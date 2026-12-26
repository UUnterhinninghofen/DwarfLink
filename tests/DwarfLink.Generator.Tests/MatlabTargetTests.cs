using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using DwarfLink.Cli;
using DwarfLink.Model;
using Xunit;

namespace DwarfLink.Generator.Tests;

/// <summary>Generates MATLAB code from the test ELFs and runs it in Octave with the checks in <c>tests/matlab</c>.</summary>
/// <remarks>Octave is a free program that runs most MATLAB code. The checks can also be run in MATLAB, see <c>runtimes/matlab/README.md</c>.</remarks>
public sealed class MatlabTargetTests
{
    /// <summary>The environment variable with the path of <c>octave-cli</c>.</summary>
    private const string OctaveVariable = "DWARFLINK_OCTAVE";

    /// <summary>The environment variable with the path of <c>gdbserver</c>.</summary>
    private const string GdbServerVariable = "DWARFLINK_GDBSERVER";

    private static readonly TimeSpan timeout = TimeSpan.FromMinutes(5);

    /// <summary>Every file contains one class or function with the name of the file.</summary>
    /// <param name="profile">The name of the profile.</param>
    [Theory]
    [InlineData("idiomatic")]
    [InlineData("c-names")]
    public void WritesOneTypePerFile(string profile)
    {
        foreach (string firmware in GetFirmware())
        {
            using TemporaryFolder folder = new TemporaryFolder();
            Generate(folder, firmware, "--profile", profile);
            string[] files = Directory.GetFiles(folder.Path, "*.m", SearchOption.AllDirectories);
            Assert.NotEmpty(files);
            Assert.All(files, file =>
            {
                Assert.Equal("+mcu", Path.GetFileName(Path.GetDirectoryName(file)));
                Match start = Regex.Match(File.ReadAllText(file), @"\A(?:classdef|function \w+ =) (\w+)");
                Assert.Equal(Path.GetFileNameWithoutExtension(file), start.Groups[1].Value);
            });
        }
    }

    /// <summary>The runtime works without generated code.</summary>
    [Fact]
    public void Runtime()
    {
        RunOctave([], "runtimeChecks();");
    }

    /// <summary>The generated code reads and writes the initial values of the firmware.</summary>
    /// <param name="firmware">The name of the ELF file.</param>
    /// <param name="checks">The name of the function with the checks.</param>
    /// <param name="options">Values of the profile, separated by spaces.</param>
    [Theory]
    [InlineData("fw_cm4_dwarf4", "motorChecks", "")]
    [InlineData("fw_cm4_dwarf5", "motorChecks", "")]
    [InlineData("fw_x64_dwarf3", "motorChecks", "")]
    [InlineData("edge_ppc_dwarf2", "edgeCaseChecks", "")]
    [InlineData("edge_ppc_dwarf4", "edgeCaseChecks", "")]
    [InlineData("edge_x64_dwarf5", "edgeCaseChecks", "")]
    [InlineData("fw_cm4_dwarf5", "writableConstChecks", "writableConst=true")]
    public void AccessesInitialValues(string firmware, string checks, string options)
    {
        using TemporaryFolder folder = new TemporaryFolder();
        Generate(folder, firmware, GetArguments(options));
        RunOctave([folder.Path], $"{checks}({Quote(GeneratedProject.GetElfPath(firmware))});");
    }

    /// <summary>Octave loads all generated files of all test ELFs, and reads and writes all their data.</summary>
    /// <param name="options">Values of the profile, separated by spaces.</param>
    /// <param name="profile">The name of the profile.</param>
    [Theory]
    [InlineData("", "idiomatic")]
    [InlineData("", "c-names")]
    [InlineData("grouping=perUnit typePlacement=byHeader", "idiomatic")]
    [InlineData("grouping=sourceTree writableConst=true", "idiomatic")]
    [InlineData("grouping=flat generateSnapshots=false functions=all collisions=suffix", "idiomatic")]
    public void LoadsAndUsesEverything(string options, string profile)
    {
        // One package for each firmware, so that one start of Octave is enough.
        using TemporaryFolder folder = new TemporaryFolder();
        List<string> commands = new List<string>();
        foreach (string firmware in GetFirmware())
        {
            string root = Path.Combine(folder.Path, firmware);
            Generate(folder, firmware, ["--profile", profile, "--set", "namespace=" + firmware, "--out", root, .. GetArguments(options)]);
            commands.Add($"addpath({Quote(root)}); packageChecks({Quote(root)}, {Quote(GeneratedProject.GetElfPath(firmware))}, {Quote(firmware)});");
        }

        RunOctave([], string.Join('\n', commands));
    }

    /// <summary>The generated code calls functions of a firmware that runs in an emulator.</summary>
    /// <param name="firmware">The name of the ELF file.</param>
    /// <param name="cpu">Its CPU.</param>
    [Theory]
    [InlineData("functions_cm4_dwarf5", "cm4")]
    [InlineData("functions_cm0_dwarf4", "cm0")]
    public void CallsFunctions(string firmware, string cpu)
    {
        string? python = Environment.GetEnvironmentVariable(EmulatedFirmware.PythonVariable);
        Assert.SkipWhen(string.IsNullOrEmpty(python), $"The environment variable {EmulatedFirmware.PythonVariable} is not set.");
        string elf = GeneratedProject.GetElfPath(firmware);
        ulong add = FirmwareModel.Load(elf, new ModelOptions { IncludeFunctions = true })
            .Units.SelectMany(unit => unit.Subprograms).Single(function => function.Name == "add").Address | 1;
        using TemporaryFolder folder = new TemporaryFolder();
        Generate(folder, firmware);

        string script = Path.Combine(AppContext.BaseDirectory, "prototype", "rpc", "serve.py");
        RunOctave(
            [folder.Path],
            $"access = EmulatedFirmware({Quote(python ?? string.Empty)}, {Quote(script)}, {Quote(elf)}, '{cpu}'); functionChecks(access, {add}); access.stop();");
    }

    /// <summary>The generated code accesses a running Linux program through gdbserver.</summary>
    [Fact]
    public void AccessesRunningProgram()
    {
        string? server = Environment.GetEnvironmentVariable(GdbServerVariable);
        Assert.SkipWhen(string.IsNullOrEmpty(server) || OperatingSystem.IsWindows(), $"The environment variable {GdbServerVariable} is not set.");
        using TemporaryFolder folder = new TemporaryFolder();
        Generate(folder, "fw_x64_dwarf3");
        string program = Path.Combine(folder.Path, "firmware");
        File.Copy(GeneratedProject.GetElfPath("fw_x64_dwarf3"), program);
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(program, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        // Port 0: gdbserver takes a free one and prints it.
        ProcessStartInfo start = new ProcessStartInfo(server ?? string.Empty, [":0", program]) { RedirectStandardError = true };
        using Process process = Process.Start(start) ?? throw new InvalidOperationException("gdbserver does not start.");
        try
        {
            string processId = ReadNumber(process.StandardError, @"pid = (\d+)");
            string port = ReadNumber(process.StandardError, @"Listening on port (\d+)");
            RunOctave([folder.Path], $"pkg load instrument-control; gdbServerChecks({port}, {processId});");
        }
        finally
        {
            process.Kill(entireProcessTree: true);
        }
    }

    /// <summary>The MATLAB examples of the documentation run.</summary>
    [Fact]
    public void DocumentationExample()
    {
        string text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "docs", "matlab.md")).ReplaceLineEndings("\n");
        string example = Regex.Match(text, "^```matlab\n(.*?)^```", RegexOptions.Multiline | RegexOptions.Singleline).Groups[1].Value;
        Assert.Contains("'firmware.elf'", example, StringComparison.Ordinal);
        using TemporaryFolder folder = new TemporaryFolder();
        Generate(folder, "fw_cm4_dwarf5");
        RunOctave([folder.Path], example.Replace("'firmware.elf'", Quote(GeneratedProject.GetElfPath("fw_cm4_dwarf5")), StringComparison.Ordinal));
    }

    private static string ReadNumber(StreamReader reader, string pattern)
    {
        while (reader.ReadLine() is string line)
        {
            Match match = Regex.Match(line, pattern);
            if (match.Success)
            {
                return match.Groups[1].Value;
            }
        }

        throw new InvalidOperationException($"gdbserver does not print '{pattern}'.");
    }

    private static IEnumerable<string> GetFirmware()
    {
        return Directory.GetFiles(Path.GetDirectoryName(GeneratedProject.GetElfPath("x")) ?? string.Empty, "*.elf")
            .Select(path => Path.GetFileNameWithoutExtension(path))
            .Order(StringComparer.Ordinal);
    }

    private static string[] GetArguments(string options)
    {
        return options.Split(' ', StringSplitOptions.RemoveEmptyEntries).SelectMany(option => new[] { "--set", option }).ToArray();
    }

    // Writes the package into the folder, unless the options name another one.
    private static void Generate(TemporaryFolder folder, string firmware, params string[] options)
    {
        using StringWriter output = new StringWriter();
        using StringWriter error = new StringWriter();
        string[] target = options.Contains("--out") ? [] : ["--out", folder.Path];
        int exitCode = Program.Run(["--elf", GeneratedProject.GetElfPath(firmware), "--target", "matlab", .. target, .. options], folder.Path, output, error);
        Assert.Equal((string.Empty, 0), (error.ToString(), exitCode));
    }

    private static string Quote(string text)
    {
        return "'" + text.Replace("'", "''", StringComparison.Ordinal) + "'";
    }

    private static void RunOctave(IEnumerable<string> folders, string commands)
    {
        string? octave = Environment.GetEnvironmentVariable(OctaveVariable);
        Assert.SkipWhen(string.IsNullOrEmpty(octave), $"The environment variable {OctaveVariable} is not set.");
        IEnumerable<string> path = folders.Prepend(Path.Combine(AppContext.BaseDirectory, "matlab")).Prepend(Path.Combine(AppContext.BaseDirectory, "runtimes", "matlab"));
        string script = string.Concat(path.Select(folder => $"addpath({Quote(folder)});\n")) + commands;
        ProcessStartInfo start = new ProcessStartInfo(octave ?? string.Empty, ["--no-gui", "--norc", "--eval", script])
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        using Process process = Process.Start(start) ?? throw new InvalidOperationException("Octave does not start.");
        Task<string> output = process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
        Task<string> error = process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
        if (!process.WaitForExit(timeout))
        {
            process.Kill(entireProcessTree: true);
            Assert.Fail("Octave does not end.");
        }

        Assert.True(process.ExitCode == 0, output.GetAwaiter().GetResult() + error.GetAwaiter().GetResult());
    }
}
