namespace DwarfLink.Model;

/// <summary>A base type of the compiler, for example <c>unsigned int</c> or <c>float</c>.</summary>
public sealed class BaseType : ModelType
{
    /// <summary>Initializes a base type.</summary>
    /// <param name="name">The name the compiler gives the type.</param>
    /// <param name="encoding">The interpretation of the bytes.</param>
    /// <param name="size">The size in bytes.</param>
    public BaseType(string name, BaseTypeEncoding encoding, ulong? size)
    {
        Name = name;
        Encoding = encoding;
        Size = size;
    }

    /// <summary>The name the compiler gives the type, for example <c>long long</c>; it differs between compilers.</summary>
    public string Name { get; }

    /// <summary>The interpretation of the bytes.</summary>
    public BaseTypeEncoding Encoding { get; }

    /// <inheritdoc/>
    public override ulong? Size { get; }
}
