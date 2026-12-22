using System;
using System.Collections.Generic;

namespace DwarfLink.Runtime;

/// <summary>One call of a function of the firmware: takes the arguments, executes the call and gives the result. For generated code.</summary>
/// <remarks>
/// Offsets are those of the frame: the argument registers, then the stack arguments, then the data that pointers refer to.
/// The generator calculates them from the calling convention of the target.
/// </remarks>
public sealed class RemoteCall
{
    private const int RegisterSize = 4;
    private const int DataAlignment = 8;

    private readonly RemoteCaller caller;
    private readonly string name;
    private readonly ulong function;
    private readonly int stackSize;
    private readonly byte[] frame;
    private readonly List<Action> copyBack = new List<Action>();
    private int usedSize;

    /// <summary>Initializes the call.</summary>
    /// <param name="caller">The caller that executes it.</param>
    /// <param name="name">The name of the function.</param>
    /// <param name="function">The address of the function.</param>
    /// <param name="stackSize">The size of the stack arguments.</param>
    /// <param name="returnedSize">The size of a result that the function writes to memory, otherwise 0.</param>
    /// <param name="bufferSize">The size of the buffer behind the registers.</param>
    internal RemoteCall(RemoteCaller caller, string name, ulong function, int stackSize, int returnedSize, int bufferSize)
    {
        this.caller = caller;
        this.name = name;
        this.function = function;
        this.stackSize = stackSize;
        frame = new byte[caller.RegistersSize + bufferSize];
        Memory = new TargetMemory(new MemoryBlock(caller.FrameAddress, frame), caller.Memory.IsLittleEndian, caller.Memory.AddressSize, isConstWritable: true);
        usedSize = caller.RegistersSize;
        Reserve(stackSize);
        if (returnedSize > 0)
        {
            // The function gets the address for its result as a hidden first argument.
            ReturnedAddress = Reserve(returnedSize);
            Memory.WriteAddress(caller.FrameAddress, ReturnedAddress);
        }
    }

    /// <summary>A copy of the frame, at its addresses in the target: from it a result is decoded after <see cref="Execute"/>.</summary>
    public TargetMemory Memory { get; }

    /// <summary>The address of a result that the function writes to memory.</summary>
    public ulong ReturnedAddress { get; }

    /// <summary>Calculates the address of a result in registers.</summary>
    /// <param name="offset">The offset in the frame.</param>
    /// <returns>The address in <see cref="Memory"/>.</returns>
    public ulong GetAddress(int offset)
    {
        return caller.FrameAddress + (ulong)offset;
    }

    /// <summary>Passes a number, Boolean, character or enumeration value.</summary>
    /// <typeparam name="T">The type, of the size that the parameter has in the target.</typeparam>
    /// <param name="offset">The offset in the frame.</param>
    /// <param name="value">The value.</param>
    public void Pass<T>(int offset, T value)
        where T : struct
    {
        // The caller extends small integers to a register. The low byte comes first: only little-endian targets are supported.
        int size = ValueConverter<T>.Size;
        if (size < RegisterSize)
        {
            Span<byte> bytes = stackalloc byte[ValueConverter<T>.MaximumSize];
            ValueConverter<T>.Encode(value, bytes[..size], isLittleEndian: true);
            bool isNegative = ValueConverter<T>.IsSignedInteger && (bytes[size - 1] & 0x80) != 0;
            frame.AsSpan(offset + size, RegisterSize - size).Fill(isNegative ? (byte)0xFF : (byte)0);
        }

        Memory.Write(GetAddress(offset), value);
    }

    /// <summary>Passes an address, for example of a function.</summary>
    /// <param name="offset">The offset in the frame.</param>
    /// <param name="address">The address; 0 is the null pointer.</param>
    public void PassAddress(int offset, ulong address)
    {
        Memory.WriteAddress(GetAddress(offset), address);
    }

    /// <summary>Passes a struct or union by value.</summary>
    /// <typeparam name="TValue">The type of the snapshot.</typeparam>
    /// <param name="value">The value.</param>
    /// <param name="size">The size in bytes.</param>
    /// <param name="createView">Creates the view that encodes the value.</param>
    /// <param name="parts">The parts of the frame, more than one if it is split between registers and stack.</param>
    public void PassStruct<TValue>(TValue value, int size, Func<TargetMemory, ulong, IValueView<TValue>> createView, params (int Offset, int Length)[] parts)
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentNullException.ThrowIfNull(createView);
        ArgumentNullException.ThrowIfNull(parts);
        byte[] bytes = new byte[size];
        createView(new TargetMemory(new MemoryBlock(0, bytes), Memory.IsLittleEndian, Memory.AddressSize, isConstWritable: true), 0).Write(value);
        int start = 0;
        foreach ((int offset, int length) in parts)
        {
            bytes.AsSpan(start, length).CopyTo(frame.AsSpan(offset, length));
            start += length;
        }
    }

    /// <summary>Passes a pointer to numbers, Booleans, characters or enumeration values.</summary>
    /// <typeparam name="T">The type of a value.</typeparam>
    /// <param name="offset">The offset in the frame.</param>
    /// <param name="argument">The address or the data; <see langword="null"/> is the null pointer.</param>
    /// <param name="isTargetConst">Whether the function cannot change the data, so that it is not copied back.</param>
    public void PassPointer<T>(int offset, PointerArgument<T>? argument, bool isTargetConst)
        where T : struct
    {
        int size = ValueConverter<T>.Size;
        PassData(offset, argument, size, isTargetConst, (address, value) => Memory.Write(address, value), address => Memory.Read<T>(address));
    }

    /// <summary>Passes a pointer to structs or unions.</summary>
    /// <typeparam name="TValue">The type of the snapshot.</typeparam>
    /// <param name="offset">The offset in the frame.</param>
    /// <param name="argument">The address or the data; <see langword="null"/> is the null pointer.</param>
    /// <param name="size">The size of a struct in bytes.</param>
    /// <param name="createView">Creates the view that encodes and decodes a struct.</param>
    /// <param name="isTargetConst">Whether the function cannot change the data, so that it is not copied back.</param>
    public void PassStructPointer<TValue>(int offset, PointerArgument<TValue>? argument, int size, Func<TargetMemory, ulong, IValueView<TValue>> createView, bool isTargetConst)
    {
        ArgumentNullException.ThrowIfNull(createView);
        PassData(offset, argument, size, isTargetConst, (address, value) => createView(Memory, address).Write(value), address => createView(Memory, address).Read());
    }

    /// <summary>Calls the function and waits until it returns. Then arrays that were passed for pointers have their new content.</summary>
    /// <exception cref="RemoteCallException">The call failed.</exception>
    public void Execute()
    {
        caller.Execute(name, function, stackSize, frame.AsSpan(0, usedSize));
        foreach (Action action in copyBack)
        {
            action();
        }
    }

    private void PassData<T>(int offset, PointerArgument<T>? argument, int size, bool isTargetConst, Action<ulong, T> write, Func<ulong, T> read)
    {
        if (argument?.Values is not T[] values)
        {
            PassAddress(offset, argument?.Address ?? 0);
            return;
        }

        ulong start = Reserve(checked(size * values.Length));
        for (int i = 0; i < values.Length; i++)
        {
            write(start + (ulong)(i * size), values[i]);
        }

        PassAddress(offset, start);
        if (!isTargetConst)
        {
            copyBack.Add(() =>
            {
                for (int i = 0; i < values.Length; i++)
                {
                    values[i] = read(start + (ulong)(i * size));
                }
            });
        }
    }

    private ulong Reserve(int size)
    {
        int start = (usedSize + DataAlignment - 1) / DataAlignment * DataAlignment;
        if (size > frame.Length - start)
        {
            throw new RemoteCallException(
                RemoteCallError.TooMuchData,
                $"The call of '{name}' needs more than the {frame.Length - caller.RegistersSize} bytes that the RPC server has for data. Increase DWARFLINK_RPC_BUFFER_SIZE in the firmware.");
        }

        usedSize = start + size;
        return GetAddress(start);
    }
}
