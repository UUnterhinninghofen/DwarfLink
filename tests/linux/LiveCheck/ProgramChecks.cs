using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using DwarfLink.Runtime;

namespace LiveCheck;

/// <summary>The checks of one variant; the derived classes come from <c>VariantChecks.cs.in</c>.</summary>
internal abstract class ProgramChecks
{
    private readonly List<string> errors = new List<string>();

    /// <summary>The generated symbol table.</summary>
    internal abstract SymbolCollection Symbols { get; }

    /// <summary>The number of comparisons so far.</summary>
    internal int Count { get; private set; }

    /// <summary>Runs all checks.</summary>
    /// <param name="process">The running program.</param>
    /// <param name="memory">Its memory.</param>
    /// <returns>The errors.</returns>
    internal IReadOnlyList<string> Run(TestProcess process, IMemoryAccess memory)
    {
        CheckReport(process.Execute("report"));
        CheckInitialValues(memory);
        process.Execute("step");
        CheckStep(memory);
        Write(memory);

        // The program looks at the written values with its own code.
        List<string> answer = process.Execute("check");
        Equal("ok", string.Join("; ", answer));
        return errors;
    }

    /// <summary>Checks the values from the initializers of the C code.</summary>
    /// <param name="memory">The memory of the program.</param>
    protected abstract void CheckInitialValues(IMemoryAccess memory);

    /// <summary>Checks the values after the command <c>step</c>.</summary>
    /// <param name="memory">The memory of the program.</param>
    protected abstract void CheckStep(IMemoryAccess memory);

    /// <summary>Writes the values that the command <c>check</c> expects.</summary>
    /// <param name="memory">The memory of the program.</param>
    protected abstract void Write(IMemoryAccess memory);

    /// <summary>Compares two values.</summary>
    /// <typeparam name="T">The type of the values.</typeparam>
    /// <param name="expected">The expected value.</param>
    /// <param name="actual">The value.</param>
    /// <param name="expression">The code of the value; from the compiler.</param>
    protected void Equal<T>(T expected, T actual, [CallerArgumentExpression(nameof(actual))] string expression = "")
    {
        Count++;
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
        {
            errors.Add(string.Create(CultureInfo.InvariantCulture, $"{expression}: expected {expected}, but was {actual}"));
        }
    }

    // Each line is "path address size", as the compiler computes them for the running program.
    private void CheckReport(List<string> lines)
    {
        Equal(true, lines.Count > 0);
        foreach (string line in lines)
        {
            string[] parts = line.Split(' ');
            string actual = Symbols.TryGetSymbol(parts[0], out SymbolInfo? symbol)
                ? string.Create(CultureInfo.InvariantCulture, $"{symbol.Path} 0x{symbol.Address:x} {symbol.Size}")
                : $"{parts[0]} is missing";
            Equal(line, actual);
        }
    }
}
