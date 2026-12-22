using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using DwarfLink.Model;

namespace DwarfLink.Projection;

/// <summary>Projects the types that the selected variables use.</summary>
internal sealed class TypeProjector
{
    private readonly ProjectionContext context;
    private readonly NameScope typeNames;
    private readonly Dictionary<ModelType, TypeView?> views = new Dictionary<ModelType, TypeView?>();
    private readonly Dictionary<CompositeType, CompositeView> composites = new Dictionary<CompositeType, CompositeView>();
    private readonly Dictionary<EnumType, EnumView> enums = new Dictionary<EnumType, EnumView>();
    private readonly Dictionary<string, string> namespaces = new Dictionary<string, string>();

    /// <summary>Names and projects types.</summary>
    /// <param name="context">The context.</param>
    /// <param name="typeNames">The scope for the names of all types.</param>
    /// <param name="roots">The types of the variables with the names of their units.</param>
    internal TypeProjector(ProjectionContext context, NameScope typeNames, IEnumerable<(ModelType Type, string UnitName)> roots)
    {
        this.context = context;
        this.typeNames = typeNames;
        Dictionary<NamedType, string> unitNames = CollectNamedTypes(roots);
        List<NamedType> types = unitNames.Keys.ToList();

        // All names first: members refer to types that come later.
        Dictionary<NamedType, string> paths = CreatePaths(unitNames);
        foreach (NamedType type in types)
        {
            AddNamespace(type);
        }

        foreach (NamedType type in types)
        {
            string path = paths[type];
            string name = context.FindRename(path) ?? NameConverter.Convert(path[(path.IndexOf(' ', StringComparison.Ordinal) + 1)..], context.Profile.Naming.Type);
            if (type is CompositeType composite)
            {
                AddComposite(composite, path, name);
            }
            else if (type is EnumType enumType)
            {
                AddEnum(enumType, path, name);
            }
        }

        foreach (KeyValuePair<CompositeType, CompositeView> pair in composites)
        {
            pair.Value.Members = CreateMembers(pair.Key, pair.Value);
        }
    }

    /// <summary>The structs and unions in the order of first use.</summary>
    internal IReadOnlyCollection<CompositeView> Composites => composites.Values;

    /// <summary>The enums in the order of first use.</summary>
    internal IReadOnlyCollection<EnumView> Enums => enums.Values;

    /// <summary>The namespaces of the types that differ from the one of the profile.</summary>
    internal IReadOnlyCollection<string> Namespaces => namespaces.Values;

    /// <summary>Finds the source file that declares a type.</summary>
    /// <param name="location">The location of the view of the type.</param>
    /// <returns>The path of the file, or <see langword="null"/>.</returns>
    internal static string? GetFile(string? location)
    {
        int end = location?.LastIndexOf(':') ?? -1;
        return end < 0 ? location : location?[..end];
    }

    /// <summary>Projects a type.</summary>
    /// <param name="type">The type; its structs, unions and enums must be known from the constructor.</param>
    /// <returns>The view, or <see langword="null"/> if data of the type cannot be accessed, because its size is unknown.</returns>
    internal TypeView? GetView(ModelType type)
    {
        if (!views.TryGetValue(type, out TypeView? view))
        {
            view = CreateView(type);
            views.Add(type, view);
        }

        return view;
    }

    // Returns the types in the order of first use with the name of the unit that uses them first.
    private static Dictionary<NamedType, string> CollectNamedTypes(IEnumerable<(ModelType Type, string UnitName)> roots)
    {
        Dictionary<NamedType, string> types = new Dictionary<NamedType, string>();
        string unitName = string.Empty;
        HashSet<ModelType> visited = new HashSet<ModelType>();

        void VisitMembers(CompositeType composite)
        {
            foreach (CompositeMember member in composite.Members)
            {
                // The members of an unnamed struct or union become members of the outer one.
                if (member is { Name: null, Type: CompositeType inner })
                {
                    VisitMembers(inner);
                }
                else
                {
                    Visit(member.Type);
                }
            }
        }

        void Visit(ModelType type)
        {
            if (!visited.Add(type))
            {
                return;
            }

            if (type is NamedType { IsIncomplete: false, Size: <= int.MaxValue } named)
            {
                types.Add(named, unitName);
            }

            switch (type)
            {
                case PointerType pointer:
                    Visit(pointer.Target);
                    break;
                case ArrayType array:
                    Visit(array.Element);
                    break;
                case CompositeType composite:
                    VisitMembers(composite);
                    break;
            }
        }

        foreach ((ModelType type, string name) in roots)
        {
            unitName = name;
            Visit(type);
        }

        return types;
    }

    // "struct Motor"; "struct main.Motor" if there are different types of this name.
    private static Dictionary<NamedType, string> CreatePaths(Dictionary<NamedType, string> unitNames)
    {
        Dictionary<NamedType, string> prefixes = new Dictionary<NamedType, string>();
        foreach (IGrouping<string?, NamedType> equalNames in unitNames.Keys.Where(type => type.Name is not null).GroupBy(type => type.Name))
        {
            List<NamedType> clashing = equalNames.ToList();
            if (clashing.Count > 1)
            {
                // A header can declare different types in different units, by conditional compilation. Types in type units
                // have no location.
                List<string?> files = clashing.ConvertAll(type => type.Location is SourceLocation location ? ProjectionContext.GetStem(location.File.Path) : null);
                bool hasFiles = !files.Contains(null) && files.Distinct().Count() == files.Count;
                for (int i = 0; i < clashing.Count; i++)
                {
                    prefixes.Add(clashing[i], (hasFiles ? files[i] : unitNames[clashing[i]]) + ".");
                }
            }
        }

        Dictionary<NamedType, string> paths = new Dictionary<NamedType, string>();
        int unnamed = 0;
        foreach (NamedType type in unitNames.Keys)
        {
            string keyword = type switch
            {
                StructType => "struct",
                UnionType => "union",
                _ => "enum",
            };
            string name = type.Name ?? string.Create(CultureInfo.InvariantCulture, $"unnamed_{++unnamed}");
            paths.Add(type, $"{keyword} {prefixes.GetValueOrDefault(type)}{name}");
        }

        return paths;
    }

    private void AddNamespace(NamedType type)
    {
        if (context.Profile.TypePlacement == TypePlacement.ByHeader && type.Location is SourceLocation location)
        {
            string stem = ProjectionContext.GetStem(location.File.Path);
            if (!namespaces.ContainsKey(stem))
            {
                string name = typeNames.Add(NameConverter.ConvertWithoutAffixes(stem, context.Profile.Naming.Unit), location.File.Path);
                namespaces.Add(stem, context.Profile.Namespace + "." + context.Escape(name));
            }
        }
    }

    private string GetNamespace(NamedType type)
    {
        return type.Location is SourceLocation location && namespaces.TryGetValue(ProjectionContext.GetStem(location.File.Path), out string? name)
            ? name
            : context.Profile.Namespace;
    }

    private void AddComposite(CompositeType type, string path, string name)
    {
        string viewName = typeNames.Add(NameConverter.Convert(name, context.Profile.Naming.View), path);
        string snapshotName = context.Profile.GenerateSnapshots
            ? typeNames.Add(NameConverter.Convert(name, context.Profile.Naming.Snapshot), path + " (snapshot)")
            : string.Empty;
        composites.Add(type, new CompositeView
        {
            ViewName = context.Escape(viewName),
            SnapshotName = context.Escape(snapshotName),
            Namespace = GetNamespace(type),
            Path = path,
            Location = ProjectionContext.WriteLocation(type.Location),
            Size = (int)(type.Size ?? 0),
            HasOverlappingMembers = HasOverlappingMembers(type),
        });
    }

    private static bool HasOverlappingMembers(CompositeType type)
    {
        return (type is UnionType && type.Members.Count > 1)
            || type.Members.Any(member => member is { Name: null, Type: CompositeType inner } && HasOverlappingMembers(inner));
    }

    private void AddEnum(EnumType type, string path, string name)
    {
        // Without a counterpart of its integer type the data of the enum is opaque.
        if (FindInteger(type.IsSigned, type.Size) is not string underlyingType)
        {
            context.Warnings.Add($"'{path}' is not generated, because {context.Target.DisplayName} has no integer type of {type.Size} bytes.");
            return;
        }

        string enumName = typeNames.Add(name, path);
        NameScope scope = context.CreateScope($"in the enum '{enumName}'", context.Target.Identifiers.Reserved.EnumItems.Select(reserved => reserved == "{type}" ? enumName : reserved));
        List<EnumItemView> items = new List<EnumItemView>();
        foreach (Enumerator enumerator in type.Enumerators)
        {
            string itemPath = path + "." + enumerator.Name;
            string itemName = context.FindRename(itemPath) ?? NameConverter.Convert(enumerator.Name, context.Profile.Naming.EnumItem);
            items.Add(new EnumItemView
            {
                Name = context.Escape(scope.Add(itemName, itemPath)),
                CName = enumerator.Name,
                Value = enumerator.Value.ToString(CultureInfo.InvariantCulture),
            });
        }

        enums.Add(type, new EnumView
        {
            Name = context.Escape(enumName),
            Namespace = GetNamespace(type),
            Path = path,
            Location = ProjectionContext.WriteLocation(type.Location),
            UnderlyingType = underlyingType,
            Items = items,
        });
    }

    private List<MemberView> CreateMembers(CompositeType type, CompositeView view)
    {
        // A member cannot have the name of its class in C#.
        NameScope scope = context.CreateScope($"in '{view.ViewName}'", [.. context.Target.Identifiers.Reserved.Members, view.ViewName, view.SnapshotName]);
        List<MemberView> members = new List<MemberView>();
        AddMembers(type, view.Path, 0, false, scope, members);
        return members;
    }

    private void AddMembers(CompositeType type, string path, ulong offset, bool isConst, NameScope scope, List<MemberView> members)
    {
        foreach (CompositeMember member in type.Members)
        {
            ulong memberOffset = offset + member.Offset;
            bool isMemberConst = isConst || member.IsConst;
            if (member is { Name: null, Type: CompositeType inner })
            {
                AddMembers(inner, path, memberOffset, isMemberConst, scope, members);
                continue;
            }

            if (member.Name is null)
            {
                continue;
            }

            string memberPath = path + "." + member.Name;
            TypeView? memberType = GetView(member.Type);
            if (memberType is null || (member.BitField is not null && !memberType.IsValue))
            {
                context.Warnings.Add($"'{memberPath}' of type '{member.TypeName}' is left out, because its size is unknown or the type cannot be decoded.");
                continue;
            }

            string name = context.FindRename(memberPath) ?? NameConverter.Convert(member.Name, context.Profile.Naming.Member);
            members.Add(new MemberView
            {
                Name = context.Escape(scope.Add(name, memberPath)),
                CName = member.Name,
                CType = member.TypeName,
                Location = ProjectionContext.WriteLocation(member.Location),
                Offset = checked((int)memberOffset),
                BitField = member.BitField,
                Type = memberType,
                IsConst = isMemberConst,
                IsWritable = !isMemberConst || context.Profile.WritableConst,
                IsInSnapshot = memberType.Size > 0,
            });
        }
    }

    private TypeView? CreateView(ModelType type)
    {
        if (type is PointerType pointer)
        {
            // Without the content of the target only the address can be used.
            TypeView? target = GetView(pointer.Target);
            return new TypeView
            {
                Kind = TypeKind.PointerTo,
                Size = (int)(pointer.Size ?? 0),
                Element = target?.Kind == TypeKind.Opaque ? null : target,
                IsTargetConst = pointer.IsTargetConst,
            };
        }

        if (type.Size is not ulong longSize || longSize > int.MaxValue)
        {
            return null;
        }

        int size = (int)longSize;
        switch (type)
        {
            case BaseType baseType when FindScalar(baseType) is string name:
                return new TypeView { Kind = TypeKind.Scalar, Size = size, Name = name };
            case EnumType enumType when enums.TryGetValue(enumType, out EnumView? enumView):
                return new TypeView { Kind = TypeKind.Enumeration, Size = size, Name = enumView.Name, Enumeration = enumView };
            case CompositeType composite when composites.TryGetValue(composite, out CompositeView? compositeView):
                return new TypeView { Kind = TypeKind.Composite, Size = size, Composite = compositeView };
            case ArrayType { Dimensions.Count: > 0 } array when GetView(array.Element) is TypeView element:
                TypeView view = element;
                foreach (ulong length in array.Dimensions.Reverse())
                {
                    view = new TypeView { Kind = TypeKind.Array, Size = checked((int)length * view.Size), Element = view, Length = (int)length };
                }

                return view;
            default:
                return new TypeView { Kind = TypeKind.Opaque, Size = size };
        }
    }

    private string? FindScalar(BaseType type)
    {
        switch (type.Encoding)
        {
            case BaseTypeEncoding.Boolean:
                return type.Size == 1 ? context.Target.Types.GetValueOrDefault("bool") : FindInteger(false, type.Size);
            case BaseTypeEncoding.FloatingPoint:
                return FindType("float", type.Size);
            case BaseTypeEncoding.SignedInteger or BaseTypeEncoding.SignedCharacter:
                return FindInteger(true, type.Size);
            case BaseTypeEncoding.UnsignedInteger or BaseTypeEncoding.UnsignedCharacter or BaseTypeEncoding.Address:
                return FindInteger(false, type.Size);
            case BaseTypeEncoding.Utf:
                return type.Size == 1 ? FindInteger(false, 1) : FindType("char", type.Size);
            default:
                return null;
        }
    }

    private string? FindInteger(bool isSigned, ulong? size)
    {
        return FindType(isSigned ? "int" : "uint", size);
    }

    private string? FindType(string kind, ulong? size)
    {
        return context.Target.Types.GetValueOrDefault(string.Create(CultureInfo.InvariantCulture, $"{kind}{size * 8}"));
    }
}
