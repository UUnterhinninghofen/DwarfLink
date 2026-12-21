using System.Collections.Generic;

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
}
