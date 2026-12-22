using DwarfLink.Model;

namespace DwarfLink.Projection;

/// <summary>A variable or a member of one in the symbol table of the generated code.</summary>
public sealed class SymbolView
{
    /// <summary>The path of C names, for example <c>main.motor.speed</c>.</summary>
    public required string Path { get; init; }

    /// <summary>The address; for a bit field that of its storage bytes.</summary>
    public required ulong Address { get; init; }

    /// <summary>The size in bytes; for a bit field that of its storage bytes.</summary>
    public required int Size { get; init; }

    /// <summary>The type as written in C.</summary>
    public required string CType { get; init; }

    /// <summary>The position of a bit field, or <see langword="null"/>.</summary>
    public required BitField? BitField { get; init; }
}
