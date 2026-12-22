using System;

namespace DwarfLink.Runtime;

/// <summary>Base class of the generated views of structs and unions, whose properties are the members.</summary>
public abstract class StructView : MemoryView
{
    /// <summary>Initializes the view.</summary>
    /// <param name="memory">The memory.</param>
    /// <param name="address">The address of the struct.</param>
    /// <param name="size">The size of the struct in bytes.</param>
    protected StructView(TargetMemory memory, ulong address, int size)
        : base(memory, address, size)
    {
    }
}

/// <summary>Base class of the generated views of structs and unions with snapshots.</summary>
/// <typeparam name="TValue">The generated class or struct that holds the values of all members.</typeparam>
public abstract class StructView<TValue> : StructView, IValueView<TValue>
{
    /// <summary>Initializes the view.</summary>
    /// <param name="memory">The memory.</param>
    /// <param name="address">The address of the struct.</param>
    /// <param name="size">The size of the struct in bytes.</param>
    protected StructView(TargetMemory memory, ulong address, int size)
        : base(memory, address, size)
    {
    }

    /// <inheritdoc/>
    public TValue Read()
    {
        return ReadMembers(Memory.ReadBlock(Address, Size));
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Writes the whole struct: also members that the firmware has changed since the value was read, <c>const</c>
    /// members, and padding, which becomes 0.
    /// </remarks>
    /// <exception cref="NotSupportedException">The struct itself is <c>const</c>.</exception>
    public void Write(TValue value)
    {
        ArgumentNullException.ThrowIfNull(value);
        Memory.WriteBlock(Address, Size, block => WriteMembers(block, value));
    }

    /// <summary>Reads all members from a copy of the struct, which needs no transfers.</summary>
    /// <param name="block">A memory with the bytes of this struct at the same address.</param>
    /// <returns>The values of the members.</returns>
    protected abstract TValue ReadMembers(TargetMemory block);

    /// <summary>Writes all members, including <c>const</c> members, into a copy of the struct, which needs no transfers.</summary>
    /// <param name="block">A memory for the bytes of this struct at the same address, initially 0.</param>
    /// <param name="value">The values of the members.</param>
    protected abstract void WriteMembers(TargetMemory block, TValue value);
}
