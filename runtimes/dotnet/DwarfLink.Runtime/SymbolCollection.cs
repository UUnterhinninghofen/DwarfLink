using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace DwarfLink.Runtime;

/// <summary>The symbols of a firmware, found by their path. They are enumerated in the order in which they were given.</summary>
public sealed class SymbolCollection : IReadOnlyCollection<SymbolInfo>
{
    private readonly List<SymbolInfo> symbols = new List<SymbolInfo>();
    private readonly Dictionary<string, SymbolInfo> symbolsByPath = new Dictionary<string, SymbolInfo>(StringComparer.Ordinal);

    /// <summary>Initializes the collection.</summary>
    /// <param name="symbols">The symbols.</param>
    /// <exception cref="ArgumentException">Two symbols have the same path.</exception>
    public SymbolCollection(IEnumerable<SymbolInfo> symbols)
    {
        ArgumentNullException.ThrowIfNull(symbols);
        foreach (SymbolInfo symbol in symbols)
        {
            symbolsByPath.Add(symbol.Path, symbol);
            this.symbols.Add(symbol);
        }
    }

    /// <inheritdoc/>
    public int Count => symbols.Count;

    /// <summary>Finds a symbol.</summary>
    /// <param name="path">The path of C names; upper and lower case are different.</param>
    /// <returns>The symbol.</returns>
    /// <exception cref="KeyNotFoundException">There is no symbol with this path.</exception>
    public SymbolInfo this[string path] => TryGetSymbol(path, out SymbolInfo? symbol)
        ? symbol
        : throw new KeyNotFoundException($"The firmware has no symbol \"{path}\".");

    /// <summary>Finds a symbol that may not exist.</summary>
    /// <param name="path">The path of C names; upper and lower case are different.</param>
    /// <param name="symbol">Receives the symbol.</param>
    /// <returns>Whether there is a symbol with this path.</returns>
    public bool TryGetSymbol(string path, [NotNullWhen(true)] out SymbolInfo? symbol)
    {
        return symbolsByPath.TryGetValue(path, out symbol);
    }

    /// <inheritdoc/>
    public IEnumerator<SymbolInfo> GetEnumerator()
    {
        return symbols.GetEnumerator();
    }

    /// <inheritdoc/>
    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }
}
