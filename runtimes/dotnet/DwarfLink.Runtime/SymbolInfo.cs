namespace DwarfLink.Runtime;

/// <summary>Describes a variable or a member of one, for tools that work with names and addresses, such as recorders.</summary>
/// <param name="Path">The path of C names, for example <c>main.motor.speed</c>.</param>
/// <param name="Address">The address of the first byte.</param>
/// <param name="Size">The size in bytes.</param>
/// <param name="TypeName">The type as written in C, for example <c>float</c>.</param>
public sealed record SymbolInfo(string Path, ulong Address, int Size, string TypeName);
