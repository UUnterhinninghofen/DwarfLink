using System;
using System.Diagnostics.CodeAnalysis;
using ElfTools.Dwarf;

namespace DwarfLink.Model;

/// <summary>Typed access to the attributes of debugging information entries.</summary>
internal static class DieExtensions
{
    // Real chains have at most three entries (inlined instance, definition, declaration); the
    // limit only ends the cycles of a damaged file.
    private const int MaximumOriginSteps = 8;

    /// <summary>Finds the entry that carries an attribute: the entry itself, or the declaration or abstract instance it completes.</summary>
    /// <param name="die">The entry to start from.</param>
    /// <param name="name">The attribute.</param>
    /// <returns>The first entry on the way that has the attribute, or <see langword="null"/>.</returns>
    /// <remarks>
    /// DWARF 5, section 2.13.2 (<c>DW_AT_specification</c>) and section 3.3.8.1 (<c>DW_AT_abstract_origin</c>): attributes
    /// of the referenced entry apply unless the referring entry has its own. The own attribute comes first, because the
    /// definition can be more precise: <c>extern int a[]; int a[5];</c>.
    /// </remarks>
    internal static DebugInfoEntry? FindOwner(this DebugInfoEntry die, DwarfAttributeName name)
    {
        DebugInfoEntry current = die;
        for (int step = 0; step < MaximumOriginSteps; step++)
        {
            if (current.Attributes.ContainsKey(name))
            {
                return current;
            }

            if (current.Attributes.ContainsKey(DwarfAttributeName.Specification))
            {
                current = current.GetDieFromAttribute(DwarfAttributeName.Specification);
            }
            else if (current.Attributes.ContainsKey(DwarfAttributeName.AbstractOrigin))
            {
                current = current.GetDieFromAttribute(DwarfAttributeName.AbstractOrigin);
            }
            else
            {
                return null;
            }
        }

        return null;
    }

    /// <summary>Reads the name of an entry, also through its declaration or abstract instance.</summary>
    /// <param name="die">The entry.</param>
    /// <returns>The name, or <see langword="null"/> if it has none.</returns>
    internal static string? GetName(this DebugInfoEntry die)
    {
        return die.FindOwner(DwarfAttributeName.Name)?.GetText(DwarfAttributeName.Name);
    }

    /// <summary>Reads a string attribute.</summary>
    /// <param name="die">The entry.</param>
    /// <param name="name">The attribute.</param>
    /// <returns>The string, or <see langword="null"/> if the attribute is missing.</returns>
    internal static string? GetText(this DebugInfoEntry die, DwarfAttributeName name)
    {
        return die.TryGetValue(name, out DwarfAttrValue? value) && value is DwarfString text ? text.Value : null;
    }

    /// <summary>Reads a constant attribute.</summary>
    /// <param name="die">The entry.</param>
    /// <param name="name">The attribute.</param>
    /// <returns>The value as stored, or <see langword="null"/> if the attribute is missing or not a constant (for example an expression).</returns>
    /// <remarks>The <c>DW_FORM_data</c> forms have no sign in DWARF; ElfTools reads them as unsigned.</remarks>
    internal static Int128? GetInteger(this DebugInfoEntry die, DwarfAttributeName name)
    {
        if (!die.TryGetValue(name, out DwarfAttrValue? value))
        {
            return null;
        }

        return value switch
        {
            DwarfUInt unsigned => unsigned.Value,
            DwarfSInt signed => signed.Value,
            _ => null,
        };
    }

    /// <summary>Reads a constant attribute that cannot be negative, for example a size.</summary>
    /// <param name="die">The entry.</param>
    /// <param name="name">The attribute.</param>
    /// <returns>The value, or <see langword="null"/> if the attribute is missing, not a constant or out of range.</returns>
    internal static ulong? GetUnsigned(this DebugInfoEntry die, DwarfAttributeName name)
    {
        Int128? value = die.GetInteger(name);
        return value >= 0 && value <= ulong.MaxValue ? (ulong)value.Value : null;
    }

    /// <summary>Reads a flag of an entry, also through its declaration or abstract instance.</summary>
    /// <param name="die">The entry.</param>
    /// <param name="name">The attribute.</param>
    /// <returns><see langword="true"/> if the flag is present and set.</returns>
    internal static bool HasFlag(this DebugInfoEntry die, DwarfAttributeName name)
    {
        return die.FindOwner(name) is DebugInfoEntry owner
            && owner.TryGetValue(name, out DwarfAttrValue? value)
            && value is DwarfFlag { Value: true };
    }

    /// <summary>Reads the value of an attribute of the entry itself.</summary>
    /// <param name="die">The entry.</param>
    /// <param name="name">The attribute.</param>
    /// <param name="value">The value.</param>
    /// <returns><see langword="true"/> if the attribute exists and has a value.</returns>
    internal static bool TryGetValue(this DebugInfoEntry die, DwarfAttributeName name, [NotNullWhen(true)] out DwarfAttrValue? value)
    {
        value = die.Attributes.TryGetValue(name, out DwarfAttributeEntry? attribute) ? attribute.Value : null;
        return value is not null;
    }
}
