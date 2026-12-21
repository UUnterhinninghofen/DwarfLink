using System.Collections.Generic;

namespace DwarfLink.Model;

/// <summary>An enum.</summary>
public sealed class EnumType : NamedType
{
    /// <summary>Initializes an enum type.</summary>
    /// <param name="name">The name.</param>
    /// <param name="size">The size in bytes, or <see langword="null"/> for an incomplete type.</param>
    /// <param name="isSigned">Whether the underlying integer is signed.</param>
    /// <param name="enumerators">The named values in declaration order.</param>
    /// <param name="isIncomplete">Whether the type is only declared.</param>
    /// <param name="location">The source location of the declaration.</param>
    public EnumType(string? name, ulong? size, bool isSigned, IReadOnlyList<Enumerator> enumerators, bool isIncomplete, SourceLocation? location)
        : base(name, size, isIncomplete, location)
    {
        IsSigned = isSigned;
        Enumerators = enumerators;
    }

    /// <summary>Whether the underlying integer is signed.</summary>
    public bool IsSigned { get; }

    /// <summary>The named values in declaration order; several names can share a value.</summary>
    public IReadOnlyList<Enumerator> Enumerators { get; }
}
