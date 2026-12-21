using System.Collections.Generic;

namespace DwarfLink.Model;

/// <summary>An array with one or more dimensions, stored in row-major order as C defines it.</summary>
/// <remarks>
/// An array of arrays is one array with the dimensions of both, so <see cref="Element"/> is never an array. C applies the
/// qualifier of <c>const T a[n]</c> to the elements; the model reports it where the array is used, for example in
/// <see cref="Variable.IsConst"/>.
/// </remarks>
public sealed class ArrayType : ModelType
{
    /// <summary>Initializes an array type.</summary>
    /// <param name="element">The type of the elements.</param>
    /// <param name="dimensions">The number of elements per dimension, outermost first.</param>
    public ArrayType(ModelType element, IReadOnlyList<ulong> dimensions)
    {
        Element = element;
        Dimensions = dimensions;
    }

    /// <summary>The type of the elements.</summary>
    public ModelType Element { get; internal set; }

    /// <summary>The number of elements per dimension, outermost first; 0 for the open dimension of a flexible array member.</summary>
    public IReadOnlyList<ulong> Dimensions { get; }

    /// <summary>The size of all elements in bytes, or <see langword="null"/> if the size of an element is unknown.</summary>
    public override ulong? Size
    {
        get
        {
            ulong? size = Element.Size;
            foreach (ulong dimension in Dimensions)
            {
                size *= dimension;
            }

            return size;
        }
    }
}
