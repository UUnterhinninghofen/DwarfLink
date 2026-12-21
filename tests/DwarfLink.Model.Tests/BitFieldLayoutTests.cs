using Xunit;

namespace DwarfLink.Model.Tests;

/// <summary>Tests the normalization of bit fields.</summary>
public sealed class BitFieldLayoutTests
{
    /// <summary>The offset from the start of the struct gives the smallest group of bytes that contains the field.</summary>
    /// <param name="dataBitOffset">The value of <c>DW_AT_data_bit_offset</c>.</param>
    /// <param name="bitSize">The size of the field.</param>
    /// <param name="isLittleEndian">The byte order.</param>
    /// <param name="byteOffset">The expected offset of the storage.</param>
    /// <param name="storageSize">The expected size of the storage.</param>
    /// <param name="leastSignificantBit">The expected position of the lowest bit.</param>
    [Theory]
    [InlineData(0, 1, true, 0, 1, 0)]
    [InlineData(2, 6, true, 0, 1, 2)]
    [InlineData(3, 9, true, 0, 2, 3)]
    [InlineData(16, 16, true, 2, 2, 0)]
    [InlineData(0, 3, false, 0, 1, 5)]
    [InlineData(3, 9, false, 0, 2, 4)]
    [InlineData(12, 4, false, 1, 1, 0)]
    public void DataBitOffsetIsNormalized(int dataBitOffset, int bitSize, bool isLittleEndian, int byteOffset, int storageSize, int leastSignificantBit)
    {
        (ulong actualOffset, BitField bitField) = BitFieldLayout.FromDataBitOffset((ulong)dataBitOffset, bitSize, isLittleEndian);

        Assert.Equal((ulong)byteOffset, actualOffset);
        Assert.Equal(new BitField(storageSize, leastSignificantBit, bitSize), bitField);
    }

    /// <summary>The offset from the most significant bit of the storage unit is counted from the other end.</summary>
    /// <param name="bitOffset">The value of <c>DW_AT_bit_offset</c>.</param>
    /// <param name="bitSize">The size of the field.</param>
    /// <param name="leastSignificantBit">The expected position of the lowest bit in four bytes.</param>
    [Theory]
    [InlineData(31, 1, 0)]
    [InlineData(24, 6, 2)]
    [InlineData(0, 16, 16)]
    public void BitOffsetIsNormalized(int bitOffset, int bitSize, int leastSignificantBit)
    {
        Assert.Equal(new BitField(4, leastSignificantBit, bitSize), BitFieldLayout.FromBitOffset(bitOffset, bitSize, 4));
    }
}
