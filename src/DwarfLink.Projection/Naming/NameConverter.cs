using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace DwarfLink.Projection;

/// <summary>Converts C names. The result is not yet a valid or unique name of the target language.</summary>
public static class NameConverter
{
    /// <summary>Applies all steps of a rule.</summary>
    /// <param name="name">The C name.</param>
    /// <param name="rule">The rule.</param>
    /// <returns>The converted name.</returns>
    public static string Convert(string name, NamingRule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        return rule.Prefix + ConvertWithoutAffixes(name, rule) + rule.Suffix;
    }

    /// <summary>Applies the steps of a rule except <see cref="NamingRule.Prefix"/> and <see cref="NamingRule.Suffix"/>.</summary>
    /// <param name="name">The C name.</param>
    /// <param name="rule">The rule.</param>
    /// <returns>The converted name.</returns>
    public static string ConvertWithoutAffixes(string name, NamingRule rule)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(rule);

        // A name is never removed as a whole: the type "_t" stays "_t".
        string stripped = name;
        if (rule.StripPrefix.FirstOrDefault(prefix => stripped.Length > prefix.Length && stripped.StartsWith(prefix, StringComparison.Ordinal)) is string first)
        {
            stripped = stripped[first.Length..];
        }

        if (rule.StripSuffix.FirstOrDefault(suffix => stripped.Length > suffix.Length && stripped.EndsWith(suffix, StringComparison.Ordinal)) is string last)
        {
            stripped = stripped[..^last.Length];
        }

        return ConvertCase(stripped, rule.Case);
    }

    /// <summary>Joins the words of a name in another way.</summary>
    /// <param name="name">The name.</param>
    /// <param name="nameCase">How to join them.</param>
    /// <returns>The converted name, or <paramref name="name"/> if it has no letters and digits.</returns>
    public static string ConvertCase(string name, NameCase nameCase)
    {
        ArgumentNullException.ThrowIfNull(name);
        List<string> words = SplitWords(name);
        if (nameCase == NameCase.Keep || words.Count == 0)
        {
            return name;
        }

        return nameCase switch
        {
            NameCase.Pascal => JoinCapitalized(words),
            NameCase.Camel => words[0].ToLowerInvariant() + JoinCapitalized(words)[words[0].Length..],
            NameCase.Snake => string.Join('_', words.Select(word => word.ToLowerInvariant())),
            NameCase.UpperSnake => string.Join('_', words.Select(word => word.ToUpperInvariant())),
            _ => throw new ArgumentOutOfRangeException(nameof(nameCase)),
        };
    }

    /// <summary>Splits a name into its words.</summary>
    /// <param name="name">The name.</param>
    /// <returns>The words in their original case.</returns>
    /// <remarks>
    /// A word ends at each character that is not a letter or digit, and before an upper-case letter that follows a
    /// lower-case letter or a digit or starts a word after an abbreviation: <c>PIDController2Gain</c> is PID,
    /// Controller2, Gain. Digits stay with the word before them: <c>i2c_bus</c> is i2c, bus.
    /// </remarks>
    public static List<string> SplitWords(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        List<string> words = new List<string>();
        StringBuilder word = new StringBuilder();
        for (int i = 0; i < name.Length; i++)
        {
            char character = name[i];
            bool startsWord = char.IsAsciiLetterUpper(character)
                && word.Length > 0
                && (!char.IsAsciiLetterUpper(name[i - 1]) || (i + 1 < name.Length && char.IsAsciiLetterLower(name[i + 1])));
            if ((startsWord || !char.IsAsciiLetterOrDigit(character)) && word.Length > 0)
            {
                words.Add(word.ToString());
                word.Clear();
            }

            if (char.IsAsciiLetterOrDigit(character))
            {
                word.Append(character);
            }
        }

        if (word.Length > 0)
        {
            words.Add(word.ToString());
        }

        return words;
    }

    private static string JoinCapitalized(List<string> words)
    {
        StringBuilder name = new StringBuilder();
        foreach (string word in words)
        {
            // "adc_1_2" and "adc_12" stay different.
            if (name.Length > 0 && char.IsAsciiDigit(name[^1]) && char.IsAsciiDigit(word[0]))
            {
                name.Append('_');
            }

            name.Append(char.ToUpper(word[0], CultureInfo.InvariantCulture)).Append(word[1..].ToLowerInvariant());
        }

        return name.ToString();
    }
}
