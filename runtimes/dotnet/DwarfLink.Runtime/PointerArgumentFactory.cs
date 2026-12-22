namespace DwarfLink.Runtime;

/// <summary>Creates arguments for pointer parameters from addresses.</summary>
public static class PointerArgument
{
    /// <summary>Passes an address, for example <c>PointerArgument.At&lt;float&gt;(Firmware.Symbols["main.motor.speed"].Address)</c>.</summary>
    /// <typeparam name="T">The type that the pointer points to.</typeparam>
    /// <param name="address">The address of data that the target has; 0 is the null pointer.</param>
    /// <returns>The argument.</returns>
    public static PointerArgument<T> At<T>(ulong address)
    {
        return new PointerArgument<T>(address);
    }
}
