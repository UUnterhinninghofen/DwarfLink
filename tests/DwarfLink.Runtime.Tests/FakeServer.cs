using System;

namespace DwarfLink.Runtime.Tests;

/// <summary>Memory with the mailbox of an RPC server, whose functions are C# code that works on the frame like the firmware on registers.</summary>
internal sealed class FakeServer : IMemoryAccess
{
    /// <summary>The address of the mailbox.</summary>
    internal const ulong Address = 0x2000_0000;

    /// <summary>The address of the registers.</summary>
    internal const ulong Frame = Address + 24;

    /// <summary>The size of the registers without hard float.</summary>
    internal const int RegistersSize = 16;

    private const int BufferSize = 64;

    private readonly MemoryImage image = new MemoryImage();

    /// <summary>Creates the memory with an idle server.</summary>
    internal FakeServer()
    {
        image.Map(Address, 0x200);
        Memory = new TargetMemory(image, isLittleEndian: true, addressSize: 4);
        Memory.Write(Address, 0x50524C44u);
        Memory.Write(Address + 4, (ushort)BufferSize);
        Memory.Write(Address + 6, (byte)1);
    }

    /// <summary>The memory without the server, for the functions.</summary>
    internal TargetMemory Memory { get; }

    /// <summary>What happens at a call; gets the address of the function and the size of the stack arguments.</summary>
    internal Action<uint, uint>? Function { get; set; }

    /// <summary>The status after a call.</summary>
    internal byte Status { get; set; } = 2;

    /// <summary>Whether the server answers.</summary>
    internal bool IsAnswering { get; set; } = true;

    /// <summary>The number of transfers.</summary>
    internal int TransferCount { get; private set; }

    /// <inheritdoc/>
    public void Read(ulong address, Span<byte> destination)
    {
        TransferCount++;
        image.Read(address, destination);
    }

    /// <inheritdoc/>
    public void Write(ulong address, ReadOnlySpan<byte> source)
    {
        TransferCount++;
        image.Write(address, source);
        if (address != Address + 8)
        {
            return;
        }

        Function?.Invoke(Memory.Read<uint>(Address + 12), Memory.Read<uint>(Address + 16));
        Memory.Write(Address + 10, Status);
        if (IsAnswering)
        {
            Memory.Write(Address + 9, source[0]);
        }
    }
}
