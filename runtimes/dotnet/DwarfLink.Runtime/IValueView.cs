namespace DwarfLink.Runtime;

/// <summary>A view whose complete data can be read and written as one value, each in one transfer.</summary>
/// <typeparam name="TValue">The type of the value: a snapshot of a struct, an array, the address in a pointer.</typeparam>
public interface IValueView<TValue>
{
    /// <summary>Reads the complete data in one transfer.</summary>
    /// <returns>The value, which no longer changes with the memory.</returns>
    TValue Read();

    /// <summary>Writes the complete data in one transfer.</summary>
    /// <param name="value">The value.</param>
    void Write(TValue value);
}
