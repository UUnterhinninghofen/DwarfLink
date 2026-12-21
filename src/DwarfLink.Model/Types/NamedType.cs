namespace DwarfLink.Model;

/// <summary>A type that the firmware defines: a struct, a union or an enum. Generators emit one declaration for each.</summary>
public abstract class NamedType : ModelType
{
    /// <summary>Initializes the common part and restricts the variants to this assembly.</summary>
    /// <param name="name">The name.</param>
    /// <param name="size">The size in bytes, or <see langword="null"/> for an incomplete type.</param>
    /// <param name="isIncomplete">Whether the type is only declared.</param>
    /// <param name="location">The source location of the declaration.</param>
    private protected NamedType(string? name, ulong? size, bool isIncomplete, SourceLocation? location)
    {
        Name = name;
        Size = size;
        IsIncomplete = isIncomplete;
        Location = location;
    }

    /// <summary>
    /// The tag name; for an anonymous type the name of the outermost typedef, else <c>&lt;Parent&gt;_&lt;member&gt;</c>
    /// for a member or <c>&lt;variable&gt;_t</c> for a variable; <see langword="null"/> if there is none.
    /// </summary>
    public string? Name { get; }

    /// <inheritdoc/>
    public override ulong? Size { get; }

    /// <summary>Whether the firmware only declares the type (<c>struct Foo;</c>), so that its content is unknown.</summary>
    public bool IsIncomplete { get; }

    /// <summary>The place of the declaration, or <see langword="null"/> if the compiler does not record it.</summary>
    public SourceLocation? Location { get; }
}
