using System;
using System.Text;

namespace DwarfLink.Runtime;

/// <summary>A one-dimensional array of numbers, Booleans, characters or enumeration values.</summary>
/// <typeparam name="T">The type of an element, as for <see cref="TargetMemory.Read{T}"/>.</typeparam>
public sealed class ValueArrayView<T> : MemoryView, IValueView<T[]>
    where T : struct
{
    /// <summary>Initializes the view.</summary>
    /// <param name="memory">The memory.</param>
    /// <param name="address">The address of the first element.</param>
    /// <param name="length">The number of elements; 0 for a flexible array, see <see cref="WithLength"/>.</param>
    public ValueArrayView(TargetMemory memory, ulong address, int length)
        : base(memory, address, checked(length * ValueConverter<T>.Size))
    {
        Length = length;
    }

    /// <summary>Passes the address of the first element to a function of the firmware; no data is copied.</summary>
    /// <param name="view">The view; <see langword="null"/> is the null pointer.</param>
    public static implicit operator PointerArgument<T>?(ValueArrayView<T>? view)
    {
        return view is null ? null : new PointerArgument<T>(view.Address);
    }

    /// <summary>The number of elements.</summary>
    public int Length { get; }

    /// <summary>Reads or writes one element.</summary>
    /// <param name="index">The index, 0 to <see cref="Length"/> - 1.</param>
    /// <returns>The value of the element.</returns>
    /// <exception cref="NotSupportedException">The array is <c>const</c> and cannot be written.</exception>
    public T this[int index]
    {
        get => Memory.Read<T>(GetElementAddress(index));
        set => Memory.Write(GetElementAddress(index), value);
    }

    /// <summary>Reads all elements in one transfer.</summary>
    /// <returns>The values.</returns>
    public T[] ReadAll()
    {
        return Memory.ReadArray<T>(Address, Length);
    }

    /// <summary>Writes all elements in one transfer.</summary>
    /// <param name="values">Exactly <see cref="Length"/> values.</param>
    /// <exception cref="ArgumentException">The number of values is wrong.</exception>
    /// <exception cref="NotSupportedException">The array is <c>const</c>.</exception>
    public void WriteAll(T[] values)
    {
        ArgumentNullException.ThrowIfNull(values);
        ThrowIfWrongLength(values.Length, Length, nameof(values));
        Memory.WriteArray(Address, values);
    }

    /// <summary>Reads the string in a character array, up to its zero byte or the end of the array.</summary>
    /// <param name="encoding">The encoding of the string; UTF-8, which includes ASCII, if it is <see langword="null"/>.</param>
    /// <returns>The string without the zero byte.</returns>
    /// <exception cref="InvalidOperationException">The elements are not characters of one byte.</exception>
    public string ReadCString(Encoding? encoding = null)
    {
        if (ValueConverter<T>.Size != 1)
        {
            throw new InvalidOperationException($"An array of {typeof(T)} is not a string of one-byte characters.");
        }

        return Memory.ReadCString(Address, Length, encoding);
    }

    /// <summary>Returns a view of the same array with another length, for a flexible array whose length the firmware stores elsewhere.</summary>
    /// <param name="length">The number of elements.</param>
    /// <returns>The view.</returns>
    public ValueArrayView<T> WithLength(int length)
    {
        return new ValueArrayView<T>(Memory, Address, length);
    }

    /// <inheritdoc/>
    T[] IValueView<T[]>.Read()
    {
        return ReadAll();
    }

    /// <inheritdoc/>
    void IValueView<T[]>.Write(T[] value)
    {
        WriteAll(value);
    }

    private ulong GetElementAddress(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, Length);
        return Address + ((ulong)index * (ulong)ValueConverter<T>.Size);
    }
}
