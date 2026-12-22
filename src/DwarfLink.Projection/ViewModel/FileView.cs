using System.Collections.Generic;

namespace DwarfLink.Projection;

/// <summary>A file to write.</summary>
public sealed class FileView
{
    /// <summary>The path relative to the output folder, with <c>/</c>.</summary>
    public required string Path { get; init; }

    /// <summary>The content, grouped by namespace.</summary>
    public required IReadOnlyList<NamespaceView> Namespaces { get; init; }
}

/// <summary>The part of a file that belongs to one namespace.</summary>
/// <param name="Name">The name of the namespace.</param>
/// <param name="Items">The elements.</param>
public sealed record NamespaceView(string Name, IReadOnlyList<ItemView> Items);

/// <summary>The kinds of elements in a file, the values of <see cref="ItemView.Kind"/>.</summary>
public static class ItemKind
{
    /// <summary>The root class: <see cref="ItemView.Group"/>.</summary>
    public const string Root = "root";

    /// <summary>The symbol table of the root class.</summary>
    public const string Symbols = "symbols";

    /// <summary>Another group: <see cref="ItemView.Group"/>.</summary>
    public const string Group = "group";

    /// <summary>The functions: <see cref="ItemView.Functions"/>. Only with <see cref="Profile.Functions"/>.</summary>
    public const string Functions = "functions";

    /// <summary>The view of a struct or union: <see cref="ItemView.Composite"/>.</summary>
    public const string Struct = "struct";

    /// <summary>The snapshot of a struct or union: <see cref="ItemView.Composite"/>.</summary>
    public const string Snapshot = "snapshot";

    /// <summary>An enum: <see cref="ItemView.Enumeration"/>.</summary>
    public const string Enumeration = "enum";
}

/// <summary>An element of a file.</summary>
public sealed class ItemView
{
    /// <summary>One of <see cref="ItemKind"/>, which is also the name of the template.</summary>
    public required string Kind { get; init; }

    /// <summary>The group, else <see langword="null"/>.</summary>
    public GroupView? Group { get; init; }

    /// <summary>The functions, else <see langword="null"/>.</summary>
    public FunctionGroupView? Functions { get; init; }

    /// <summary>The struct or union, else <see langword="null"/>.</summary>
    public CompositeView? Composite { get; init; }

    /// <summary>The enum, else <see langword="null"/>.</summary>
    public EnumView? Enumeration { get; init; }
}
