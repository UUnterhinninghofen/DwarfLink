using System;
using System.Globalization;
using System.Security;
using DwarfLink.Projection;
using Scriban.Runtime;

namespace DwarfLink.Rendering;

/// <summary>The functions of DwarfLink for templates, in addition to those of Scriban. Templates call them in snake case.</summary>
internal sealed class TemplateFunctions : ScriptObject
{
    /// <summary>Writes a number in hexadecimal digits: <c>hex variable.address</c>.</summary>
    /// <param name="value">The number.</param>
    /// <returns>At least eight digits without a prefix.</returns>
    public static string Hex(ulong value)
    {
        return value.ToString("X8", CultureInfo.InvariantCulture);
    }

    /// <summary>Escapes text for XML documentation: <c>xml member.c_type</c>.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The escaped text.</returns>
    public static string Xml(string? text)
    {
        return SecurityElement.Escape(text) ?? string.Empty;
    }

    /// <summary>Converts a name: <c>convert_case name "snake"</c>.</summary>
    /// <param name="name">The name.</param>
    /// <param name="nameCase">The value of <c>case</c> in a profile.</param>
    /// <returns>The converted name.</returns>
    public static string ConvertCase(string name, string nameCase)
    {
        return NameConverter.ConvertCase(name, Enum.Parse<NameCase>(nameCase, ignoreCase: true));
    }
}
