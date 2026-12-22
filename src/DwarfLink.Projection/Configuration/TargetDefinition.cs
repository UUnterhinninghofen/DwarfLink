using System.Collections.Generic;

namespace DwarfLink.Projection;

/// <summary>What a target language dictates: <c>targets/&lt;language&gt;/target.json</c>.</summary>
public sealed record TargetDefinition
{
    /// <summary>The name of the language, for messages.</summary>
    public required string DisplayName { get; init; }

    /// <summary>The version of the view model for which the templates are written.</summary>
    public required int ViewModelVersion { get; init; }

    /// <summary>The profile that is used if the project names none.</summary>
    public required string DefaultProfile { get; init; }

    /// <summary>The extension of the generated files with its dot.</summary>
    public required string FileExtension { get; init; }

    /// <summary>The rules for names.</summary>
    public required IdentifierRules Identifiers { get; init; }

    /// <summary>
    /// The type of the language for each base type: <c>bool</c>, <c>int8</c> to <c>int128</c>, <c>uint8</c> to
    /// <c>uint128</c>, <c>float16</c> to <c>float128</c>, <c>char16</c>, <c>char32</c>. Data of a type that is missing
    /// here can only be accessed as bytes.
    /// </summary>
    public required IReadOnlyDictionary<string, string> Types { get; init; }

    /// <summary>The choices of a profile that the language allows.</summary>
    public LayoutRules Layout { get; init; } = new LayoutRules();
}

/// <summary>The rules of a language for names.</summary>
public sealed record IdentifierRules
{
    /// <summary>Whether names that differ only in upper and lower case are different.</summary>
    public required bool CaseSensitive { get; init; }

    /// <summary>The words that cannot be used as names without <see cref="Escape"/>.</summary>
    public required IReadOnlyList<string> Keywords { get; init; }

    /// <summary>How a keyword is written as a name; <c>{0}</c> stands for the keyword, for example <c>@{0}</c>.</summary>
    public required string Escape { get; init; }

    /// <summary>Text that replaces each character that is not an ASCII letter, a digit or an underscore.</summary>
    public string InvalidCharacter { get; init; } = "_";

    /// <summary>Text to put in front of a name that starts with a digit.</summary>
    public string DigitPrefix { get; init; } = "_";

    /// <summary>Text to put in front of a name that starts with an underscore; empty if the language allows such names.</summary>
    public string UnderscorePrefix { get; init; } = string.Empty;

    /// <summary>
    /// Whether the names of types that differ only in upper and lower case are different; if missing, as
    /// <see cref="CaseSensitive"/>. It is <see langword="false"/> for a language in which the name of a file is the name of its
    /// type, because Windows does not distinguish such files.
    /// </summary>
    public bool? TypesCaseSensitive { get; init; }

    /// <summary>Names that the runtime or the templates already use.</summary>
    public ReservedNames Reserved { get; init; } = new ReservedNames();
}

/// <summary>Names that the runtime or the templates already use. An element with such a name gets <see cref="Suffix"/>.</summary>
public sealed record ReservedNames
{
    /// <summary>The text to append to an element with a reserved name.</summary>
    public string Suffix { get; init; } = "_";

    /// <summary>Names that no type can have.</summary>
    public IReadOnlyList<string> Types { get; init; } = [];

    /// <summary>Names that no variable or group can have.</summary>
    public IReadOnlyList<string> Variables { get; init; } = [];

    /// <summary>Names that no member of a struct or union can have.</summary>
    public IReadOnlyList<string> Members { get; init; } = [];

    /// <summary>Names that no enumerator can have; <c>{type}</c> stands for the name of its enum.</summary>
    public IReadOnlyList<string> EnumItems { get; init; } = [];

    /// <summary>Names that no function can have.</summary>
    public IReadOnlyList<string> Functions { get; init; } = [];

    /// <summary>Names that no parameter of a function can have.</summary>
    public IReadOnlyList<string> Parameters { get; init; } = [];
}

/// <summary>The choices of a profile that a language allows.</summary>
public sealed record LayoutRules
{
    /// <summary>The allowed values of <see cref="Profile.Files"/>.</summary>
    public IReadOnlyList<FileLayout> Files { get; init; } = [FileLayout.PerType, FileLayout.PerUnit, FileLayout.SingleFile];

    /// <summary>The allowed values of <see cref="Profile.Folders"/>.</summary>
    public IReadOnlyList<FolderLayout> Folders { get; init; } = [FolderLayout.Flat, FolderLayout.SourceTree, FolderLayout.ByKind];

    /// <summary>The allowed values of <see cref="Profile.TypePlacement"/>.</summary>
    public IReadOnlyList<TypePlacement> TypePlacement { get; init; } = [Projection.TypePlacement.Common, Projection.TypePlacement.ByHeader];

    /// <summary>
    /// The folder for each part of a namespace, if the language finds a type by its folder; <c>{0}</c> stands for the part,
    /// for example <c>+{0}</c>. If missing, the folders do not depend on the namespace.
    /// </summary>
    public string? NamespaceFolder { get; init; }

    /// <summary>
    /// The name of the type with the symbol table, for example <c>{0}Symbols</c>; <c>{0}</c> stands for the name of the root
    /// class. If missing, the symbol table belongs to the root class.
    /// </summary>
    public string? SymbolsType { get; init; }
}
