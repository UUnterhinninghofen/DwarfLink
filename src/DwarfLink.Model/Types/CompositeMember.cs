namespace DwarfLink.Model;

/// <summary>A member of a struct or union.</summary>
public sealed record CompositeMember
{
    /// <summary>The name, or <see langword="null"/> for an anonymous struct or union member.</summary>
    public required string? Name { get; init; }

    /// <summary>The type.</summary>
    public required ModelType Type { get; init; }

    /// <summary>The type as written in the C sources, with typedef names and qualifiers, for example <c>const uint8_t[4]</c>.</summary>
    public required string TypeName { get; init; }

    /// <summary>Whether the member, or for an array its elements, are <c>const</c> and must not be written.</summary>
    public required bool IsConst { get; init; }

    /// <summary>The offset from the start of the struct in bytes; for a bit field the offset of its storage bytes.</summary>
    public required ulong Offset { get; init; }

    /// <summary>The position inside the storage bytes for a bit field, else <see langword="null"/>.</summary>
    public required BitField? BitField { get; init; }

    /// <summary>The place of the declaration, or <see langword="null"/> if the compiler does not record it.</summary>
    public required SourceLocation? Location { get; init; }
}
