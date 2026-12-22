using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ElfTools.Dwarf;

namespace DwarfLink.Model;

/// <summary>Writes types as in the C sources, with the typedef names and qualifiers that <see cref="TypeBuilder"/> skips.</summary>
internal static class TypeSpelling
{
    /// <summary>Writes the type of a variable, member or parameter.</summary>
    /// <param name="user">The entry with the <c>DW_AT_type</c> attribute.</param>
    /// <returns>The type, for example <c>const uint8_t[4]</c> or <c>void (*)(int)</c>.</returns>
    internal static string Write(DebugInfoEntry user)
    {
        return Write(GetNext(user), string.Empty);
    }

    // C writes types around the declarator, so it grows from the inside: "*", "(*)[4]", "int (*)[4]".
    private static string Write(DebugInfoEntry? die, string declarator)
    {
        List<string> words = new List<string>();
        while (GetQualifier(die) is string word)
        {
            if (!words.Contains(word))
            {
                words.Add(word);
            }

            die = GetNext(die);
        }

        string qualifiers = string.Concat(words.Select(word => word + " "));
        switch (die?.Tag)
        {
            case DwarfTag.PointerType:
                string pointer = ("*" + qualifiers + declarator).TrimEnd();
                DebugInfoEntry? target = GetNext(die);
                bool needsParentheses = SkipQualifiers(target)?.Tag is DwarfTag.ArrayType or DwarfTag.SubroutineType;
                return Write(target, needsParentheses ? $"({pointer})" : pointer);

            case DwarfTag.ArrayType:
                IEnumerable<string> dimensions = TypeBuilder.ReadDimensions(die).Select(length => length == 0 ? "[]" : string.Create(CultureInfo.InvariantCulture, $"[{length}]"));
                string array = Write(GetNext(die), declarator + string.Concat(dimensions));

                // The const of an array is on the elements, around the array, or both.
                return array.StartsWith(qualifiers, System.StringComparison.Ordinal) ? array : qualifiers + array;

            case DwarfTag.SubroutineType:
                return Write(GetNext(die), $"{declarator}({WriteParameters(die)})");

            default:
                string? keyword = die?.Tag switch
                {
                    DwarfTag.StructureType => "struct",
                    DwarfTag.ClassType => "class",
                    DwarfTag.UnionType => "union",
                    DwarfTag.EnumerationType => "enum",
                    _ => null,
                };
                string name = string.Join(' ', new[] { keyword, die is null ? "void" : die.GetName() }.OfType<string>());
                string separator = declarator.Length > 0 && declarator[0] is '*' or '(' ? " " : string.Empty;
                return qualifiers + (name.Length == 0 ? "?" : name) + separator + declarator;
        }
    }

    private static string WriteParameters(DebugInfoEntry die)
    {
        List<string> parameters = new List<string>();
        foreach (DebugInfoEntry child in die.EnumerateChildren())
        {
            if (child.Tag == DwarfTag.FormalParameter)
            {
                parameters.Add(Write(child));
            }
            else if (child.Tag == DwarfTag.UnspecifiedParameters)
            {
                parameters.Add("...");
            }
        }

        // "()" and "(void)" differ in C.
        return parameters.Count == 0 && die.HasFlag(DwarfAttributeName.Prototyped) ? "void" : string.Join(", ", parameters);
    }

    private static DebugInfoEntry? SkipQualifiers(DebugInfoEntry? die)
    {
        while (GetQualifier(die) is not null)
        {
            die = GetNext(die);
        }

        return die;
    }

    private static DebugInfoEntry? GetNext(DebugInfoEntry? die)
    {
        return die?.FindOwner(DwarfAttributeName.Type)?.GetDieFromAttribute(DwarfAttributeName.Type);
    }

    private static string? GetQualifier(DebugInfoEntry? die)
    {
        return die?.Tag switch
        {
            DwarfTag.ConstType => "const",
            DwarfTag.VolatileType => "volatile",
            DwarfTag.RestrictType => "restrict",
            DwarfTag.AtomicType => "_Atomic",
            _ => null,
        };
    }
}
