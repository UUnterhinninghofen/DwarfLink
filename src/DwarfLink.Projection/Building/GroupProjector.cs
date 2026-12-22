using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using DwarfLink.Model;

namespace DwarfLink.Projection;

/// <summary>Projects the variables and their groups.</summary>
internal sealed class GroupProjector
{
    private readonly ProjectionContext context;
    private readonly NameScope typeNames;
    private readonly TypeProjector types;
    private readonly Dictionary<GroupView, string> files = new Dictionary<GroupView, string>();

    /// <summary>Initializes the projector.</summary>
    /// <param name="context">The context.</param>
    /// <param name="typeNames">The scope for the names of all types.</param>
    /// <param name="types">The projected types.</param>
    internal GroupProjector(ProjectionContext context, NameScope typeNames, TypeProjector types)
    {
        this.context = context;
        this.typeNames = typeNames;
        this.types = types;
    }

    /// <summary>The nested groups with the source file of their unit, in the order in which they were created; for source folders the path of the folder with <c>/</c> at the end.</summary>
    internal IReadOnlyDictionary<GroupView, string> Files => files;

    /// <summary>Gives every unit a short name: that of the file, with as many folders as needed to be unique.</summary>
    /// <param name="units">The units.</param>
    /// <returns>The names, for example <c>main</c> or <c>motor/main</c>, in the order of the units.</returns>
    internal static List<string> CreateUnitNames(IReadOnlyList<FirmwareUnit> units)
    {
        List<string[]> segments = units.Select(unit => unit.File.Path.Split('/')).ToList();
        List<int> lengths = units.Select(_ => 1).ToList();
        while (true)
        {
            List<string> names = segments.Select((path, i) => GetName(path, lengths[i])).ToList();
            HashSet<string> duplicates = names.GroupBy(name => name, StringComparer.OrdinalIgnoreCase).Where(group => group.Count() > 1).SelectMany(group => group).ToHashSet();
            bool isChanged = false;
            for (int i = 0; i < names.Count; i++)
            {
                if (duplicates.Contains(names[i]) && lengths[i] < segments[i].Length)
                {
                    lengths[i]++;
                    isChanged = true;
                }
            }

            if (!isChanged)
            {
                return names;
            }
        }

        static string GetName(string[] path, int length)
        {
            return string.Join('/', [.. path[^length..^1], ProjectionContext.GetStem(path[^1])]);
        }
    }

    /// <summary>Projects all variables.</summary>
    /// <param name="units">The units.</param>
    /// <param name="unitNames">The names of the units.</param>
    /// <param name="rootTypeName">The name of the root class.</param>
    /// <returns>The root group.</returns>
    internal GroupView CreateRoot(IReadOnlyList<FirmwareUnit> units, IReadOnlyList<string> unitNames, string rootTypeName)
    {
        GroupBuilder root = new GroupBuilder(GroupKind.Root, string.Empty, string.Empty);
        HashSet<(string Name, ulong Address)> external = new HashSet<(string Name, ulong Address)>();
        Dictionary<string, int> flatNames = CountNames(units);
        for (int i = 0; i < units.Count; i++)
        {
            FirmwareUnit unit = units[i];
            GroupBuilder unitGroup = new GroupBuilder(GroupKind.Unit, unit.File.Path, unitNames[i]);
            foreach (Variable variable in unit.Variables)
            {
                // A tentative definition ("int x;") in a header is one variable that several units describe (-fcommon).
                if (variable.IsExternal && !external.Add((variable.Name, variable.Address)))
                {
                    continue;
                }

                bool isAtRoot = context.Profile.Grouping == Grouping.Flat || (context.Profile.Grouping == Grouping.Hybrid && variable.IsExternal);
                bool needsUnit = context.Profile.Grouping == Grouping.Flat && !variable.IsExternal && flatNames[variable.Name] > 1;
                (isAtRoot ? root : unitGroup).Variables.Add((variable, unitNames[i], needsUnit ? unitNames[i] + "_" + variable.Name : variable.Name));
            }

            foreach (FunctionScope function in context.Profile.IncludeStaticLocals ? unit.Functions : [])
            {
                string path = unitNames[i] + "." + function.Name;
                GroupBuilder functionGroup = new GroupBuilder(GroupKind.Function, unit.File.Path, path) { CName = function.Name };
                functionGroup.Variables.AddRange(function.StaticLocals.Select(variable => (variable, path, variable.Name)));
                unitGroup.Groups.Add(functionGroup);
            }

            if (unitGroup.Variables.Count > 0 || unitGroup.Groups.Count > 0)
            {
                GetParent(root, unit.File.Path).Groups.Add(unitGroup);
            }
        }

        return Build(root, rootTypeName, rootTypeName);
    }

    private static Dictionary<string, int> CountNames(IReadOnlyList<FirmwareUnit> units)
    {
        return units
            .SelectMany(unit => unit.Variables)
            .DistinctBy(variable => (variable.Name, variable.Address))
            .GroupBy(variable => variable.Name)
            .ToDictionary(group => group.Key, group => group.Count());
    }

    // The group for a unit: the root, or that of its source folder.
    private GroupBuilder GetParent(GroupBuilder root, string file)
    {
        GroupBuilder parent = root;
        if (context.Profile.Grouping != Grouping.SourceTree)
        {
            return parent;
        }

        string path = string.Empty;
        foreach (string folder in ProjectionContext.GetFolders(file))
        {
            path += folder + "/";
            GroupBuilder? group = parent.Groups.Find(candidate => candidate.Kind == GroupKind.Folder && candidate.File == path);
            if (group is null)
            {
                group = new GroupBuilder(GroupKind.Folder, path, path[..^1]) { CName = folder };
                parent.Groups.Add(group);
            }

            parent = group;
        }

        return parent;
    }

    private GroupView Build(GroupBuilder group, string name, string typeName)
    {
        NameScope scope = context.CreateScope($"in '{typeName}'", [.. context.Target.Identifiers.Reserved.Variables, typeName]);
        List<VariableView> variables = new List<VariableView>();
        Dictionary<(string Scope, string Name), int> counts = new Dictionary<(string Scope, string Name), int>();
        foreach ((Variable variable, string path, string variableName) in group.Variables)
        {
            // Nested blocks of a function can have static locals of the same name.
            int count = counts.GetValueOrDefault((path, variable.Name)) + 1;
            counts[(path, variable.Name)] = count;
            string number = count == 1 ? string.Empty : count.ToString(CultureInfo.InvariantCulture);
            string variablePath = $"{path}.{variable.Name}{(count == 1 ? string.Empty : "#")}{number}";
            if (types.GetView(variable.Type) is not TypeView type)
            {
                context.Warnings.Add($"'{variablePath}' of type '{variable.TypeName}' is left out, because its size is unknown.");
                continue;
            }

            string newName = context.FindRename(variablePath)
                ?? NameConverter.Convert(count == 1 ? variableName : $"{variableName}_{number}", context.Profile.Naming.Variable);
            variables.Add(new VariableView
            {
                Name = context.Escape(scope.Add(newName, variablePath)),
                Path = variablePath,
                CName = variable.Name,
                CType = variable.TypeName,
                Location = ProjectionContext.WriteLocation(variable.Location),
                Address = variable.Address,
                Type = type,
                IsConst = variable.IsConst,
                IsWritable = !variable.IsConst || context.Profile.WritableConst,
            });
        }

        List<GroupView> groups = group.Groups.ConvertAll(child => BuildChild(child, scope));
        GroupView view = new GroupView
        {
            Kind = group.Kind,
            Name = context.Escape(name),
            TypeName = context.Escape(typeName),
            CName = group.CName ?? group.File,
            Variables = variables,
            Groups = groups,
        };
        if (group.Kind != GroupKind.Root)
        {
            files.Add(view, group.File);
        }

        return view;
    }

    private GroupView BuildChild(GroupBuilder group, NameScope scope)
    {
        NamingConfiguration naming = context.Profile.Naming;
        NamingRule rule = group.Kind switch
        {
            GroupKind.Folder => naming.Folder,
            GroupKind.Unit => naming.Unit,
            _ => naming.Function,
        };
        string file = group.File[(group.File.LastIndexOf('/') + 1)..];
        string path = group.Kind switch
        {
            GroupKind.Folder => group.File,
            GroupKind.Unit => group.Path + file[ProjectionContext.GetStem(file).Length..],
            _ => group.Path,
        };
        string ownName = group.CName ?? group.Path;
        string? rename = context.FindRename(path);
        string fullName = rename is null ? NameConverter.Convert(ownName, rule) : rule.Prefix + rename + rule.Suffix;
        string name = rename ?? (group.Kind == GroupKind.Function ? fullName : NameConverter.ConvertWithoutAffixes(ownName, rule));

        // "motor.c" often defines a variable "motor".
        if (rename is null && !scope.IsFree(name))
        {
            name = fullName;
        }

        // Functions and folders of the same name can exist in several places.
        string typeName = group.Kind == GroupKind.Unit ? fullName : NameConverter.Convert(group.Path, rule);
        return Build(group, scope.Add(name, path), typeNames.Add(typeName, path));
    }

    // A group while its content is collected.
    private sealed class GroupBuilder(string kind, string file, string path)
    {
        internal string Kind { get; } = kind;

        // The source file of the unit, or the path of the folder.
        internal string File { get; } = file;

        // The C path: "main", "main.function", "Application/Motor".
        internal string Path { get; } = path;

        internal string? CName { get; init; }

        internal List<(Variable Variable, string Path, string Name)> Variables { get; } = new List<(Variable Variable, string Path, string Name)>();

        internal List<GroupBuilder> Groups { get; } = new List<GroupBuilder>();
    }
}
