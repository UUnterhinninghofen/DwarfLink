using System.Text.Json.Serialization;

namespace DwarfLink.Projection;

/// <summary>The shape of the generated code within what a target language allows.</summary>
public sealed record Profile
{
    /// <summary>The namespace of the generated code.</summary>
    public string Namespace { get; init; } = "Mcu";

    /// <summary>The name of the class through which the firmware is accessed.</summary>
    public string RootName { get; init; } = "Firmware";

    /// <summary>How C names become names of the target language.</summary>
    public NamingConfiguration Naming { get; init; } = new NamingConfiguration();

    /// <summary>How variables are grouped.</summary>
    public Grouping Grouping { get; init; }

    /// <summary>The namespaces of the types.</summary>
    public TypePlacement TypePlacement { get; init; }

    /// <summary>What one file contains.</summary>
    public FileLayout Files { get; init; }

    /// <summary>The folders of the files.</summary>
    public FolderLayout Folders { get; init; }

    /// <summary>Whether static locals are generated.</summary>
    public bool IncludeStaticLocals { get; init; } = true;

    /// <summary>Which functions can be called, if the firmware has an RPC server.</summary>
    public FunctionSelection Functions { get; init; }

    /// <summary>Whether a type for the values of all members is generated for every struct and union.</summary>
    public bool GenerateSnapshots { get; init; } = true;

    /// <summary>Whether data that is <c>const</c> in C can be written.</summary>
    public bool WritableConst { get; init; }

    /// <summary>What happens if two elements get the same name.</summary>
    public CollisionHandling Collisions { get; init; }
}

/// <summary>How variables are grouped.</summary>
public enum Grouping
{
    /// <summary>External variables at the root, the others in a group for their compile unit.</summary>
    Hybrid,

    /// <summary>One group per compile unit.</summary>
    PerUnit,

    /// <summary>All variables at the root; file-static variables of the same name with the name of their unit in front.</summary>
    Flat,

    /// <summary>Nested groups for the source folders and the compile units.</summary>
    SourceTree,
}

/// <summary>Which functions of the firmware can be called.</summary>
public enum FunctionSelection
{
    /// <summary>None.</summary>
    None,

    /// <summary>Those that other units can refer to, except names with <c>_</c> in front, which C reserves for the compiler and its libraries.</summary>
    External,

    /// <summary>Also <c>static</c> functions and those of the compiler and its libraries.</summary>
    All,
}

/// <summary>The namespaces of the types.</summary>
public enum TypePlacement
{
    /// <summary>All types are in the namespace of the profile.</summary>
    Common,

    /// <summary>Types are in a nested namespace for the source file that declares them.</summary>
    ByHeader,
}

/// <summary>What one file contains.</summary>
public enum FileLayout
{
    /// <summary>One type or group.</summary>
    PerType,

    /// <summary>All types and groups of one source file.</summary>
    PerUnit,

    /// <summary>Everything.</summary>
    [JsonStringEnumMemberName("single")]
    SingleFile,
}

/// <summary>The folders of the files.</summary>
public enum FolderLayout
{
    /// <summary>No folders.</summary>
    Flat,

    /// <summary>The folders of the source files.</summary>
    SourceTree,

    /// <summary>A folder per kind of element, for example one for all enums.</summary>
    ByKind,
}

/// <summary>What happens if two elements get the same name.</summary>
public enum CollisionHandling
{
    /// <summary>The generator reports an error.</summary>
    Error,

    /// <summary>All but the first element get a number.</summary>
    Suffix,
}
