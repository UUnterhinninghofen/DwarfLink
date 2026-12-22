using System;
using System.IO;
using System.Linq;
using Xunit;

namespace DwarfLink.Model.Tests;

/// <summary>The ELF files of <c>testfirmware/</c>, copied next to the tests.</summary>
internal static class TestFirmware
{
    /// <summary>The names of all ELF files, without extension, as test data.</summary>
    /// <returns>One row per file.</returns>
    public static TheoryData<string> GetNames()
    {
        return new TheoryData<string>(Directory.GetFiles(GetPath(string.Empty), "*.elf").Select(path => Path.GetFileNameWithoutExtension(path)).Order(StringComparer.Ordinal));
    }

    /// <summary>Builds the path of a file.</summary>
    /// <param name="relativePath">The path relative to <c>testfirmware/</c>.</param>
    /// <returns>The absolute path.</returns>
    internal static string GetPath(string relativePath)
    {
        return Path.Combine(AppContext.BaseDirectory, "testfirmware", relativePath);
    }

    /// <summary>Loads the model of a test firmware.</summary>
    /// <param name="name">The name of the ELF file without extension.</param>
    /// <param name="options">What the model contains; <see langword="null"/> for the default.</param>
    /// <returns>The model.</returns>
    internal static FirmwareModel Load(string name, ModelOptions? options = null)
    {
        return FirmwareModel.Load(GetPath(name + ".elf"), options);
    }

    /// <summary>Finds a variable that is defined at file level.</summary>
    /// <param name="model">The model.</param>
    /// <param name="name">The C name.</param>
    /// <returns>The variable.</returns>
    internal static Variable GetVariable(this FirmwareModel model, string name)
    {
        return model.Units.SelectMany(unit => unit.Variables).Single(variable => variable.Name == name);
    }
}
