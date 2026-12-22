using System;

namespace DwarfLink.Runtime;

/// <summary>
/// A pointer variable. This class itself is used for opaque pointers, whose target has no type to access it with:
/// <c>void *</c> and function pointers.
/// </summary>
/// <remarks>
/// <see cref="MemoryView.Address"/> is the address of the pointer variable, as for every view;
/// <see cref="TargetAddress"/> is the address that it holds.
/// </remarks>
public class PointerView : MemoryView, IValueView<ulong>
{
    /// <summary>Initializes the view.</summary>
    /// <param name="memory">The memory.</param>
    /// <param name="address">The address of the pointer variable.</param>
    public PointerView(TargetMemory memory, ulong address)
        : base(memory, address, GetPointerSize(memory))
    {
    }

    /// <summary>The address that the pointer points to; 0 is the null pointer. Every access is a transfer.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The address has more bytes than a pointer of the target.</exception>
    /// <exception cref="NotSupportedException">The pointer is <c>const</c> and cannot be written.</exception>
    public ulong TargetAddress
    {
        get => Memory.ReadAddress(Address);
        set => Memory.WriteAddress(Address, value);
    }

    /// <summary>Reads the address that the pointer points to.</summary>
    /// <returns>The value of <see cref="TargetAddress"/>.</returns>
    public ulong Read()
    {
        return TargetAddress;
    }

    /// <summary>Changes the address that the pointer points to.</summary>
    /// <param name="value">The new value of <see cref="TargetAddress"/>.</param>
    public void Write(ulong value)
    {
        TargetAddress = value;
    }

    /// <summary>Selects the memory to access the target of a pointer with.</summary>
    /// <param name="isTargetConst">Whether the pointer points to <c>const</c> data.</param>
    /// <returns>The memory. That the pointer itself is <c>const</c> does not matter.</returns>
    private protected TargetMemory GetTargetMemory(bool isTargetConst)
    {
        TargetMemory writable = Memory.AsWritable();
        return isTargetConst ? writable.AsReadOnly() : writable;
    }

    /// <summary>Reads the pointer and calculates the address of an element relative to it, as pointer arithmetic in C.</summary>
    /// <param name="index">The index of the element, which can be negative.</param>
    /// <param name="elementSize">The size of an element in bytes.</param>
    /// <returns>The address, which wraps around at the address size of the target.</returns>
    /// <exception cref="InvalidOperationException">The pointer is null.</exception>
    private protected ulong GetElementAddress(long index, int elementSize)
    {
        ulong target = TargetAddress;
        if (target == 0)
        {
            throw new InvalidOperationException($"The pointer at 0x{Address:X} is null.");
        }

        return unchecked(target + (ulong)(index * elementSize)) & Memory.MaximumAddress;
    }

    private static int GetPointerSize(TargetMemory memory)
    {
        ArgumentNullException.ThrowIfNull(memory);
        return memory.AddressSize;
    }
}

/// <summary>A pointer to data that has a view: a struct, an array or another pointer.</summary>
/// <typeparam name="TView">The type of the view of the target.</typeparam>
public sealed class PointerView<TView> : PointerView
    where TView : MemoryView
{
    private readonly int elementSize;
    private readonly Func<TargetMemory, ulong, TView> createElement;
    private readonly bool isTargetConst;

    /// <summary>Initializes the view.</summary>
    /// <param name="memory">The memory.</param>
    /// <param name="address">The address of the pointer variable.</param>
    /// <param name="elementSize">The size of the data that the pointer points to, in bytes.</param>
    /// <param name="createElement">Creates the view of the target from its memory and address.</param>
    /// <param name="isTargetConst">Whether the pointer points to <c>const</c> data.</param>
    public PointerView(TargetMemory memory, ulong address, int elementSize, Func<TargetMemory, ulong, TView> createElement, bool isTargetConst)
        : base(memory, address)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(elementSize);
        ArgumentNullException.ThrowIfNull(createElement);
        this.elementSize = elementSize;
        this.createElement = createElement;
        this.isTargetConst = isTargetConst;
    }

    /// <summary>Returns the view at an index relative to the pointer, <c>p[index]</c> in C. Reads the pointer in one transfer.</summary>
    /// <param name="index">The index, which is not checked and can be negative.</param>
    /// <returns>The view.</returns>
    /// <exception cref="InvalidOperationException">The pointer is null.</exception>
    public TView this[long index] => createElement(GetTargetMemory(isTargetConst), GetElementAddress(index, elementSize));

    /// <summary>Returns the view of the data that the pointer points to now, <c>*p</c> in C. Reads the pointer in one transfer.</summary>
    /// <returns>The view, which stays at its address when the pointer changes.</returns>
    /// <exception cref="InvalidOperationException">The pointer is null.</exception>
    public TView Dereference()
    {
        return this[0];
    }

    /// <summary>Returns the data that the pointer points to now as an array. Reads the pointer in one transfer.</summary>
    /// <param name="length">The number of elements.</param>
    /// <returns>The view of the array.</returns>
    /// <exception cref="InvalidOperationException">The pointer is null.</exception>
    public ArrayView<TView> AsArray(int length)
    {
        return new ArrayView<TView>(GetTargetMemory(isTargetConst), GetElementAddress(0, elementSize), length, elementSize, createElement);
    }
}
