using System;
using System.IO;
using Xunit;

namespace DwarfLink.Runtime.Tests;

/// <summary>Tests of <see cref="MemoryImage"/>.</summary>
public sealed class MemoryImageTests
{
    /// <summary>Data across page borders is written and read back; the rest of the pages is 0.</summary>
    [Fact]
    public void DataCrossesPages()
    {
        MemoryImage image = new MemoryImage();
        image.Map(0x1000, 3 * MemoryImage.PageSize);
        byte[] data = new byte[(2 * MemoryImage.PageSize) + 10];
        new Random(1).NextBytes(data);

        image.Write(0x1005, data);
        image.Map(0x1000, 1);

        byte[] actual = new byte[data.Length + 1];
        image.Read(0x1005, actual);
        Assert.Equal(data, actual[..^1]);
        Assert.Equal(0, actual[^1]);
    }

    /// <summary>Access outside the mapped pages fails, and such a write changes nothing.</summary>
    [Fact]
    public void UnmappedMemoryIsRefused()
    {
        MemoryImage image = new MemoryImage();
        image.Map(0x1000, 1);
        image.Map(ulong.MaxValue, 1);
        byte[] bytes = [1, 2];

        Assert.Throws<ArgumentOutOfRangeException>(() => image.Read(0x0FFF, bytes));
        Assert.Throws<ArgumentOutOfRangeException>(() => image.Write(0x10FF, bytes));
        Assert.Throws<ArgumentOutOfRangeException>(() => image.Read(ulong.MaxValue, bytes));
        Assert.Throws<ArgumentOutOfRangeException>(() => image.Map(ulong.MaxValue, 2));
        byte[] last = [9];
        image.Read(0x10FF, last);
        Assert.Equal(0, last[0]);
        image.Read(ulong.MaxValue, last);
        image.Read(0, []);
    }

    /// <summary>Files that are not a linked ELF file are refused with an explanation.</summary>
    [Fact]
    public void InvalidElfFilesAreRefused()
    {
        byte[] elf = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "testfirmware", "fw_cm4_dwarf4.elf"));
        byte[] objectFile = (byte[])elf.Clone();
        objectFile[44] = 0;

        Assert.Throws<InvalidDataException>(() => MemoryImage.FromElf([]));
        Assert.Throws<InvalidDataException>(() => MemoryImage.FromElf(new byte[100]));
        Assert.Throws<InvalidDataException>(() => MemoryImage.FromElf(elf[..20]));
        Assert.Throws<InvalidDataException>(() => MemoryImage.FromElf(elf[..100]));
        Assert.Throws<InvalidDataException>(() => MemoryImage.FromElf(objectFile));
    }
}
