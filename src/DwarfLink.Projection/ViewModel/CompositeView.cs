using System.Collections.Generic;
using DwarfLink.Model;

namespace DwarfLink.Projection;

/// <summary>A struct or union.</summary>
public sealed class CompositeView
{
    /// <summary>The name of the view, which accesses the memory of the target.</summary>
    public required string ViewName { get; init; }

    /// <summary>The name of the snapshot, which holds the values of all members.</summary>
    public required string SnapshotName { get; init; }

    /// <summary>The namespace.</summary>
    public required string Namespace { get; init; }

    /// <summary>The type as in C with its keyword, for example <c>struct Motor</c>; also the key in <see cref="NamingConfiguration.Rename"/>.</summary>
    public required string Path { get; init; }

    /// <summary>The place of the declaration as <c>file:line</c>, or <see langword="null"/>.</summary>
    public required string? Location { get; init; }

    /// <summary>The size in bytes.</summary>
    public required int Size { get; init; }

    /// <summary>
    /// Whether members share memory: in a union, or in a struct with an unnamed union. A snapshot then keeps the bytes
    /// and not the members, because it could not tell which member to write back.
    /// </summary>
    public required bool HasOverlappingMembers { get; init; }

    /// <summary>The members. Those of unnamed structs and unions are listed like own members, as C accesses them.</summary>
    /// <remarks>Set after construction, because a member can point to the type itself.</remarks>
    public IReadOnlyList<MemberView> Members { get; internal set; } = [];
}

/// <summary>A member of a struct or union.</summary>
public sealed class MemberView
{
    /// <summary>The name in the generated code.</summary>
    public required string Name { get; init; }

    /// <summary>The C name.</summary>
    public required string CName { get; init; }

    /// <summary>The type as written in C.</summary>
    public required string CType { get; init; }

    /// <summary>The place of the declaration as <c>file:line</c>, or <see langword="null"/>.</summary>
    public required string? Location { get; init; }

    /// <summary>The offset in bytes; for a bit field that of its storage bytes.</summary>
    public required int Offset { get; init; }

    /// <summary>The position of a bit field, or <see langword="null"/> for other members.</summary>
    public required BitField? BitField { get; init; }

    /// <summary>The type.</summary>
    public required TypeView Type { get; init; }

    /// <summary>Whether the member is <c>const</c> in C.</summary>
    public required bool IsConst { get; init; }

    /// <summary>Whether the generated code can write the member.</summary>
    public required bool IsWritable { get; init; }

    /// <summary>Whether snapshots have the member; not for flexible arrays, whose length is unknown.</summary>
    public required bool IsInSnapshot { get; init; }
}
