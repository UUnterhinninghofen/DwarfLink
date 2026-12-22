using System.Collections.Generic;
using ElfTools.Dwarf;
using ElfTools.Elf;

namespace DwarfLink.Model;

/// <summary>Recognizes variables that the linker removed from the image (<c>--gc-sections</c>).</summary>
/// <remarks>
/// The debug information still describes them, with a meaningless address: linkers replace it with 0. The address alone
/// does not decide, because a target can have memory at address 0. The symbol table, in contrast, only has what remains.
/// </remarks>
internal sealed class RemovedVariableFilter
{
    // Null if the file has no symbol table.
    private readonly HashSet<(string Name, ulong Address)>? symbols;
    private readonly List<(ulong Start, ulong Size)> allocatedSections = new List<(ulong Start, ulong Size)>();

    /// <summary>Reads the symbol table and the allocated sections.</summary>
    /// <param name="elf">The ELF file.</param>
    internal RemovedVariableFilter(ElfFile elf)
    {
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

        symbols = new HashSet<(string Name, ulong Address)>();
        foreach (ElfSymbol symbol in table.EnumerateSymbols())
        {
            if (symbol.SectionIndex == SpecialSectionIndex.Undef)
            {
                continue;
            }

            // Compilers append a number to static locals (gcc: "local.0") or prepend the function (clang: "main.local").
            symbols.Add((symbol.Name, symbol.Value));
            foreach (string part in symbol.Name.Split('.'))
            {
                symbols.Add((part, symbol.Value));
            }
        }
    }

    /// <summary>Decides whether the linker removed a variable.</summary>
    /// <param name="die">The entry of the variable.</param>
    /// <param name="name">The C name.</param>
    /// <param name="address">The address in the debug information.</param>
    /// <param name="isExternal">Whether other units can refer to the variable.</param>
    /// <returns><see langword="true"/> if the variable has no memory in the image.</returns>
    internal bool IsRemoved(DebugInfoEntry die, string name, ulong address, bool isExternal)
    {
        if (symbols is null)
        {
            return !IsAllocated(address);
        }

        // The linkage name differs from the C name for "int x asm("y")" and in C++.
        if (symbols.Contains((name, address))
            || (die.FindOwner(DwarfAttributeName.LinkageName)?.GetText(DwarfAttributeName.LinkageName) is string linkageName
                && symbols.Contains((linkageName, address))))
        {
            return false;
        }

        // The linker option --discard-all drops the symbols of variables that are not external.
        // Such a variable is kept if it has a plausible address.
        return isExternal || address == 0 || !IsAllocated(address);
    }

    private bool IsAllocated(ulong address)
    {
        return allocatedSections.Exists(section => address >= section.Start && address - section.Start < section.Size);
    }
}
