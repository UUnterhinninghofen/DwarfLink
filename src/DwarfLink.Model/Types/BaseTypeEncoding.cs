namespace DwarfLink.Model;

/// <summary>How the bytes of a base type are interpreted.</summary>
/// <remarks>DWARF 5, section 5.1.1, <c>DW_AT_encoding</c>, reduced to the encodings a C firmware for a microcontroller uses.</remarks>
public enum BaseTypeEncoding
{
    /// <summary>An encoding without a decoding in the runtimes, for example a complex or decimal floating point number.</summary>
    Other,

    /// <summary>A machine address (<c>DW_ATE_address</c>).</summary>
    Address,

    /// <summary>A truth value, <c>_Bool</c> (<c>DW_ATE_boolean</c>).</summary>
    Boolean,

    /// <summary>An IEEE 754 binary floating point number (<c>DW_ATE_float</c>).</summary>
    FloatingPoint,

    /// <summary>A signed integer in two's complement (<c>DW_ATE_signed</c>).</summary>
    SignedInteger,

    /// <summary>A signed character (<c>DW_ATE_signed_char</c>).</summary>
    SignedCharacter,

    /// <summary>An unsigned integer (<c>DW_ATE_unsigned</c>).</summary>
    UnsignedInteger,

    /// <summary>An unsigned character (<c>DW_ATE_unsigned_char</c>); plain <c>char</c> on ARM.</summary>
    UnsignedCharacter,

    /// <summary>A Unicode character, <c>char16_t</c> or <c>char32_t</c> (<c>DW_ATE_UTF</c>).</summary>
    Utf,
}
