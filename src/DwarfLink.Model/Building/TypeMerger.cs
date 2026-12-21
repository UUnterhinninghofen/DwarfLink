using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace DwarfLink.Model;

/// <summary>Merges structurally equal types, which every unit that includes a header has its own copy of.</summary>
/// <remarks>
/// <para>
/// Two types are equal if their descriptions (kind, name, size, members, enumerators, ...) and the types they refer to are
/// equal. Because types can be recursive, equality is found by partition refinement: types start in one class per
/// description, and a class is split as long as its types refer to types of different classes. What is left in one class is
/// the same type.
/// </para>
/// <para>
/// A type that one unit only declares (<c>struct Foo;</c>) is replaced by the definition from another unit if all definitions
/// of that name are the same. Otherwise a struct with a <c>struct Foo *</c> member would appear twice, once per kind of unit.
/// </para>
/// </remarks>
internal sealed class TypeMerger
{
    private const char Separator = '\u001f';

    private readonly List<ModelType> types = new List<ModelType>();
    private readonly Dictionary<ModelType, int> indices = new Dictionary<ModelType, int>();
    private readonly List<string> descriptions = new List<string>();
    private readonly Dictionary<ModelType, ModelType> definitions = new Dictionary<ModelType, ModelType>();
    private readonly Dictionary<ModelType, ModelType> representatives = new Dictionary<ModelType, ModelType>();

    /// <summary>Merges the types and redirects the references between them to the remaining ones.</summary>
    /// <param name="allTypes">All types; every type they refer to is among them or is <see cref="VoidType"/>. The first of several equal types remains.</param>
    internal TypeMerger(IEnumerable<ModelType> allTypes)
    {
        Add(VoidType.Instance);
        foreach (ModelType type in allTypes)
        {
            Add(type);
        }

        FindDefinitions();
        int[] classes = Refine(comparePointersByName: false);
        Dictionary<int, ModelType> firstOfClass = new Dictionary<int, ModelType>();
        for (int i = 0; i < types.Count; i++)
        {
            firstOfClass.TryAdd(classes[i], types[i]);
            representatives.Add(types[i], firstOfClass[classes[i]]);
        }

        foreach (ModelType type in firstOfClass.Values)
        {
            Redirect(type);
        }
    }

    /// <summary>Finds the type that remains for a type.</summary>
    /// <param name="type">A type passed to the constructor, or <see cref="VoidType"/>.</param>
    /// <returns>The remaining type.</returns>
    internal ModelType GetMerged(ModelType type)
    {
        return representatives[GetDefinition(type)];
    }

    private void Add(ModelType type)
    {
        // Several entries can share the function type.
        if (indices.TryAdd(type, types.Count))
        {
            types.Add(type);
            descriptions.Add(Describe(type));
        }
    }

    private ModelType GetDefinition(ModelType type)
    {
        return definitions.GetValueOrDefault(type, type);
    }

    // The definitions are compared with pointers to named types taken by name only: two copies of a
    // definition can differ in whether the target of such a pointer is defined in their unit.
    private void FindDefinitions()
    {
        int[] classes = Refine(comparePointersByName: true);
        Dictionary<string, int> definitionByName = new Dictionary<string, int>();
        HashSet<string> ambiguous = new HashSet<string>();
        for (int i = 0; i < types.Count; i++)
        {
            if (types[i] is NamedType { IsIncomplete: false, Name: not null } named)
            {
                string name = GetTag(named);
                if (!definitionByName.TryAdd(name, i) && classes[definitionByName[name]] != classes[i])
                {
                    ambiguous.Add(name);
                }
            }
        }

        foreach (ModelType type in types)
        {
            if (type is NamedType { IsIncomplete: true, Name: not null } declaration
                && definitionByName.TryGetValue(GetTag(declaration), out int definition)
                && !ambiguous.Contains(GetTag(declaration)))
            {
                definitions.Add(declaration, types[definition]);
            }
        }
    }

    // Returns the class of every type.
    private int[] Refine(bool comparePointersByName)
    {
        int[] classes = new int[types.Count];
        int count = 0;
        while (true)
        {
            Dictionary<string, int> classByKey = new Dictionary<string, int>();
            int[] refined = new int[types.Count];
            for (int i = 0; i < types.Count; i++)
            {
                string key = GetKey(i, classes, comparePointersByName);
                if (!classByKey.TryGetValue(key, out int number))
                {
                    number = classByKey.Count;
                    classByKey.Add(key, number);
                }

                refined[i] = number;
            }

            // Every round splits classes and never joins them, so an equal count means no change.
            if (classByKey.Count == count)
            {
                return refined;
            }

            classes = refined;
            count = classByKey.Count;
        }
    }

    private string GetKey(int index, int[] classes, bool comparePointersByName)
    {
        StringBuilder key = new StringBuilder(descriptions[index]);
        key.Append(Separator).Append(classes[index]);
        switch (types[index])
        {
            case PointerType { Target: NamedType { Name: not null } target } when comparePointersByName:
                key.Append(Separator).Append(GetTag(target));
                break;
            case PointerType pointer:
                AppendClass(key, pointer.Target, classes);
                break;
            case ArrayType array:
                AppendClass(key, array.Element, classes);
                break;
            case CompositeType composite:
                foreach (CompositeMember member in composite.Members)
                {
                    AppendClass(key, member.Type, classes);
                }

                break;
        }

        return key.ToString();
    }

    private void AppendClass(StringBuilder key, ModelType type, int[] classes)
    {
        key.Append(Separator).Append(classes[indices[GetDefinition(type)]]);
    }

    private void Redirect(ModelType type)
    {
        switch (type)
        {
            case PointerType pointer:
                pointer.Target = GetMerged(pointer.Target);
                break;
            case ArrayType array:
                array.Element = GetMerged(array.Element);
                break;
            case CompositeType composite:
                List<CompositeMember> members = new List<CompositeMember>(composite.Members.Count);
                foreach (CompositeMember member in composite.Members)
                {
                    members.Add(member with { Type = GetMerged(member.Type) });
                }

                composite.Members = members;
                break;
        }
    }

    // C has one name space for the tags of structs, unions and enums, but the kind is part of the type.
    private static string GetTag(NamedType type)
    {
        return type.GetType().Name + Separator + type.Name;
    }

    // Everything that distinguishes a type except the types it refers to.
    private static string Describe(ModelType type)
    {
        StringBuilder text = new StringBuilder(type.GetType().Name);
        switch (type)
        {
            case BaseType baseType:
                Append(text, $"{baseType.Name}{Separator}{baseType.Encoding}{Separator}{baseType.Size}");
                break;
            case OpaqueType opaque:
                Append(text, $"{opaque.Description}{Separator}{opaque.Size}");
                break;
            case PointerType pointer:
                Append(text, $"{pointer.Size}{Separator}{pointer.IsTargetConst}");
                break;
            case ArrayType array:
                Append(text, $"{string.Join(',', array.Dimensions)}");
                break;
            case EnumType enumType:
                AppendNamed(text, enumType);
                Append(text, $"{enumType.IsSigned}");
                foreach (Enumerator enumerator in enumType.Enumerators)
                {
                    Append(text, $"{enumerator.Name}={enumerator.Value}");
                }

                break;
            case CompositeType composite:
                AppendNamed(text, composite);
                foreach (CompositeMember member in composite.Members)
                {
                    Append(text, $"{member.Name}@{member.Offset}:{member.BitField}:{member.IsConst}");
                }

                break;
        }

        return text.ToString();
    }

    private static void AppendNamed(StringBuilder text, NamedType type)
    {
        Append(text, $"{type.Name}{Separator}{type.Size}{Separator}{type.IsIncomplete}");
    }

    private static void Append(StringBuilder text, System.FormattableString part)
    {
        text.Append(Separator).Append(part.ToString(CultureInfo.InvariantCulture));
    }
}
