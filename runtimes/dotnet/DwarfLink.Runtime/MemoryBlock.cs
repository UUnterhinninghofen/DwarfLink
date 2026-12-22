using System;

namespace DwarfLink.Runtime;

/// <summary>A copy of a range of target memory, from which many values are decoded after one transfer.</summary>
/// <param name="address">The address of the first byte in the memory of the target.</param>
/// <param name="bytes">The bytes; writes change this array.</param>
internal sealed class MemoryBlock(ulong address, byte[] bytes) : IMemoryAccess
{
    /// <inheritdoc/>
    public void Read(ulong address, Span<byte> destination)
    {
        GetRange(address, destination.Length).CopyTo(destination);
    }

    /// <inheritdoc/>
    public void Write(ulong address, ReadOnlySpan<byte> source)
    {
        source.CopyTo(GetRange(address, source.Length));
    }

    private Span<byte> GetRange(ulong start, int length)
    {
        ulong offset = unchecked(start - address);
        if (offset > (ulong)bytes.Length || (ulong)length > (ulong)bytes.Length - offset)
        {
            throw new ArgumentOutOfRangeException(nameof(start), $"The {length} bytes at 0x{start:X} are outside the snapshot of {bytes.Length} bytes at 0x{address:X}.");
        }

        return bytes.AsSpan((int)offset, length);
    }
}
