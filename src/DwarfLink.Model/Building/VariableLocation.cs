using System.Collections.Generic;
using ElfTools.Dwarf;

namespace DwarfLink.Model;

/// <summary>Decodes the location of variables.</summary>
internal static class VariableLocation
{
    /// <summary>Reads the fixed address of a variable.</summary>
    /// <param name="die">The <c>DW_TAG_variable</c> entry.</param>
    /// <returns>The address, or <see langword="null"/> if the variable has none: declarations, registers, stack and thread-local variables, location lists.</returns>
    /// <remarks>
    /// Accepted is only an expression of a single address operation (DWARF 5, section 2.5.1.1): <c>DW_OP_addr</c>, or
    /// <c>DW_OP_addrx</c> and <c>DW_OP_GNU_addr_index</c> with an index into <c>.debug_addr</c>, which clang writes for
    /// DWARF 5.
    /// </remarks>
    internal static ulong? GetAddress(DebugInfoEntry die)
    {
        if (!die.TryGetValue(DwarfAttributeName.Location, out DwarfAttrValue? value) || value is not DwarfBlock block || block.Data.IsEmpty)
        {
            return null;
        }

        // Checked before parsing, because the parser throws for opcodes it does not know.
        DwarfExpressionOpcode first = (DwarfExpressionOpcode)block.Data.Span[0];
        if (first is not (DwarfExpressionOpcode.Addr or DwarfExpressionOpcode.Addrx or DwarfExpressionOpcode.GnuAddrIndex))
        {
            return null;
        }

        IReadOnlyList<DwarfExpressionOperation> operations = new DwarfExpressionParser(die.Unit.Encoding).Parse(block.Data);
        if (operations.Count != 1 || operations[0].Arguments[0] is not DwarfUnsignedOperand operand)
        {
            return null;
        }

        return first == DwarfExpressionOpcode.Addr ? operand.Value : die.DwarfInfo.GetAddress(die.Unit, operand.Value);
    }
}
