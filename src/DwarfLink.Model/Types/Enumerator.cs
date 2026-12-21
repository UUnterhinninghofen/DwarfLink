using System;

namespace DwarfLink.Model;

/// <summary>A named value of an enum.</summary>
/// <param name="Name">The C name.</param>
/// <param name="Value">The value; 128 bits hold every signed and unsigned 64-bit value.</param>
public sealed record Enumerator(string Name, Int128 Value);
