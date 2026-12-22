using System;
using System.Collections.Generic;
using System.Linq;

namespace DwarfLink.Model;

/// <summary>The calling convention of 32-bit Arm, little endian (AAPCS32, "Procedure Call Standard for the Arm Architecture").</summary>
/// <remarks>The rules are checked against the prototype (<c>tools/prototype/calls.py</c>), which is tested with code of clang and gcc.</remarks>
internal sealed class ArmCallingConvention
{
    private const int CoreRegisters = 4;
    private const int FloatRegisters = 16;
    private const int RegisterSize = 4;
    private const int CoreSize = CoreRegisters * RegisterSize;
    private const int StackAlignment = 8;

    private readonly bool usesFloatRegisters;

    /// <summary>Initializes the convention.</summary>
    /// <param name="usesFloatRegisters">Whether floating-point values are passed in VFP registers ("hard float").</param>
    internal ArmCallingConvention(bool usesFloatRegisters)
    {
        this.usesFloatRegisters = usesFloatRegisters;
    }

    /// <summary>Places the arguments and the result of a function.</summary>
    /// <param name="parameters">The types of the parameters.</param>
    /// <param name="result">The type of the result, or <see cref="VoidType"/>.</param>
    /// <returns>The layout, or <see langword="null"/> if there is no rule for one of the types.</returns>
    internal CallLayout? Place(IReadOnlyList<ModelType> parameters, ModelType result)
    {
        if ((result is not VoidType && !IsSupported(result)) || !parameters.All(IsSupported))
        {
            return null;
        }

        FramePart? resultPart = null;
        bool returnsThroughMemory = false;
        if (result is not VoidType)
        {
            int size = GetSize(result);
            if (usesFloatRegisters && GetHomogeneous(result) is not null)
            {
                resultPart = new FramePart(CoreSize, size);
            }
            else if (result is CompositeType && size > RegisterSize)
            {
                returnsThroughMemory = true;
            }
            else
            {
                resultPart = new FramePart(0, size);
            }
        }

        // Section 6.4 of AAPCS32: "next core register number" (here in registers), "next stacked argument address" (here
        // from the start of the stack arguments) and the VFP registers that are free.
        int stackOffset = CoreSize + (usesFloatRegisters ? FloatRegisters * RegisterSize : 0);
        int core = returnsThroughMemory ? 1 : 0;
        int stack = 0;
        bool[] isTaken = new bool[FloatRegisters];
        List<IReadOnlyList<FramePart>> arguments = new List<IReadOnlyList<FramePart>>();
        foreach (ModelType type in parameters)
        {
            int size = GetSize(type);
            int alignment = GetAlignment(type) >= 8 ? 8 : RegisterSize;
            if (usesFloatRegisters && GetHomogeneous(type) is (int elementSize, int count))
            {
                if (TakeFloatRegisters(isTaken, elementSize / RegisterSize, count) is int first)
                {
                    arguments.Add([new FramePart(CoreSize + (first * RegisterSize), size)]);
                    continue;
                }

                // Once such an argument is on the stack, the remaining registers stay unused.
                Array.Fill(isTaken, true);
            }
            else
            {
                if (alignment == 8)
                {
                    core = Align(core, 2);
                }

                int registers = Align(size, RegisterSize) / RegisterSize;
                if (core + registers <= CoreRegisters)
                {
                    arguments.Add([new FramePart(core * RegisterSize, size)]);
                    core += registers;
                    continue;
                }

                if (core < CoreRegisters && stack == 0)
                {
                    int inRegisters = (CoreRegisters - core) * RegisterSize;
                    arguments.Add([new FramePart(core * RegisterSize, inRegisters), new FramePart(stackOffset, size - inRegisters)]);
                    core = CoreRegisters;
                    stack = Align(size - inRegisters, RegisterSize);
                    continue;
                }

                core = CoreRegisters;
            }

            stack = Align(stack, alignment);
            arguments.Add([new FramePart(stackOffset + stack, size)]);
            stack += Align(size, RegisterSize);
        }

        return new CallLayout
        {
            Arguments = arguments,
            Result = resultPart,
            ReturnsThroughMemory = returnsThroughMemory,
            StackOffset = stackOffset,
            StackSize = Align(stack, StackAlignment),
        };
    }

    // Finds consecutive free registers; a gap that the alignment of a double left is filled by a later float.
    private static int? TakeFloatRegisters(bool[] isTaken, int registersPerElement, int count)
    {
        int length = registersPerElement * count;
        for (int first = 0; first + length <= FloatRegisters; first += registersPerElement)
        {
            if (!isTaken.AsSpan(first, length).Contains(true))
            {
                isTaken.AsSpan(first, length).Fill(true);
                return first;
            }
        }

        return null;
    }

    // Complete types with a defined way to pass them. Not supported are complex and half-precision numbers, 128-bit
    // integers and empty structs, which C does not have.
    private static bool IsSupported(ModelType type)
    {
        return type switch
        {
            BaseType { Encoding: BaseTypeEncoding.FloatingPoint } => type.Size is 4 or 8,
            BaseType { Encoding: BaseTypeEncoding.Other or BaseTypeEncoding.Address } => false,
            BaseType or EnumType or PointerType => type.Size is 1 or 2 or 4 or 8,
            ArrayType array => array.Dimensions.All(length => length > 0) && IsSupported(array.Element),
            CompositeType { IsIncomplete: false, Size: > 0 and <= int.MaxValue, Members.Count: > 0 } composite => composite.Members.All(member => IsSupported(member.Type)),
            _ => false,
        };
    }

    private static int GetSize(ModelType type)
    {
        return type is ArrayType array ? checked(GetLength(array) * GetSize(array.Element)) : checked((int)type.Size!.Value);
    }

    private static int GetLength(ArrayType array)
    {
        return array.Dimensions.Aggregate(1, (length, dimension) => checked(length * (int)dimension));
    }

    // The debug information does not mention "packed". It shows in a member or a size that is not aligned.
    private static int GetAlignment(ModelType type)
    {
        switch (type)
        {
            case ArrayType array:
                return GetAlignment(array.Element);
            case CompositeType composite:
                int alignment = composite.Members.Max(member => GetAlignment(member.Type));
                bool isPacked = GetSize(composite) % alignment != 0
                    || composite.Members.Any(member => member.BitField is null && member.Offset % (ulong)GetAlignment(member.Type) != 0);
                return isPacked ? 1 : alignment;
            default:
                return GetSize(type);
        }
    }

    // A "homogeneous aggregate" is a type of one to four floating-point values of one size; also a single value.
    private static (int ElementSize, int Count)? GetHomogeneous(ModelType type)
    {
        return CountFloats(type) is (int elementSize, int count) && count is >= 1 and <= 4 && elementSize * count == GetSize(type)
            ? (elementSize, count)
            : null;
    }

    private static (int ElementSize, int Count)? CountFloats(ModelType type)
    {
        switch (type)
        {
            case BaseType { Encoding: BaseTypeEncoding.FloatingPoint }:
                return (GetSize(type), 1);
            case ArrayType array when CountFloats(array.Element) is (int elementSize, int count):
                return (elementSize, count * GetLength(array));
            case CompositeType composite:
                int commonSize = 0;
                int total = 0;
                foreach (CompositeMember member in composite.Members)
                {
                    if (member.BitField is not null
                        || CountFloats(member.Type) is not (int memberSize, int memberCount)
                        || (commonSize != 0 && memberSize != commonSize))
                    {
                        return null;
                    }

                    commonSize = memberSize;
                    total = composite is UnionType ? Math.Max(total, memberCount) : total + memberCount;
                }

                return (commonSize, total);
            default:
                return null;
        }
    }

    private static int Align(int value, int alignment)
    {
        return (value + alignment - 1) / alignment * alignment;
    }
}
