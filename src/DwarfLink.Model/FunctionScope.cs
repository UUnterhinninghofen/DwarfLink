using System.Collections.Generic;

namespace DwarfLink.Model;

/// <summary>A function that has static locals.</summary>
public sealed class FunctionScope
{
    /// <summary>The C name of the function.</summary>
    public required string Name { get; init; }

    /// <summary>
    /// The static locals in declaration order, including those of nested blocks. Two blocks can each have a static
    /// local of the same name; both are listed.
    /// </summary>
    public required IReadOnlyList<Variable> StaticLocals { get; init; }
}
