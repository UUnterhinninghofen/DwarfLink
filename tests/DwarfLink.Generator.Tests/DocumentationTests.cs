using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using DwarfLink.Cli;
using DwarfLink.Projection;
using Xunit;

namespace DwarfLink.Generator.Tests;

/// <summary>Runs the examples in <c>docs/</c>.</summary>
public sealed class DocumentationTests
{
    /// <summary>The project file and the C# of the first steps work with the test firmware.</summary>
    [Fact]
    public void GettingStarted()
    {
        string text = ReadDocument("getting-started.md");
        using TemporaryFolder folder = new TemporaryFolder();
        folder.Write("firmware/dwarflink.json", GetBlock(text, "json"));
        folder.Write("firmware/build/firmware.elf", string.Empty);
        File.Copy(GeneratedProject.GetElfPath("fw_cm4_dwarf5"), Path.Combine(folder.Path, "firmware", "build", "firmware.elf"), overwrite: true);
        using StringWriter output = new StringWriter();
        using StringWriter error = new StringWriter();
        Assert.Equal((0, string.Empty), (Program.Run([], Path.Combine(folder.Path, "firmware"), output, error), error.ToString()));
        Assert.True(File.Exists(Path.Combine(folder.Path, "pc", "Generated", "Firmware.cs")));

        // The usings, then the statements as the body of a method.
        string[] parts = GetBlock(text, "csharp").Replace("\"firmware.elf\"", "elf", StringComparison.Ordinal).Split("\n\n", 2);
        SortedDictionary<string, string> files = GeneratedProject.Generate("fw_cm4_dwarf5");
        files.Add("Example.cs", $$"""
            #pragma warning disable CS1591, CS0219
            {{parts[0]}}

            public static class Example
            {
                public static void Run(string elf)
                {
            {{parts[1]}}
                }
            }
            """);
        Type type = Assert.IsType<Type>(GeneratedProject.Compile(files).GetType("Example"), exactMatch: false);
        type.GetMethod("Run")?.Invoke(null, BindingFlags.DoNotWrapExceptions, null, [GeneratedProject.GetElfPath("fw_cm4_dwarf5")], null);
    }

    /// <summary>The calls of the last step compile with the code for the RPC test firmware.</summary>
    [Fact]
    public void CallFunctions()
    {
        string text = ReadDocument("getting-started.md");
        string[] parts = GetBlock(text[text.IndexOf("## 4.", StringComparison.Ordinal)..], "csharp").Split("\n\n", 2);
        SortedDictionary<string, string> files = GeneratedProject.Generate("functions_cm4_dwarf5");
        files.Add("Example.cs", $$"""
            #pragma warning disable CS1591, CS0219
            {{parts[0]}}

            public static class Example
            {
                public static void Run(IMemoryAccess link)
                {
            {{parts[1]}}
                }
            }
            """);
        GeneratedProject.Compile(files);
    }

    /// <summary>The example target can be used as it is described.</summary>
    [Fact]
    public void WritingATarget()
    {
        using TemporaryFolder folder = new TemporaryFolder();
        foreach (Match match in Regex.Matches(ReadDocument("writing-a-target.md"), @"^`(\.dwarflink/[^`]+)`:\n\n```\w+\n(.*?)^```", RegexOptions.Multiline | RegexOptions.Singleline))
        {
            folder.Write(match.Groups[1].Value, match.Groups[2].Value);
        }

        using StringWriter output = new StringWriter();
        using StringWriter error = new StringWriter();
        string[] args = ["--elf", GeneratedProject.GetElfPath("fw_cm4_dwarf5"), "--target", "markdown", "--out", "doc"];
        Assert.Equal((0, string.Empty), (Program.Run(args, folder.Path, output, error), error.ToString()));
        Assert.StartsWith(
            """
            # Variables of fw_cm4_dwarf5.elf

            | Name | Type | Address | Size |
            |---|---|---|---|
            | motor | `struct Motor` | 0x20000000 | 84 |
            | big | `int64_t` | 0x20000058 | 8 |

            """.ReplaceLineEndings("\n"),
            folder.Read("doc/Variables.md"),
            StringComparison.Ordinal);
    }

    /// <summary>The configuration reference names every setting, and its example is valid.</summary>
    [Fact]
    public void ConfigurationReference()
    {
        string text = ReadDocument("configuration.md");
        IEnumerable<string> settings = new[] { typeof(Profile), typeof(NamingConfiguration), typeof(NamingRule) }
            .SelectMany(type => type.GetProperties())
            .Select(property => JsonNamingPolicy.CamelCase.ConvertName(property.Name));
        Assert.All(settings, setting => Assert.Contains($"`{setting}`", text, StringComparison.Ordinal));

        using TemporaryFolder folder = new TemporaryFolder();
        folder.Write("own.json", GetBlock(text, "json"));
        SortedDictionary<string, string> files = GeneratedProject.Generate("fw_cm4_dwarf5", "--profile", Path.Combine(folder.Path, "own.json"));
        GeneratedProject.Compile(files);
        Assert.Contains("public MotorView MainMotor =>", files["MainUnit.cs"], StringComparison.Ordinal);
        Assert.Contains("public short PolePairCount", files["MotorView.cs"], StringComparison.Ordinal);
    }

    private static string ReadDocument(string name)
    {
        return File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "docs", name)).ReplaceLineEndings("\n");
    }

    // The first code block of a language.
    private static string GetBlock(string text, string language)
    {
        Match match = Regex.Match(text, $"^```{language}\n(.*?)^```", RegexOptions.Multiline | RegexOptions.Singleline);
        Assert.True(match.Success);
        return match.Groups[1].Value;
    }
}
