using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;
using Xunit;

namespace DwarfLink.Projection.Tests;

/// <summary>Tests of <see cref="ConfigurationReader"/>.</summary>
public sealed class ConfigurationReaderTests
{
    private readonly ConfigurationReader reader = new ConfigurationReader();

    /// <summary>The project file of <c>PLAN.md</c>, section 4, with comments and a trailing comma.</summary>
    [Fact]
    public void ProjectFile()
    {
        ProjectConfiguration project = reader.ReadProject(new ConfigurationFile("dwarflink.json", """
            {
              "$schema": "https://example.com/project.schema.json",
              "elf": "build/firmware.elf", // comment
              "include": ["**/Application/**"],
              "outputs": [
                { "target": "csharp", "profile": "idiomatic", "out": "../pc/Generated", "options": { "namespace": "Mcu" } },
                { "target": "matlab", "out": "../matlab/+mcu" },
              ]
            }
            """));

        Assert.Equal("build/firmware.elf", project.Elf);
        Assert.Equal(["**/Application/**"], project.Include);
        Assert.Empty(project.Exclude);
        Assert.Equal("Mcu", (string?)project.Outputs[0].Options?["namespace"]);
        Assert.Null(project.Outputs[1].Profile);
    }

    /// <summary>Mistakes are reported with the name of the file and of the property.</summary>
    /// <param name="text">The content of the project file.</param>
    /// <param name="expected">A part of the message.</param>
    [Theory]
    [InlineData("""{ "outputs": [] }""", "elf")]
    [InlineData("""{ "elf": "a", "outputs": [], "inlcude": [] }""", "inlcude")]
    [InlineData("""{ "elf": null, "outputs": [] }""", "elf")]
    [InlineData("""{ "elf": 1, "outputs": [] }""", "elf")]
    [InlineData("""{ "elf": "a", "elf": "b", "outputs": [] }""", "elf")]
    [InlineData("[]", "object")]
    [InlineData("{", "dwarflink.json")]
    public void InvalidProjectFile(string text, string expected)
    {
        ConfigurationException exception = Assert.Throws<ConfigurationException>(() => reader.ReadProject(new ConfigurationFile("dwarflink.json", text)));

        Assert.StartsWith("dwarflink.json: ", exception.Message, StringComparison.Ordinal);
        Assert.Contains(expected, exception.Message, StringComparison.Ordinal);
    }

    /// <summary>A profile replaces single values of the one it extends; options replace those of both.</summary>
    [Fact]
    public void ProfilesAreInherited()
    {
        Dictionary<string, string> files = new Dictionary<string, string>
        {
            ["base"] = """{ "namespace": "A", "grouping": "perUnit", "naming": { "type": { "case": "Pascal", "stripSuffix": ["_t", "_T"] } } }""",
            ["derived"] = """{ "extends": "base", "namespace": "B", "naming": { "type": { "stripSuffix": ["_s"] }, "member": { "case": "UpperSnake" } } }""",
        };
        JsonObject first = new JsonObject { ["namespace"] = "C", ["files"] = "single" };
        JsonObject second = new JsonObject { ["namespace"] = "D" };

        Profile profile = reader.ReadProfile("derived", name => new ConfigurationFile(name, files[name]), first, second);

        Assert.Equal("D", profile.Namespace);
        Assert.Equal(Grouping.PerUnit, profile.Grouping);
        Assert.Equal(FileLayout.SingleFile, profile.Files);
        Assert.Equal(NameCase.Pascal, profile.Naming.Type.Case);
        Assert.Equal(["_s"], profile.Naming.Type.StripSuffix);
        Assert.Equal(NameCase.UpperSnake, profile.Naming.Member.Case);
        Assert.True(profile.IncludeStaticLocals);
        Assert.False(profile.WritableConst);
    }

    /// <summary>Profiles that extend each other, missing profiles and wrong values are reported.</summary>
    [Fact]
    public void InvalidProfiles()
    {
        Assert.Contains("a -> b -> a", GetError(name => new ConfigurationFile(name, name == "a" ? """{ "extends": "b" }""" : """{ "extends": "a" }""")), StringComparison.Ordinal);
        Assert.Contains("'a' does not exist", GetError(name => null), StringComparison.Ordinal);
        Assert.Contains("grouping", GetError(name => new ConfigurationFile(name, """{ "grouping": "byColor" }""")), StringComparison.Ordinal);
        Assert.Contains("extends", GetError(name => new ConfigurationFile(name, """{ "extends": 1 }""")), StringComparison.Ordinal);
    }

    /// <summary>The definition and the profiles of the C# target are valid.</summary>
    [Fact]
    public void BuiltInTarget()
    {
        TargetDefinition target = TestTargets.ReadTarget("csharp");
        Profile idiomatic = TestTargets.ReadProfile("csharp", target.DefaultProfile);
        Profile cNames = TestTargets.ReadProfile("csharp", "c-names");

        Assert.Equal("ushort", target.Types["uint16"]);
        Assert.Contains("class", target.Identifiers.Keywords);
        Assert.Equal(NameCase.Pascal, idiomatic.Naming.Variable.Case);
        Assert.Equal(["_t", "_T"], idiomatic.Naming.Type.StripSuffix);
        Assert.Equal(NameCase.Keep, cNames.Naming.Variable.Case);
        Assert.Empty(cNames.Naming.Type.StripSuffix);
    }

    private string GetError(Func<string, ConfigurationFile?> findProfile)
    {
        return Assert.Throws<ConfigurationException>(() => reader.ReadProfile("a", findProfile)).Message;
    }
}
