using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace DwarfLink.Runtime;

/// <summary>Converts between values and their bytes in the memory of a target.</summary>
/// <typeparam name="T">A number type, <see cref="bool"/>, <see cref="char"/> or an enumeration. Its size is the size in the memory of the target.</typeparam>
internal static class ValueConverter<T>
    where T : struct
{
    /// <summary>The size of the largest supported type in bytes.</summary>
    internal const int MaximumSize = 16;

    private static readonly int SupportedSize = IsSupported() ? Unsafe.SizeOf<T>() : 0;

    /// <summary>The size of a value in bytes.</summary>
    /// <exception cref="NotSupportedException"><typeparamref name="T"/> has no counterpart among the C types.</exception>
    internal static int Size => SupportedSize != 0
        ? SupportedSize
        : throw new NotSupportedException($"The type {typeof(T)} is not a number, Boolean, character or enumeration type.");

    /// <summary>Whether the type can hold a bit field.</summary>
    internal static bool IsBitFieldType { get; } =
        Type.GetTypeCode(typeof(T)) is TypeCode.Boolean or (>= TypeCode.SByte and <= TypeCode.UInt64)
        || typeof(T) == typeof(Int128)
        || typeof(T) == typeof(UInt128);

    /// <summary>Whether the type is a signed integer or an enumeration based on one.</summary>
    internal static bool IsSignedInteger { get; } =
        Type.GetTypeCode(typeof(T)) is TypeCode.SByte or TypeCode.Int16 or TypeCode.Int32 or TypeCode.Int64
        || typeof(T) == typeof(Int128);

    /// <summary>Decodes a value.</summary>
    /// <param name="source">The bytes of the value, exactly <see cref="Size"/>.</param>
    /// <param name="isLittleEndian">The byte order of <paramref name="source"/>.</param>
    /// <returns>The value.</returns>
    internal static T Decode(ReadOnlySpan<byte> source, bool isLittleEndian)
    {
        Span<byte> buffer = stackalloc byte[Size];
        source.CopyTo(buffer);
        if (isLittleEndian != BitConverter.IsLittleEndian)
        {
            buffer.Reverse();
        }

        // Any byte other than 0 is true in C, but only 1 is a valid Boolean in .NET.
        if (typeof(T) == typeof(bool) && buffer[0] != 0)
        {
            buffer[0] = 1;
        }

        return MemoryMarshal.Read<T>(buffer);
    }

    /// <summary>Encodes a value.</summary>
    /// <param name="value">The value.</param>
    /// <param name="destination">Receives the bytes of the value, exactly <see cref="Size"/>.</param>
    /// <param name="isLittleEndian">The byte order of <paramref name="destination"/>.</param>
    internal static void Encode(T value, Span<byte> destination, bool isLittleEndian)
    {
        MemoryMarshal.Write(destination, in value);
        if (isLittleEndian != BitConverter.IsLittleEndian)
        {
            destination.Reverse();
        }
    }

    private static bool IsSupported()
    {
        // The type code of an enumeration is the one of its underlying type.
        return Type.GetTypeCode(typeof(T)) is >= TypeCode.Boolean and <= TypeCode.Double
            || typeof(T) == typeof(Half)
            || typeof(T) == typeof(Int128)
            || typeof(T) == typeof(UInt128);
    }
}
