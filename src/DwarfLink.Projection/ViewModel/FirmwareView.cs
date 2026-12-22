using System.Collections.Generic;

namespace DwarfLink.Projection;

/// <summary>Everything that the templates of a target need: the variables and types of a firmware with their final names.</summary>
/// <remarks>
/// The view model does not depend on the language and does not assume that memory accesses are synchronous. Templates see
/// the properties in snake case, for example <c>firmware.address_size</c>.
/// </remarks>
public sealed class FirmwareView
{
    /// <summary>
    /// The version of the view model. It is increased when a change can break templates; <c>target.json</c> states the
    /// version for which its templates are written.
    /// </summary>
    public const int CurrentVersion = 1;

    /// <summary>The name of the ELF file without its folder.</summary>
    public required string SourceName { get; init; }

    /// <summary>The name of the root class.</summary>
    public required string Name { get; init; }

    /// <summary>The name of the type with the symbol table, or <see langword="null"/> if the table belongs to the root class.</summary>
    public required string? SymbolsName { get; init; }

    /// <summary>The namespace of the root class and the groups.</summary>
    public required string Namespace { get; init; }

    /// <summary>All namespaces, starting with <see cref="Namespace"/>.</summary>
    public required IReadOnlyList<string> Namespaces { get; init; }

    /// <summary>Whether the target stores the least significant byte first.</summary>
    public required bool IsLittleEndian { get; init; }

    /// <summary>The size of a pointer of the target in bytes.</summary>
    public required int AddressSize { get; init; }

    /// <summary>Whether <c>const</c> data can be written (<see cref="Profile.WritableConst"/>).</summary>
    public required bool IsConstWritable { get; init; }

    /// <summary>Whether snapshots are generated.</summary>
    public required bool HasSnapshots { get; init; }

    /// <summary>The root group.</summary>
    public required GroupView Root { get; init; }

    /// <summary>The functions that can be called, or <see langword="null"/> if there are none.</summary>
    public required FunctionGroupView? Functions { get; init; }

    /// <summary>The structs and unions.</summary>
    public required IReadOnlyList<CompositeView> Composites { get; init; }

    /// <summary>The enums.</summary>
    public required IReadOnlyList<EnumView> Enums { get; init; }

    /// <summary>The variables and their members as a flat list.</summary>
    public required IReadOnlyList<SymbolView> Symbols { get; init; }

    /// <summary>The files to write.</summary>
    public required IReadOnlyList<FileView> Files { get; init; }

    /// <summary>Messages for the user about things that do not prevent the generation.</summary>
    public required IReadOnlyList<string> Warnings { get; init; }

    /// <summary>Messages for the user that are no problems, for example about functions that cannot be called.</summary>
    public required IReadOnlyList<string> Notes { get; init; }
}
