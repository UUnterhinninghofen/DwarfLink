using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DwarfLink.Projection;

namespace DwarfLink.Rendering;

/// <summary>Targets in a folder with one subfolder per target.</summary>
public sealed class FolderTargetLayer : ITargetLayer
{
    private readonly string folder;

    /// <summary>Initializes the layer.</summary>
    /// <param name="folder">The folder, which does not need to exist.</param>
    public FolderTargetLayer(string folder)
    {
        ArgumentNullException.ThrowIfNull(folder);
        this.folder = folder;
    }

    /// <inheritdoc/>
    public bool IsBuiltIn => false;

    /// <inheritdoc/>
    public IEnumerable<string> EnumerateFiles()
    {
        return Directory.Exists(folder)
            ? Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Select(path => Path.GetRelativePath(folder, path).Replace('\\', '/'))
            : [];
    }

    /// <inheritdoc/>
    public ConfigurationFile? ReadFile(string path)
    {
        string fullPath = Path.Combine(folder, path);
        return File.Exists(fullPath) ? new ConfigurationFile(fullPath, File.ReadAllText(fullPath)) : null;
    }
}
