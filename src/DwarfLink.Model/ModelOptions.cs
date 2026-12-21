namespace DwarfLink.Model;

/// <summary>What a <see cref="FirmwareModel"/> contains.</summary>
public sealed record ModelOptions
{
    /// <summary>Whether to read static locals of functions into <see cref="FirmwareUnit.Functions"/>. The default is <see langword="true"/>.</summary>
    public bool IncludeStaticLocals { get; init; } = true;
}
