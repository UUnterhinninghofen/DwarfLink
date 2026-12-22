using System.Collections.Generic;
using System.Linq;
using ElfTools.Elf;
using Xunit;

namespace DwarfLink.Model.Tests;

/// <summary>Compares the models with the symbol tables, which the linker writes independently of the debug information.</summary>
public sealed class SymbolTableTests
{
    /// <summary>Every data symbol of the ELF file is a variable of the model with the same address and size, and the other way round.</summary>
    /// <param name="name">The name of the ELF file.</param>
    [Theory]
    [MemberData(nameof(TestFirmware.GetNames), MemberType = typeof(TestFirmware))]
    public void VariablesEqualDataSymbols(string name)
    {
        using ElfFile elf = ElfFile.Open(TestFirmware.GetPath(name + ".elf"));
        SymbolTableSection table = Assert.IsType<SymbolTableSection>(elf.GetSectionByName(".symtab"));
        SortedSet<string> expected = new SortedSet<string>();
        foreach (ElfSymbol symbol in table.EnumerateSymbols())
        {
            if (symbol.Type == SymbolType.DataObject)
            {
                // Compilers append a number to static locals (gcc) or prepend the function (clang).
                string symbolName = symbol.Name.Split('.').First(part => part.Length > 0 && !functionNames.Contains(part));
                expected.Add($"{symbolName} at 0x{symbol.Value:x}, {symbol.Size} bytes");
            }
        }

        FirmwareModel model = TestFirmware.Load(name);
        IEnumerable<Variable> variables = model.Units.SelectMany(unit => unit.Variables.Concat(unit.Functions.SelectMany(function => function.StaticLocals)));
        if (name == "removed_x64_dwarf4")
        {
            // Linked with --discard-all, so the symbol table only has external variables.
            variables = variables.Where(variable => variable.IsExternal);
        }

        SortedSet<string> actual = new SortedSet<string>(variables.Select(variable => $"{variable.Name} at 0x{variable.Address:x}, {variable.Type.Size} bytes"));

        Assert.Equal(expected, actual);
    }

    private static readonly HashSet<string> functionNames = new HashSet<string> { "main", "use", "count_up", "_start" };
}
