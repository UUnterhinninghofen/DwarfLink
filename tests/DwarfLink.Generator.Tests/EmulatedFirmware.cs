using System;
using System.Buffers.Binary;
using System.Diagnostics;
using System.IO;
using DwarfLink.Runtime;

namespace DwarfLink.Generator.Tests;

/// <summary>A test firmware that runs in an emulator (<c>tools/prototype/rpc/serve.py</c>), and the access to its memory.</summary>
internal sealed class EmulatedFirmware : IMemoryAccess, IDisposable
{
    /// <summary>The environment variable with the Python that has the packages <c>unicorn</c> and <c>pyelftools</c>.</summary>
    internal const string PythonVariable = "DWARFLINK_EMULATOR_PYTHON";

    private readonly Process process;

    /// <summary>Starts a firmware.</summary>
    /// <param name="python">The path of Python.</param>
    /// <param name="elf">The path of the ELF file.</param>
    /// <param name="cpu">The CPU: <c>cm0</c> or <c>cm4</c>.</param>
    internal EmulatedFirmware(string python, string elf, string cpu)
    {
        ProcessStartInfo start = new ProcessStartInfo(python, [Path.Combine(AppContext.BaseDirectory, "prototype", "rpc", "serve.py"), elf, cpu])
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            UseShellExecute = false,
        };
        process = Process.Start(start) ?? throw new InvalidOperationException("Python does not start.");
    }

    /// <inheritdoc/>
    public void Read(ulong address, Span<byte> destination)
    {
        Send('R', address, destination.Length, []);
        process.StandardOutput.BaseStream.ReadExactly(destination);
    }

    /// <inheritdoc/>
    public void Write(ulong address, ReadOnlySpan<byte> source)
    {
        Send('W', address, source.Length, source);
        Span<byte> answer = stackalloc byte[1];
        process.StandardOutput.BaseStream.ReadExactly(answer);
    }

    /// <summary>Stops the firmware.</summary>
    public void Dispose()
    {
        process.StandardInput.Close();
        process.WaitForExit();
        process.Dispose();
    }

    private void Send(char kind, ulong address, int count, ReadOnlySpan<byte> data)
    {
        byte[] request = new byte[9 + data.Length];
        request[0] = (byte)kind;
        BinaryPrimitives.WriteUInt32LittleEndian(request.AsSpan(1), checked((uint)address));
        BinaryPrimitives.WriteInt32LittleEndian(request.AsSpan(5), count);
        data.CopyTo(request.AsSpan(9));
        process.StandardInput.BaseStream.Write(request);
        process.StandardInput.BaseStream.Flush();
    }
}
