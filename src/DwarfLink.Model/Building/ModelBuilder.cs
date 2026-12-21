using System.Collections.Generic;
using ElfTools.Dwarf;
using ElfTools.Elf;

namespace DwarfLink.Model;

/// <summary>Builds a <see cref="FirmwareModel"/> from an ELF file; implements the model rules of <c>PLAN.md</c>, section 6.</summary>
internal sealed class ModelBuilder
{
    private readonly ElfFile elf;
    private readonly TypeBuilder types;

    // The variables of the current unit, to read each only once.
    private readonly HashSet<(string Name, ulong Address)> knownVariables = new HashSet<(string Name, ulong Address)>();

    /// <summary>Initializes the builder.</summary>
    /// <param name="elf">The ELF file, which must have debug information.</param>
    internal ModelBuilder(ElfFile elf)
    {
        this.elf = elf;
        types = new TypeBuilder(elf.IsLittleEndian);
    }

    /// <summary>Reads all units.</summary>
    /// <returns>The model.</returns>
    internal FirmwareModel Build()
    {
        List<FirmwareUnit> units = new List<FirmwareUnit>();
        foreach (CompileUnit unit in elf.GetDwarfInfo().EnumerateCompileUnits())
        {
            // DWARF 5 keeps type units in the same section; they are read through references.
            if (unit.GetTopDie().Tag == DwarfTag.CompileUnit)
            {
                units.Add(ReadUnit(unit));
            }
        }

        return new FirmwareModel
        {
            IsLittleEndian = elf.IsLittleEndian,
            AddressSize = elf.ElfClass == ElfClass.Elf64 ? 8 : 4,
            Units = units,
            Types = [],
        };
    }

    private FirmwareUnit ReadUnit(CompileUnit unit)
    {
        knownVariables.Clear();
        List<Variable> variables = new List<Variable>();
        foreach (DebugInfoEntry die in unit.GetTopDie().EnumerateChildren())
        {
            if (die.Tag == DwarfTag.Variable)
            {
                AddVariable(die, variables);
            }
        }

        return new FirmwareUnit
        {
            File = GetFile(unit),
            Variables = variables,
            Functions = [],
        };
    }

    private static SourceFile GetFile(CompileUnit unit)
    {
        DebugInfoEntry top = unit.GetTopDie();
        return SourcePath.CreateFile(top.GetText(DwarfAttributeName.CompDir) ?? string.Empty, top.GetText(DwarfAttributeName.Name) ?? string.Empty);
    }

    private void AddVariable(DebugInfoEntry die, List<Variable> variables)
    {
        // Variables without a name are made by the compiler: clang describes string literals this way.
        if (VariableLocation.GetAddress(die) is not ulong address || die.GetName() is not string name)
        {
            return;
        }

        if (!knownVariables.Add((name, address)))
        {
            return;
        }

        ResolvedType resolved = types.ResolveTypeOf(die, name + "_t");
        variables.Add(new Variable
        {
            Name = name,
            Address = address,
            Type = resolved.Type,
            IsConst = resolved.IsConst,
            IsExternal = die.HasFlag(DwarfAttributeName.External),
            Location = null,
        });
    }
}
