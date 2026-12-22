using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace DwarfLink.Projection;

/// <summary>Reads project files, target definitions and profiles.</summary>
/// <remarks>Unknown properties are errors, so that a spelling mistake is not ignored.</remarks>
public sealed class ConfigurationReader
{
    private const string SchemaProperty = "$schema";
    private const string ExtendsProperty = "extends";

    /// <summary>The mapping between the files and the classes, also used to write the schemas.</summary>
    internal static JsonSerializerOptions SerializerOptions { get; } = new JsonSerializerOptions
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectNullableAnnotations = true,
        TypeInfoResolver = new DefaultJsonTypeInfoResolver(),
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    private readonly IConfigurationFormat format;

    /// <summary>Initializes the reader.</summary>
    /// <param name="format">The syntax of the files, or <see langword="null"/> for JSON.</param>
    public ConfigurationReader(IConfigurationFormat? format = null)
    {
        this.format = format ?? new JsonConfigurationFormat();
    }

    /// <summary>Reads a project file.</summary>
    /// <param name="file">The file.</param>
    /// <returns>The project; its paths are relative to the folder of the file.</returns>
    /// <exception cref="ConfigurationException">The file is invalid.</exception>
    public ProjectConfiguration ReadProject(ConfigurationFile file)
    {
        ArgumentNullException.ThrowIfNull(file);
        return Convert<ProjectConfiguration>(format.Parse(file), file.Name);
    }

    /// <summary>Reads a target definition.</summary>
    /// <param name="file">The file.</param>
    /// <returns>The target definition.</returns>
    /// <exception cref="ConfigurationException">The file is invalid.</exception>
    public TargetDefinition ReadTarget(ConfigurationFile file)
    {
        ArgumentNullException.ThrowIfNull(file);
        return Convert<TargetDefinition>(format.Parse(file), file.Name);
    }

    /// <summary>Reads a profile with the profiles it extends.</summary>
    /// <param name="name">The name of the profile.</param>
    /// <param name="findProfile">Finds the file of a profile by the name in the project or in <c>extends</c>; <see langword="null"/> if there is none.</param>
    /// <param name="overrides">Values that take precedence, from the project file or the command line; later ones come first.</param>
    /// <returns>The profile.</returns>
    /// <exception cref="ConfigurationException">A file is invalid or missing, or the profiles extend each other.</exception>
    public Profile ReadProfile(string name, Func<string, ConfigurationFile?> findProfile, params IEnumerable<JsonObject> overrides)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(findProfile);
        ArgumentNullException.ThrowIfNull(overrides);
        List<JsonObject> layers = new List<JsonObject>();
        HashSet<string> files = new HashSet<string>();
        List<string> names = new List<string>();
        string? next = name;
        while (next is not null)
        {
            names.Add(next);
            ConfigurationFile file = findProfile(next) ?? throw new ConfigurationException($"The profile '{next}' does not exist.");
            if (!files.Add(file.Name))
            {
                throw new ConfigurationException($"The profiles extend each other: {string.Join(" -> ", names)}.");
            }

            JsonObject layer = format.Parse(file);
            next = null;
            if (layer.TryGetPropertyValue(ExtendsProperty, out JsonNode? value))
            {
                next = value is JsonValue text && text.TryGetValue(out string? extended)
                    ? extended
                    : throw new ConfigurationException($"{file.Name}: '{ExtendsProperty}' must be the name of a profile.");
                layer.Remove(ExtendsProperty);
            }

            // Checked alone first, so that a mistake is reported with the file that contains it.
            Convert<Profile>(layer, file.Name);
            layers.Insert(0, layer);
        }

        layers.AddRange(overrides);
        JsonObject merged = new JsonObject();
        foreach (JsonObject layer in layers)
        {
            Merge(merged, layer);
        }

        return Convert<Profile>(merged, $"profile '{name}' with its options");
    }

    /// <summary>Copies all values of an object into another one: objects are merged, other values and arrays are replaced.</summary>
    /// <param name="target">The object to change.</param>
    /// <param name="source">The values that take precedence.</param>
    public static void Merge(JsonObject target, JsonObject source)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(source);
        foreach (KeyValuePair<string, JsonNode?> property in source)
        {
            if (property.Value is JsonObject inner && target[property.Key] is JsonObject existing)
            {
                Merge(existing, inner);
            }
            else
            {
                target[property.Key] = property.Value?.DeepClone();
            }
        }
    }

    private static T Convert<T>(JsonObject content, string name)
    {
        JsonObject withoutSchema = content.DeepClone().AsObject();
        withoutSchema.Remove(SchemaProperty);
        try
        {
            return withoutSchema.Deserialize<T>(SerializerOptions) ?? throw new ConfigurationException($"{name}: The file is empty.");
        }
        catch (JsonException exception)
        {
            throw new ConfigurationException($"{name}: {exception.Message}", exception);
        }
    }
}
