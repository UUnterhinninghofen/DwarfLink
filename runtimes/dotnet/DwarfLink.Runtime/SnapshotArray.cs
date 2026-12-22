using System;

namespace DwarfLink.Runtime;

/// <summary>Creates the arrays of new snapshots; used by the generated code.</summary>
public static class SnapshotArray
{
    /// <summary>Creates an array whose elements are objects: snapshots, or the rows of a multi-dimensional array.</summary>
    /// <typeparam name="T">The type of an element.</typeparam>
    /// <param name="length">The number of elements.</param>
    /// <param name="createElement">Creates one element.</param>
    /// <returns>The array with a new object for each element.</returns>
    public static T[] Create<T>(int length, Func<T> createElement)
    {
        ArgumentNullException.ThrowIfNull(createElement);
        T[] array = new T[length];
        for (int i = 0; i < length; i++)
        {
            array[i] = createElement();
        }

        return array;
    }
}
