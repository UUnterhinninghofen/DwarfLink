using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace DwarfLink.Projection;

/// <summary>How C names become names of the target language, per kind of element.</summary>
public sealed record NamingConfiguration
{
    /// <summary>Source folders with <see cref="Grouping.SourceTree"/>. Prefix and suffix are only used for the type of the group.</summary>
    public NamingRule Folder { get; init; } = new NamingRule();

    /// <summary>Compile units. Prefix and suffix are only used for the type of the group.</summary>
    public NamingRule Unit { get; init; } = new NamingRule();

    /// <summary>Functions, as groups of their static locals.</summary>
    public NamingRule Function { get; init; } = new NamingRule();

    /// <summary>Structs, unions and enums.</summary>
    public NamingRule Type { get; init; } = new NamingRule();

    /// <summary>The view of a struct or union; applied to the result of <see cref="Type"/>.</summary>
    public NamingRule View { get; init; } = new NamingRule();

    /// <summary>The snapshot of a struct or union; applied to the result of <see cref="Type"/>.</summary>
    public NamingRule Snapshot { get; init; } = new NamingRule();

    /// <summary>Members of structs and unions.</summary>
    public NamingRule Member { get; init; } = new NamingRule();

    /// <summary>Variables.</summary>
    public NamingRule Variable { get; init; } = new NamingRule();

    /// <summary>Enumerators.</summary>
    public NamingRule EnumItem { get; init; } = new NamingRule();

    /// <summary>Functions that can be called.</summary>
    public NamingRule Call { get; init; } = new NamingRule();

    /// <summary>Parameters of functions.</summary>
    public NamingRule Parameter { get; init; } = new NamingRule();

    /// <summary>
    /// Names for single elements, which replace the converted name. The keys are C paths: <c>main.c</c> (unit),
    /// <c>main.motor</c> (variable), <c>main.main</c> (function, also as the group of its static locals), <c>main.main.counter</c> (static local),
    /// <c>struct Motor</c>, <c>union Raw_t</c>, <c>enum Led_t</c> (types, also without a tag),
    /// <c>struct Motor.speed</c> and <c>enum Led_t.LED_RED</c>.
    /// </summary>
    public IReadOnlyDictionary<string, string> Rename { get; init; } = new Dictionary<string, string>();
}

/// <summary>The conversion of a name. The steps are applied in the order of the properties.</summary>
public sealed record NamingRule
{
    /// <summary>Prefixes to remove; the first that matches.</summary>
    public IReadOnlyList<string> StripPrefix { get; init; } = [];

    /// <summary>Suffixes to remove; the first that matches.</summary>
    public IReadOnlyList<string> StripSuffix { get; init; } = [];

    /// <summary>How the words are joined.</summary>
    public NameCase Case { get; init; }

    /// <summary>Text to put in front.</summary>
    public string Prefix { get; init; } = string.Empty;

    /// <summary>Text to append.</summary>
    public string Suffix { get; init; } = string.Empty;
}

/// <summary>How the words of a name are joined.</summary>
public enum NameCase
{
    /// <summary>The name stays as it is.</summary>
    [JsonStringEnumMemberName("Keep")]
    Keep,

    /// <summary><c>MotorSpeed</c>.</summary>
    [JsonStringEnumMemberName("Pascal")]
    Pascal,

    /// <summary><c>motorSpeed</c>.</summary>
    [JsonStringEnumMemberName("camel")]
    Camel,

    /// <summary><c>motor_speed</c>.</summary>
    [JsonStringEnumMemberName("snake")]
    Snake,

    /// <summary><c>MOTOR_SPEED</c>.</summary>
    [JsonStringEnumMemberName("UpperSnake")]
    UpperSnake,
}
