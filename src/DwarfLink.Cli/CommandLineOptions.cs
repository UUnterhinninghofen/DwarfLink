using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Nodes;
using DwarfLink.Projection;

namespace DwarfLink.Cli;

/// <summary>The options of the command line.</summary>
internal sealed class CommandLineOptions
{
    /// <summary>The arguments that are not options: the command.</summary>
    internal List<string> Arguments { get; } = new List<string>();

    /// <summary><c>--project</c>: the project file.</summary>
    internal string? Project { get; private set; }

    /// <summary><c>--elf</c>: the ELF file.</summary>
    internal string? Elf { get; private set; }

    /// <summary><c>--target</c>: the target.</summary>
    internal string? Target { get; private set; }

    /// <summary><c>--profile</c>: the profile.</summary>
    internal string? Profile { get; private set; }

    /// <summary><c>--out</c>: the output folder.</summary>
    internal string? Out { get; private set; }

    /// <summary><c>--target-dir</c>: a folder with targets.</summary>
    internal string? TargetFolder { get; private set; }

    /// <summary><c>--set</c>: values of the profile.</summary>
    internal JsonObject Overrides { get; } = new JsonObject();

    /// <summary><c>--help</c>.</summary>
    internal bool IsHelp { get; private set; }

    /// <summary><c>--version</c>.</summary>
    internal bool IsVersion { get; private set; }

    /// <summary>Parses the arguments of the program.</summary>
    /// <param name="args">The arguments.</param>
    /// <returns>The options.</returns>
    /// <exception cref="UsageException">An option is unknown or has no value.</exception>
    internal static CommandLineOptions Parse(IReadOnlyList<string> args)
    {
        CommandLineOptions options = new CommandLineOptions();
        for (int i = 0; i < args.Count; i++)
        {
            string name = args[i];
            if (!name.StartsWith('-'))
            {
                options.Arguments.Add(name);
                continue;
            }

            // "--out folder" and "--out=folder".
            string? value = null;
            int separator = name.IndexOf('=', StringComparison.Ordinal);
            if (separator > 0)
            {
                value = name[(separator + 1)..];
                name = name[..separator];
            }

            string GetValue()
            {
                return value ?? (++i < args.Count ? args[i] : throw new UsageException($"The option '{name}' needs a value."));
            }

            switch (name)
            {
                case "--project":
                    options.Project = GetValue();
                    break;
                case "--elf":
                    options.Elf = GetValue();
                    break;
                case "--target":
                    options.Target = GetValue();
                    break;
                case "--profile":
                    options.Profile = GetValue();
                    break;
                case "--out":
                    options.Out = GetValue();
                    break;
                case "--target-dir":
                    options.TargetFolder = GetValue();
                    break;
                case "--set":
                    options.AddOverride(GetValue());
                    break;
                case "--help" or "-h":
                    options.IsHelp = true;
                    break;
                case "--version":
                    options.IsVersion = true;
                    break;
                default:
                    throw new UsageException($"The option '{name}' is unknown.");
            }
        }

        return options;
    }

    // "naming.unit.suffix=Module" becomes { "naming": { "unit": { "suffix": "Module" } } }.
    private void AddOverride(string text)
    {
        int separator = text.IndexOf('=', StringComparison.Ordinal);
        if (separator <= 0)
        {
            throw new UsageException($"'--set {text}' must have the form '--set name=value'.");
        }

        string[] names = text[..separator].Split('.');
        JsonNode? node = ParseValue(text[(separator + 1)..]);
        for (int i = names.Length - 1; i > 0; i--)
        {
            node = new JsonObject { [names[i]] = node };
        }

        ConfigurationReader.Merge(Overrides, new JsonObject { [names[0]] = node });
    }

    // Numbers do not occur in profiles, so "namespace=1" can stay a text.
    private static JsonNode? ParseValue(string text)
    {
        if (text is "true" or "false" || text.StartsWith('[') || text.StartsWith('{'))
        {
            try
            {
                return JsonNode.Parse(text);
            }
            catch (JsonException exception)
            {
                throw new UsageException($"'{text}' is not valid JSON: {exception.Message}", exception);
            }
        }

        return JsonValue.Create(text);
    }
}
