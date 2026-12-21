namespace DwarfLink.Model;

/// <summary>The place of a declaration in the C sources.</summary>
/// <param name="File">The file.</param>
/// <param name="Line">The line number counted from 1, or <see langword="null"/> if it is not recorded.</param>
public sealed record SourceLocation(SourceFile File, int? Line);
