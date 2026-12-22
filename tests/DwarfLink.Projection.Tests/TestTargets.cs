using System;
using System.IO;

namespace DwarfLink.Projection.Tests;

/// <summary>The target definitions and profiles of <c>targets/</c>, copied next to the tests.</summary>
internal static class TestTargets
{
    /// <summary>Reads the definition of a target.</summary>
    /// <param name="target">The name of the target.</param>
    /// <returns>The definition.</returns>
    internal static TargetDefinition ReadTarget(string target)
    {
        return new ConfigurationReader().ReadTarget(ReadFile(target, "target.json"));
    }

    /// <summary>Reads a profile of a target.</summary>
    /// <param name="target">The name of the target.</param>
    /// <param name="profile">The name of the profile.</param>
    /// <param name="overrides">JSON with values that take precedence.</param>
    /// <returns>The profile.</returns>
    internal static Profile ReadProfile(string target, string profile, string overrides = "{}")
    {
        return new ConfigurationReader().ReadProfile(
            profile,
            name => ReadFile(target, Path.Combine("profiles", name + ".json")),
            new JsonConfigurationFormat().Parse(new ConfigurationFile("overrides", overrides)));
    }

    private static ConfigurationFile ReadFile(string target, string relativePath)
    {
        return new ConfigurationFile(relativePath, File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "targets", target, relativePath)));
    }
}
