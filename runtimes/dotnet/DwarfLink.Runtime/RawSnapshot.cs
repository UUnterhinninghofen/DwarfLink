using System;

namespace DwarfLink.Runtime;

/// <summary>
/// Base class of the generated snapshots of unions, and of structs with an unnamed union. The members share memory, so the
/// snapshot keeps the bytes, and its properties decode and encode them: as in C, writing one member changes the others.
/// </summary>
public abstract class RawSnapshot
{
    private readonly byte[] bytes;

    /// <summary>Initializes the snapshot.</summary>
    /// <param name="bytes">The bytes of the struct or union, which are copied, or <see langword="null"/> for zeros.</param>
    /// <param name="size">The size of the struct or union.</param>
    /// <param name="isLittleEndian">Whether the target stores the least significant byte first.</param>
    /// <param name="addressSize">The size of a pointer of the target in bytes.</param>
    /// <exception cref="ArgumentException">The number of bytes is wrong.</exception>
    protected RawSnapshot(byte[]? bytes, int size, bool isLittleEndian, int addressSize)
    {
        if (bytes is not null && bytes.Length != size)
        {
            throw new ArgumentException($"The snapshot has {bytes.Length} bytes instead of {size}.", nameof(bytes));
        }

        this.bytes = (byte[]?)bytes?.Clone() ?? new byte[size];
        Memory = new TargetMemory(new MemoryBlock(0, this.bytes), isLittleEndian, addressSize, isConstWritable: true);
    }

    /// <summary>The bytes of the snapshot as a memory that starts at address 0.</summary>
    protected TargetMemory Memory { get; }

    /// <summary>Returns the bytes of the struct or union.</summary>
    /// <returns>A copy of the bytes in the order of their addresses.</returns>
    public byte[] GetBytes()
    {
        return (byte[])bytes.Clone();
    }
}
