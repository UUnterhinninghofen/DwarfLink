using System;
using System.Collections.Generic;
using System.IO;

namespace DwarfLink.Runtime;

/// <summary>A target memory in the memory of the PC, for tests and for work without a target.</summary>
/// <remarks>
/// Only mapped memory can be read and written, like on a target. Memory is mapped in pages of
/// <see cref="PageSize"/> bytes; bytes that nothing was written to are 0.
/// </remarks>
public sealed class MemoryImage : IMemoryAccess
{
    /// <summary>The size of the parts in which memory is mapped, in bytes.</summary>
    public const int PageSize = 256;

    private readonly Dictionary<ulong, byte[]> pages = new Dictionary<ulong, byte[]>();

    /// <summary>Creates an image with the initial content of a firmware: the loadable segments of its ELF file.</summary>
    /// <param name="path">The path of the ELF file.</param>
    /// <returns>The image.</returns>
    /// <remarks>
    /// The segments are placed at the addresses the firmware uses at run time (virtual addresses). Initialized
    /// variables have their initial values, although a microcontroller copies them from flash to RAM only at startup.
    /// </remarks>
    /// <exception cref="InvalidDataException">The file is not an ELF file with loadable segments.</exception>
    public static MemoryImage FromElf(string path)
    {
        return FromElf(File.ReadAllBytes(path));
    }

    /// <summary>Creates an image with the initial content of a firmware: the loadable segments of its ELF file.</summary>
    /// <param name="content">The content of the ELF file.</param>
    /// <returns>The image.</returns>
    /// <exception cref="InvalidDataException">The content is not an ELF file with loadable segments.</exception>
    public static MemoryImage FromElf(byte[] content)
    {
        ArgumentNullException.ThrowIfNull(content);
        MemoryImage image = new MemoryImage();
        foreach (ElfSegment segment in ElfSegment.ReadLoadable(content))
        {
            image.Map(segment.Address, segment.MemorySize);
            image.Write(segment.Address, content.AsSpan(segment.FileOffset, segment.FileSize));
        }

        return image;
    }

    /// <summary>Makes a range of addresses accessible. Pages that are mapped already keep their content.</summary>
    /// <param name="address">The address of the first byte.</param>
    /// <param name="size">The number of bytes.</param>
    public void Map(ulong address, ulong size)
    {
        if (size == 0)
        {
            return;
        }

        ArgumentOutOfRangeException.ThrowIfGreaterThan(size - 1, ulong.MaxValue - address);
        ulong last = (address + (size - 1)) / PageSize;
        for (ulong page = address / PageSize; page <= last; page++)
        {
            pages.TryAdd(page, new byte[PageSize]);
        }
    }

    /// <inheritdoc/>
    /// <exception cref="ArgumentOutOfRangeException">A byte is not mapped.</exception>
    public void Read(ulong address, Span<byte> destination)
    {
        CheckMapped(address, destination.Length);
        while (!destination.IsEmpty)
        {
            ReadOnlySpan<byte> source = GetPagePart(address, destination.Length);
            source.CopyTo(destination);
            destination = destination[source.Length..];
            address = unchecked(address + (ulong)source.Length);
        }
    }

    /// <inheritdoc/>
    /// <exception cref="ArgumentOutOfRangeException">A byte is not mapped; nothing is written.</exception>
    public void Write(ulong address, ReadOnlySpan<byte> source)
    {
        CheckMapped(address, source.Length);
        while (!source.IsEmpty)
        {
            Span<byte> destination = GetPagePart(address, source.Length);
            source[..destination.Length].CopyTo(destination);
            source = source[destination.Length..];
            address = unchecked(address + (ulong)destination.Length);
        }
    }

    private Span<byte> GetPagePart(ulong address, int maximumLength)
    {
        int offset = (int)(address % PageSize);
        return pages[address / PageSize].AsSpan(offset, Math.Min(maximumLength, PageSize - offset));
    }

    private void CheckMapped(ulong address, int length)
    {
        if (length == 0)
        {
            return;
        }

        bool isMapped = (ulong)(length - 1) <= ulong.MaxValue - address;
        if (isMapped)
        {
            ulong last = (address + (ulong)(length - 1)) / PageSize;
            for (ulong page = address / PageSize; isMapped && page <= last; page++)
            {
                isMapped = pages.ContainsKey(page);
            }
        }

        if (!isMapped)
        {
            throw new ArgumentOutOfRangeException(nameof(address), $"The memory image has no memory for the {length} bytes at 0x{address:X}.");
        }
    }
}
