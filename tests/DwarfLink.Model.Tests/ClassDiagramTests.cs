using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace DwarfLink.Model.Tests;

/// <summary>Keeps <c>docs/model-classes.md</c> up to date.</summary>
public sealed partial class ClassDiagramTests
{
    /// <summary>The diagram shows exactly the public types of the library and their inheritance.</summary>
    [Fact]
    public void DiagramShowsPublicTypes()
    {
        string text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "docs", "model-classes.md"));
        Type[] types = typeof(FirmwareModel).Assembly.GetExportedTypes();

        IEnumerable<string> names = ClassPattern().Matches(text).Select(match => match.Groups[1].Value);
        Assert.Equal(types.Select(type => type.Name).Order(StringComparer.Ordinal), names.Order(StringComparer.Ordinal));

        IEnumerable<string> inheritance = InheritancePattern().Matches(text).Select(match => match.Value);
        IEnumerable<string> expected = types.Where(type => types.Contains(type.BaseType)).Select(type => $"{type.BaseType?.Name} <|-- {type.Name}");
        Assert.Equal(expected.Order(StringComparer.Ordinal), inheritance.Order(StringComparer.Ordinal));
    }

    [GeneratedRegex(@"^\s*class (\w+)", RegexOptions.Multiline)]
    private static partial Regex ClassPattern();

    [GeneratedRegex(@"\w+ <\|-- \w+")]
    private static partial Regex InheritancePattern();
}
