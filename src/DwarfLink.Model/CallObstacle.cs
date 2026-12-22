namespace DwarfLink.Model;

/// <summary>Why a function cannot be called from outside of the firmware.</summary>
public enum CallObstacle
{
    /// <summary>The function can be called.</summary>
    None = 0,

    /// <summary>The compiler changed the calling convention (<c>DW_CC_nocall</c>), because it knows all callers.</summary>
    ChangedConvention,

    /// <summary>The function never returns.</summary>
    NoReturn,

    /// <summary>The function has variable arguments (<c>...</c>).</summary>
    VariableArguments,

    /// <summary>There is no rule how to pass the parameters or the result: the CPU or one of the types is not supported.</summary>
    UnsupportedSignature,
}
