namespace DwarfLink.Model;

/// <summary>The normalized position of a bit field, independent of the DWARF version that described it.</summary>
/// <param name="StorageSize">The number of bytes to read and write, starting at <see cref="CompositeMember.Offset"/>.</param>
/// <param name="LeastSignificantBit">The position of the lowest bit in the integer formed by the storage bytes in target byte order.</param>
/// <param name="BitSize">The number of bits.</param>
/// <remarks>Reading: load the storage bytes as an unsigned integer, shift right by <paramref name="LeastSignificantBit"/>, mask <paramref name="BitSize"/> bits, sign-extend if the member type is signed.</remarks>
public readonly record struct BitField(int StorageSize, int LeastSignificantBit, int BitSize);
