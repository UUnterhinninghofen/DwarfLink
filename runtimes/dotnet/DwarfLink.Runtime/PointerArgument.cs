using System;
using System.Text;

namespace DwarfLink.Runtime;

/// <summary>An argument for a pointer parameter of a function of the firmware.</summary>
/// <typeparam name="T">The type that the pointer points to: a value or the snapshot of a struct.</typeparam>
/// <remarks>
/// <para>It is created by a conversion from</para>
/// <list type="bullet">
/// <item><description>an array: the values are copied to the target and, unless the parameter points to <c>const</c>, back into the array after the call;</description></item>
/// <item><description>a single value, or a string for characters: copied to the target, but not back;</description></item>
/// <item><description>a view of a struct or an array: the address of the data in the target, nothing is copied.</description></item>
/// </list>
/// <para>
/// <see cref="PointerArgument.At{T}(ulong)"/> creates it from an address; <see langword="null"/> is the null pointer. Copied data only exists
/// during the call: a function that keeps the pointer needs an address.
/// </para>
/// </remarks>
public sealed class PointerArgument<T>
{
    /// <summary>Initializes an argument that is an address.</summary>
    /// <param name="address">The address.</param>
    internal PointerArgument(ulong address)
    {
        Address = address;
    }

    private PointerArgument(T[] values)
    {
        Values = values;
    }

    /// <summary>The address, if there are no <see cref="Values"/>.</summary>
    internal ulong Address { get; }

    /// <summary>The data to copy, or <see langword="null"/>.</summary>
    internal T[]? Values { get; }

    /// <summary>Passes a copy of an array, which gets the changes of the function.</summary>
    /// <param name="values">The values; <see langword="null"/> is the null pointer.</param>
    public static implicit operator PointerArgument<T>?(T[]? values)
    {
        return values is null ? null : new PointerArgument<T>(values);
    }

    /// <summary>Passes a copy of a single value. To get the changes of the function, pass an array with one element.</summary>
    /// <param name="value">The value.</param>
    public static implicit operator PointerArgument<T>?(T? value)
    {
        return value is null ? null : new PointerArgument<T>([value]);
    }

    /// <summary>Passes a copy of a string in UTF-8 with a zero byte at its end, for pointers to characters.</summary>
    /// <param name="text">The string; <see langword="null"/> is the null pointer.</param>
    /// <exception cref="NotSupportedException">The pointer does not point to bytes.</exception>
    public static implicit operator PointerArgument<T>?(string? text)
    {
        if (text is null)
        {
            return null;
        }

        byte[] bytes = Encoding.UTF8.GetBytes(text + "\0");
        if (typeof(T) == typeof(byte))
        {
            return new PointerArgument<T>((T[])(object)bytes);
        }

        return typeof(T) == typeof(sbyte)
            ? new PointerArgument<T>((T[])(object)Array.ConvertAll(bytes, value => unchecked((sbyte)value)))
            : throw new NotSupportedException($"A string cannot be passed for a pointer to {typeof(T)}.");
    }

    /// <summary>Passes the address of a struct of the firmware.</summary>
    /// <param name="view">The view; <see langword="null"/> is the null pointer.</param>
    public static implicit operator PointerArgument<T>?(StructView<T>? view)
    {
        return view is null ? null : new PointerArgument<T>(view.Address);
    }
}
