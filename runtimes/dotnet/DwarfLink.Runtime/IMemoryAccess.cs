using System;

namespace DwarfLink.Runtime;

/// <summary>The transport to the memory of a target: a debug probe, a remote procedure call, a simulation.</summary>
/// <remarks>
/// The contract is bytes only. Byte order, types and bit fields are decoded by <see cref="TargetMemory"/>.
/// Every call is one transfer. An implementation reports a failed transfer with an exception, which reaches the
/// caller of the generated code unchanged.
/// </remarks>
public interface IMemoryAccess
{
    /// <summary>Reads consecutive bytes.</summary>
    /// <param name="address">The address of the first byte.</param>
    /// <param name="destination">Receives the bytes; its length is the number of bytes to read.</param>
    void Read(ulong address, Span<byte> destination);

    /// <summary>Writes consecutive bytes.</summary>
    /// <param name="address">The address of the first byte.</param>
    /// <param name="source">The bytes to write.</param>
    void Write(ulong address, ReadOnlySpan<byte> source);
}
