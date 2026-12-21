using System.Collections.Generic;
using ElfTools.Dwarf;

namespace DwarfLink.Model;

/// <summary>Builds the types of a model from their debugging information entries.</summary>
/// <remarks>
/// Implements the type rules of <c>PLAN.md</c>, section 6. Every unit has its own copy of the types of a header.
/// </remarks>
internal sealed class TypeBuilder
{
    // By unit kind and offset: type units have offsets in a section of their own before DWARF 5.
    private readonly Dictionary<(bool IsTypeUnit, ulong Offset), ModelType> typesByDie = new Dictionary<(bool IsTypeUnit, ulong Offset), ModelType>();

    /// <summary>Follows the type of a variable, member, element or target through typedefs and qualifiers.</summary>
    /// <param name="user">The entry with the <c>DW_AT_type</c> attribute.</param>
    /// <returns>The type; <see cref="VoidType"/> if the chain ends without one.</returns>
    internal ResolvedType ResolveTypeOf(DebugInfoEntry user)
    {
        bool isConst = false;
        DebugInfoEntry? die = GetNext(user);
        while (die is not null)
        {
            switch (die.Tag)
            {
                case DwarfTag.ConstType:
                    isConst = true;
                    break;
                case DwarfTag.Typedef:
                case DwarfTag.VolatileType:
                case DwarfTag.RestrictType:
                case DwarfTag.AtomicType:
                    break;
                default:
                    ModelType type = GetOrBuild(die);
                    return new ResolvedType(type, isConst);
            }

            die = GetNext(die);
        }

        return new ResolvedType(VoidType.Instance, isConst);
    }

    private static DebugInfoEntry? GetNext(DebugInfoEntry die)
    {
        return die.FindOwner(DwarfAttributeName.Type)?.GetDieFromAttribute(DwarfAttributeName.Type);
    }

    private ModelType GetOrBuild(DebugInfoEntry die)
    {
        (bool IsTypeUnit, ulong Offset) key = (die.Unit is TypeUnit, die.Offset);
        if (typesByDie.TryGetValue(key, out ModelType? type))
        {
            return type;
        }

        type = die.Tag switch
        {
            DwarfTag.BaseType => new BaseType(die.GetName() ?? string.Empty, ReadEncoding(die), GetSize(die)),
            _ => new OpaqueType(die.Tag?.ToString() ?? string.Empty, GetSize(die)),
        };

        typesByDie.Add(key, type);
        return type;
    }

    private static ulong? GetSize(DebugInfoEntry die)
    {
        return die.GetUnsigned(DwarfAttributeName.ByteSize);
    }

    private static BaseTypeEncoding ReadEncoding(DebugInfoEntry die)
    {
        return (DwarfBaseTypeEncoding?)die.GetUnsigned(DwarfAttributeName.Encoding) switch
        {
            DwarfBaseTypeEncoding.Address => BaseTypeEncoding.Address,
            DwarfBaseTypeEncoding.Boolean => BaseTypeEncoding.Boolean,
            DwarfBaseTypeEncoding.BinaryFloat => BaseTypeEncoding.FloatingPoint,
            DwarfBaseTypeEncoding.SignedInteger => BaseTypeEncoding.SignedInteger,
            DwarfBaseTypeEncoding.SignedChar => BaseTypeEncoding.SignedCharacter,
            DwarfBaseTypeEncoding.UnsignedInteger => BaseTypeEncoding.UnsignedInteger,
            DwarfBaseTypeEncoding.UnsignedChar => BaseTypeEncoding.UnsignedCharacter,
            DwarfBaseTypeEncoding.Utf => BaseTypeEncoding.Utf,
            _ => BaseTypeEncoding.Other,
        };
    }
}
