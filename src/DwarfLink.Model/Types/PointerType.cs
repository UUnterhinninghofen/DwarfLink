namespace DwarfLink.Model;

/// <summary>A pointer. A pointer to a <see cref="FunctionType"/> is opaque: only the address is accessible.</summary>
public sealed class PointerType : ModelType
{
    /// <summary>Initializes a pointer type.</summary>
    /// <param name="target">The type pointed to; <see cref="VoidType"/> for <c>void *</c>.</param>
    /// <param name="isTargetConst">Whether the target is <c>const</c>.</param>
    /// <param name="size">The size of the pointer in bytes.</param>
    public PointerType(ModelType target, bool isTargetConst, ulong size)
    {
        Target = target;
        IsTargetConst = isTargetConst;
        Size = size;
    }

    /// <summary>The type pointed to; <see cref="VoidType"/> for <c>void *</c>.</summary>
    public ModelType Target { get; internal set; }

    /// <summary>Whether the target is <c>const</c>, as in <c>const char *</c>.</summary>
    public bool IsTargetConst { get; }

    /// <inheritdoc/>
    public override ulong? Size { get; }
}
