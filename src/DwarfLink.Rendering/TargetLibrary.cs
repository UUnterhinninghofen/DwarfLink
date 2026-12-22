using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DwarfLink.Projection;

namespace DwarfLink.Rendering;

/// <summary>The available targets. Every single file is taken from the first layer that has it, so a project can replace one template.</summary>
public sealed class TargetLibrary
{
    private const string DefinitionFile = "target.json";

    private readonly IReadOnlyList<ITargetLayer> layers;
    private readonly ConfigurationReader reader = new ConfigurationReader();

    /// <summary>Initializes the library.</summary>
    /// <param name="layers">The layers; earlier ones take precedence.</param>
    public TargetLibrary(IReadOnlyList<ITargetLayer> layers)
    {
        ArgumentNullException.ThrowIfNull(layers);
        this.layers = layers;
    }

    /// <summary>Lists the targets.</summary>
    /// <returns>The names in alphabetical order.</returns>
    public IReadOnlyList<string> GetTargets()
    {
        return layers
            .SelectMany(layer => layer.EnumerateFiles())
            .Where(path => path.EndsWith("/" + DefinitionFile, StringComparison.Ordinal) && path.IndexOf('/', StringComparison.Ordinal) == path.LastIndexOf('/'))
            .Select(path => path[..path.IndexOf('/', StringComparison.Ordinal)])
            .Distinct()
            .Order(StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>Lists the profiles of a target.</summary>
    /// <param name="target">The name of the target.</param>
    /// <returns>The names in alphabetical order.</returns>
    public IReadOnlyList<string> GetProfiles(string target)
    {
        string prefix = target + "/profiles/";
        return EnumerateFiles(target)
            .Where(path => path.StartsWith(prefix, StringComparison.Ordinal) && path.EndsWith(".json", StringComparison.Ordinal))
            .Select(path => path[prefix.Length..^".json".Length])
            .Order(StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>Reads the definition of a target.</summary>
    /// <param name="target">The name of the target.</param>
    /// <returns>The definition.</returns>
    /// <exception cref="RenderingException">There is no such target.</exception>
    /// <exception cref="ConfigurationException">The definition is invalid.</exception>
    public TargetDefinition ReadTarget(string target)
    {
        ConfigurationFile file = Find(target, DefinitionFile)?.File
            ?? throw new RenderingException($"The target '{target}' does not exist. Available: {string.Join(", ", GetTargets())}.");
        return reader.ReadTarget(file);
    }

    /// <summary>Finds a profile of a target.</summary>
    /// <param name="target">The name of the target.</param>
    /// <param name="profile">The name of the profile.</param>
    /// <returns>The file, or <see langword="null"/> if there is no such profile.</returns>
    public ConfigurationFile? FindProfile(string target, string profile)
    {
        return Find(target, $"profiles/{profile}.json")?.File;
    }

    /// <summary>Finds a template of a target.</summary>
    /// <param name="target">The name of the target.</param>
    /// <param name="template">The path of the template in the folder <c>templates</c>.</param>
    /// <returns>The file, or <see langword="null"/> if there is no such template.</returns>
    public ConfigurationFile? FindTemplate(string target, string template)
    {
        return Find(target, "templates/" + template)?.File;
    }

    /// <summary>Lists the templates of a target that are not the ones of DwarfLink.</summary>
    /// <param name="target">The name of the target.</param>
    /// <returns>The paths in the folder <c>templates</c>.</returns>
    public IReadOnlyList<string> GetCustomTemplates(string target)
    {
        string prefix = target + "/templates/";
        return EnumerateFiles(target)
            .Where(path => path.StartsWith(prefix, StringComparison.Ordinal) && Find(target, path[(target.Length + 1)..]) is { Layer.IsBuiltIn: false })
            .Select(path => path[prefix.Length..])
            .Order(StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>Copies all files of a target to a folder, as a starting point for changes.</summary>
    /// <param name="target">The name of the target.</param>
    /// <param name="folder">The folder; a subfolder with the name of the target is created in it.</param>
    /// <returns>The paths of the files.</returns>
    /// <exception cref="RenderingException">There is no such target, or a file already exists.</exception>
    public IReadOnlyList<string> Export(string target, string folder)
    {
        ReadTarget(target);
        List<string> files = EnumerateFiles(target).ToList();
        List<string> outputs = files.ConvertAll(file => Path.Combine(folder, file));
        if (outputs.Find(File.Exists) is string existing)
        {
            throw new RenderingException($"'{existing}' already exists. Nothing was exported.");
        }

        for (int i = 0; i < files.Count; i++)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(outputs[i]) ?? folder);
            File.WriteAllText(outputs[i], Find(target, files[i][(target.Length + 1)..])?.File.Text);
        }

        return outputs;
    }

    private IEnumerable<string> EnumerateFiles(string target)
    {
        return layers.SelectMany(layer => layer.EnumerateFiles()).Where(path => path.StartsWith(target + "/", StringComparison.Ordinal)).Distinct();
    }

    private (ITargetLayer Layer, ConfigurationFile File)? Find(string target, string path)
    {
        foreach (ITargetLayer layer in layers)
        {
            if (layer.ReadFile($"{target}/{path}") is ConfigurationFile file)
            {
                return (layer, file);
            }
        }

        return null;
    }
}
