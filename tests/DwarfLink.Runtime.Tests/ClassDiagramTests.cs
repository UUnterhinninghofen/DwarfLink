using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace DwarfLink.Runtime.Tests;

/// <summary>Keeps <c>docs/runtime-classes.md</c> up to date.</summary>
public sealed partial class ClassDiagramTests
{
    /// <summary>The diagram shows exactly the public types of the library and their inheritance.</summary>
    [Fact]
    public void DiagramShowsPublicTypes()
    {
        string text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "docs", "runtime-classes.md"));
        Type[] types = typeof(TargetMemory).Assembly.GetExportedTypes();

        IEnumerable<string> names = ClassPattern().Matches(text).Select(match => match.Groups[1].Value);
        Assert.Equal(types.Select(type => GetDiagramName(type, types)).Order(StringComparer.Ordinal), names.Order(StringComparer.Ordinal));

        IEnumerable<string> inheritance = InheritancePattern().Matches(text).Select(match => match.Value);
        IEnumerable<string> expected = types
            .Where(type => type.BaseType is not null && types.Contains(GetDefinition(type.BaseType)))
            .Select(type => $"{GetDiagramName(GetDefinition(type.BaseType!), types)} <|-- {GetDiagramName(type, types)}");
        Assert.Equal(expected.Order(StringComparer.Ordinal), inheritance.Order(StringComparer.Ordinal));
    }

    private static Type GetDefinition(Type type)
    {
        return type.IsGenericType ? type.GetGenericTypeDefinition() : type;
    }

    /// <summary>Mermaid identifies classes without their type parameters; types that differ only in these have them in the name.</summary>
    private static string GetDiagramName(Type type, Type[] types)
    {
        string name = type.Name.Split('`')[0];
        bool isUnique = types.Count(other => other.Name.Split('`')[0] == name) == 1;
        return isUnique || !type.IsGenericType ? name : string.Join('_', type.GetGenericArguments().Select(argument => argument.Name).Prepend(name));
    }

    [GeneratedRegex(@"^\s*class (\w+)", RegexOptions.Multiline)]
    private static partial Regex ClassPattern();

    [GeneratedRegex(@"\w+ <\|-- \w+")]
    private static partial Regex InheritancePattern();
}
