using System;
using System.Text;
using Xunit;

namespace DwarfLink.Runtime.Tests;

/// <summary>Tests of <see cref="TargetMemory"/>: base types, addresses, bit fields and strings in both byte orders.</summary>
public sealed class TargetMemoryTests
{
    private const ulong Address = 0x2000_0000;

    private enum Mode
    {
        Run = 2,
        Fault = -1,
    }

    private enum Led : byte
    {
        Blue = 200,
    }

    /// <summary>All base types are stored in the byte order of the target and read back.</summary>
    [Fact]
    public void BaseTypesUseTargetByteOrder()
    {
        CheckValue(true, "01");
        CheckValue((byte)0xFE, "FE");
        CheckValue((sbyte)-2, "FE");
        CheckValue((short)-2, "FFFE");
        CheckValue((ushort)0x1234, "1234");
        CheckValue('A', "0041");
        CheckValue(0x12345678, "12345678");
        CheckValue(0xFEDCBA98U, "FEDCBA98");
        CheckValue(-5L, "FFFFFFFFFFFFFFFB");
        CheckValue(0x123456789ABCDEF0UL, "123456789ABCDEF0");
        CheckValue((Half)1.5f, "3E00");
        CheckValue(1.5f, "3FC00000");
        CheckValue(0.25, "3FD0000000000000");
        CheckValue((Int128)(-2), "FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFE");
        CheckValue(new UInt128(1, 2), "00000000000000010000000000000002");
        CheckValue(Mode.Fault, "FFFFFFFF");
        CheckValue(Led.Blue, "C8");
    }

    /// <summary>Every byte other than 0 is true, as in C.</summary>
    [Fact]
    public void AnyNonZeroByteIsTrue()
    {
        TargetMemory memory = CreateMemory(true, 0x80, 0x00);

        Assert.True(memory.Read<bool>(Address) == true);
        Assert.False(memory.Read<bool>(Address + 1));
    }

    /// <summary>Types without a fixed C counterpart are refused.</summary>
    [Fact]
    public void UnsupportedTypeIsRefused()
    {
        TargetMemory memory = CreateMemory(true, new byte[32]);

        Assert.Throws<NotSupportedException>(() => memory.Read<decimal>(Address));
        Assert.Throws<NotSupportedException>(() => memory.Read<DateTime>(Address));
        Assert.Throws<NotSupportedException>(() => memory.Read<nint>(Address));
        Assert.Throws<NotSupportedException>(() => memory.ReadBitField<float>(Address, 4, 0, 4));
    }

    /// <summary>Arrays take one transfer; empty arrays take none.</summary>
    [Fact]
    public void ArraysTakeOneTransfer()
    {
        RecordingAccess access = RecordingAccess.Create(Address, new byte[8]);
        TargetMemory memory = new TargetMemory(access, isLittleEndian: false, addressSize: 4);
        ushort[] values = [1, 2, 0x1234];

        memory.WriteArray(Address, values);

        Assert.Equal([0, 1, 0, 2, 0x12, 0x34, 0, 0], access.Peek(Address, 8));
        Assert.Equal(values, memory.ReadArray<ushort>(Address, 3));
        Assert.Empty(memory.ReadArray<ushort>(Address, 0));
        memory.WriteArray(Address, Array.Empty<ushort>());
        Assert.Equal(["W 0x20000000 6", "R 0x20000000 6"], access.Transfers);
    }

    /// <summary>Pointers have the address size of the target, also one that no .NET type has.</summary>
    /// <param name="isLittleEndian">The byte order.</param>
    /// <param name="addressSize">The address size.</param>
    /// <param name="value">The largest address.</param>
    [Theory]
    [InlineData(true, 2, 0xFFFFUL)]
    [InlineData(false, 3, 0xFFFFFFUL)]
    [InlineData(true, 4, 0xFFFFFFFFUL)]
    [InlineData(false, 8, ulong.MaxValue)]
    public void AddressesHaveTargetSize(bool isLittleEndian, int addressSize, ulong value)
    {
        RecordingAccess access = RecordingAccess.Create(Address, new byte[16]);
        TargetMemory memory = new TargetMemory(access, isLittleEndian, addressSize);

        memory.WriteAddress(Address, value - 1);

        byte[] bytes = access.Peek(Address, 16);
        Assert.Equal(0xFE, bytes[isLittleEndian ? 0 : addressSize - 1]);
        Assert.Equal(0xFF, bytes[isLittleEndian ? addressSize - 1 : 0]);
        Assert.Equal(0, bytes[addressSize]);
        Assert.Equal(value - 1, memory.ReadAddress(Address));
        if (addressSize < 8)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => memory.WriteAddress(Address, value + 1));
        }
    }

    /// <summary>A bit field is extracted from its storage bytes and sign-extended if its type is signed.</summary>
    [Fact]
    public void BitFieldsAreExtracted()
    {
        TargetMemory little = CreateMemory(true, 0b1110_0101, 0b0001_0110);
        TargetMemory big = CreateMemory(false, 0b0001_0110, 0b1110_0101);

        foreach (TargetMemory memory in (TargetMemory[])[little, big])
        {
            Assert.Equal(5, memory.ReadBitField<ushort>(Address, 2, 0, 3));
            Assert.Equal(0b1011_0111U, memory.ReadBitField<uint>(Address, 2, 5, 8));
            Assert.Equal(-3, memory.ReadBitField<int>(Address, 2, 0, 3));
            Assert.Equal(Mode.Fault, memory.ReadBitField<Mode>(Address, 2, 5, 3));
            Assert.True(memory.ReadBitField<bool>(Address, 2, 12, 1));
            Assert.False(memory.ReadBitField<bool>(Address, 2, 13, 1));
        }
    }

    /// <summary>Every position, size and byte order: a write changes the bits of the field only, and the value is read back.</summary>
    /// <param name="isLittleEndian">The byte order.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void BitFieldWritesKeepOtherBits(bool isLittleEndian)
    {
        const int StorageSize = 5;
        const ulong Pattern = 0xA5_5A_C3_3C_96;
        RecordingAccess access = RecordingAccess.Create(Address, new byte[8]);
        TargetMemory memory = new TargetMemory(access, isLittleEndian, addressSize: 4);
        for (int size = 1; size <= 8 * StorageSize; size++)
        {
            for (int position = 0; position + size <= 8 * StorageSize; position++)
            {
                ulong mask = ulong.MaxValue >> (64 - size);
                foreach (ulong value in (ulong[])[0, mask, 0x5A5A5A5A5A & mask])
                {
                    long signedValue = (long)(value << (64 - size)) >> (64 - size);
                    memory.WriteBitField(Address, StorageSize, 0, 8 * StorageSize, Pattern);
                    memory.WriteBitField(Address, StorageSize, position, size, value);

                    Assert.Equal((Pattern & ~(mask << position)) | (value << position), GetInteger(access.Peek(Address, StorageSize), isLittleEndian));
                    Assert.Equal(value, memory.ReadBitField<ulong>(Address, StorageSize, position, size));
                    Assert.Equal(signedValue, memory.ReadBitField<long>(Address, StorageSize, position, size));

                    memory.WriteBitField(Address, StorageSize, position, size, signedValue);
                    Assert.Equal(value, memory.ReadBitField<ulong>(Address, StorageSize, position, size));
                }
            }
        }
    }

    /// <summary>A 64-bit field that does not start at a byte border needs nine storage bytes.</summary>
    [Fact]
    public void WideBitFieldAcrossNineBytes()
    {
        TargetMemory memory = CreateMemory(true, new byte[9]);

        memory.WriteBitField(Address, 9, 7, 64, ulong.MaxValue);

        Assert.Equal(ulong.MaxValue, memory.ReadBitField<ulong>(Address, 9, 7, 64));
        Assert.Equal([0x80, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0x7F], memory.ReadBytes(Address, 9));
    }

    /// <summary>A value that does not fit into the bit field is refused before any transfer.</summary>
    [Fact]
    public void BitFieldRefusesValuesOutOfRange()
    {
        RecordingAccess access = RecordingAccess.Create(Address, 0);
        TargetMemory memory = new TargetMemory(access, isLittleEndian: true, addressSize: 4);

        Assert.Throws<ArgumentOutOfRangeException>(() => memory.WriteBitField(Address, 1, 2, 6, 64U));
        Assert.Throws<ArgumentOutOfRangeException>(() => memory.WriteBitField(Address, 1, 0, 5, 16));
        Assert.Throws<ArgumentOutOfRangeException>(() => memory.WriteBitField(Address, 1, 0, 5, -17));
        Assert.Throws<ArgumentOutOfRangeException>(() => memory.WriteBitField(Address, 1, 4, 5, 0));
        Assert.Empty(access.Transfers);

        memory.WriteBitField(Address, 1, 0, 5, -16);
        Assert.Equal(["R 0x20000000 1", "W 0x20000000 1"], access.Transfers);
    }

    /// <summary>Strings end at the zero byte or at the maximum length, and no transfer crosses a 32-byte border.</summary>
    [Fact]
    public void StringsAreReadInAlignedParts()
    {
        byte[] bytes = new byte[256];
        string text = new string('a', 40) + "°C";
        int length = Encoding.UTF8.GetBytes(text, bytes.AsSpan(180));
        RecordingAccess access = RecordingAccess.Create(0x100, bytes);
        TargetMemory memory = new TargetMemory(access, isLittleEndian: true, addressSize: 4);

        Assert.Equal(text, memory.ReadCString(0x1B4, 1000));
        Assert.Equal(["R 0x1B4 12", "R 0x1C0 32"], access.Transfers);
        Assert.Equal("aaa", memory.ReadCString(0x1B4, 3));
        Assert.Equal(new string('a', 40) + "Â°C", memory.ReadCString(0x1B4, length, Encoding.Latin1));
        Assert.Equal(string.Empty, memory.ReadCString(0x100, 10));
        Assert.Equal(string.Empty, memory.ReadCString(0x100, 0));
    }

    /// <summary>Read-only memory refuses every write before any transfer, and gives back the writable memory.</summary>
    [Fact]
    public void ReadOnlyMemoryRefusesWrites()
    {
        RecordingAccess access = RecordingAccess.Create(Address, 7, 0, 0, 0);
        TargetMemory memory = new TargetMemory(access, isLittleEndian: true, addressSize: 4);
        TargetMemory readOnly = memory.AsReadOnly();

        Assert.Throws<NotSupportedException>(() => readOnly.Write(Address, 1));
        Assert.Throws<NotSupportedException>(() => readOnly.WriteBytes(Address, [1]));
        Assert.Throws<NotSupportedException>(() => readOnly.WriteArray<byte>(Address, [1]));
        Assert.Throws<NotSupportedException>(() => readOnly.WriteAddress(Address, 1));
        Assert.Throws<NotSupportedException>(() => readOnly.WriteBitField(Address, 1, 0, 1, 1U));
        Assert.Empty(access.Transfers);
        Assert.Equal(7, readOnly.Read<int>(Address));
        Assert.True(readOnly.IsReadOnly);
        Assert.False(memory.IsReadOnly);
        Assert.Same(readOnly, readOnly.AsReadOnly());
        Assert.Same(memory, readOnly.AsWritable());
        Assert.Same(memory, memory.AsWritable());
    }

    private static TargetMemory CreateMemory(bool isLittleEndian, params byte[] bytes)
    {
        return new TargetMemory(RecordingAccess.Create(Address, bytes), isLittleEndian, addressSize: 4);
    }

    private static ulong GetInteger(byte[] bytes, bool isLittleEndian)
    {
        ulong value = 0;
        for (int i = 0; i < bytes.Length; i++)
        {
            value = (value << 8) | bytes[isLittleEndian ? bytes.Length - 1 - i : i];
        }

        return value;
    }

    private static void CheckValue<T>(T value, string bigEndianBytes)
        where T : struct
    {
        byte[] bytes = Convert.FromHexString(bigEndianBytes);
        foreach (bool isLittleEndian in (bool[])[false, true])
        {
            TargetMemory memory = CreateMemory(isLittleEndian, new byte[16]);
            memory.Write(Address, value);
            Assert.Equal(bytes, memory.ReadBytes(Address, bytes.Length));
            Assert.Equal(value, memory.Read<T>(Address));
            Array.Reverse(bytes);
        }
    }
}
