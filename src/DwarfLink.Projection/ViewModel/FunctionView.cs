using System.Collections.Generic;
using DwarfLink.Model;

namespace DwarfLink.Projection;

/// <summary>The functions of the firmware that can be called through its RPC server (<c>docs/rpc.md</c>).</summary>
public sealed class FunctionGroupView
{
    /// <summary>The name of the class with the functions.</summary>
    public required string TypeName { get; init; }

    /// <summary>The path of the C name of the server, the variable of the type <c>dwarflink_rpc_server_t</c>.</summary>
    public required string ServerPath { get; init; }

    /// <summary>The address of the server.</summary>
    public required ulong ServerAddress { get; init; }

    /// <summary>The size of the registers in the server in bytes.</summary>
    public required int RegistersSize { get; init; }

    /// <summary>The functions.</summary>
    public required IReadOnlyList<FunctionView> Functions { get; init; }
}

/// <summary>A function.</summary>
public sealed class FunctionView
{
    /// <summary>The name in the generated code.</summary>
    public required string Name { get; init; }

    /// <summary>The path of C names, for example <c>main.set_limit</c>; also the key in <see cref="NamingConfiguration.Rename"/>.</summary>
    public required string Path { get; init; }

    /// <summary>The C name.</summary>
    public required string CName { get; init; }

    /// <summary>The declaration as in C, for example <c>void set_limit(float limit)</c>.</summary>
    public required string Signature { get; init; }

    /// <summary>The place of the declaration as <c>file:line</c>, or <see langword="null"/>.</summary>
    public required string? Location { get; init; }

    /// <summary>The address to call; bit 0 is set for Thumb code.</summary>
    public required ulong Address { get; init; }

    /// <summary>The parameters.</summary>
    public required IReadOnlyList<ParameterView> Parameters { get; init; }

    /// <summary>The result, or <see langword="null"/> if there is none.</summary>
    public required ResultView? Result { get; init; }

    /// <summary>The size of the stack arguments in bytes.</summary>
    public required int StackSize { get; init; }
}

/// <summary>A parameter of a function.</summary>
public sealed class ParameterView
{
    /// <summary>The name in the generated code.</summary>
    public required string Name { get; init; }

    /// <summary>The C name, or <see langword="null"/> if the parameter has none.</summary>
    public required string? CName { get; init; }

    /// <summary>The type as written in C.</summary>
    public required string CType { get; init; }

    /// <summary>The type: a value, a pointer, or a struct or union.</summary>
    public required TypeView Type { get; init; }

    /// <summary>The parts of the frame with the argument; more than one only for a struct or union.</summary>
    public required IReadOnlyList<FramePart> Parts { get; init; }
}

/// <summary>The result of a function.</summary>
public sealed class ResultView
{
    /// <summary>The type as written in C.</summary>
    public required string CType { get; init; }

    /// <summary>The type: a value, a pointer, or a struct or union.</summary>
    public required TypeView Type { get; init; }

    /// <summary>Whether the function writes the result to memory, whose address it gets from the caller, instead of registers.</summary>
    public required bool IsThroughMemory { get; init; }

    /// <summary>The offset in the frame, if the result is in registers.</summary>
    public required int Offset { get; init; }
}
