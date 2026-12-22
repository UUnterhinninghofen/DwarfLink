using System.Collections.Generic;
using System.IO;
using System.Text.Json.Nodes;
using Xunit;

namespace DwarfLink.Model.Tests;

/// <summary>Compares the models of all test ELFs with the reference written by the Python prototype.</summary>
public sealed class ExpectedModelTests
{
    /// <summary>The model has exactly the content of <c>testfirmware/expected/*.json</c>.</summary>
    /// <param name="name">The name of the ELF file.</param>
    [Theory]
    [MemberData(nameof(TestFirmware.GetNames), MemberType = typeof(TestFirmware))]
    public void ModelEqualsReference(string name)
    {
        JsonNode? expected = JsonNode.Parse(File.ReadAllText(TestFirmware.GetPath(Path.Combine("expected", name + ".json"))));
        JsonNode? actual = JsonNode.Parse(ModelJson.Write(TestFirmware.Load(name, new ModelOptions { IncludeFunctions = true })).ToJsonString());

        List<string> differences = new List<string>();
        Compare(expected, actual, "$", differences);

        Assert.Empty(differences);
    }

    // Reports the path of each difference; the whole documents are too long to read in a test log.
    private static void Compare(JsonNode? expected, JsonNode? actual, string path, List<string> differences)
    {
        if (expected is JsonObject expectedObject && actual is JsonObject actualObject)
        {
            foreach (KeyValuePair<string, JsonNode?> property in expectedObject)
            {
                if (actualObject.TryGetPropertyValue(property.Key, out JsonNode? value))
                {
                    Compare(property.Value, value, path + "." + property.Key, differences);
                }
                else
                {
                    differences.Add($"{path}.{property.Key} is missing");
                }
            }

            foreach (KeyValuePair<string, JsonNode?> property in actualObject)
            {
                if (!expectedObject.ContainsKey(property.Key))
                {
                    differences.Add($"{path}.{property.Key} is not expected");
                }
            }
        }
        else if (expected is JsonArray expectedArray && actual is JsonArray actualArray && expectedArray.Count == actualArray.Count)
        {
            for (int i = 0; i < expectedArray.Count; i++)
            {
                Compare(expectedArray[i], actualArray[i], $"{path}[{i}]", differences);
            }
        }
        else if (!JsonNode.DeepEquals(expected, actual))
        {
            differences.Add($"{path}: expected {expected?.ToJsonString() ?? "null"}, found {actual?.ToJsonString() ?? "null"}");
        }
    }
}
