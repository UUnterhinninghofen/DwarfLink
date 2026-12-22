using System.Collections.Generic;

namespace DwarfLink.Model;

/// <summary>A compile unit: one C file with the headers it includes.</summary>
public sealed class FirmwareUnit
{
    /// <summary>The primary source file.</summary>
    public required SourceFile File { get; init; }

    /// <summary>
    /// The variables the unit defines at file level, in the order of the debug information, and static locals whose
    /// function the debug information does not name.
    /// </summary>
    public required IReadOnlyList<Variable> Variables { get; init; }

    /// <summary>The functions with static locals; empty if static locals are not included.</summary>
    public required IReadOnlyList<FunctionScope> Functions { get; init; }

    /// <summary>The functions that have code in the image; empty if functions are not included.</summary>
    public IReadOnlyList<FirmwareFunction> Subprograms { get; init; } = [];
}
