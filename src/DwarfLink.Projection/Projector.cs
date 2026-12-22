using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using DwarfLink.Model;

namespace DwarfLink.Projection;

/// <summary>Turns the model of a firmware into the view model for one target and profile.</summary>
/// <example>
/// <code>
/// FirmwareModel model = FirmwareModel.Load("build/firmware.elf");
/// FirmwareView view = Projector.Project(model, "firmware.elf", target, profile);
/// </code>
/// </example>
public static class Projector
{
    /// <summary>Projects a model.</summary>
    /// <param name="model">The model; with its static locals and functions, because the profile decides about them.</param>
    /// <param name="sourceName">The name of the ELF file, for the documentation in the generated code.</param>
    /// <param name="target">The target definition.</param>
    /// <param name="profile">The profile.</param>
    /// <param name="filter">Selects the compile units, or <see langword="null"/> for all.</param>
    /// <returns>The view model.</returns>
    /// <exception cref="ProjectionException">The target does not support the profile, or elements get the same name.</exception>
    public static FirmwareView Project(FirmwareModel model, string sourceName, TargetDefinition target, Profile profile, SourceFilter? filter = null)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(profile);
        CheckProfile(target, profile);

        ProjectionContext context = new ProjectionContext(target, profile);
        List<string> unitNames = GroupProjector.CreateUnitNames(model.Units);
        List<FirmwareUnit> units = new List<FirmwareUnit>();
        List<string> selectedNames = new List<string>();
        for (int i = 0; i < model.Units.Count; i++)
        {
            // The names do not depend on the filter, so that they stay when it changes.
            if (filter is null || filter.Includes(model.Units[i].File.Path))
            {
                FirmwareUnit unit = model.Units[i];
                units.Add(new FirmwareUnit
                {
                    File = unit.File,
                    Variables = unit.Variables.Where(variable => !FunctionProjector.IsInternal(variable)).ToList(),
                    Functions = unit.Functions,
                    Subprograms = unit.Subprograms,
                });
                selectedNames.Add(unitNames[i]);
            }
        }

        if (units.Count == 0)
        {
            context.Warnings.Add("No compile unit is selected. Check 'include' and 'exclude' in the project file.");
        }

        NameScope typeNames = context.CreateTypeScope();
        string rootName = typeNames.Add(profile.RootName, "rootName");
        string? symbolsName = target.Layout.SymbolsType is string format
            ? typeNames.Add(string.Format(CultureInfo.InvariantCulture, format, rootName), "layout.symbolsType")
            : null;
        IEnumerable<(ModelType Type, string UnitName)> variableTypes = units.Zip(selectedNames).SelectMany(pair =>
            pair.First.Variables
                .Concat(profile.IncludeStaticLocals ? pair.First.Functions.SelectMany(function => function.StaticLocals) : [])
                .Select(variable => (variable.Type, pair.Second)));
        FunctionProjector functions = new FunctionProjector(context, model.Units, unitNames, units, selectedNames);

        // The types of the variables first, so that their names do not depend on the functions.
        TypeProjector types = new TypeProjector(context, typeNames, variableTypes.Concat(functions.Types));
        GroupProjector groups = new GroupProjector(context, typeNames, types);
        GroupView root = groups.CreateRoot(units, selectedNames, rootName);
        FunctionGroupView? functionGroup = functions.CreateGroup(typeNames, types, rootName);
        context.ReportUnusedRenames();
        if (context.Errors.Count > 0)
        {
            throw new ProjectionException(string.Join('\n', context.Errors));
        }

        return new FirmwareView
        {
            SourceName = sourceName,
            Name = root.TypeName,
            SymbolsName = symbolsName,
            Namespace = profile.Namespace,
            Namespaces = types.Namespaces.Prepend(profile.Namespace).Distinct().ToList(),
            IsLittleEndian = model.IsLittleEndian,
            AddressSize = model.AddressSize,
            IsConstWritable = profile.WritableConst,
            HasSnapshots = profile.GenerateSnapshots,
            Root = root,
            Functions = functionGroup,
            Composites = types.Composites.ToList(),
            Enums = types.Enums.ToList(),
            Symbols = CreateSymbols(root),
            Files = CreateFiles(context, rootName, symbolsName, root, groups, functionGroup, types),
            Warnings = context.Warnings,
            Notes = context.Notes,
        };
    }

    private static void CheckProfile(TargetDefinition target, Profile profile)
    {
        List<string> errors = new List<string>();

        void Check<T>(string name, T value, IReadOnlyList<T> allowed)
        {
            if (!allowed.Contains(value))
            {
                errors.Add($"{target.DisplayName} does not support the value '{value}' of '{name}' in a profile. Possible: {string.Join(", ", allowed)}.");
            }
        }

        Check("files", profile.Files, target.Layout.Files);
        Check("folders", profile.Folders, target.Layout.Folders);
        Check("typePlacement", profile.TypePlacement, target.Layout.TypePlacement);
        if (errors.Count > 0)
        {
            throw new ProjectionException(string.Join('\n', errors));
        }
    }

    private static List<SymbolView> CreateSymbols(GroupView root)
    {
        List<SymbolView> symbols = new List<SymbolView>();

        void AddMembers(string path, ulong address, TypeView type)
        {
            foreach (MemberView member in type.Composite?.Members ?? [])
            {
                string memberPath = path + "." + member.CName;
                ulong memberAddress = address + (ulong)member.Offset;
                symbols.Add(new SymbolView
                {
                    Path = memberPath,
                    Address = memberAddress,
                    Size = member.BitField?.StorageSize ?? member.Type.Size,
                    CType = member.CType,
                    BitField = member.BitField,
                });
                AddMembers(memberPath, memberAddress, member.Type);
            }
        }

        void AddGroup(GroupView group)
        {
            foreach (VariableView variable in group.Variables)
            {
                symbols.Add(new SymbolView
                {
                    Path = variable.Path,
                    Address = variable.Address,
                    Size = variable.Type.Size,
                    CType = variable.CType,
                    BitField = null,
                });
                AddMembers(variable.Path, variable.Address, variable.Type);
            }

            foreach (GroupView child in group.Groups)
            {
                AddGroup(child);
            }
        }

        AddGroup(root);
        return symbols;
    }

    private static List<FileView> CreateFiles(ProjectionContext context, string rootName, string? symbolsName, GroupView root, GroupProjector groups, FunctionGroupView? functions, TypeProjector types)
    {
        FilePlanner planner = new FilePlanner(context, rootName);
        string rootNamespace = context.Profile.Namespace;
        planner.Add(new ItemView { Kind = ItemKind.Root, Group = root }, rootNamespace, rootName, string.Empty, null);
        planner.Add(new ItemView { Kind = ItemKind.Symbols, Group = root }, rootNamespace, symbolsName ?? rootName + ".Symbols", string.Empty, null);
        if (functions is not null)
        {
            planner.Add(new ItemView { Kind = ItemKind.Functions, Functions = functions }, rootNamespace, functions.TypeName, "Groups", null);
        }

        foreach (KeyValuePair<GroupView, string> group in groups.Files.OrderBy(group => group.Value, StringComparer.Ordinal))
        {
            // The group of a folder belongs to no source file, but to the folder.
            string? file = group.Key.Kind == GroupKind.Folder && context.Profile.Files == FileLayout.PerUnit ? null : group.Value;
            planner.Add(new ItemView { Kind = ItemKind.Group, Group = group.Key }, rootNamespace, group.Key.TypeName, "Groups", file);
        }

        foreach (CompositeView composite in types.Composites)
        {
            string? file = TypeProjector.GetFile(composite.Location);
            planner.Add(new ItemView { Kind = ItemKind.Struct, Composite = composite }, composite.Namespace, composite.ViewName, "Structs", file);
            if (context.Profile.GenerateSnapshots)
            {
                planner.Add(new ItemView { Kind = ItemKind.Snapshot, Composite = composite }, composite.Namespace, composite.SnapshotName, "Snapshots", file);
            }
        }

        foreach (EnumView enumeration in types.Enums)
        {
            string? file = TypeProjector.GetFile(enumeration.Location);
            planner.Add(new ItemView { Kind = ItemKind.Enumeration, Enumeration = enumeration }, enumeration.Namespace, enumeration.Name, "Enums", file);
        }

        return planner.CreateFiles();
    }
}
