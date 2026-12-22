using System;
using System.Collections.Generic;
using System.IO;
using ElfTools.Common;
using ElfTools.Dwarf;
using ElfTools.Elf;

namespace DwarfLink.Model;

/// <summary>The variables and types of a firmware as recorded in its debug information, independent of any target language.</summary>
/// <remarks>The model has the original C names and makes no naming, grouping or file decisions (<c>PLAN.md</c>, section 2).</remarks>
public sealed class FirmwareModel
{
    /// <summary>Whether the target stores the least significant byte first.</summary>
    public required bool IsLittleEndian { get; init; }

    /// <summary>The size of a target address in bytes: 4 or 8, from the class of the ELF file.</summary>
    public required int AddressSize { get; init; }

    /// <summary>The compile units in the order of the debug information, including those without variables.</summary>
    public required IReadOnlyList<FirmwareUnit> Units { get; init; }

    /// <summary>
    /// The distinct structs, unions and enums that the variables use directly or through members, elements and pointers,
    /// in the order of first use. Different types can have the same name.
    /// </summary>
    public required IReadOnlyList<NamedType> Types { get; init; }

    /// <summary>
    /// The C names of the variables that the debug information describes but the linker removed from the image, because
    /// nothing uses them (<c>--gc-sections</c>). They are not in <see cref="Units"/>.
    /// </summary>
    public required IReadOnlyList<string> RemovedVariables { get; init; }

    /// <summary>Reads the model of a firmware from its ELF file.</summary>
    /// <param name="path">The path of the ELF file.</param>
    /// <param name="options">What to include, or <see langword="null"/> for the defaults.</param>
    /// <returns>The model; the file is closed again.</returns>
    /// <exception cref="ModelException">The file is not a valid ELF file or has no usable debug information.</exception>
    /// <exception cref="IOException">The file cannot be read.</exception>
    /// <example>
    /// <code>
    /// FirmwareModel model = FirmwareModel.Load("build/firmware.elf");
    /// foreach (FirmwareUnit unit in model.Units)
    /// {
    ///     foreach (Variable variable in unit.Variables)
    ///     {
    ///         Console.WriteLine($"{unit.File.Path}: {variable.Name} at 0x{variable.Address:x}");
    ///     }
    /// }
    /// </code>
    /// </example>
    public static FirmwareModel Load(string path, ModelOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(path);
        try
        {
            using ElfFile elf = ElfFile.Open(path);
            if (!elf.HasDwarfInfo(strict: true))
            {
                throw new ModelException($"'{path}' has no DWARF debug information. Compile the firmware with -g and do not strip the ELF file.");
            }

            return new ModelBuilder(elf, options ?? new ModelOptions()).Build();
        }
        catch (Exception exception) when (exception is ElfException or DwarfException or NotSupportedException or KeyNotFoundException)
        {
            throw new ModelException($"The debug information of '{path}' cannot be read: {exception.Message}", exception);
        }
    }
}
