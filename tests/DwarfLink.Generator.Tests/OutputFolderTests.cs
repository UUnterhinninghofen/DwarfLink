using System;
using System.IO;
using DwarfLink.Rendering;
using Xunit;

namespace DwarfLink.Generator.Tests;

/// <summary>Tests of <see cref="OutputFolder"/>.</summary>
public sealed class OutputFolderTests : IDisposable
{
    private readonly TemporaryFolder folder = new TemporaryFolder();

    /// <inheritdoc/>
    public void Dispose()
    {
        folder.Dispose();
    }

    /// <summary>Unchanged files are not written, files that are no longer generated are removed, and other files stay.</summary>
    [Fact]
    public void FilesAreUpdated()
    {
        folder.Write("Own.cs", "own");

        Assert.Equal((2, 0), OutputFolder.Write(folder.Path, [new RenderedFile("A.cs", "a"), new RenderedFile("Enums/B.cs", "b")]));
        Assert.Equal((0, 0), OutputFolder.Write(folder.Path, [new RenderedFile("A.cs", "a"), new RenderedFile("Enums/B.cs", "b")]));
        Assert.Equal((2, 1), OutputFolder.Write(folder.Path, [new RenderedFile("A.cs", "a2"), new RenderedFile("C.cs", "c")]));

        Assert.Equal("a2", folder.Read("A.cs"));
        Assert.False(folder.Exists("Enums/B.cs"));
        Assert.Equal("own", folder.Read("Own.cs"));
        Assert.Equal("A.cs\nC.cs\n", folder.Read(OutputFolder.ListFile));
    }

    /// <summary>A file that DwarfLink has not generated is not replaced.</summary>
    [Fact]
    public void OtherFilesAreProtected()
    {
        folder.Write("Own.cs", "own");

        RenderingException exception = Assert.Throws<RenderingException>(() => OutputFolder.Write(folder.Path, [new RenderedFile("A.cs", "a"), new RenderedFile("Own.cs", "new")]));

        Assert.Contains("Own.cs", exception.Message, StringComparison.Ordinal);
        Assert.Equal("own", folder.Read("Own.cs"));
        Assert.False(folder.Exists("A.cs"));
    }

    /// <summary>Neither generated files nor a changed list lead out of the folder.</summary>
    [Fact]
    public void FilesStayInTheFolder()
    {
        folder.Write("outside.txt", "outside");
        string output = Path.Combine(folder.Path, "output");
        folder.Write("output/" + OutputFolder.ListFile, "../outside.txt\n");

        Assert.Throws<RenderingException>(() => OutputFolder.Write(output, [new RenderedFile("../A.cs", "a")]));
        Assert.Equal((1, 0), OutputFolder.Write(output, [new RenderedFile("A.cs", "a")]));

        Assert.True(folder.Exists("outside.txt"));
    }
}
