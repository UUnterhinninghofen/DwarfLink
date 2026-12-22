using System.Collections.Generic;
using DwarfLink.Projection;

namespace DwarfLink.Rendering;

/// <summary>A place with files of targets: a folder or the resources of a program.</summary>
public interface ITargetLayer
{
    /// <summary>Whether the files belong to DwarfLink and are always up to date with it.</summary>
    bool IsBuiltIn { get; }

    /// <summary>Lists all files.</summary>
    /// <returns>The paths with <c>/</c>, starting with the name of the target, for example <c>csharp/templates/file.sbn</c>.</returns>
    IEnumerable<string> EnumerateFiles();

    /// <summary>Reads a file.</summary>
    /// <param name="path">The path as in <see cref="EnumerateFiles"/>.</param>
    /// <returns>The file, or <see langword="null"/> if this layer does not have it.</returns>
    ConfigurationFile? ReadFile(string path);
}
