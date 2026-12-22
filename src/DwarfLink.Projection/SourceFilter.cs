using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace DwarfLink.Projection;

/// <summary>Selects compile units by the paths of their source files.</summary>
/// <remarks>
/// In a pattern, <c>*</c> stands for any characters within a folder or file name, <c>?</c> for one character and
/// <c>**</c> for any number of folders. Upper and lower case are the same, and <c>/</c> also matches <c>\</c>.
/// </remarks>
public sealed class SourceFilter
{
    private readonly List<Regex> include;
    private readonly List<Regex> exclude;

    /// <summary>Initializes the filter.</summary>
    /// <param name="include">The patterns of the units to include; all if empty.</param>
    /// <param name="exclude">The patterns of the units to leave out, even if they are included.</param>
    public SourceFilter(IEnumerable<string> include, IEnumerable<string> exclude)
    {
        this.include = include.Select(CreateRegex).ToList();
        this.exclude = exclude.Select(CreateRegex).ToList();
    }

    /// <summary>Decides whether a unit is included.</summary>
    /// <param name="path">The path of its source file with <c>/</c>.</param>
    /// <returns><see langword="true"/> if it is included.</returns>
    public bool Includes(string path)
    {
        return (include.Count == 0 || include.Exists(regex => regex.IsMatch(path))) && !exclude.Exists(regex => regex.IsMatch(path));
    }

    private static Regex CreateRegex(string pattern)
    {
        string text = pattern.Replace('\\', '/');
        StringBuilder regex = new StringBuilder("^");
        int i = 0;
        while (i < text.Length)
        {
            if (text.AsSpan(i).StartsWith("**/"))
            {
                regex.Append("(.*/)?");
                i += 3;
            }
            else if (text.AsSpan(i).StartsWith("**"))
            {
                regex.Append(".*");
                i += 2;
            }
            else
            {
                regex.Append(text[i] switch
                {
                    '*' => "[^/]*",
                    '?' => "[^/]",
                    _ => Regex.Escape(text[i].ToString()),
                });
                i++;
            }
        }

        return new Regex(regex.Append('$').ToString(), RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
    }
}
