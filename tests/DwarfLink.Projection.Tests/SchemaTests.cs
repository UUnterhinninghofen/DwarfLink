using System;
using System.IO;
using Xunit;

namespace DwarfLink.Projection.Tests;

/// <summary>Keeps <c>schemas/*.json</c> up to date with the configuration classes.</summary>
/// <remarks>After a change, run the tests with the environment variable <c>DWARFLINK_SCHEMAS</c> set to the folder <c>schemas</c> to write the files.</remarks>
public sealed class SchemaTests
{
    /// <summary>The schema of the project file describes <see cref="ProjectConfiguration"/>.</summary>
    [Fact]
    public void ProjectSchema()
    {
        Check("project.schema.json", SchemaWriter.Write<ProjectConfiguration>("DwarfLink project file"));
    }

    /// <summary>The schema of profiles describes <see cref="Profile"/>.</summary>
    [Fact]
    public void ProfileSchema()
    {
        Check("profile.schema.json", SchemaWriter.Write<Profile>("DwarfLink profile"));
    }

    /// <summary>The schema of target definitions describes <see cref="TargetDefinition"/>.</summary>
    [Fact]
    public void TargetSchema()
    {
        Check("target.schema.json", SchemaWriter.Write<TargetDefinition>("DwarfLink target definition"));
    }

    private static void Check(string name, string expected)
    {
        if (Environment.GetEnvironmentVariable("DWARFLINK_SCHEMAS") is string folder)
        {
            File.WriteAllText(Path.Combine(folder, name), expected);
            return;
        }

        string actual = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "schemas", name));
        Assert.Equal(expected, actual.ReplaceLineEndings("\n"));
    }
}
