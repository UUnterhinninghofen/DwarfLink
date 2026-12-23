using System;
using System.Collections.Generic;
using System.Globalization;
using DwarfLink.Runtime;

namespace LiveCheck;

/// <summary>
/// <c>LiveCheck symbols &lt;variant&gt;</c> prints the generated symbol table, for the comparison with gdb;
/// <c>LiveCheck run &lt;variant&gt; &lt;program&gt;</c> starts the test program and checks the generated code with it.
/// </summary>
internal static class Program
{
    private static int Main(string[] args)
    {
        // run.py generates one namespace per variant, so that one build has all of them.
        Type type = Type.GetType($"LiveCheck.{args[1]}.VariantChecks", throwOnError: true)!; // throws instead of returning null
        ProgramChecks checks = (ProgramChecks)(Activator.CreateInstance(type) ?? throw new InvalidOperationException(args[1]));
        if (args[0] == "symbols")
        {
            foreach (SymbolInfo symbol in checks.Symbols)
            {
                Console.WriteLine(string.Create(
                    CultureInfo.InvariantCulture,
                    $"{symbol.Path}\t{symbol.Address}\t{symbol.Size}\t{symbol.LeastSignificantBit}\t{symbol.BitSize}\t{symbol.TypeName}"));
            }

            return 0;
        }

        using TestProcess process = new TestProcess(args[2]);
        using ProcessMemory memory = new ProcessMemory(process.Id);
        IReadOnlyList<string> errors = checks.Run(process, memory);
        foreach (string error in errors)
        {
            Console.WriteLine(error);
        }

        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{checks.Count} checks, {errors.Count} errors"));
        return errors.Count == 0 ? 0 : 1;
    }
}
