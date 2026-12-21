using System.Reflection;
using Xunit;

namespace DwarfLink.Model.Tests;

/// <summary>
/// Placeholder test of milestone M0: the test project builds, runs and loads the project under test.
/// </summary>
public sealed class ProjectReferenceTests
{
    /// <summary>
    /// The referenced assembly <c>DwarfLink.Model</c> is found next to the tests.
    /// </summary>
    [Fact]
    public void ReferencedAssemblyLoads()
    {
        Assembly assembly = Assembly.Load("DwarfLink.Model");

        Assert.Equal("DwarfLink.Model", assembly.GetName().Name);
    }
}
