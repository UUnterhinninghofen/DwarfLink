namespace DwarfLink.Model;

/// <summary>A source file as named in the debug information, with <c>/</c> as separator on every platform.</summary>
/// <param name="Path">
/// The path relative to the compilation directory of the unit, for example <c>../Core/Src/main.c</c>; absolute if the
/// two have no directory in common, as for the headers of the compiler.
/// </param>
/// <param name="FullPath">The absolute path on the machine that built the firmware, as far as the debug information records it.</param>
public sealed record SourceFile(string Path, string FullPath);
