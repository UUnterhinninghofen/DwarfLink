using System;
using System.Collections.Generic;
using System.Text;
using ElfTools.Dwarf;

namespace DwarfLink.Model;

/// <summary>Resolves <c>DW_AT_decl_file</c> and <c>DW_AT_decl_line</c> through the file tables of the line programs.</summary>
internal sealed class SourceLocationReader
{
    private readonly Dictionary<ulong, IReadOnlyList<SourceFile?>> fileTables = new Dictionary<ulong, IReadOnlyList<SourceFile?>>();

    /// <summary>Reads the primary source file of a unit.</summary>
    /// <param name="unit">The unit.</param>
    /// <returns>The file; its paths are empty if the unit has no name.</returns>
    internal static SourceFile GetUnitFile(DwarfUnit unit)
    {
        return SourcePath.CreateFile(GetCompilationDirectory(unit), unit.GetTopDie().GetText(DwarfAttributeName.Name) ?? string.Empty);
    }

    /// <summary>Reads the place where an entry is declared.</summary>
    /// <param name="die">The entry.</param>
    /// <returns>The location, or <see langword="null"/> if none is recorded.</returns>
    internal SourceLocation? GetLocation(DebugInfoEntry die)
    {
        // The index refers to the table of the unit that contains the attribute, which for a
        // referenced declaration need not be the unit of the entry.
        DebugInfoEntry? owner = die.FindOwner(DwarfAttributeName.DeclFile);
        if (owner?.GetUnsigned(DwarfAttributeName.DeclFile) is not ulong index || owner.Unit is not CompileUnit unit)
        {
            return null;
        }

        IReadOnlyList<SourceFile?> files = GetFiles(unit);
        if (index >= (ulong)files.Count || files[(int)index] is not SourceFile file)
        {
            return null;
        }

        ulong? line = die.FindOwner(DwarfAttributeName.DeclLine)?.GetUnsigned(DwarfAttributeName.DeclLine);
        return new SourceLocation(file, line is > 0 and <= int.MaxValue ? (int)line.Value : null);
    }

    // The files of a unit by the index that DW_AT_decl_file uses.
    private IReadOnlyList<SourceFile?> GetFiles(CompileUnit unit)
    {
        if (fileTables.TryGetValue(unit.Offset, out IReadOnlyList<SourceFile?>? files))
        {
            return files;
        }

        files = ReadFiles(unit);
        fileTables.Add(unit.Offset, files);
        return files;
    }

    private static List<SourceFile?> ReadFiles(CompileUnit unit)
    {
        List<SourceFile?> files = new List<SourceFile?>();
        if (unit.DwarfInfo.GetLineProgram(unit) is not LineProgram program)
        {
            return files;
        }

        // DWARF 5, section 6.2.4: files and directories count from 0 and directory 0 is the
        // compilation directory. Before, both count from 1, file 0 means "no file" and directory 0
        // is the compilation directory, which the table does not list.
        bool countsFromZero = program.Header.Version >= 5;
        if (!countsFromZero)
        {
            files.Add(null);
        }

        string compilationDirectory = GetCompilationDirectory(unit);
        IReadOnlyList<ReadOnlyMemory<byte>> directories = program.Header.IncludeDirectories;
        foreach (LineProgramFileEntry entry in program.Header.FileEntries)
        {
            if (entry.Name is not ReadOnlyMemory<byte> name)
            {
                files.Add(null);
                continue;
            }

            ulong directoryIndex = entry.DirectoryIndex ?? 0;
            ulong position = countsFromZero ? directoryIndex : directoryIndex - 1;
            string directory = (countsFromZero || directoryIndex > 0) && position < (ulong)directories.Count
                ? Encoding.UTF8.GetString(directories[(int)position].Span)
                : string.Empty;
            files.Add(SourcePath.CreateFile(compilationDirectory, SourcePath.Combine(directory, Encoding.UTF8.GetString(name.Span))));
        }

        return files;
    }

    private static string GetCompilationDirectory(DwarfUnit unit)
    {
        return unit.GetTopDie().GetText(DwarfAttributeName.CompDir) ?? string.Empty;
    }
}
