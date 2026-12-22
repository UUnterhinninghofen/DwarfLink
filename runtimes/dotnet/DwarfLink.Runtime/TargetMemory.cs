using System;
using System.Text;

namespace DwarfLink.Runtime;

/// <summary>The memory of a target with its byte order and address size: reads and writes values of the C base types.</summary>
/// <remarks>
/// Every read or write of a value is one transfer of the underlying <see cref="IMemoryAccess"/>. Only a write to a
/// bit field that shares its bytes with other data takes two, see <see cref="WriteBitField{T}"/>.
/// </remarks>
public sealed class TargetMemory
{
    /// <summary>
    /// The transfer size of <see cref="ReadCString"/>. Transfers are aligned to it, so that none reaches into
    /// memory that does not exist after the end of the string.
    /// </summary>
    private const int StringChunkSize = 32;

    private readonly TargetMemory? writable;

    private TargetMemory? readOnly;

    /// <summary>Initializes the memory of a target.</summary>
    /// <param name="access">The transport.</param>
    /// <param name="isLittleEndian">Whether the target stores the least significant byte first.</param>
    /// <param name="addressSize">The size of a pointer of the target in bytes, 1 to 8.</param>
    /// <param name="isConstWritable">Whether <c>const</c> data can be written, see <see cref="IsConstWritable"/>.</param>
    public TargetMemory(IMemoryAccess access, bool isLittleEndian, int addressSize, bool isConstWritable = false)
    {
        ArgumentNullException.ThrowIfNull(access);
        ArgumentOutOfRangeException.ThrowIfLessThan(addressSize, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(addressSize, 8);
        Access = access;
        IsLittleEndian = isLittleEndian;
        AddressSize = addressSize;
        IsConstWritable = isConstWritable;
    }

    private TargetMemory(TargetMemory original, MemoryBlock block)
        : this(block, original.IsLittleEndian, original.AddressSize, isConstWritable: true)
    {
        // A snapshot is written as a whole, including the const members of the struct.
    }

    private TargetMemory(TargetMemory writable)
        : this(writable.Access, writable.IsLittleEndian, writable.AddressSize)
    {
        this.writable = writable;
    }

    /// <summary>The transport.</summary>
    public IMemoryAccess Access { get; }

    /// <summary>Whether the target stores the least significant byte first.</summary>
    public bool IsLittleEndian { get; }

    /// <summary>The size of a pointer of the target in bytes.</summary>
    public int AddressSize { get; }

    /// <summary>Whether data that is <c>const</c> in C can be written; <see langword="false"/> by default.</summary>
    /// <remarks>
    /// This only removes the check on the PC. The write fails or has no effect if the data is in flash and the
    /// transport cannot write there, and the firmware does not see the new value where the compiler has put the
    /// old one into the code.
    /// </remarks>
    public bool IsConstWritable { get; }

    /// <summary>Whether writes are refused, see <see cref="AsReadOnly"/>.</summary>
    public bool IsReadOnly => writable is not null;

    /// <summary>The highest address that a pointer of the target can hold.</summary>
    internal ulong MaximumAddress => ulong.MaxValue >> (64 - (8 * AddressSize));

    /// <summary>Returns the same memory without write access, for data that is <c>const</c> in C.</summary>
    /// <returns>A memory whose write methods throw a <see cref="NotSupportedException"/>, or this memory if <see cref="IsConstWritable"/> is set.</returns>
    public TargetMemory AsReadOnly()
    {
        return IsReadOnly || IsConstWritable ? this : readOnly ??= new TargetMemory(this);
    }

    /// <summary>Returns the same memory with write access: a pointer in <c>const</c> data can point to data that is not.</summary>
    /// <returns>The memory on which <see cref="AsReadOnly"/> was called, or this memory.</returns>
    public TargetMemory AsWritable()
    {
        return writable ?? this;
    }

    /// <summary>Reads consecutive bytes in one transfer.</summary>
    /// <param name="address">The address of the first byte.</param>
    /// <param name="count">The number of bytes.</param>
    /// <returns>The bytes in the order of their addresses.</returns>
    public byte[] ReadBytes(ulong address, int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        byte[] bytes = new byte[count];
        if (count > 0)
        {
            Access.Read(address, bytes);
        }

        return bytes;
    }

    /// <summary>Writes consecutive bytes in one transfer.</summary>
    /// <param name="address">The address of the first byte.</param>
    /// <param name="bytes">The bytes in the order of their addresses.</param>
    /// <exception cref="NotSupportedException">The memory is read-only.</exception>
    public void WriteBytes(ulong address, byte[] bytes)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        WriteSpan(address, bytes);
    }

    /// <summary>Reads a value.</summary>
    /// <typeparam name="T">A number type, <see cref="bool"/>, <see cref="char"/> or an enumeration of the size that the value has in the memory of the target.</typeparam>
    /// <param name="address">The address of the value.</param>
    /// <returns>The value.</returns>
    public T Read<T>(ulong address)
        where T : struct
    {
        Span<byte> bytes = stackalloc byte[ValueConverter<T>.Size];
        Access.Read(address, bytes);
        return ValueConverter<T>.Decode(bytes, IsLittleEndian);
    }

    /// <summary>Writes a value.</summary>
    /// <typeparam name="T">A number type, <see cref="bool"/>, <see cref="char"/> or an enumeration of the size that the value has in the memory of the target.</typeparam>
    /// <param name="address">The address of the value.</param>
    /// <param name="value">The value.</param>
    /// <exception cref="NotSupportedException">The memory is read-only.</exception>
    public void Write<T>(ulong address, T value)
        where T : struct
    {
        Span<byte> bytes = stackalloc byte[ValueConverter<T>.Size];
        ValueConverter<T>.Encode(value, bytes, IsLittleEndian);
        WriteSpan(address, bytes);
    }

    /// <summary>Reads consecutive values in one transfer.</summary>
    /// <typeparam name="T">The type of a value, as for <see cref="Read{T}"/>.</typeparam>
    /// <param name="address">The address of the first value.</param>
    /// <param name="count">The number of values.</param>
    /// <returns>The values.</returns>
    public T[] ReadArray<T>(ulong address, int count)
        where T : struct
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        int size = ValueConverter<T>.Size;
        byte[] bytes = ReadBytes(address, checked(count * size));
        T[] values = new T[count];
        for (int i = 0; i < count; i++)
        {
            values[i] = ValueConverter<T>.Decode(bytes.AsSpan(i * size, size), IsLittleEndian);
        }

        return values;
    }

    /// <summary>Writes consecutive values in one transfer.</summary>
    /// <typeparam name="T">The type of a value, as for <see cref="Write{T}"/>.</typeparam>
    /// <param name="address">The address of the first value.</param>
    /// <param name="values">The values.</param>
    /// <exception cref="NotSupportedException">The memory is read-only.</exception>
    public void WriteArray<T>(ulong address, T[] values)
        where T : struct
    {
        ArgumentNullException.ThrowIfNull(values);
        int size = ValueConverter<T>.Size;
        byte[] bytes = new byte[checked(values.Length * size)];
        for (int i = 0; i < values.Length; i++)
        {
            ValueConverter<T>.Encode(values[i], bytes.AsSpan(i * size, size), IsLittleEndian);
        }

        WriteSpan(address, bytes);
    }

    /// <summary>Reads the address that a pointer variable holds.</summary>
    /// <param name="address">The address of the pointer variable.</param>
    /// <returns>The address that the pointer points to; 0 is the null pointer.</returns>
    public ulong ReadAddress(ulong address)
    {
        Span<byte> bytes = stackalloc byte[AddressSize];
        Access.Read(address, bytes);
        return (ulong)LoadInteger(bytes, IsLittleEndian);
    }

    /// <summary>Changes the address that a pointer variable holds.</summary>
    /// <param name="address">The address of the pointer variable.</param>
    /// <param name="value">The address to point to; 0 is the null pointer.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="value"/> has more bytes than a pointer of the target.</exception>
    /// <exception cref="NotSupportedException">The memory is read-only.</exception>
    public void WriteAddress(ulong address, ulong value)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(value, MaximumAddress);
        Span<byte> bytes = stackalloc byte[AddressSize];
        StoreInteger(value, bytes, IsLittleEndian);
        WriteSpan(address, bytes);
    }

    /// <summary>Reads a bit field.</summary>
    /// <typeparam name="T">An integer type, <see cref="bool"/> or an enumeration; the value is sign-extended if it is signed.</typeparam>
    /// <param name="address">The address of the first storage byte.</param>
    /// <param name="storageSize">The number of storage bytes, 1 to 16.</param>
    /// <param name="leastSignificantBit">The position of the lowest bit in the integer that the storage bytes form in the byte order of the target.</param>
    /// <param name="bitSize">The number of bits.</param>
    /// <returns>The value.</returns>
    public T ReadBitField<T>(ulong address, int storageSize, int leastSignificantBit, int bitSize)
        where T : struct
    {
        CheckBitField<T>(storageSize, leastSignificantBit, bitSize);
        Span<byte> storage = stackalloc byte[storageSize];
        Access.Read(address, storage);
        UInt128 value = Normalize<T>(LoadInteger(storage, IsLittleEndian) >> leastSignificantBit, bitSize);

        Span<byte> bytes = stackalloc byte[ValueConverter<T>.Size];
        StoreInteger(value, bytes, isLittleEndian: true);
        return ValueConverter<T>.Decode(bytes, isLittleEndian: true);
    }

    /// <summary>Writes a bit field and keeps the other bits of its storage bytes.</summary>
    /// <typeparam name="T">An integer type, <see cref="bool"/> or an enumeration.</typeparam>
    /// <param name="address">The address of the first storage byte.</param>
    /// <param name="storageSize">The number of storage bytes, 1 to 16.</param>
    /// <param name="leastSignificantBit">The position of the lowest bit in the integer that the storage bytes form in the byte order of the target.</param>
    /// <param name="bitSize">The number of bits.</param>
    /// <param name="value">The value.</param>
    /// <remarks>
    /// The storage bytes are read, changed and written back. If the firmware changes another bit of these bytes
    /// between the two transfers, that change is lost.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="value"/> does not fit into the bit field.</exception>
    /// <exception cref="NotSupportedException">The memory is read-only.</exception>
    public void WriteBitField<T>(ulong address, int storageSize, int leastSignificantBit, int bitSize, T value)
        where T : struct
    {
        CheckBitField<T>(storageSize, leastSignificantBit, bitSize);
        ThrowIfReadOnly(address);
        int size = ValueConverter<T>.Size;
        Span<byte> bytes = stackalloc byte[size];
        ValueConverter<T>.Encode(value, bytes, isLittleEndian: true);
        UInt128 bits = Normalize<T>(LoadInteger(bytes, isLittleEndian: true), 8 * size);
        if (Normalize<T>(bits, bitSize) != bits)
        {
            throw new ArgumentOutOfRangeException(nameof(value), value, $"The value does not fit into a bit field of {bitSize} bits.");
        }

        UInt128 mask = GetMask(bitSize) << leastSignificantBit;
        Span<byte> storage = stackalloc byte[storageSize];
        Access.Read(address, storage);
        UInt128 others = LoadInteger(storage, IsLittleEndian) & ~mask;
        StoreInteger(others | ((bits << leastSignificantBit) & mask), storage, IsLittleEndian);
        Access.Write(address, storage);
    }

    /// <summary>Reads a string that ends with a zero byte.</summary>
    /// <param name="address">The address of the first character.</param>
    /// <param name="maximumLength">The number of bytes after which reading stops if there is no zero byte.</param>
    /// <param name="encoding">The encoding of the string; UTF-8, which includes ASCII, if it is <see langword="null"/>.</param>
    /// <returns>The string without the zero byte.</returns>
    /// <remarks>The string is read in several short transfers, so that reading stops soon after its end.</remarks>
    public string ReadCString(ulong address, int maximumLength, Encoding? encoding = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maximumLength);
        byte[] bytes = new byte[Math.Min(maximumLength, StringChunkSize)];
        int length = 0;
        while (length < maximumLength)
        {
            ulong start = unchecked(address + (ulong)length);
            int count = Math.Min(maximumLength - length, StringChunkSize - (int)(start % StringChunkSize));
            if (bytes.Length < length + count)
            {
                Array.Resize(ref bytes, Math.Max(length + count, (int)Math.Min(2L * bytes.Length, maximumLength)));
            }

            Span<byte> chunk = bytes.AsSpan(length, count);
            Access.Read(start, chunk);
            int end = chunk.IndexOf((byte)0);
            if (end >= 0)
            {
                length += end;
                break;
            }

            length += count;
        }

        return (encoding ?? Encoding.UTF8).GetString(bytes, 0, length);
    }

    /// <summary>Copies a part of the memory in one transfer.</summary>
    /// <param name="address">The address of the first byte.</param>
    /// <param name="size">The number of bytes.</param>
    /// <returns>A memory that has only these bytes, at the same addresses.</returns>
    internal TargetMemory ReadBlock(ulong address, int size)
    {
        return new TargetMemory(this, new MemoryBlock(address, ReadBytes(address, size)));
    }

    /// <summary>Writes a part of the memory in one transfer.</summary>
    /// <param name="address">The address of the first byte.</param>
    /// <param name="size">The number of bytes.</param>
    /// <param name="fill">Writes the values into a memory that has only these bytes, initially 0, at the same addresses.</param>
    internal void WriteBlock(ulong address, int size, Action<TargetMemory> fill)
    {
        ThrowIfReadOnly(address);
        byte[] bytes = new byte[size];
        fill(new TargetMemory(this, new MemoryBlock(address, bytes)));
        WriteSpan(address, bytes);
    }

    private static void CheckBitField<T>(int storageSize, int leastSignificantBit, int bitSize)
        where T : struct
    {
        if (!ValueConverter<T>.IsBitFieldType)
        {
            throw new NotSupportedException($"The type {typeof(T)} cannot hold a bit field.");
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(storageSize, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(storageSize, ValueConverter<T>.MaximumSize);
        ArgumentOutOfRangeException.ThrowIfNegative(leastSignificantBit);
        ArgumentOutOfRangeException.ThrowIfLessThan(bitSize, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(bitSize, 8 * ValueConverter<T>.Size);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(bitSize, (8 * storageSize) - leastSignificantBit);
    }

    /// <summary>Clears the bits above a bit field or, for a signed type, sets them to its sign.</summary>
    private static UInt128 Normalize<T>(UInt128 value, int bitSize)
        where T : struct
    {
        UInt128 mask = GetMask(bitSize);
        bool isNegative = ValueConverter<T>.IsSignedInteger && ((value >> (bitSize - 1)) & UInt128.One) != UInt128.Zero;
        return isNegative ? value | ~mask : value & mask;
    }

    private static UInt128 GetMask(int bitSize)
    {
        return UInt128.MaxValue >> (128 - bitSize);
    }

    private static UInt128 LoadInteger(ReadOnlySpan<byte> bytes, bool isLittleEndian)
    {
        UInt128 value = UInt128.Zero;
        for (int i = 0; i < bytes.Length; i++)
        {
            value = (value << 8) | bytes[isLittleEndian ? bytes.Length - 1 - i : i];
        }

        return value;
    }

    private static void StoreInteger(UInt128 value, Span<byte> bytes, bool isLittleEndian)
    {
        for (int i = 0; i < bytes.Length; i++)
        {
            bytes[isLittleEndian ? i : bytes.Length - 1 - i] = unchecked((byte)value);
            value >>= 8;
        }
    }

    private void WriteSpan(ulong address, ReadOnlySpan<byte> bytes)
    {
        ThrowIfReadOnly(address);
        if (!bytes.IsEmpty)
        {
            Access.Write(address, bytes);
        }
    }

    private void ThrowIfReadOnly(ulong address)
    {
        if (IsReadOnly)
        {
            throw new NotSupportedException($"The data at 0x{address:X} is const and cannot be written, unless the option for writable const data is set.");
        }
    }
}
