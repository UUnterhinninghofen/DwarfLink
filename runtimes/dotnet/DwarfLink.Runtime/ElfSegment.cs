using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;

namespace DwarfLink.Runtime;

/// <summary>A loadable segment of an ELF file.</summary>
/// <param name="Address">The address at run time (<c>p_vaddr</c>).</param>
/// <param name="MemorySize">The size in memory; the bytes after <paramref name="FileSize"/> are 0.</param>
/// <param name="FileOffset">The position of the content in the file.</param>
/// <param name="FileSize">The size of the content in the file.</param>
/// <remarks>
/// The runtime has its own reader for this small part of the ELF format, so that programs with generated code
/// do not depend on ElfTools.NET.
/// </remarks>
internal readonly record struct ElfSegment(ulong Address, ulong MemorySize, int FileOffset, int FileSize)
{
    private const uint LoadableSegmentType = 1;

    /// <summary>Reads the loadable segments.</summary>
    /// <param name="content">The content of the ELF file.</param>
    /// <returns>The segments, at least one.</returns>
    /// <exception cref="InvalidDataException">The content is not an ELF file with loadable segments.</exception>
    internal static IReadOnlyList<ElfSegment> ReadLoadable(byte[] content)
    {
        if (content.Length < 16
            || !content.AsSpan(0, 4).SequenceEqual("\u007fELF"u8)
            || content[4] is not (1 or 2)
            || content[5] is not (1 or 2))
        {
            throw new InvalidDataException("The content is not an ELF file.");
        }

        List<ElfSegment> segments = new List<ElfSegment>();
        try
        {
            bool is64Bit = content[4] == 2;
            bool isLittleEndian = content[5] == 1;
            ulong tableOffset = ReadUnsigned(content, is64Bit ? 32UL : 28UL, is64Bit ? 8 : 4, isLittleEndian);
            ulong entrySize = ReadUnsigned(content, is64Bit ? 54UL : 42UL, 2, isLittleEndian);
            ulong count = ReadUnsigned(content, is64Bit ? 56UL : 44UL, 2, isLittleEndian);
            for (ulong i = 0; i < count; i++)
            {
                ulong entry = checked(tableOffset + (i * entrySize));
                if (ReadUnsigned(content, entry, 4, isLittleEndian) == LoadableSegmentType)
                {
                    segments.Add(ReadSegment(content, entry, is64Bit, isLittleEndian));
                }
            }
        }
        catch (Exception exception) when (exception is ArgumentOutOfRangeException or OverflowException)
        {
            throw new InvalidDataException("The ELF file is damaged: a segment is outside the file.", exception);
        }

        return segments.Count > 0
            ? segments
            : throw new InvalidDataException("The ELF file has no loadable segments; it must be a linked firmware, not an object file.");
    }

    private static ElfSegment ReadSegment(byte[] content, ulong entry, bool is64Bit, bool isLittleEndian)
    {
        // Elf32_Phdr: p_type, p_offset, p_vaddr, p_paddr, p_filesz, p_memsz, ... with 4 bytes each.
        // Elf64_Phdr: p_type and p_flags with 4 bytes, then the same order with 8 bytes each.
        int size = is64Bit ? 8 : 4;
        ulong ReadField(int index)
        {
            return ReadUnsigned(content, checked(entry + (ulong)(index * size)), size, isLittleEndian);
        }

        ulong fileOffset = ReadField(1);
        ulong address = ReadField(2);
        ulong fileSize = ReadField(4);
        ulong memorySize = ReadField(5);
        if (fileSize > memorySize)
        {
            throw new InvalidDataException("The ELF file is damaged: a segment is larger in the file than in memory.");
        }

        int offset = checked((int)fileOffset);
        int length = checked((int)fileSize);
        _ = content.AsSpan(offset, length);
        return new ElfSegment(address, memorySize, offset, length);
    }

    private static ulong ReadUnsigned(byte[] content, ulong offset, int size, bool isLittleEndian)
    {
        ReadOnlySpan<byte> bytes = content.AsSpan(checked((int)offset), size);
        return size switch
        {
            2 => isLittleEndian ? BinaryPrimitives.ReadUInt16LittleEndian(bytes) : BinaryPrimitives.ReadUInt16BigEndian(bytes),
            4 => isLittleEndian ? BinaryPrimitives.ReadUInt32LittleEndian(bytes) : BinaryPrimitives.ReadUInt32BigEndian(bytes),
            _ => isLittleEndian ? BinaryPrimitives.ReadUInt64LittleEndian(bytes) : BinaryPrimitives.ReadUInt64BigEndian(bytes),
        };
    }
}
