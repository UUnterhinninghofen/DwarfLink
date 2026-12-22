namespace DwarfLink.Model;

/// <summary>A variable with a fixed address: a global variable, a file-static variable or a static local.</summary>
public sealed record Variable
{
    /// <summary>The C name.</summary>
    public required string Name { get; init; }

    /// <summary>The address in the memory of the target.</summary>
    public required ulong Address { get; init; }

    /// <summary>The type.</summary>
    public required ModelType Type { get; init; }

    /// <summary>The type as written in the C sources, with typedef names and qualifiers, for example <c>const uint8_t[4]</c>.</summary>
    public required string TypeName { get; init; }

    /// <summary>Whether the variable, or for an array its elements, are <c>const</c> and must not be written.</summary>
    public required bool IsConst { get; init; }

    /// <summary>Whether other units can refer to the variable by name (<c>DW_AT_external</c>); <see langword="false"/> for <c>static</c> ones.</summary>
    public required bool IsExternal { get; init; }

    /// <summary>The place of the declaration, or <see langword="null"/> if the compiler does not record it.</summary>
    public required SourceLocation? Location { get; init; }
}
