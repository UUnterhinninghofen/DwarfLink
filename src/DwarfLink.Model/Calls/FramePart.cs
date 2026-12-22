namespace DwarfLink.Model;

/// <summary>A part of the frame of a call, see <see cref="CallLayout"/>.</summary>
/// <param name="Offset">The offset of the first byte in the frame.</param>
/// <param name="Length">The number of bytes.</param>
public readonly record struct FramePart(int Offset, int Length);
