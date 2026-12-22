using System.Collections.Generic;

namespace DwarfLink.Model;

/// <summary>Where the arguments and the result of a function are, by the calling convention of the target.</summary>
/// <remarks>
/// The frame is the memory image that the RPC server loads into the registers and onto the stack (<c>docs/rpc.md</c>):
/// first the argument registers (Arm: r0 to r3, with hard float also s0 to s15), then the stack arguments. After the call
/// its first part has the result registers.
/// </remarks>
public sealed record CallLayout
{
    /// <summary>
    /// The parts of the frame for each parameter. An argument can be split into two parts, between registers and stack. A part
    /// has the size of the type; the caller extends an integer smaller than 4 bytes to 4 bytes.
    /// </summary>
    public required IReadOnlyList<IReadOnlyList<FramePart>> Arguments { get; init; }

    /// <summary>The part with the result, or <see langword="null"/> if there is none or <see cref="ReturnsThroughMemory"/> is set.</summary>
    public required FramePart? Result { get; init; }

    /// <summary>Whether the function writes its result to memory, whose address the caller passes at the start of the frame.</summary>
    public required bool ReturnsThroughMemory { get; init; }

    /// <summary>The offset of the stack arguments in the frame, which is the size of the registers.</summary>
    public required int StackOffset { get; init; }

    /// <summary>The size of the stack arguments, a multiple of 8.</summary>
    public required int StackSize { get; init; }
}
