namespace DwarfLink.Projection;

/// <summary>A configuration file that has been read but not parsed.</summary>
/// <param name="Name">The path or another name of the file, for messages.</param>
/// <param name="Text">The content.</param>
public sealed record ConfigurationFile(string Name, string Text);
