using System.Reflection;
using Xunit;

namespace DwarfLink.Projection.Tests;

/// <summary>
/// Placeholder test of milestone M0: the test project builds, runs and loads the project under test.
/// </summary>
public sealed class ProjectReferenceTests
{
    /// <summary>
    /// The referenced assembly <c>DwarfLink.Projection</c> is found next to the tests.
    /// </summary>
    [Fact]
    public void ReferencedAssemblyLoads()
    {
        Assembly assembly = Assembly.Load("DwarfLink.Projection");

        Assert.Equal("DwarfLink.Projection", assembly.GetName().Name);
    }
}
