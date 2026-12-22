using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace DwarfLink.Projection;

/// <summary>Distributes the elements of the generated code to files and folders.</summary>
internal sealed class FilePlanner
{
    private readonly ProjectionContext context;
    private readonly string rootName;

    // By path without regard to case: "Motor.cs" and "motor.cs" are the same file on Windows.
    private readonly Dictionary<string, (string Path, List<(string Namespace, ItemView Item)> Items)> files =
        new Dictionary<string, (string Path, List<(string Namespace, ItemView Item)> Items)>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Initializes the planner.</summary>
    /// <param name="context">The context.</param>
    /// <param name="rootName">The name of the root class.</param>
    internal FilePlanner(ProjectionContext context, string rootName)
    {
        this.context = context;
        this.rootName = rootName;
    }

    /// <summary>The files. Elements that would get the same file share it.</summary>
    /// <returns>The files in the order in which they were created.</returns>
    internal List<FileView> CreateFiles()
    {
        return files.Values
            .Select(file => new FileView
            {
                Path = file.Path,
                Namespaces = file.Items
                    .GroupBy(item => item.Namespace)
                    .Select(group => new NamespaceView(group.Key, group.Select(item => item.Item).ToList()))
                    .ToList(),
            })
            .ToList();
    }

    /// <summary>Adds an element.</summary>
    /// <param name="item">The element.</param>
    /// <param name="itemNamespace">Its namespace.</param>
    /// <param name="name">The name of its own file, as it appears in the generated code.</param>
    /// <param name="kindFolder">The name of its folder with <see cref="FolderLayout.ByKind"/>.</param>
    /// <param name="sourceFile">The source file it comes from, or <see langword="null"/>.</param>
    internal void Add(ItemView item, string itemNamespace, string name, string kindFolder, string? sourceFile)
    {
        bool isUnitFile = context.Profile.Files == FileLayout.PerUnit;
        bool isRootFile = context.Profile.Files == FileLayout.SingleFile || (sourceFile is null && isUnitFile);
        string fileName = isRootFile ? rootName
            : isUnitFile && sourceFile is not null ? NameConverter.ConvertWithoutAffixes(ProjectionContext.GetStem(sourceFile), context.Profile.Naming.Unit)
            : name;
        IEnumerable<string> folders = (isRootFile ? FolderLayout.Flat : context.Profile.Folders) switch
        {
            // The files of a unit have elements of all kinds.
            FolderLayout.ByKind when !isUnitFile && kindFolder.Length > 0 => [kindFolder],
            FolderLayout.SourceTree when sourceFile is not null => ProjectionContext.GetFolders(sourceFile),
            _ => [],
        };

        string path = string.Join('/', GetNamespaceFolders(itemNamespace).Concat(folders.Append(fileName).Select(MakeFileName))) + context.Target.FileExtension;
        if (!files.TryGetValue(path, out (string Path, List<(string Namespace, ItemView Item)> Items) file))
        {
            file = (path, new List<(string Namespace, ItemView Item)>());
            files.Add(path, file);
        }

        file.Items.Add((itemNamespace, item));
    }

    private IEnumerable<string> GetNamespaceFolders(string itemNamespace)
    {
        return context.Target.Layout.NamespaceFolder is string format
            ? itemNamespace.Split('.').Select(part => string.Format(CultureInfo.InvariantCulture, format, part))
            : [];
    }

    // Removes the escape of keywords, for example the "@" of C#.
    private string MakeFileName(string name)
    {
        string escaped = context.Target.Identifiers.Escape;
        int position = escaped.IndexOf("{0}", StringComparison.Ordinal);
        string prefix = escaped[..Math.Max(position, 0)];
        return new string((prefix.Length > 0 ? name.Replace(prefix, string.Empty, StringComparison.Ordinal) : name)
            .Select(character => char.IsAsciiLetterOrDigit(character) || character is '_' or '-' or '.' or ' ' ? character : '_')
            .ToArray());
    }
}
