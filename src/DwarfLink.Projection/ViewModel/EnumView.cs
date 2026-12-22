using System.Collections.Generic;

namespace DwarfLink.Projection;

/// <summary>An enum.</summary>
public sealed class EnumView
{
    /// <summary>The name in the generated code.</summary>
    public required string Name { get; init; }

    /// <summary>The namespace.</summary>
    public required string Namespace { get; init; }

    /// <summary>The type as in C with its keyword, for example <c>enum Mode_t</c>; also the key in <see cref="NamingConfiguration.Rename"/>.</summary>
    public required string Path { get; init; }

    /// <summary>The place of the declaration as <c>file:line</c>, or <see langword="null"/>.</summary>
    public required string? Location { get; init; }

    /// <summary>The integer type of the language that has the size and sign of the enum.</summary>
    public required string UnderlyingType { get; init; }

    /// <summary>The enumerators.</summary>
    public required IReadOnlyList<EnumItemView> Items { get; init; }
}

/// <summary>An enumerator.</summary>
public sealed class EnumItemView
{
    /// <summary>The name in the generated code.</summary>
    public required string Name { get; init; }

    /// <summary>The C name.</summary>
    public required string CName { get; init; }

    /// <summary>The value in decimal digits; a text, because it can have 64 bits with or without a sign.</summary>
    public required string Value { get; init; }
}
