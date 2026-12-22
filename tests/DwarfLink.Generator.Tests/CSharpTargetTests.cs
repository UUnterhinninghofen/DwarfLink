using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using DwarfLink.Model;
using Xunit;

namespace DwarfLink.Generator.Tests;

/// <summary>Generates C# from the test ELFs, compiles it and runs it.</summary>
public sealed class CSharpTargetTests
{
    /// <summary>All test ELFs with both profiles.</summary>
    /// <returns>The name of the ELF file and of the profile.</returns>
    public static TheoryData<string, string> GetFirmwareAndProfiles()
    {
        TheoryData<string, string> data = new TheoryData<string, string>();
        foreach (string path in Directory.GetFiles(Path.GetDirectoryName(GeneratedProject.GetElfPath("x")) ?? string.Empty, "*.elf").Order(StringComparer.Ordinal))
        {
            data.Add(Path.GetFileNameWithoutExtension(path), "idiomatic");
            data.Add(Path.GetFileNameWithoutExtension(path), "c-names");
        }

        return data;
    }

    /// <summary>The code for every test ELF compiles without a warning.</summary>
    /// <param name="firmware">The name of the ELF file.</param>
    /// <param name="profile">The name of the profile.</param>
    [Theory]
    [MemberData(nameof(GetFirmwareAndProfiles))]
    public void CompilesWithoutWarnings(string firmware, string profile)
    {
        GeneratedProject.Compile(GeneratedProject.Generate(firmware, "--profile", profile));
    }

    /// <summary>The code compiles with every value of the profile.</summary>
    /// <param name="options">The values, separated by spaces.</param>
    [Theory]
    [InlineData("grouping=perUnit folders=byKind")]
    [InlineData("grouping=flat files=perUnit")]
    [InlineData("grouping=sourceTree folders=sourceTree")]
    [InlineData("grouping=sourceTree files=perUnit folders=sourceTree")]
    [InlineData("files=single")]
    [InlineData("files=single typePlacement=byHeader")]
    [InlineData("files=perUnit typePlacement=byHeader")]
    [InlineData("typePlacement=byHeader namespace=Company.Mcu rootName=Board")]
    [InlineData("generateSnapshots=false")]
    [InlineData("generateSnapshots=false includeStaticLocals=false files=single")]
    [InlineData("writableConst=true")]
    public void CompilesWithOptions(string options)
    {
        foreach (string firmware in new[] { "fw_cm4_dwarf5", "edge_x64_dwarf5" })
        {
            GeneratedProject.Compile(GeneratedProject.Generate(firmware, options.Split(' ').SelectMany(option => new[] { "--set", option })));
        }
    }

    /// <summary>The code compiles with every selection of functions.</summary>
    /// <param name="options">The values, separated by spaces.</param>
    [Theory]
    [InlineData("functions=none")]
    [InlineData("functions=all collisions=suffix")]
    [InlineData("functions=external generateSnapshots=false")]
    [InlineData("functions=external files=perUnit typePlacement=byHeader")]
    [InlineData("functions=external files=single folders=byKind writableConst=true")]
    public void CompilesFunctionsWithOptions(string options)
    {
        foreach (string firmware in new[] { "functions_cm4_dwarf5", "signatures_cm0_dwarf4" })
        {
            GeneratedProject.Compile(GeneratedProject.Generate(firmware, options.Split(' ').SelectMany(option => new[] { "--set", option })));
        }
    }

    /// <summary>The generated code calls functions of a firmware that runs in an emulator (<c>GeneratedCode/FunctionChecks.cs</c>).</summary>
    /// <param name="firmware">The name of the ELF file.</param>
    /// <param name="cpu">Its CPU.</param>
    [Theory]
    [InlineData("functions_cm4_dwarf5", "cm4")]
    [InlineData("functions_cm0_dwarf4", "cm0")]
    public void CallsFunctions(string firmware, string cpu)
    {
        string? python = Environment.GetEnvironmentVariable(EmulatedFirmware.PythonVariable);
        Assert.SkipWhen(string.IsNullOrEmpty(python), $"The environment variable {EmulatedFirmware.PythonVariable} is not set.");
        SortedDictionary<string, string> files = GeneratedProject.Generate(firmware);
        files.Add("FunctionChecks.cs", File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "GeneratedCode", "FunctionChecks.cs")));
        Type type = Assert.IsType<Type>(GeneratedProject.Compile(files).GetType("FunctionChecks"), exactMatch: false);
        MethodInfo run = Assert.IsType<MethodInfo>(type.GetMethod("Run"), exactMatch: false);

        string elf = GeneratedProject.GetElfPath(firmware);
        ulong add = FirmwareModel.Load(elf, new ModelOptions { IncludeFunctions = true })
            .Units.SelectMany(unit => unit.Subprograms).Single(function => function.Name == "add").Address | 1;
        using EmulatedFirmware access = new EmulatedFirmware(python ?? string.Empty, elf, cpu);
        run.Invoke(null, BindingFlags.DoNotWrapExceptions, null, [access, add], null);
    }

    /// <summary>The generated code reads and writes the initial values of the firmware (<c>GeneratedCode/*.cs</c>).</summary>
    /// <param name="firmware">The name of the ELF file.</param>
    /// <param name="checks">The name of the class with the checks.</param>
    /// <param name="options">Values of the profile, separated by spaces.</param>
    [Theory]
    [InlineData("fw_cm4_dwarf4", "MotorChecks", "")]
    [InlineData("fw_cm4_dwarf5", "MotorChecks", "")]
    [InlineData("fw_x64_dwarf3", "MotorChecks", "")]
    [InlineData("edge_ppc_dwarf2", "EdgeCaseChecks", "")]
    [InlineData("edge_ppc_dwarf4", "EdgeCaseChecks", "")]
    [InlineData("edge_x64_dwarf5", "EdgeCaseChecks", "")]
    [InlineData("fw_cm4_dwarf5", "WritableConstChecks", "writableConst=true")]
    public void AccessesInitialValues(string firmware, string checks, string options)
    {
        SortedDictionary<string, string> files = GeneratedProject.Generate(
            firmware,
            options.Split(' ', StringSplitOptions.RemoveEmptyEntries).SelectMany(option => new[] { "--set", option }));
        files.Add(checks + ".cs", File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "GeneratedCode", checks + ".cs")));

        Type type = Assert.IsType<Type>(GeneratedProject.Compile(files).GetType(checks), exactMatch: false);
        MethodInfo run = Assert.IsType<MethodInfo>(type.GetMethod("Run"), exactMatch: false);
        run.Invoke(null, BindingFlags.DoNotWrapExceptions, null, [GeneratedProject.GetElfPath(firmware)], null);
    }
}
