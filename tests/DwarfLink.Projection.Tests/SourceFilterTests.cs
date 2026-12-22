using Xunit;

namespace DwarfLink.Projection.Tests;

/// <summary>Tests of <see cref="SourceFilter"/>.</summary>
public sealed class SourceFilterTests
{
    /// <summary>Patterns match whole paths.</summary>
    /// <param name="pattern">The pattern.</param>
    /// <param name="path">The path.</param>
    /// <param name="expected">Whether it matches.</param>
    [Theory]
    [InlineData("**/Application/**", "Application/main.c", true)]
    [InlineData("**/Application/**", "../Core/Application/Motor/pid.c", true)]
    [InlineData("**/Application/**", "MyApplication/main.c", false)]
    [InlineData("**\\application\\**", "C:/fw/Application/main.c", true)]
    [InlineData("*.c", "main.c", true)]
    [InlineData("*.c", "Application/main.c", false)]
    [InlineData("**/*.c", "main.c", true)]
    [InlineData("**/ma?n.c", "a/b/main.c", true)]
    [InlineData("main.c", "mainXc", false)]
    public void Patterns(string pattern, string path, bool expected)
    {
        Assert.Equal(expected, new SourceFilter([pattern], []).Includes(path));
        Assert.Equal(!expected, new SourceFilter([], [pattern]).Includes(path));
    }

    /// <summary>Without patterns everything is included; an exclusion wins.</summary>
    [Fact]
    public void ExclusionWins()
    {
        Assert.True(new SourceFilter([], []).Includes("main.c"));
        Assert.False(new SourceFilter(["**"], ["**/main.c"]).Includes("a/main.c"));
    }
}
