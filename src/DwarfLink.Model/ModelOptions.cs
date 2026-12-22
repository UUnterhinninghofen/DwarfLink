namespace DwarfLink.Model;

/// <summary>What a <see cref="FirmwareModel"/> contains.</summary>
public sealed record ModelOptions
{
    /// <summary>Whether to read static locals of functions into <see cref="FirmwareUnit.Functions"/>. The default is <see langword="true"/>.</summary>
    public bool IncludeStaticLocals { get; init; } = true;

    /// <summary>
    /// Whether to read the functions into <see cref="FirmwareUnit.Subprograms"/>. The default is <see langword="false"/>,
    /// because their types then also appear in <see cref="FirmwareModel.Types"/>.
    /// </summary>
    public bool IncludeFunctions { get; init; }
}
