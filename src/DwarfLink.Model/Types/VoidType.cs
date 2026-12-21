namespace DwarfLink.Model;

/// <summary>The type <c>void</c>, which DWARF expresses by a missing <c>DW_AT_type</c>.</summary>
public sealed class VoidType : ModelType
{
    /// <summary>Prevents further instances.</summary>
    private VoidType()
    {
    }

    /// <summary>The only instance.</summary>
    public static VoidType Instance { get; } = new VoidType();

    /// <inheritdoc/>
    public override ulong? Size => null;
}
