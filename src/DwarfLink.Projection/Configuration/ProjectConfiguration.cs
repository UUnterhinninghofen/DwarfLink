using System.Collections.Generic;
using System.Text.Json.Nodes;

namespace DwarfLink.Projection;

/// <summary>A project file, <c>dwarflink.json</c>: what to generate from which firmware.</summary>
public sealed record ProjectConfiguration
{
    /// <summary>The path of the ELF file.</summary>
    public required string Elf { get; init; }

    /// <summary>Patterns for the source paths of the compile units to include; all if empty.</summary>
    public IReadOnlyList<string> Include { get; init; } = [];

    /// <summary>Patterns for the source paths of the compile units to leave out, even if they are included.</summary>
    public IReadOnlyList<string> Exclude { get; init; } = [];

    /// <summary>What to generate.</summary>
    public required IReadOnlyList<OutputConfiguration> Outputs { get; init; }
}

/// <summary>One output of a project: a target language with a profile and a folder.</summary>
public sealed record OutputConfiguration
{
    /// <summary>The name of the target, for example <c>csharp</c>.</summary>
    public required string Target { get; init; }

    /// <summary>The name of a profile of the target or the path of a <c>.json</c> file; <see langword="null"/> for the default of the target.</summary>
    public string? Profile { get; init; }

    /// <summary>The folder for the generated files.</summary>
    public required string Out { get; init; }

    /// <summary>Values that replace those of the profile, in the same form as in a profile.</summary>
    public JsonObject? Options { get; init; }
}
