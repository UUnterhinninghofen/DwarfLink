using System.Collections.Generic;
using System.Linq;
using ElfTools.Elf;
using Xunit;

namespace DwarfLink.Model.Tests;

/// <summary>Compares the models with the symbol tables, which the linker writes independently of the debug information.</summary>
public sealed class SymbolTableTests
{
    /// <summary>The variables that other units can refer to are the global data symbols of the ELF file, with the same address and size.</summary>
    /// <param name="name">The name of the ELF file.</param>
    [Theory]
    [MemberData(nameof(TestFirmware.GetNames), MemberType = typeof(TestFirmware))]
    public void ExternalVariablesEqualGlobalSymbols(string name)
    {
        using ElfFile elf = ElfFile.Open(TestFirmware.GetPath(name + ".elf"));
        SymbolTableSection table = Assert.IsType<SymbolTableSection>(elf.GetSectionByName(".symtab"));
        IEnumerable<string> expected = table.EnumerateSymbols()
            .Where(symbol => symbol.Type == SymbolType.DataObject && symbol.Binding == SymbolBinding.Global)
            .Select(symbol => $"{symbol.Name} at 0x{symbol.Value:x}, {symbol.Size} bytes");

        FirmwareModel model = TestFirmware.Load(name);
        IEnumerable<string> actual = model.Units.SelectMany(unit => unit.Variables)
            .Where(variable => variable.IsExternal)
            .Select(variable => $"{variable.Name} at 0x{variable.Address:x}, {variable.Type.Size} bytes");

        Assert.Equal(expected.Order(), actual.Order());
    }
}
