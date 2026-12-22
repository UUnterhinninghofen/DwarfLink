using System;
using DwarfLink.Runtime;
using Mcu;
using Xunit;

/// <summary>Calls the functions of <c>testfirmware/Functions/functions.c</c>.</summary>
public static class FunctionChecks
{
    /// <summary>Calls the functions of a running firmware.</summary>
    /// <param name="access">The memory of the firmware.</param>
    /// <param name="add">The address of the function <c>add</c>.</param>
    public static void Run(IMemoryAccess access, ulong add)
    {
        Firmware mcu = new Firmware(access);
        FirmwareFunctions functions = mcu.Functions;
        functions.Caller.Timeout = TimeSpan.FromSeconds(20);

        // Numbers, enums and Booleans, in registers and on the stack.
        Assert.Equal(-3, functions.Add(2, -5));
        functions.Count();
        functions.Count();
        Assert.Equal(2, mcu.Calls);
        Assert.Equal(7, functions.Negate(-7));
        Assert.True(functions.IsRunning(Mode.ModeRun));
        Assert.False(functions.IsRunning(Mode.ModeStop));
        Assert.Equal(Mode.ModeFault, functions.Fail());
        Assert.Equal(200 + (1L << 40) + 3 + 1000000 + 65535, functions.Mix(200, -(1L << 40), 3, 1e6, 65535, 1L << 41));
        Assert.Equal(45, functions.FirstOfTwo(6));
        Assert.Equal(45, functions.SecondOfTwo(6));
        Assert.Equal(5, functions.Apply(add, 2, 3));

        // Structs and unions by value.
        PidValue scaled = functions.Scale(mcu.Pid.Read(), 0.5f);
        Assert.Equal((0.5f, 0.25f, 0f), (scaled.Kp, scaled.Ki, scaled.Kd));
        PointValue mirrored = functions.Mirror(new PointValue { X = 1, Y = 2 });
        Assert.Equal((2d, 1d), (mirrored.X, mirrored.Y));
        Assert.Equal(0x44223311u, functions.Swap(new WordValue { Word = 0x11223344 }).Word);
        BlockValue block = new BlockValue();
        block.Bytes[0] = 100;
        block.Bytes[11] = 50;
        Assert.Equal(383.75, functions.Spread(0.5f, new PointValue { X = 1, Y = 2 }, 0.25f, 10, 20, block, 200));

        // Pointers: a string, arrays, a single struct, and data of the firmware.
        RecordValue record = functions.MakeRecord(42, 2.5, "motor");
        Assert.Equal((42, 2.5), (record.Id, record.Value));
        Assert.Equal("motor\0\0\0"u8.ToArray(), record.Name);
        Assert.Equal(65538u, functions.Sum(new ushort[] { 1, 2, 65535 }, 3));
        int[] values = { 5, -1, 3 };
        functions.Sort(values, 3);
        Assert.Equal(new[] { -1, 3, 5 }, values);
        functions.SetPid(new PidValue { Kp = 7 });
        Assert.Equal(7, mcu.Pid.Kp);
        functions.SetPid(mcu.Pid);
        Assert.Equal(mcu.Pid.Address, functions.KpOf(mcu.Pid));
        Assert.Equal(0u, functions.KpOf(null));

        // Last, because it never returns.
        functions.Caller.Timeout = TimeSpan.FromSeconds(0.2);
        Assert.Equal(RemoteCallError.NotReturned, Assert.Throws<RemoteCallException>(functions.Hang).Error);
        Assert.Equal(RemoteCallError.Busy, Assert.Throws<RemoteCallException>(() => functions.Add(1, 1)).Error);
    }
}
