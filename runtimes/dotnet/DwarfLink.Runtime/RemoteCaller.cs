using System;
using System.Diagnostics;
using System.Threading;

namespace DwarfLink.Runtime;

/// <summary>Calls functions of the firmware through its RPC server (<c>runtimes/c/dwarflink_rpc.h</c>).</summary>
/// <remarks>
/// The server has a mailbox in the memory of the target. The caller writes the arguments, in the layout that the calling
/// convention of the target requires, and a request number; the server makes the call and answers with the same number.
/// Calls from several threads are executed one after the other. Only one PC at a time can use a server.
/// </remarks>
public sealed class RemoteCaller
{
    // The layout of dwarflink_rpc_server_t, version 1.
    private const int BufferSizeOffset = 4;
    private const int VersionOffset = 6;
    private const int RequestOffset = 8;
    private const int StatusOffset = 10;
    private const int FunctionOffset = 12;
    private const int RegistersOffset = 24;
    private const uint Magic = 0x50524C44;
    private const byte Version = 1;
    private const byte StatusIdle = 0;
    private const byte StatusRunning = 1;
    private const byte StatusDone = 2;

    // Most functions return at once; only then does the PC wait between two looks at the answer.
    private const int PollsWithoutPause = 20;

    private readonly object synchronization = new object();
    private readonly TargetMemory memory;
    private readonly ulong address;
    private int bufferSize = -1;

    /// <summary>Initializes the caller, without a transfer.</summary>
    /// <param name="memory">The memory of the target.</param>
    /// <param name="address">The address of the mailbox, a variable of the type <c>dwarflink_rpc_server_t</c>.</param>
    /// <param name="registersSize">The size of the registers in the mailbox: 16 bytes, or 80 with hard float.</param>
    public RemoteCaller(TargetMemory memory, ulong address, int registersSize)
    {
        ArgumentNullException.ThrowIfNull(memory);
        ArgumentOutOfRangeException.ThrowIfNegative(registersSize);
        this.memory = memory;
        this.address = address;
        RegistersSize = registersSize;
    }

    /// <summary>How long to wait for a function to return; one second by default.</summary>
    /// <remarks>A function that takes longer goes on running. Until it returns, further calls fail with <see cref="RemoteCallError.Busy"/>.</remarks>
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(1);

    /// <summary>The memory of the target.</summary>
    internal TargetMemory Memory => memory;

    /// <summary>The size of the registers in the mailbox.</summary>
    internal int RegistersSize { get; }

    /// <summary>The address of the frame: the registers and the buffer that follows them.</summary>
    internal ulong FrameAddress => address + RegistersOffset;

    /// <summary>Starts to describe a call. For generated code.</summary>
    /// <param name="name">The name of the function, for error messages.</param>
    /// <param name="function">The address of the function; for Thumb code with bit 0 set.</param>
    /// <param name="stackSize">The size of the stack arguments in bytes, a multiple of 8.</param>
    /// <param name="returnedSize">The size of a result that the function writes to memory, otherwise 0.</param>
    /// <returns>The call, which takes the arguments.</returns>
    /// <exception cref="RemoteCallException">There is no RPC server, or its buffer is too small.</exception>
    public RemoteCall Prepare(string name, ulong function, int stackSize, int returnedSize)
    {
        lock (synchronization)
        {
            if (bufferSize < 0)
            {
                bufferSize = ReadBufferSize();
            }
        }

        return new RemoteCall(this, name, function, stackSize, returnedSize, bufferSize);
    }

    /// <summary>Executes a call.</summary>
    /// <param name="name">The name of the function.</param>
    /// <param name="function">The address of the function.</param>
    /// <param name="stackSize">The size of the stack arguments.</param>
    /// <param name="frame">The used part of the frame, which receives the results.</param>
    internal void Execute(string name, ulong function, int stackSize, Span<byte> frame)
    {
        lock (synchronization)
        {
            byte[] numbers = memory.ReadBytes(address + RequestOffset, 2);
            if (numbers[0] != numbers[1])
            {
                throw new RemoteCallException(RemoteCallError.Busy, $"'{name}' cannot be called, because an earlier call has not returned yet.");
            }

            byte request = unchecked((byte)(numbers[1] + 1));
            byte[] call = new byte[RegistersOffset - FunctionOffset + frame.Length];
            TargetMemory writer = new TargetMemory(new MemoryBlock(0, call), memory.IsLittleEndian, addressSize: 4);
            writer.Write(0, checked((uint)function));
            writer.Write(4, (uint)stackSize);
            frame.CopyTo(call.AsSpan(RegistersOffset - FunctionOffset));

            memory.Write(address + StatusOffset, StatusIdle);
            memory.WriteBytes(address + FunctionOffset, call);
            memory.Write(address + RequestOffset, request); // last: this starts the call
            WaitForAnswer(name, request);
            memory.Access.Read(FrameAddress, frame);
        }
    }

    private void WaitForAnswer(string name, byte request)
    {
        long start = Stopwatch.GetTimestamp();
        for (int poll = 0; ; poll++)
        {
            // Checked before the transfer, so that the answer is looked at once more after a long pause of the PC.
            bool isLate = Stopwatch.GetElapsedTime(start) > Timeout;
            byte[] state = memory.ReadBytes(address + RequestOffset, 3);
            byte status = state[2];
            if (state[0] != request)
            {
                throw new RemoteCallException(RemoteCallError.TargetReset, $"The target was reset during the call of '{name}'.");
            }

            if (state[1] == request)
            {
                if (status != StatusDone)
                {
                    throw new RemoteCallException(RemoteCallError.Rejected, $"The RPC server rejected the call of '{name}'.");
                }

                return;
            }

            if (isLate)
            {
                throw status == StatusRunning
                    ? new RemoteCallException(RemoteCallError.NotReturned, $"'{name}' did not return within {Timeout.TotalSeconds:0.###} s. It is still running.")
                    : new RemoteCallException(RemoteCallError.NotStarted, $"The RPC server did not start the call of '{name}' within {Timeout.TotalSeconds:0.###} s. Does the firmware call dwarflink_rpc_poll?");
            }

            if (poll >= PollsWithoutPause)
            {
                Thread.Sleep(1);
            }
        }
    }

    private int ReadBufferSize()
    {
        byte[] bytes = memory.ReadBytes(address, RequestOffset);
        TargetMemory header = new TargetMemory(new MemoryBlock(0, bytes), memory.IsLittleEndian, memory.AddressSize);
        if (header.Read<uint>(0) != Magic)
        {
            throw new RemoteCallException(RemoteCallError.NoServer, $"There is no RPC server at 0x{address:X}. Is the firmware running, and is it the one that the code was generated for?");
        }

        byte version = header.Read<byte>(VersionOffset);
        if (version != Version)
        {
            throw new RemoteCallException(RemoteCallError.NoServer, $"The RPC server has version {version}, but this runtime needs version {Version}.");
        }

        return header.Read<ushort>(BufferSizeOffset);
    }
}
