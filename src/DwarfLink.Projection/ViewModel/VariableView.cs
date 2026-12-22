namespace DwarfLink.Projection;

/// <summary>A variable.</summary>
public sealed class VariableView
{
    /// <summary>The name in the generated code.</summary>
    public required string Name { get; init; }

    /// <summary>The path of C names, for example <c>main.motor</c>; also the key in <see cref="NamingConfiguration.Rename"/> and the path of the symbol.</summary>
    public required string Path { get; init; }

    /// <summary>The C name.</summary>
    public required string CName { get; init; }

    /// <summary>The type as written in C.</summary>
    public required string CType { get; init; }

    /// <summary>The place of the declaration as <c>file:line</c>, or <see langword="null"/>.</summary>
    public required string? Location { get; init; }

    /// <summary>The address.</summary>
    public required ulong Address { get; init; }

    /// <summary>The type.</summary>
    public required TypeView Type { get; init; }

    /// <summary>Whether the variable is <c>const</c> in C.</summary>
    public required bool IsConst { get; init; }

    /// <summary>Whether the generated code can write the variable.</summary>
    public required bool IsWritable { get; init; }
}
