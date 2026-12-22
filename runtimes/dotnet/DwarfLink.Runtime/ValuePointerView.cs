using System;
using System.Text;

namespace DwarfLink.Runtime;

/// <summary>A pointer to a number, Boolean, character or enumeration value.</summary>
/// <typeparam name="T">The type of the target, as for <see cref="TargetMemory.Read{T}"/>.</typeparam>
public sealed class ValuePointerView<T> : PointerView
    where T : struct
{
    private readonly bool isTargetConst;

    /// <summary>Initializes the view.</summary>
    /// <param name="memory">The memory.</param>
    /// <param name="address">The address of the pointer variable.</param>
    /// <param name="isTargetConst">Whether the pointer points to <c>const</c> data.</param>
    public ValuePointerView(TargetMemory memory, ulong address, bool isTargetConst)
        : base(memory, address)
    {
        this.isTargetConst = isTargetConst;
    }

    /// <summary>Reads or writes the value at an index relative to the pointer, <c>p[index]</c> in C. Takes two transfers: the pointer and the value.</summary>
    /// <param name="index">The index, which is not checked and can be negative.</param>
    /// <returns>The value.</returns>
    /// <exception cref="InvalidOperationException">The pointer is null.</exception>
    /// <exception cref="NotSupportedException">The pointer points to <c>const</c> data, which cannot be written.</exception>
    public T this[long index]
    {
        get => GetTargetMemory(isTargetConst).Read<T>(GetElementAddress(index, ValueConverter<T>.Size));
        set => GetTargetMemory(isTargetConst).Write(GetElementAddress(index, ValueConverter<T>.Size), value);
    }

    /// <summary>Reads the value that the pointer points to, <c>*p</c> in C. Takes two transfers: the pointer and the value.</summary>
    /// <returns>The value. To write it, use index 0.</returns>
    /// <exception cref="InvalidOperationException">The pointer is null.</exception>
    public T Dereference()
    {
        return this[0];
    }

    /// <summary>Returns the data that the pointer points to now as an array. Reads the pointer in one transfer.</summary>
    /// <param name="length">The number of elements.</param>
    /// <returns>The view of the array.</returns>
    /// <exception cref="InvalidOperationException">The pointer is null.</exception>
    public ValueArrayView<T> AsArray(int length)
    {
        return new ValueArrayView<T>(GetTargetMemory(isTargetConst), GetElementAddress(0, ValueConverter<T>.Size), length);
    }

    /// <summary>Reads the string that a character pointer points to, up to its zero byte.</summary>
    /// <param name="maximumLength">The number of bytes after which reading stops if there is no zero byte.</param>
    /// <param name="encoding">The encoding of the string; UTF-8, which includes ASCII, if it is <see langword="null"/>.</param>
    /// <returns>The string without the zero byte.</returns>
    /// <exception cref="InvalidOperationException">The pointer is null, or it does not point to characters of one byte.</exception>
    public string ReadCString(int maximumLength, Encoding? encoding = null)
    {
        if (ValueConverter<T>.Size != 1)
        {
            throw new InvalidOperationException($"A pointer to {typeof(T)} does not point to a string of one-byte characters.");
        }

        return Memory.ReadCString(GetElementAddress(0, 1), maximumLength, encoding);
    }
}
