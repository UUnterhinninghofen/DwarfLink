using System.Collections.Generic;
using System.Linq;
using ElfTools.Dwarf;
using ElfTools.Elf;

namespace DwarfLink.Model;

/// <summary>Reads the functions of a unit that have code in the image.</summary>
internal sealed class FunctionReader
{
    // EF_ARM_ABI_FLOAT_HARD in the flags of the ELF header: the image passes floating-point values in VFP registers.
    private const uint ArmHardFloatFlag = 0x400;

    // Null if the CPU is not supported.
    private readonly ArmCallingConvention? callingConvention;
    private readonly TypeBuilder types;
    private readonly SourceLocationReader locations;
    private readonly bool hasSymbols;
    private readonly HashSet<(string Name, ulong Address)> symbols = new HashSet<(string Name, ulong Address)>();
    private readonly Dictionary<string, ulong> globalSymbols = new Dictionary<string, ulong>();
    private readonly List<(ulong Start, ulong Size)> allocatedSections = new List<(ulong Start, ulong Size)>();

    /// <summary>Reads the symbols of the functions.</summary>
    /// <param name="elf">The ELF file.</param>
    /// <param name="types">Builds the types of parameters and results.</param>
    /// <param name="locations">The reader for source locations.</param>
    internal FunctionReader(ElfFile elf, TypeBuilder types, SourceLocationReader locations)
    {
        this.types = types;
        this.locations = locations;
        if (elf.Header.Machine == ElfMachine.Arm && elf.IsLittleEndian)
        {
            callingConvention = new ArmCallingConvention((elf.Header.Flags & ArmHardFloatFlag) != 0);
        }

        foreach (ElfSection section in elf.EnumerateSections())
        {
            if ((section.Header.Flags & SectionAttributes.Alloc) != 0)
            {
                allocatedSections.Add((section.Header.Address, section.Header.Size));
            }
        }

        if (elf.GetSectionByName(".symtab") is not SymbolTableSection table)
        {
            return;
        }

        hasSymbols = true;

        // On Arm, bit 0 of the symbol of a function says that it is Thumb code.
        ulong mask = elf.Header.Machine == ElfMachine.Arm ? ~1UL : ~0UL;
        foreach (ElfSymbol symbol in table.EnumerateSymbols())
        {
            if (symbol.Type != SymbolType.Func || symbol.SectionIndex == SpecialSectionIndex.Undef)
            {
                continue;
            }

            symbols.Add((symbol.Name, symbol.Value & mask));
            if (symbol.Binding != SymbolBinding.Local)
            {
                globalSymbols[symbol.Name] = symbol.Value & mask;
            }
        }
    }

    /// <summary>Reads the functions of a unit in the order of the debug information.</summary>
    /// <param name="unit">The unit.</param>
    /// <returns>The functions, without those that the linker removed or that exist only inlined.</returns>
    internal List<FirmwareFunction> Read(CompileUnit unit)
    {
        List<DebugInfoEntry> entries = new List<DebugInfoEntry>();
        HashSet<string> namesWithAddress = new HashSet<string>();
        foreach (DebugInfoEntry die in unit.GetTopDie().EnumerateChildren())
        {
            if (die.Tag != DwarfTag.Subprogram || die.Attributes.ContainsKey(DwarfAttributeName.Declaration) || GetLinkageName(die) is not string name)
            {
                continue;
            }

            entries.Add(die);
            if (die.Attributes.ContainsKey(DwarfAttributeName.LowPc))
            {
                namesWithAddress.Add(name);
            }
        }

        List<FirmwareFunction> functions = new List<FirmwareFunction>();
        foreach (DebugInfoEntry die in entries)
        {
            string linkageName = GetLinkageName(die)!;
            if (GetAddress(die, linkageName, namesWithAddress) is ulong address)
            {
                functions.Add(ReadFunction(die, linkageName, address));
            }
        }

        return functions;
    }

    /// <summary>Completes a function whose types have been merged with the layout of its calls.</summary>
    /// <param name="function">The function.</param>
    /// <returns>The function with a layout or an obstacle.</returns>
    /// <remarks>Only after the merge, because a unit can lack the definition of a struct that another one has.</remarks>
    internal FirmwareFunction AddLayout(FirmwareFunction function)
    {
        if (function.Obstacle != CallObstacle.None)
        {
            return function;
        }

        CallLayout? layout = callingConvention?.Place([.. function.Parameters.Select(parameter => parameter.Type)], function.ResultType);
        return function with { Layout = layout, Obstacle = layout is null ? CallObstacle.UnsupportedSignature : CallObstacle.None };
    }

    private static string? GetLinkageName(DebugInfoEntry die)
    {
        return die.FindOwner(DwarfAttributeName.LinkageName)?.GetText(DwarfAttributeName.LinkageName) ?? die.GetName();
    }

    private ulong? GetAddress(DebugInfoEntry die, string linkageName, HashSet<string> namesWithAddress)
    {
        if (die.GetUnsigned(DwarfAttributeName.LowPc) is not ulong address)
        {
            // Usually the function is inlined everywhere, or another entry has the address. But gcc -O2 also merges equal
            // functions (-fipa-icf) and describes only one of them with an address; the other one has a symbol.
            return !namesWithAddress.Contains(linkageName) && globalSymbols.TryGetValue(linkageName, out ulong symbolAddress) ? symbolAddress : null;
        }

        // Without a symbol of exactly this name, the linker removed the function, or it is a copy with changed parameters,
        // which gcc names "f.constprop.0" or "f.isra.0".
        bool exists = hasSymbols
            ? symbols.Contains((linkageName, address))
            : address != 0 && allocatedSections.Exists(section => address >= section.Start && address - section.Start < section.Size);
        return exists ? address : null;
    }

    private FirmwareFunction ReadFunction(DebugInfoEntry die, string linkageName, ulong address)
    {
        List<FunctionParameter> parameters = new List<FunctionParameter>();
        bool hasVariableArguments = false;
        foreach (DebugInfoEntry child in die.EnumerateChildren())
        {
            if (child.Tag == DwarfTag.FormalParameter)
            {
                parameters.Add(new FunctionParameter
                {
                    Name = child.GetName(),
                    Type = types.ResolveTypeOf(child, null).Type,
                    TypeName = TypeSpelling.Write(child),
                });
            }
            else if (child.Tag == DwarfTag.UnspecifiedParameters)
            {
                hasVariableArguments = true;
            }
        }

        CallObstacle obstacle = CallObstacle.None;
        if (die.GetUnsigned(DwarfAttributeName.CallingConvention) == (ulong)DwarfCallingConvention.Nocall)
        {
            obstacle = CallObstacle.ChangedConvention;
        }
        else if (die.HasFlag(DwarfAttributeName.Noreturn))
        {
            obstacle = CallObstacle.NoReturn;
        }
        else if (hasVariableArguments)
        {
            obstacle = CallObstacle.VariableArguments;
        }

        return new FirmwareFunction
        {
            Name = die.GetName() ?? linkageName,
            LinkageName = linkageName,
            Address = address,
            Parameters = parameters,
            ResultType = types.ResolveTypeOf(die, null).Type,
            ResultTypeName = TypeSpelling.Write(die),
            Obstacle = obstacle,
            Layout = null,
            IsExternal = die.HasFlag(DwarfAttributeName.External),
            Location = locations.GetLocation(die),
        };
    }
}
