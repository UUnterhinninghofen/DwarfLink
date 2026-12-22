using System.Text.Json.Nodes;

namespace DwarfLink.Projection;

/// <summary>A syntax for configuration files. JSON is the only one for now; YAML can be added without other changes.</summary>
public interface IConfigurationFormat
{
    /// <summary>Parses a file.</summary>
    /// <param name="file">The file.</param>
    /// <returns>The content.</returns>
    /// <exception cref="ConfigurationException">The syntax is wrong or the content is not an object.</exception>
    JsonObject Parse(ConfigurationFile file);
}
