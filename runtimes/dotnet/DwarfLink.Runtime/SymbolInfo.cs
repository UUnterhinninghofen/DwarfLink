namespace DwarfLink.Runtime;

/// <summary>Describes a variable or a member of one, for tools that work with names and addresses, such as recorders.</summary>
/// <param name="Path">The path of C names, for example <c>main.motor.speed</c>.</param>
/// <param name="Address">The address of the first byte; for a bit field that of its storage bytes.</param>
/// <param name="Size">The size in bytes; for a bit field that of its storage bytes.</param>
/// <param name="TypeName">The type as written in C, for example <c>float</c>.</param>
/// <param name="LeastSignificantBit">The position of the lowest bit of a bit field, see <see cref="TargetMemory.ReadBitField{T}"/>; else 0.</param>
/// <param name="BitSize">The number of bits of a bit field; 0 for all other symbols.</param>
public sealed record SymbolInfo(string Path, ulong Address, int Size, string TypeName, int LeastSignificantBit = 0, int BitSize = 0);
