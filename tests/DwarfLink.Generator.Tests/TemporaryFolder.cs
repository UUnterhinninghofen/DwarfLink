using System;
using System.IO;

namespace DwarfLink.Generator.Tests;

/// <summary>An empty folder that is deleted after the test.</summary>
internal sealed class TemporaryFolder : IDisposable
{
    /// <summary>Creates the folder.</summary>
    internal TemporaryFolder()
    {
        Path = Directory.CreateTempSubdirectory("dwarflink-").FullName;
    }

    /// <summary>The path of the folder.</summary>
    internal string Path { get; }

    /// <summary>Writes a file.</summary>
    /// <param name="path">The path in the folder.</param>
    /// <param name="text">The content.</param>
    internal void Write(string path, string text)
    {
        string fullPath = System.IO.Path.Combine(Path, path);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(fullPath) ?? Path);
        File.WriteAllText(fullPath, text);
    }

    /// <summary>Reads a file.</summary>
    /// <param name="path">The path in the folder.</param>
    /// <returns>The content.</returns>
    internal string Read(string path)
    {
        return File.ReadAllText(System.IO.Path.Combine(Path, path));
    }

    /// <summary>Whether a file exists.</summary>
    /// <param name="path">The path in the folder.</param>
    /// <returns><see langword="true"/> if it exists.</returns>
    internal bool Exists(string path)
    {
        return File.Exists(System.IO.Path.Combine(Path, path));
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        Directory.Delete(Path, recursive: true);
    }
}
