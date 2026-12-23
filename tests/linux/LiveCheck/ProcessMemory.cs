using System;
using System.Globalization;
using System.IO;
using DwarfLink.Runtime;
using Microsoft.Win32.SafeHandles;

namespace LiveCheck;

/// <summary>The memory of a running process of Linux as the transport, in the place of a debug probe.</summary>
/// <remarks>
/// See proc_pid_mem(5). Linux allows the access to the parent of the process (ptrace(2), "ptrace_scope").
/// </remarks>
internal sealed class ProcessMemory : IMemoryAccess, IDisposable
{
    private readonly SafeFileHandle file;

    /// <summary>Opens the memory of a process.</summary>
    /// <param name="processId">The process.</param>
    internal ProcessMemory(int processId)
    {
        string path = string.Create(CultureInfo.InvariantCulture, $"/proc/{processId}/mem");
        file = File.OpenHandle(path, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite);
    }

    /// <inheritdoc />
    public void Read(ulong address, Span<byte> destination)
    {
        int count = RandomAccess.Read(file, destination, checked((long)address));
        if (count != destination.Length)
        {
            throw new IOException($"Only {count} of {destination.Length} bytes at 0x{address:X} can be read.");
        }
    }

    /// <inheritdoc />
    public void Write(ulong address, ReadOnlySpan<byte> source)
    {
        RandomAccess.Write(file, source, checked((long)address));
    }

    /// <inheritdoc />
    public void Dispose()
    {
        file.Dispose();
    }
}
