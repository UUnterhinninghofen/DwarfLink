using System;
using System.Collections.Generic;
using ElfTools.Dwarf;

namespace DwarfLink.Model;

/// <summary>Builds the types of a model from their debugging information entries.</summary>
/// <remarks>
/// Implements the type rules of <c>PLAN.md</c>, section 6. Every unit has its own copy of the types of a header;
/// <see cref="TypeMerger"/> merges them afterwards.
/// </remarks>
internal sealed class TypeBuilder
{
    private readonly bool isLittleEndian;
    private readonly SourceLocationReader locations;

    // By unit kind and offset: type units have offsets in a section of their own before DWARF 5.
    private readonly Dictionary<(bool IsTypeUnit, ulong Offset), ModelType> typesByDie = new Dictionary<(bool IsTypeUnit, ulong Offset), ModelType>();

    // Compilers put the const of "const T a[n]" on the elements (clang) or around the array (gcc).
    // It is reported in the second way, so the arrays with const elements are remembered.
    private readonly HashSet<ModelType> arraysOfConst = new HashSet<ModelType>();

    /// <summary>Initializes the builder.</summary>
    /// <param name="isLittleEndian">The byte order of the target.</param>
    /// <param name="locations">The reader for source locations.</param>
    internal TypeBuilder(bool isLittleEndian, SourceLocationReader locations)
    {
        this.isLittleEndian = isLittleEndian;
        this.locations = locations;
    }

    /// <summary>All types built so far.</summary>
    internal IReadOnlyCollection<ModelType> Types => typesByDie.Values;

    /// <summary>Follows the type of a variable, member, element or target through typedefs and qualifiers.</summary>
    /// <param name="user">The entry with the <c>DW_AT_type</c> attribute.</param>
    /// <param name="nameHint">The name for an anonymous type that no typedef names.</param>
    /// <returns>The type; <see cref="VoidType"/> if the chain ends without one.</returns>
    internal ResolvedType ResolveTypeOf(DebugInfoEntry user, string? nameHint)
    {
        bool isConst = false;
        string? typedefName = null;
        DebugInfoEntry? die = GetNext(user);
        while (die is not null)
        {
            switch (die.Tag)
            {
                case DwarfTag.Typedef:
                    typedefName ??= die.GetName();
                    break;
                case DwarfTag.ConstType:
                    isConst = true;
                    break;
                case DwarfTag.VolatileType:
                case DwarfTag.RestrictType:
                case DwarfTag.AtomicType:
                    break;
                default:
                    ModelType type = GetOrBuild(die, typedefName ?? nameHint);
                    return new ResolvedType(type, isConst || arraysOfConst.Contains(type));
            }

            die = GetNext(die);
        }

        return new ResolvedType(VoidType.Instance, isConst);
    }

    private static DebugInfoEntry? GetNext(DebugInfoEntry die)
    {
        return die.FindOwner(DwarfAttributeName.Type)?.GetDieFromAttribute(DwarfAttributeName.Type);
    }

    private ModelType GetOrBuild(DebugInfoEntry die, string? nameHint)
    {
        (bool IsTypeUnit, ulong Offset) key = (die.Unit is TypeUnit, die.Offset);
        if (typesByDie.TryGetValue(key, out ModelType? type))
        {
            return type;
        }

        if (die.Tag is DwarfTag.StructureType or DwarfTag.UnionType or DwarfTag.ClassType)
        {
            // Registered before its members are read: a member can point back to the type.
            CompositeType composite = CreateComposite(die, nameHint);
            typesByDie.Add(key, composite);
            composite.Members = ReadMembers(die, composite.Name);
            return composite;
        }

        type = die.Tag switch
        {
            DwarfTag.BaseType => new BaseType(die.GetName() ?? string.Empty, ReadEncoding(die), GetSize(die)),
            DwarfTag.EnumerationType => BuildEnum(die, nameHint),
            DwarfTag.ArrayType => BuildArray(die, nameHint),
            DwarfTag.PointerType => BuildPointer(die, nameHint),
            DwarfTag.SubroutineType => FunctionType.Instance,
            _ => new OpaqueType(die.Tag?.ToString() ?? string.Empty, GetSize(die)),
        };

        // A pointer inside a struct can lead back to the same pointer entry, which is then
        // registered already; the first object stays the one in use.
        return typesByDie.TryAdd(key, type) ? type : typesByDie[key];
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

    private CompositeType CreateComposite(DebugInfoEntry die, string? nameHint)
    {
        string? name = die.GetName() ?? nameHint;
        bool isIncomplete = die.HasFlag(DwarfAttributeName.Declaration);
        SourceLocation? location = locations.GetLocation(die);
        return die.Tag == DwarfTag.UnionType
            ? new UnionType(name, GetSize(die), isIncomplete, location)
            : new StructType(name, GetSize(die), isIncomplete, location);
    }

    private List<CompositeMember> ReadMembers(DebugInfoEntry die, string? parentName)
    {
        List<CompositeMember> members = new List<CompositeMember>();
        foreach (DebugInfoEntry child in die.EnumerateChildren())
        {
            if (child.Tag == DwarfTag.Member)
            {
                members.Add(ReadMember(child, parentName));
            }
        }

        return members;
    }

    private CompositeMember ReadMember(DebugInfoEntry die, string? parentName)
    {
        string? name = die.GetName();
        ResolvedType resolved = ResolveTypeOf(die, (parentName ?? "anon") + "_" + (name ?? "anon"));
        ulong offset = ReadMemberOffset(die);
        BitField? bitField = null;
        if (die.GetUnsigned(DwarfAttributeName.BitSize) is ulong bitSize)
        {
            if (die.GetUnsigned(DwarfAttributeName.DataBitOffset) is ulong dataBitOffset)
            {
                (ulong byteOffset, bitField) = BitFieldLayout.FromDataBitOffset(dataBitOffset, (int)bitSize, isLittleEndian);
                offset += byteOffset;
            }
            else
            {
                ulong storageSize = GetSize(die) ?? resolved.Type.Size ?? throw new ModelException($"The bit field '{parentName}.{name}' has no storage size.");
                bitField = BitFieldLayout.FromBitOffset((int)(die.GetInteger(DwarfAttributeName.BitOffset) ?? 0), (int)bitSize, (int)storageSize);
            }
        }

        return new CompositeMember
        {
            Name = name,
            Type = resolved.Type,
            TypeName = TypeSpelling.Write(die),
            IsConst = resolved.IsConst,
            Offset = offset,
            BitField = bitField,
            Location = locations.GetLocation(die),
        };
    }

    // DWARF 5, section 5.7.6. Missing for union members, where it is 0.
    private static ulong ReadMemberOffset(DebugInfoEntry die)
    {
        if (die.TryGetValue(DwarfAttributeName.DataMemberLocation, out DwarfAttrValue? value) && value is DwarfBlock block)
        {
            // DWARF 2 describes the offset as an expression that is applied to the address of the struct.
            IReadOnlyList<DwarfExpressionOperation> operations = new DwarfExpressionParser(die.Unit.Encoding).Parse(block.Data);
            return operations is [{ Opcode: DwarfExpressionOpcode.PlusUconst, Arguments: [DwarfUnsignedOperand operand] }] ? operand.Value : 0;
        }

        return die.GetUnsigned(DwarfAttributeName.DataMemberLocation) ?? 0;
    }

    private EnumType BuildEnum(DebugInfoEntry die, string? nameHint)
    {
        ModelType underlying = ResolveTypeOf(die, null).Type;
        bool isSigned = underlying is BaseType { Encoding: BaseTypeEncoding.SignedInteger or BaseTypeEncoding.SignedCharacter };
        ulong? size = GetSize(die) ?? underlying.Size;
        List<Enumerator> enumerators = new List<Enumerator>();
        foreach (DebugInfoEntry child in die.EnumerateChildren())
        {
            if (child.Tag != DwarfTag.Enumerator || child.GetInteger(DwarfAttributeName.ConstValue) is not Int128 value)
            {
                continue;
            }

            // The DW_FORM_data forms have no sign. A value beyond the signed range of the enum was
            // negative. A smaller one is not: gcc stores 40000 of a 4-byte enum as DW_FORM_data2.
            if (isSigned && size is > 0 and <= 8 && value >= Int128.One << (((int)size.Value * 8) - 1))
            {
                value -= Int128.One << ((int)size.Value * 8);
            }

            // Without DW_AT_type (DWARF 2) only a negative value shows that the enum is signed.
            isSigned |= value < 0;
            enumerators.Add(new Enumerator(child.GetName() ?? string.Empty, value));
        }

        string? name = die.GetName() ?? nameHint;
        return new EnumType(name, size, isSigned, enumerators, die.HasFlag(DwarfAttributeName.Declaration), locations.GetLocation(die));
    }

    private ArrayType BuildArray(DebugInfoEntry die, string? nameHint)
    {
        ResolvedType element = ResolveTypeOf(die, nameHint);
        List<ulong> dimensions = ReadDimensions(die);

        // An array of a typedef for an array: clang nests the two, gcc joins them.
        ModelType elementType = element.Type;
        if (elementType is ArrayType inner)
        {
            dimensions.AddRange(inner.Dimensions);
            elementType = inner.Element;
        }

        ArrayType array = new ArrayType(elementType, dimensions);
        if (element.IsConst)
        {
            arraysOfConst.Add(array);
        }

        return array;
    }

    /// <summary>Reads the dimensions of an array.</summary>
    /// <param name="die">The <c>DW_TAG_array_type</c> entry.</param>
    /// <returns>The number of elements per dimension, 0 for an open one.</returns>
    internal static List<ulong> ReadDimensions(DebugInfoEntry die)
    {
        List<ulong> dimensions = new List<ulong>();
        foreach (DebugInfoEntry child in die.EnumerateChildren())
        {
            if (child.Tag == DwarfTag.SubrangeType)
            {
                dimensions.Add(ReadDimension(child));
            }
        }

        return dimensions;
    }

    // DWARF 5, section 5.13: a count or an upper bound; neither for a flexible array member.
    private static ulong ReadDimension(DebugInfoEntry die)
    {
        if (die.GetUnsigned(DwarfAttributeName.Count) is ulong count)
        {
            return count;
        }

        if (die.GetInteger(DwarfAttributeName.UpperBound) is not Int128 upperBound)
        {
            return 0;
        }

        Int128 length = upperBound - (die.GetInteger(DwarfAttributeName.LowerBound) ?? 0) + 1;
        return length > 0 && length <= ulong.MaxValue ? (ulong)length : 0;
    }

    private PointerType BuildPointer(DebugInfoEntry die, string? nameHint)
    {
        ResolvedType target = ResolveTypeOf(die, nameHint);
        return new PointerType(target.Type, target.IsConst, GetSize(die) ?? die.Unit.Header.AddressSize);
    }
}
