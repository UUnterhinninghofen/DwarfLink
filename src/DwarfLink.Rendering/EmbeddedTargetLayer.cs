using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using DwarfLink.Projection;

namespace DwarfLink.Rendering;

/// <summary>Targets in the embedded resources of an assembly, whose names start with <c>targets/</c>.</summary>
public sealed class EmbeddedTargetLayer : ITargetLayer
{
    private const string Prefix = "targets/";

    private readonly Assembly assembly;

    // By path; MSBuild writes the names with the separators of the platform of the build.
    private readonly Dictionary<string, string> resourceNames;

    /// <summary>Initializes the layer.</summary>
    /// <param name="assembly">The assembly.</param>
    public EmbeddedTargetLayer(Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        this.assembly = assembly;
        resourceNames = assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith(Prefix, StringComparison.Ordinal))
            .ToDictionary(name => name[Prefix.Length..].Replace('\\', '/'));
    }

    /// <inheritdoc/>
    public bool IsBuiltIn => true;

    /// <inheritdoc/>
    public IEnumerable<string> EnumerateFiles()
    {
        return resourceNames.Keys;
    }

    /// <inheritdoc/>
    public ConfigurationFile? ReadFile(string path)
    {
        if (!resourceNames.TryGetValue(path, out string? name) || assembly.GetManifestResourceStream(name) is not Stream stream)
        {
            return null;
        }

        using StreamReader reader = new StreamReader(stream);
        return new ConfigurationFile($"{path} (built in)", reader.ReadToEnd());
    }
}
