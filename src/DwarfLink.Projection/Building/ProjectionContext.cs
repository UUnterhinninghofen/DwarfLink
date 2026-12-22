using System.Collections.Generic;
using System.Globalization;
using System.IO;
using DwarfLink.Model;

namespace DwarfLink.Projection;

/// <summary>What all steps of a projection share: the configuration, the messages and the renames.</summary>
internal sealed class ProjectionContext
{
    private readonly HashSet<string> usedRenames = new HashSet<string>();

    /// <summary>Initializes the context.</summary>
    /// <param name="target">The target definition.</param>
    /// <param name="profile">The profile.</param>
    internal ProjectionContext(TargetDefinition target, Profile profile)
    {
        Target = target;
        Profile = profile;
    }

    /// <summary>The target definition.</summary>
    internal TargetDefinition Target { get; }

    /// <summary>The profile.</summary>
    internal Profile Profile { get; }

    /// <summary>Problems that prevent the generation.</summary>
    internal List<string> Errors { get; } = new List<string>();

    /// <summary>Problems that the user should know about.</summary>
    internal List<string> Warnings { get; } = new List<string>();

    /// <summary>Messages that are no problems.</summary>
    internal List<string> Notes { get; } = new List<string>();

    /// <summary>Creates a scope for names.</summary>
    /// <param name="description">What the scope is, for messages.</param>
    /// <param name="reserved">Names that are already in use.</param>
    /// <returns>The scope.</returns>
    internal NameScope CreateScope(string description, params IEnumerable<string> reserved)
    {
        return new NameScope(description, Target.Identifiers, Profile.Collisions, reserved, Errors, Target.Identifiers.CaseSensitive);
    }

    /// <summary>Creates the scope for the names of all types.</summary>
    /// <returns>The scope.</returns>
    internal NameScope CreateTypeScope()
    {
        IdentifierRules rules = Target.Identifiers;
        return new NameScope($"in the namespace '{Profile.Namespace}'", rules, Profile.Collisions, rules.Reserved.Types, Errors, rules.TypesCaseSensitive ?? rules.CaseSensitive);
    }

    /// <summary>Escapes a name if it is a keyword.</summary>
    /// <param name="name">The name.</param>
    /// <returns>The name as it appears in the generated code.</returns>
    internal string Escape(string name)
    {
        return NameScope.Escape(name, Target.Identifiers);
    }

    /// <summary>Finds the name that the user gave an element.</summary>
    /// <param name="path">The C path of the element.</param>
    /// <returns>The name, or <see langword="null"/> if the name is converted.</returns>
    internal string? FindRename(string path)
    {
        if (!Profile.Naming.Rename.TryGetValue(path, out string? name))
        {
            return null;
        }

        usedRenames.Add(path);
        return name;
    }

    /// <summary>Reports the renames that no element has used.</summary>
    internal void ReportUnusedRenames()
    {
        foreach (string path in Profile.Naming.Rename.Keys)
        {
            if (!usedRenames.Contains(path))
            {
                Warnings.Add($"'naming.rename' has a name for '{path}', but there is no such element.");
            }
        }
    }

    /// <summary>Writes a source location.</summary>
    /// <param name="location">The location.</param>
    /// <returns><c>file:line</c>, or <see langword="null"/> if it is unknown.</returns>
    internal static string? WriteLocation(SourceLocation? location)
    {
        return location is null ? null
            : location.Line is int line ? string.Create(CultureInfo.InvariantCulture, $"{location.File.Path}:{line}")
            : location.File.Path;
    }

    /// <summary>Gets the name of a source file without folder and extension.</summary>
    /// <param name="path">The path with <c>/</c>.</param>
    /// <returns>The name.</returns>
    internal static string GetStem(string path)
    {
        return Path.GetFileNameWithoutExtension(path[(path.LastIndexOf('/') + 1)..]);
    }

    /// <summary>Gets the folders of a source file that can be folders of the output.</summary>
    /// <param name="path">The path with <c>/</c>.</param>
    /// <returns>The names of the folders without <c>..</c> and the root of an absolute path.</returns>
    internal static List<string> GetFolders(string path)
    {
        List<string> folders = new List<string>(path.Split('/')[..^1]);
        folders.RemoveAll(folder => folder.Length == 0 || folder == ".." || folder.EndsWith(':'));
        return folders;
    }
}
