using System;
using System.Collections.Generic;

namespace DwarfLink.Model;

/// <summary>Computes with the source paths of the debug information.</summary>
/// <remarks>
/// <see cref="System.IO.Path"/> follows the rules of the machine the generator runs on, but the paths follow those of the
/// machine that compiled the firmware. Both Windows and POSIX paths are handled on every platform.
/// </remarks>
internal static class SourcePath
{
    /// <summary>Creates a source file from the parts of its path.</summary>
    /// <param name="compilationDirectory">The compilation directory of the unit; empty if unknown.</param>
    /// <param name="path">The path of the file, absolute or relative to the compilation directory.</param>
    /// <returns>The source file.</returns>
    internal static SourceFile CreateFile(string compilationDirectory, string path)
    {
        string root = Normalize(compilationDirectory);
        string fullPath = Normalize(Combine(root, path));
        return new SourceFile(MakeRelative(root, fullPath), fullPath);
    }

    /// <summary>Joins a directory and a path.</summary>
    /// <param name="directory">The directory; empty for none.</param>
    /// <param name="path">The path.</param>
    /// <returns><paramref name="path"/> if it is absolute, else the joined path.</returns>
    internal static string Combine(string directory, string path)
    {
        return directory.Length == 0 || GetRootLength(path) > 0 ? path : directory + "/" + path;
    }

    // Replaces backslashes and removes empty, "." and ".." segments where possible.
    private static string Normalize(string path)
    {
        string unified = path.Replace('\\', '/');
        int rootLength = GetRootLength(unified);
        List<string> segments = new List<string>();
        foreach (string segment in unified[rootLength..].Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            if (segment == ".")
            {
                continue;
            }

            if (segment != "..")
            {
                segments.Add(segment);
            }
            else if (segments.Count > 0 && segments[^1] != "..")
            {
                segments.RemoveAt(segments.Count - 1);
            }
            else if (rootLength == 0)
            {
                segments.Add(segment);
            }
        }

        return unified[..rootLength] + string.Join('/', segments);
    }

    // Both paths are normalized. Relative only if a directory is shared: "../../../usr/include/stdint.h"
    // would say less than the absolute path.
    private static string MakeRelative(string directory, string path)
    {
        int rootLength = GetRootLength(directory);
        if (rootLength == 0 || GetRootLength(path) != rootLength)
        {
            return path;
        }

        // Windows paths are case-insensitive; compilers do not agree on the case of the drive letter.
        StringComparison comparison = directory[0] == '/' ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        if (!directory.AsSpan(0, rootLength).Equals(path.AsSpan(0, rootLength), comparison))
        {
            return path;
        }

        string[] from = directory[rootLength..].Split('/', StringSplitOptions.RemoveEmptyEntries);
        string[] to = path[rootLength..].Split('/', StringSplitOptions.RemoveEmptyEntries);
        int common = 0;
        while (common < from.Length && common < to.Length - 1 && string.Equals(from[common], to[common], comparison))
        {
            common++;
        }

        if (common == 0 && from.Length > 0)
        {
            return path;
        }

        List<string> segments = new List<string>();
        for (int i = common; i < from.Length; i++)
        {
            segments.Add("..");
        }

        segments.AddRange(to[common..]);
        return string.Join('/', segments);
    }

    // The length of "/" or "C:/", 0 for a relative path.
    private static int GetRootLength(string path)
    {
        if (path.Length > 0 && (path[0] is '/' or '\\'))
        {
            return 1;
        }

        return path.Length > 2 && char.IsAsciiLetter(path[0]) && path[1] == ':' && (path[2] is '/' or '\\') ? 3 : 0;
    }
}
