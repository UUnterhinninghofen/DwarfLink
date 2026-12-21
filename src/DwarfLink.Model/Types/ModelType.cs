namespace DwarfLink.Model;

/// <summary>A C type of the firmware, after skipping typedefs and qualifiers: a closed hierarchy.</summary>
/// <remarks>
/// Types are compared by reference: after deduplication (<c>PLAN.md</c>, section 6) every distinct type of a
/// <see cref="FirmwareModel"/> is one object. The type graph can contain cycles through pointers, for example
/// for a linked list node. <c>const</c> is a property of the place that uses a type (variable, member, array
/// element, pointer target), not of the type.
/// </remarks>
public abstract class ModelType
{
    /// <summary>Restricts the variants to this assembly.</summary>
    private protected ModelType()
    {
    }

    /// <summary>The size in bytes, or <see langword="null"/> if the type has none (<c>void</c>, functions, incomplete types).</summary>
    public abstract ulong? Size { get; }
}
