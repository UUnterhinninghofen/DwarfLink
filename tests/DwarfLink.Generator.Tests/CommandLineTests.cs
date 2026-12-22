using System;
using System.IO;
using DwarfLink.Cli;
using Xunit;

namespace DwarfLink.Generator.Tests;

/// <summary>Tests of the command line with a small target of a project.</summary>
public sealed class CommandLineTests : IDisposable
{
    private const string Definition = """
        {
          "displayName": "Test", "viewModelVersion": 1, "defaultProfile": "plain", "fileExtension": ".txt",
          "identifiers": { "caseSensitive": true, "keywords": [], "escape": "{0}" },
          "types": { "uint32": "u32", "float32": "f32" }
        }
        """;

    private readonly TemporaryFolder folder = new TemporaryFolder();

    /// <summary>Writes a target with one template and a project that uses it.</summary>
    public CommandLineTests()
    {
        folder.Write(".dwarflink/targets/test/target.json", Definition);
        folder.Write(".dwarflink/targets/test/profiles/plain.json", """{ "files": "single", "naming": { "variable": { "case": "Pascal" } } }""");
        folder.Write(".dwarflink/targets/test/templates/file.sbn", """
            {{ firmware.source_name }} {{ firmware.namespace }}
            {{~ for variable in firmware.root.variables ~}}
            {{ include 'variable.sbn' variable }}
            {{~ end ~}}
            """);
        folder.Write(".dwarflink/targets/test/templates/variable.sbn", "{{ $1.name }} 0x{{ hex $1.address }} {{ xml $1.c_type }} {{ convert_case $1.c_name 'camel' }}");
        File.Copy(Path.Combine(AppContext.BaseDirectory, "testfirmware", "removed_cm4_dwarf5.elf"), Path.Combine(folder.Path, "firmware.elf"));
        folder.Write("dwarflink.json", """{ "elf": "firmware.elf", "outputs": [{ "target": "test", "out": "out", "options": { "namespace": "A" } }] }""");
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        folder.Dispose();
    }

    /// <summary>Generates the outputs of the project file.</summary>
    [Fact]
    public void Project()
    {
        (int exitCode, string output, string error) = Run();

        Assert.Empty(error);
        Assert.Equal(0, exitCode);
        Assert.Contains("3 variables are left out", output, StringComparison.Ordinal);
        Assert.Contains("test: 1 files", output, StringComparison.Ordinal);
        Assert.Equal("firmware.elf A\nUsedAtZero 0x00000000 uint32_t usedAtZero\n", folder.Read("out/Firmware.txt"));
    }

    /// <summary>Options of the command line replace those of the project, which replace those of the profile.</summary>
    [Fact]
    public void OptionsTakePrecedence()
    {
        folder.Write("own.json", """{ "extends": "plain", "namespace": "Own", "naming": { "variable": { "suffix": "_x" } } }""");

        (int exitCode, _, string error) = Run("--set", "namespace=B", "--set=naming.variable.case=Keep", "--out=other", "--profile", "own.json");

        Assert.Equal((0, string.Empty), (exitCode, error));
        Assert.StartsWith("firmware.elf B\nused_at_zero_x ", folder.Read("other/Firmware.txt"), StringComparison.Ordinal);
    }

    /// <summary>Without a project file the command line needs the ELF file, the target and the folder.</summary>
    [Fact]
    public void WithoutProjectFile()
    {
        File.Delete(Path.Combine(folder.Path, "dwarflink.json"));

        Assert.Equal(2, Run().ExitCode);
        Assert.Equal((0, string.Empty), Run("--elf", "firmware.elf", "--target", "test", "--out", "out") is (int exitCode, _, string error) ? (exitCode, error) : default);
        Assert.True(folder.Exists("out/Firmware.txt"));
    }

    /// <summary>Mistakes give an exit code and a message that names the cause, and nothing is written.</summary>
    /// <param name="arguments">The arguments, separated by spaces.</param>
    /// <param name="exitCode">The exit code.</param>
    /// <param name="message">A part of the message.</param>
    [Theory]
    [InlineData("--unknown", 2, "--unknown")]
    [InlineData("--out", 2, "--out")]
    [InlineData("generate", 2, "generate")]
    [InlineData("--set x", 2, "name=value")]
    [InlineData("--project missing.json", 2, "missing.json")]
    [InlineData("--target csharp", 2, "csharp")]
    [InlineData("--target-dir missing", 2, "missing")]
    [InlineData("--elf missing.elf", 1, "missing.elf")]
    [InlineData("--elf dwarflink.json", 1, "dwarflink.json")]
    [InlineData("--profile missing", 1, "'missing'")]
    [InlineData("--set grouping=x", 1, "grouping")]
    [InlineData("--set colour=x", 1, "colour")]
    [InlineData("--target basic --out out", 1, "Available: csharp, matlab, test")]
    public void Errors(string arguments, int exitCode, string message)
    {
        (int actualExitCode, _, string error) = Run(arguments.Split(' '));

        Assert.Equal(exitCode, actualExitCode);
        Assert.StartsWith("dwarflink: error: ", error, StringComparison.Ordinal);
        Assert.Contains(message, error, StringComparison.Ordinal);
        Assert.False(folder.Exists("out/Firmware.txt"));
    }

    /// <summary>An error in a template is reported with its file and line.</summary>
    /// <param name="template">The content of the template.</param>
    /// <param name="message">A part of the message.</param>
    [Theory]
    [InlineData("\n{{ $1.colour }}", "colour")]
    [InlineData("\n{{ colour }}", "colour")]
    [InlineData("\n{{ if }}", "if")]
    [InlineData("\n{{ include 'missing.sbn' }}", "missing.sbn")]
    public void TemplateErrors(string template, string message)
    {
        folder.Write(".dwarflink/targets/test/templates/variable.sbn", template);

        (int exitCode, _, string error) = Run();

        Assert.Equal(1, exitCode);
        Assert.Contains(message, error, StringComparison.Ordinal);
        Assert.Contains("variable.sbn(2", error, StringComparison.Ordinal);
    }

    /// <summary>Templates for another version of the view model give a warning that names the changed ones.</summary>
    [Fact]
    public void OtherViewModelVersion()
    {
        folder.Write(".dwarflink/targets/test/target.json", Definition.Replace("\"viewModelVersion\": 1", "\"viewModelVersion\": 0", StringComparison.Ordinal));

        (int exitCode, _, string error) = Run();

        Assert.Equal(0, exitCode);
        Assert.Contains("file.sbn, variable.sbn", error, StringComparison.Ordinal);
    }

    /// <summary>A target can be exported, but does not replace existing files.</summary>
    [Fact]
    public void TargetCommands()
    {
        Assert.Contains("csharp: c-names, idiomatic", Run("target", "list").Output, StringComparison.Ordinal);

        Assert.Equal(0, Run("target", "export", "csharp", "exported").ExitCode);
        Assert.True(folder.Exists("exported/csharp/profiles/idiomatic.json"));
        Assert.Equal(1, Run("target", "export", "csharp", "exported").ExitCode);
        Assert.Equal(1, Run("target", "export", "missing", "exported").ExitCode);
    }

    /// <summary>Help and version are printed without a project.</summary>
    [Fact]
    public void HelpAndVersion()
    {
        Assert.Contains("--target-dir", Run("--help").Output, StringComparison.Ordinal);
        Assert.NotEmpty(Run("--version").Output.Trim());
    }

    private (int ExitCode, string Output, string Error) Run(params string[] args)
    {
        using StringWriter output = new StringWriter();
        using StringWriter error = new StringWriter();
        int exitCode = Program.Run(args, folder.Path, output, error);
        return (exitCode, output.ToString(), error.ToString());
    }
}
