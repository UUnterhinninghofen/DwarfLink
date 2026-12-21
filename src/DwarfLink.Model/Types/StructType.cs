namespace DwarfLink.Model;

/// <summary>A struct; the members follow each other in memory.</summary>
public sealed class StructType : CompositeType
{
    /// <summary>Initializes a struct without members.</summary>
    /// <param name="name">The name.</param>
    /// <param name="size">The size in bytes, or <see langword="null"/> for an incomplete type.</param>
    /// <param name="isIncomplete">Whether the type is only declared.</param>
    /// <param name="location">The source location of the declaration.</param>
    public StructType(string? name, ulong? size, bool isIncomplete, SourceLocation? location)
        : base(name, size, isIncomplete, location)
    {
    }
}
