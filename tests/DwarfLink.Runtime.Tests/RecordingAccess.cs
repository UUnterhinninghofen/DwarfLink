using System;
using System.Collections.Generic;

namespace DwarfLink.Runtime.Tests;

/// <summary>Records the transfers to a memory image, because their number matters on a slow connection.</summary>
/// <param name="image">The memory.</param>
internal sealed class RecordingAccess(MemoryImage image) : IMemoryAccess
{
    /// <summary>The transfers so far, for example <c>R 0x100 4</c>.</summary>
    internal List<string> Transfers { get; } = new List<string>();

    /// <summary>Creates memory with the given bytes and records the transfers to it.</summary>
    /// <param name="address">The address of the first byte.</param>
    /// <param name="bytes">The initial bytes.</param>
    /// <returns>The transport.</returns>
    internal static RecordingAccess Create(ulong address, params byte[] bytes)
    {
        MemoryImage image = new MemoryImage();
        image.Map(address, (ulong)bytes.Length);
        image.Write(address, bytes);
        return new RecordingAccess(image);
    }

    /// <inheritdoc/>
    public void Read(ulong address, Span<byte> destination)
    {
        Transfers.Add($"R 0x{address:X} {destination.Length}");
        image.Read(address, destination);
    }

    /// <inheritdoc/>
    public void Write(ulong address, ReadOnlySpan<byte> source)
    {
        Transfers.Add($"W 0x{address:X} {source.Length}");
        image.Write(address, source);
    }

    /// <summary>Reads bytes without recording the transfer.</summary>
    /// <param name="address">The address of the first byte.</param>
    /// <param name="count">The number of bytes.</param>
    /// <returns>The bytes.</returns>
    internal byte[] Peek(ulong address, int count)
    {
        byte[] bytes = new byte[count];
        image.Read(address, bytes);
        return bytes;
    }
}
