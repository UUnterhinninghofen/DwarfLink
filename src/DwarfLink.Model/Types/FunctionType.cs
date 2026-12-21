namespace DwarfLink.Model;

/// <summary>A function type, the target of a function pointer. Parameters are not modeled, because only the address is accessible.</summary>
public sealed class FunctionType : ModelType
{
    /// <summary>Prevents further instances.</summary>
    private FunctionType()
    {
    }

    /// <summary>The only instance.</summary>
    public static FunctionType Instance { get; } = new FunctionType();

    /// <inheritdoc/>
    public override ulong? Size => null;
}
