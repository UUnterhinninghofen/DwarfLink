namespace DwarfLink.Model;

/// <summary>A type outside the type scope of version 1 (<c>PLAN.md</c>, decision D8), for example a C++ reference; only its address and raw bytes are usable.</summary>
public sealed class OpaqueType : ModelType
{
    /// <summary>Initializes an opaque type.</summary>
    /// <param name="description">The kind of type, for messages.</param>
    /// <param name="size">The size in bytes, if known.</param>
    public OpaqueType(string description, ulong? size)
    {
        Description = description;
        Size = size;
    }

    /// <summary>The kind of type as named by its DWARF tag, for messages.</summary>
    public string Description { get; }

    /// <inheritdoc/>
    public override ulong? Size { get; }
}
