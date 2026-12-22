namespace DwarfLink.Runtime;

/// <summary>Data of a type that .NET does not have, for example <c>long double</c>, as bytes.</summary>
public sealed class OpaqueView : MemoryView, IValueView<byte[]>
{
    /// <summary>Initializes the view.</summary>
    /// <param name="memory">The memory.</param>
    /// <param name="address">The address of the first byte.</param>
    /// <param name="size">The number of bytes.</param>
    public OpaqueView(TargetMemory memory, ulong address, int size)
        : base(memory, address, size)
    {
    }

    /// <summary>Reads the bytes in one transfer, as <see cref="MemoryView.ReadRaw"/>.</summary>
    /// <returns>The bytes in the order of their addresses.</returns>
    public byte[] Read()
    {
        return ReadRaw();
    }

    /// <summary>Writes the bytes in one transfer, as <see cref="MemoryView.WriteRaw"/>.</summary>
    /// <param name="value">Exactly <see cref="MemoryView.Size"/> bytes.</param>
    public void Write(byte[] value)
    {
        WriteRaw(value);
    }
}
