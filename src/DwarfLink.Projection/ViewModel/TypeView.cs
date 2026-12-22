namespace DwarfLink.Projection;

/// <summary>The kinds of types, the values of <see cref="TypeView.Kind"/>. They are strings, because templates compare them with text.</summary>
public static class TypeKind
{
    /// <summary>A number, Boolean or character: <see cref="TypeView.Name"/>.</summary>
    public const string Scalar = "scalar";

    /// <summary>An enum: <see cref="TypeView.Name"/>.</summary>
    public const string Enumeration = "enum";

    /// <summary>A struct or union: <see cref="TypeView.Composite"/>.</summary>
    public const string Composite = "composite";

    /// <summary>An array with one dimension: <see cref="TypeView.Element"/>, <see cref="TypeView.Length"/>. Further dimensions are arrays as elements.</summary>
    public const string Array = "array";

    /// <summary>A pointer: <see cref="TypeView.Element"/> is the target, or <see langword="null"/> if only the address can be used.</summary>
    public const string PointerTo = "pointer";

    /// <summary>Data that can only be accessed as bytes.</summary>
    public const string Opaque = "opaque";
}

/// <summary>The type of a variable, member, array element or pointer target.</summary>
public sealed class TypeView
{
    /// <summary>One of <see cref="TypeKind"/>.</summary>
    public required string Kind { get; init; }

    /// <summary>The size in bytes; for an array that of all elements.</summary>
    public required int Size { get; init; }

    /// <summary>The type of the language for a scalar or enum, else <see langword="null"/>.</summary>
    public string? Name { get; init; }

    /// <summary>The struct or union, else <see langword="null"/>.</summary>
    public CompositeView? Composite { get; init; }

    /// <summary>The enum, else <see langword="null"/>.</summary>
    public EnumView? Enumeration { get; init; }

    /// <summary>The type of the elements of an array or of the target of a pointer, else <see langword="null"/>.</summary>
    public TypeView? Element { get; init; }

    /// <summary>The number of elements of an array; 0 for a flexible array.</summary>
    public int Length { get; init; }

    /// <summary>Whether the target of a pointer is <c>const</c>.</summary>
    public bool IsTargetConst { get; init; }

    /// <summary>Whether the data is a single value: a scalar or an enum. Everything else is accessed through a view.</summary>
    public bool IsValue => Kind is TypeKind.Scalar or TypeKind.Enumeration;
}
