using System;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace DwarfLink.Projection;

/// <summary>JSON with comments and trailing commas.</summary>
public sealed class JsonConfigurationFormat : IConfigurationFormat
{
    private static readonly JsonDocumentOptions options = new JsonDocumentOptions
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        AllowDuplicateProperties = false,
    };

    /// <inheritdoc/>
    public JsonObject Parse(ConfigurationFile file)
    {
        ArgumentNullException.ThrowIfNull(file);
        try
        {
            return JsonNode.Parse(file.Text, documentOptions: options) as JsonObject
                ?? throw new ConfigurationException($"{file.Name}: The file must contain a JSON object.");
        }
        catch (JsonException exception)
        {
            throw new ConfigurationException($"{file.Name}: {exception.Message}", exception);
        }
    }
}
