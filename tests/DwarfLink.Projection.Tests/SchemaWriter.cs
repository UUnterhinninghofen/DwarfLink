using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace DwarfLink.Projection.Tests;

/// <summary>Writes the JSON Schemas from the configuration classes, with their XML documentation as descriptions.</summary>
internal static partial class SchemaWriter
{
    private static readonly Dictionary<string, string> summaries = XDocument
        .Load(Path.ChangeExtension(typeof(Profile).Assembly.Location, ".xml"))
        .Descendants("member")
        .ToDictionary(member => (string?)member.Attribute("name") ?? string.Empty, member => GetText(member.Element("summary")));

    /// <summary>Writes the schema of a file.</summary>
    /// <typeparam name="T">The class of the content.</typeparam>
    /// <param name="title">The title of the schema.</param>
    /// <returns>The schema with a line feed at the end.</returns>
    internal static string Write<T>(string title)
    {
        JsonObject content = Export(typeof(T));
        JsonObject schema = new JsonObject
        {
            ["$schema"] = "https://json-schema.org/draft/2020-12/schema",
            ["title"] = title,
        };
        JsonObject properties = Assert.IsType<JsonObject>(content["properties"]);
        properties.Insert(0, "$schema", new JsonObject { ["type"] = "string", ["description"] = "The location of this schema, for editors." });
        if (typeof(T) == typeof(Profile))
        {
            properties.Insert(1, "extends", new JsonObject
            {
                ["type"] = "string",
                ["description"] = "The name of a profile of the same target, or the path of a .json file, whose values apply where this one has none.",
            });
        }

        ConfigurationReader.Merge(schema, content);
        JsonSerializerOptions options = new JsonSerializerOptions
        {
            WriteIndented = true,
            NewLine = "\n",
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };
        return schema.ToJsonString(options) + "\n";
    }

    private static JsonObject Export(Type type)
    {
        JsonSchemaExporterOptions options = new JsonSchemaExporterOptions { TreatNullObliviousAsNonNullable = true, TransformSchemaNode = Transform };
        return ConfigurationReader.SerializerOptions.GetJsonSchemaAsNode(type, options).AsObject();
    }

    private static JsonNode Transform(JsonSchemaExporterContext context, JsonNode node)
    {
        if (node is not JsonObject schema)
        {
            return node;
        }

        if (context.TypeInfo.Type == typeof(JsonObject))
        {
            schema = Export(typeof(Profile));
        }

        if (context.PropertyInfo?.AttributeProvider is not MemberInfo member)
        {
            return schema;
        }

        string description = summaries[$"P:{member.DeclaringType?.FullName}.{member.Name}"];
        if (context.TypeInfo.Type.IsEnum && schema["enum"] is JsonArray values)
        {
            IEnumerable<string> names = Enum.GetNames(context.TypeInfo.Type).Zip(
                values,
                (name, value) => $"{value}: {summaries[$"F:{context.TypeInfo.Type.FullName}.{name}"]}");
            description = string.Join('\n', names.Prepend(description));
        }

        schema.Insert(0, "description", description);
        return schema;
    }

    // References become the name of the property as it is in the file, or "null".
    private static string GetText(XElement? summary)
    {
        if (summary is null)
        {
            return string.Empty;
        }

        foreach (XElement element in summary.Elements().ToList())
        {
            string name = ((string?)element.Attribute("langword") ?? (string?)element.Attribute("cref"))?.Split('.')[^1] ?? element.Value;
            element.ReplaceWith(new XText(element.Attribute("cref") is null ? name : JsonNamingPolicy.CamelCase.ConvertName(name)));
        }

        return WhiteSpace().Replace(summary.Value, " ").Trim();
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhiteSpace();
}
