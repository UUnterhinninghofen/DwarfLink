using System.Collections.Generic;

namespace DwarfLink.Model;

/// <summary>A struct or a union.</summary>
public abstract class CompositeType : NamedType
{
    /// <summary>Initializes the type without members and restricts the variants to this assembly.</summary>
    /// <param name="name">The name.</param>
    /// <param name="size">The size in bytes, or <see langword="null"/> for an incomplete type.</param>
    /// <param name="isIncomplete">Whether the type is only declared.</param>
    /// <param name="location">The source location of the declaration.</param>
    private protected CompositeType(string? name, ulong? size, bool isIncomplete, SourceLocation? location)
        : base(name, size, isIncomplete, location)
    {
    }

    /// <summary>The members in declaration order. Unnamed bit fields are padding and not listed.</summary>
    /// <remarks>Set after construction, because a member can point to the type itself.</remarks>
    public IReadOnlyList<CompositeMember> Members { get; internal set; } = [];
}
