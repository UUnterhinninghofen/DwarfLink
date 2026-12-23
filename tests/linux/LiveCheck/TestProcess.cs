using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace LiveCheck;

/// <summary>The running test program (<c>program/main.c</c>), which obeys commands on its standard input.</summary>
internal sealed class TestProcess : IDisposable
{
    private readonly Process process;

    /// <summary>Starts the program.</summary>
    /// <param name="path">The ELF file.</param>
    internal TestProcess(string path)
    {
        ProcessStartInfo start = new ProcessStartInfo(path)
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
        };
        process = Process.Start(start) ?? throw new InvalidOperationException($"'{path}' does not start.");
    }

    /// <summary>The number of the process.</summary>
    internal int Id => process.Id;

    /// <summary>Gives a command and waits until the program has executed it.</summary>
    /// <param name="command">The command.</param>
    /// <returns>The lines of the answer.</returns>
    internal List<string> Execute(string command)
    {
        process.StandardInput.WriteLine(command);
        process.StandardInput.Flush();
        List<string> lines = new List<string>();
        while (process.StandardOutput.ReadLine() is string line)
        {
            if (line == "done")
            {
                return lines;
            }

            lines.Add(line);
        }

        throw new IOException($"The program ended during the command '{command}'.");
    }

    /// <inheritdoc />
    public void Dispose()
    {
        // The end of the input ends the program.
        process.StandardInput.Close();
        process.WaitForExit();
        process.Dispose();
    }
}
