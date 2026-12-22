using System.Collections.Generic;

namespace DwarfLink.Projection;

/// <summary>The kinds of groups, the values of <see cref="GroupView.Kind"/>. They are strings, because templates compare them with text.</summary>
public static class GroupKind
{
    /// <summary>The root.</summary>
    public const string Root = "root";

    /// <summary>A source folder.</summary>
    public const string Folder = "folder";

    /// <summary>A compile unit.</summary>
    public const string Unit = "unit";

    /// <summary>A function with static locals.</summary>
    public const string Function = "function";
}

/// <summary>A group of variables: the root, a source folder, a compile unit or a function.</summary>
public sealed class GroupView
{
    /// <summary>One of <see cref="GroupKind"/>.</summary>
    public required string Kind { get; init; }

    /// <summary>The name of the group in its parent.</summary>
    public required string Name { get; init; }

    /// <summary>The name of the type of the group.</summary>
    public required string TypeName { get; init; }

    /// <summary>The path of the source folder or file, or the C name of the function; empty for the root.</summary>
    public required string CName { get; init; }

    /// <summary>The variables.</summary>
    public required IReadOnlyList<VariableView> Variables { get; init; }

    /// <summary>The nested groups.</summary>
    public required IReadOnlyList<GroupView> Groups { get; init; }
}
