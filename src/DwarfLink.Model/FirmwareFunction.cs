using System.Collections.Generic;

namespace DwarfLink.Model;

/// <summary>A function with code in the image.</summary>
public sealed record FirmwareFunction
{
    /// <summary>The C name.</summary>
    public required string Name { get; init; }

    /// <summary>The name in the symbol table; it differs from <see cref="Name"/> in C++ and with <c>asm("name")</c>.</summary>
    public required string LinkageName { get; init; }

    /// <summary>The address of the first instruction. For Thumb code bit 0 is not set.</summary>
    public required ulong Address { get; init; }

    /// <summary>The parameters in declaration order.</summary>
    public required IReadOnlyList<FunctionParameter> Parameters { get; init; }

    /// <summary>The type of the result; <see cref="VoidType"/> if there is none.</summary>
    public required ModelType ResultType { get; init; }

    /// <summary>The type of the result as written in the C sources.</summary>
    public required string ResultTypeName { get; init; }

    /// <summary>Why the function cannot be called from outside of the firmware.</summary>
    public required CallObstacle Obstacle { get; init; }

    /// <summary>Where the arguments and the result are; <see langword="null"/> exactly if there is an <see cref="Obstacle"/>.</summary>
    public required CallLayout? Layout { get; init; }

    /// <summary>Whether other units can refer to the function by name (<c>DW_AT_external</c>); <see langword="false"/> for <c>static</c> ones.</summary>
    public required bool IsExternal { get; init; }

    /// <summary>The place of the declaration, or <see langword="null"/> if the compiler does not record it.</summary>
    public required SourceLocation? Location { get; init; }
}
