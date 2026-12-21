using Xunit;

namespace DwarfLink.Model.Tests;

/// <summary>Tests the source paths; the results must not depend on the platform that runs the tests.</summary>
public sealed class SourcePathTests
{
    /// <summary>Paths are normalized and made relative to the compilation directory.</summary>
    /// <param name="directory">The compilation directory.</param>
    /// <param name="path">The path in the debug information.</param>
    /// <param name="relative">The expected relative path.</param>
    /// <param name="full">The expected absolute path.</param>
    [Theory]
    [InlineData("/work/fw", "Application/main.c", "Application/main.c", "/work/fw/Application/main.c")]
    [InlineData("/work/fw/Debug", "../Core/Src/main.c", "../Core/Src/main.c", "/work/fw/Core/Src/main.c")]
    [InlineData("/work/fw/build", "/work/fw/src/./main.c", "../src/main.c", "/work/fw/src/main.c")]
    [InlineData("/work/fw", "/usr/include/stdint.h", "/usr/include/stdint.h", "/usr/include/stdint.h")]
    [InlineData(@"C:\work\fw\Debug", @"..\Core\Src\main.c", "../Core/Src/main.c", "C:/work/fw/Core/Src/main.c")]
    [InlineData(@"C:\work\fw", @"c:/Work/fw/main.c", "main.c", "c:/Work/fw/main.c")]
    [InlineData(@"C:\work\fw", @"D:\tools\inc\stdint.h", "D:/tools/inc/stdint.h", "D:/tools/inc/stdint.h")]
    [InlineData("", "src/main.c", "src/main.c", "src/main.c")]
    [InlineData(".", "../src/main.c", "../src/main.c", "../src/main.c")]
    [InlineData("/", "main.c", "main.c", "/main.c")]
    public void PathsAreNormalized(string directory, string path, string relative, string full)
    {
        Assert.Equal(new SourceFile(relative, full), SourcePath.CreateFile(directory, path));
    }
}
