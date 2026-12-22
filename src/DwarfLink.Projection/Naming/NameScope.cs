using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace DwarfLink.Projection;

/// <summary>The names in one scope of the target language, for example the members of a class. Makes names valid and finds collisions.</summary>
internal sealed class NameScope
{
    private readonly string description;
    private readonly IdentifierRules rules;
    private readonly CollisionHandling collisions;
    private readonly List<string> errors;
    private readonly HashSet<string> reserved;
    private readonly Dictionary<string, string> pathsByName;

    /// <summary>Initializes an empty scope.</summary>
    /// <param name="description">What the scope is, for messages.</param>
    /// <param name="rules">The rules of the language.</param>
    /// <param name="collisions">What to do with equal names.</param>
    /// <param name="reserved">Names that are already in use.</param>
    /// <param name="errors">Receives a message for each collision.</param>
    internal NameScope(string description, IdentifierRules rules, CollisionHandling collisions, IEnumerable<string> reserved, List<string> errors)
    {
        StringComparer comparer = rules.CaseSensitive ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase;
        this.description = description;
        this.rules = rules;
        this.collisions = collisions;
        this.errors = errors;
        this.reserved = new HashSet<string>(reserved, comparer);
        pathsByName = new Dictionary<string, string>(comparer);
    }

    /// <summary>Whether an element could get a name without a change.</summary>
    /// <param name="name">The converted name.</param>
    /// <returns><see langword="true"/> if the name is neither reserved nor taken.</returns>
    internal bool IsFree(string name)
    {
        string valid = MakeValid(name, rules);
        return !reserved.Contains(valid) && !pathsByName.ContainsKey(valid);
    }

    /// <summary>Adds an element.</summary>
    /// <param name="name">The converted name.</param>
    /// <param name="path">The C path of the element, for messages.</param>
    /// <returns>The name in this scope; a keyword is not escaped yet.</returns>
    internal string Add(string name, string path)
    {
        string valid = MakeValid(name, rules);
        while (reserved.Contains(valid))
        {
            valid += rules.Reserved.Suffix;
        }

        if (pathsByName.TryAdd(valid, path))
        {
            return valid;
        }

        if (collisions == CollisionHandling.Error)
        {
            errors.Add($"'{pathsByName[valid]}' and '{path}' both get the name '{valid}' {description}. Rename one of them with 'naming.rename' or set 'collisions' to 'suffix'.");
            return valid;
        }

        int number = 2;
        string numbered;
        do
        {
            numbered = string.Create(CultureInfo.InvariantCulture, $"{valid}{(char.IsAsciiDigit(valid[^1]) ? "_" : string.Empty)}{number}");
            number++;
        }
        while (reserved.Contains(numbered) || !pathsByName.TryAdd(numbered, path));
        return numbered;
    }

    /// <summary>Writes a name so that it can be used where a keyword cannot.</summary>
    /// <param name="name">The name.</param>
    /// <param name="rules">The rules of the language.</param>
    /// <returns>The name as it appears in the generated code.</returns>
    internal static string Escape(string name, IdentifierRules rules)
    {
        StringComparison comparison = rules.CaseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        return rules.Keywords.Any(keyword => string.Equals(keyword, name, comparison))
            ? string.Format(CultureInfo.InvariantCulture, rules.Escape, name)
            : name;
    }

    /// <summary>Replaces what no name can contain.</summary>
    /// <param name="name">The name.</param>
    /// <param name="rules">The rules of the language.</param>
    /// <returns>A name of ASCII letters, digits and underscores that does not start with a digit.</returns>
    internal static string MakeValid(string name, IdentifierRules rules)
    {
        StringBuilder valid = new StringBuilder();
        foreach (char character in name)
        {
            if (char.IsAsciiLetterOrDigit(character) || character == '_')
            {
                valid.Append(character);
            }
            else
            {
                valid.Append(rules.InvalidCharacter);
            }
        }

        if (valid.Length == 0 || char.IsAsciiDigit(valid[0]))
        {
            valid.Insert(0, rules.DigitPrefix);
        }

        return valid.ToString();
    }
}
