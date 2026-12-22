using System;

namespace DwarfLink.Runtime;

/// <summary>Data at a fixed address in the memory of a target. A view holds no data: every access is a transfer.</summary>
public abstract class MemoryView
{
    /// <summary>Initializes the view.</summary>
    /// <param name="memory">The memory; from <see cref="TargetMemory.AsReadOnly"/> if the data is <c>const</c>.</param>
    /// <param name="address">The address of the first byte.</param>
    /// <param name="size">The number of bytes.</param>
    protected MemoryView(TargetMemory memory, ulong address, int size)
    {
        ArgumentNullException.ThrowIfNull(memory);
        ArgumentOutOfRangeException.ThrowIfNegative(size);
        Memory = memory;
        Address = address;
        Size = size;
    }

    /// <summary>The memory that contains the data.</summary>
    public TargetMemory Memory { get; }

    /// <summary>The address of the first byte of the data.</summary>
    public ulong Address { get; }

    /// <summary>The size of the data in bytes, as <c>sizeof</c> in C.</summary>
    public int Size { get; }

    /// <summary>Reads the bytes of the data in one transfer.</summary>
    /// <returns>The <see cref="Size"/> bytes in the order of their addresses.</returns>
    public byte[] ReadRaw()
    {
        return Memory.ReadBytes(Address, Size);
    }

    /// <summary>Writes the bytes of the data in one transfer.</summary>
    /// <param name="bytes">Exactly <see cref="Size"/> bytes in the order of their addresses.</param>
    /// <exception cref="ArgumentException">The number of bytes is wrong.</exception>
    /// <exception cref="NotSupportedException">The data is <c>const</c>.</exception>
    public void WriteRaw(byte[] bytes)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        ThrowIfWrongLength(bytes.Length, Size, nameof(bytes));
        Memory.WriteBytes(Address, bytes);
    }

    /// <summary>Checks the length of an array to write.</summary>
    /// <param name="actual">The length of the array.</param>
    /// <param name="expected">The required length.</param>
    /// <param name="parameterName">The name of the parameter with the array.</param>
    private protected static void ThrowIfWrongLength(int actual, int expected, string parameterName)
    {
        if (actual != expected)
        {
            throw new ArgumentException($"The array has {actual} elements instead of {expected}.", parameterName);
        }
    }
}
