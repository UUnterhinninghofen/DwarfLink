using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using DwarfLink.Cli;
using DwarfLink.Runtime;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace DwarfLink.Generator.Tests;

/// <summary>Generates C# with the command line and compiles it.</summary>
internal static class GeneratedProject
{
    private static readonly List<MetadataReference> references = ((string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") ?? string.Empty)
        .Split(Path.PathSeparator)
        .Append(typeof(TargetMemory).Assembly.Location)
        .Append(typeof(Assert).Assembly.Location)
        .Distinct()
        .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))
        .ToList();

    /// <summary>Gets the path of a test ELF.</summary>
    /// <param name="firmware">Its name without extension.</param>
    /// <returns>The absolute path.</returns>
    internal static string GetElfPath(string firmware)
    {
        return Path.Combine(AppContext.BaseDirectory, "testfirmware", firmware + ".elf");
    }

    /// <summary>Generates C# from a test ELF.</summary>
    /// <param name="firmware">The name of the ELF file without extension.</param>
    /// <param name="options">Further options of the command line.</param>
    /// <returns>The files by path.</returns>
    internal static SortedDictionary<string, string> Generate(string firmware, params IEnumerable<string> options)
    {
        using TemporaryFolder folder = new TemporaryFolder();
        using StringWriter output = new StringWriter();
        using StringWriter error = new StringWriter();
        string[] args = ["--elf", GetElfPath(firmware), "--target", "csharp", "--out", "out", .. options];
        int exitCode = Program.Run(args, folder.Path, output, error);
        Assert.Equal(string.Empty, error.ToString());
        Assert.Equal(0, exitCode);

        string root = Path.Combine(folder.Path, "out");
        SortedDictionary<string, string> files = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (string path in Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories))
        {
            files.Add(Path.GetRelativePath(root, path).Replace('\\', '/'), File.ReadAllText(path));
        }

        return files;
    }

    /// <summary>Compiles C# files with all warnings as errors, including those for missing or wrong XML documentation.</summary>
    /// <param name="files">The files by path.</param>
    /// <returns>The assembly.</returns>
    internal static Assembly Compile(IReadOnlyDictionary<string, string> files)
    {
        CSharpParseOptions parseOptions = new CSharpParseOptions(LanguageVersion.Latest, DocumentationMode.Diagnose);
        CSharpCompilationOptions options = new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
            .WithWarningLevel(9999)
            .WithNullableContextOptions(NullableContextOptions.Enable);
        CSharpCompilation compilation = CSharpCompilation.Create(
            "Generated",
            files.Select(file => CSharpSyntaxTree.ParseText(file.Value, parseOptions, file.Key)),
            references,
            options);
        Assert.Empty(compilation.GetDiagnostics().Where(diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning).Select(diagnostic => diagnostic.ToString()));

        using MemoryStream stream = new MemoryStream();
        Assert.True(compilation.Emit(stream).Success);
        stream.Position = 0;
        return new AssemblyLoadContext("Generated", isCollectible: true).LoadFromStream(stream);
    }
}
