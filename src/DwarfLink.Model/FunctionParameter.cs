namespace DwarfLink.Model;

/// <summary>A parameter of a <see cref="FirmwareFunction"/>.</summary>
public sealed record FunctionParameter
{
    /// <summary>The C name, or <see langword="null"/> if the parameter has none.</summary>
    public required string? Name { get; init; }

    /// <summary>The type. An array parameter is a pointer, as in C.</summary>
    public required ModelType Type { get; init; }

    /// <summary>The type as written in the C sources, for example <c>const char *</c>.</summary>
    public required string TypeName { get; init; }
}
