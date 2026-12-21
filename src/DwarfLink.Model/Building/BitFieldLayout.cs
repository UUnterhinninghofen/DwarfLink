namespace DwarfLink.Model;

/// <summary>Normalizes the two DWARF descriptions of a bit field to a <see cref="BitField"/>.</summary>
internal static class BitFieldLayout
{
    /// <summary>Converts <c>DW_AT_data_bit_offset</c> (DWARF 4 and later).</summary>
    /// <param name="dataBitOffset">The number of bits from the start of the struct to the start of the field, in the bit order of the target.</param>
    /// <param name="bitSize">The number of bits of the field.</param>
    /// <param name="isLittleEndian">The byte order of the target.</param>
    /// <returns>The offset of the first storage byte and the position in the storage bytes, as few as contain the field.</returns>
    /// <remarks>
    /// DWARF 5, section 5.7.6. On a big-endian target the bits count from the most significant bit of the first byte, so
    /// the lowest bit of the field is its last one.
    /// </remarks>
    internal static (ulong ByteOffset, BitField BitField) FromDataBitOffset(ulong dataBitOffset, int bitSize, bool isLittleEndian)
    {
        int shift = (int)(dataBitOffset % 8);
        int storageSize = (shift + bitSize + 7) / 8;
        int leastSignificantBit = isLittleEndian ? shift : (storageSize * 8) - shift - bitSize;
        return (dataBitOffset / 8, new BitField(storageSize, leastSignificantBit, bitSize));
    }

    /// <summary>Converts <c>DW_AT_bit_offset</c> (DWARF 2 and 3).</summary>
    /// <param name="bitOffset">The number of bits from the most significant bit of the storage unit to that of the field.</param>
    /// <param name="bitSize">The number of bits of the field.</param>
    /// <param name="storageSize">The size of the storage unit in bytes.</param>
    /// <returns>The position in the storage unit; its offset is that of the member.</returns>
    /// <remarks>DWARF 3, section 5.6.6. Counted in the value of the storage unit, so the byte order does not matter.</remarks>
    internal static BitField FromBitOffset(int bitOffset, int bitSize, int storageSize)
    {
        return new BitField(storageSize, (storageSize * 8) - bitOffset - bitSize, bitSize);
    }
}
