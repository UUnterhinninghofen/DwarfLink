using System;

namespace DwarfLink.Runtime;

/// <summary>An array whose elements are views: structs, pointers, or the rows of a multi-dimensional array.</summary>
/// <typeparam name="TView">The type of the view of an element.</typeparam>
public class ArrayView<TView> : MemoryView
    where TView : MemoryView
{
    /// <summary>Initializes the view.</summary>
    /// <param name="memory">The memory.</param>
    /// <param name="address">The address of the first element.</param>
    /// <param name="length">The number of elements; 0 for a flexible array, see <see cref="WithLength"/>.</param>
    /// <param name="elementSize">The size of an element in bytes.</param>
    /// <param name="createElement">Creates the view of an element from the memory and the address of the element.</param>
    public ArrayView(TargetMemory memory, ulong address, int length, int elementSize, Func<TargetMemory, ulong, TView> createElement)
        : base(memory, address, checked(length * elementSize))
    {
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        ArgumentOutOfRangeException.ThrowIfNegative(elementSize);
        ArgumentNullException.ThrowIfNull(createElement);
        Length = length;
        ElementSize = elementSize;
        CreateElement = createElement;
    }

    /// <summary>The number of elements.</summary>
    public int Length { get; }

    /// <summary>The size of an element in bytes.</summary>
    public int ElementSize { get; }

    /// <summary>Creates the view of an element.</summary>
    private protected Func<TargetMemory, ulong, TView> CreateElement { get; }

    /// <summary>Returns the view of an element, without a transfer.</summary>
    /// <param name="index">The index, 0 to <see cref="Length"/> - 1.</param>
    /// <returns>The view.</returns>
    public TView this[int index]
    {
        get
        {
            ArgumentOutOfRangeException.ThrowIfNegative(index);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, Length);
            return CreateElement(Memory, GetElementAddress(index));
        }
    }

    /// <summary>Returns a view of the same array with another length, for a flexible array whose length the firmware stores elsewhere.</summary>
    /// <param name="length">The number of elements.</param>
    /// <returns>The view.</returns>
    public ArrayView<TView> WithLength(int length)
    {
        return new ArrayView<TView>(Memory, Address, length, ElementSize, CreateElement);
    }

    /// <summary>Calculates the address of an element.</summary>
    /// <param name="index">The index, which is not checked.</param>
    /// <returns>The address.</returns>
    private protected ulong GetElementAddress(int index)
    {
        return Address + ((ulong)index * (ulong)ElementSize);
    }
}

/// <summary>An array whose elements are views and can be read and written together.</summary>
/// <typeparam name="TView">The type of the view of an element.</typeparam>
/// <typeparam name="TValue">The type of the value of an element; an array for the rows of a multi-dimensional array.</typeparam>
public sealed class ArrayView<TView, TValue> : ArrayView<TView>, IValueView<TValue[]>
    where TView : MemoryView, IValueView<TValue>
{
    /// <summary>Initializes the view.</summary>
    /// <param name="memory">The memory.</param>
    /// <param name="address">The address of the first element.</param>
    /// <param name="length">The number of elements; 0 for a flexible array, see <see cref="WithLength"/>.</param>
    /// <param name="elementSize">The size of an element in bytes.</param>
    /// <param name="createElement">Creates the view of an element from the memory and the address of the element.</param>
    public ArrayView(TargetMemory memory, ulong address, int length, int elementSize, Func<TargetMemory, ulong, TView> createElement)
        : base(memory, address, length, elementSize, createElement)
    {
    }

    /// <summary>Passes the address of the first element to a function of the firmware; no data is copied.</summary>
    /// <param name="view">The view; <see langword="null"/> is the null pointer.</param>
    public static implicit operator PointerArgument<TValue>?(ArrayView<TView, TValue>? view)
    {
        return view is null ? null : new PointerArgument<TValue>(view.Address);
    }

    /// <summary>Reads all elements in one transfer.</summary>
    /// <returns>The values.</returns>
    public TValue[] ReadAll()
    {
        TargetMemory block = Memory.ReadBlock(Address, Size);
        TValue[] values = new TValue[Length];
        for (int i = 0; i < values.Length; i++)
        {
            values[i] = CreateElement(block, GetElementAddress(i)).Read();
        }

        return values;
    }

    /// <summary>Writes all elements in one transfer.</summary>
    /// <param name="values">Exactly <see cref="ArrayView{TView}.Length"/> values.</param>
    /// <exception cref="ArgumentException">The number of values is wrong.</exception>
    /// <exception cref="NotSupportedException">The array is <c>const</c>.</exception>
    public void WriteAll(TValue[] values)
    {
        ArgumentNullException.ThrowIfNull(values);
        ThrowIfWrongLength(values.Length, Length, nameof(values));
        Memory.WriteBlock(Address, Size, block =>
        {
            for (int i = 0; i < values.Length; i++)
            {
                CreateElement(block, GetElementAddress(i)).Write(values[i]);
            }
        });
    }

    /// <inheritdoc cref="ArrayView{TView}.WithLength"/>
    public new ArrayView<TView, TValue> WithLength(int length)
    {
        return new ArrayView<TView, TValue>(Memory, Address, length, ElementSize, CreateElement);
    }

    /// <inheritdoc/>
    TValue[] IValueView<TValue[]>.Read()
    {
        return ReadAll();
    }

    /// <inheritdoc/>
    void IValueView<TValue[]>.Write(TValue[] value)
    {
        WriteAll(value);
    }
}
