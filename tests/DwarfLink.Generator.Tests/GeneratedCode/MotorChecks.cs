using System;
using System.Linq;
using DwarfLink.Runtime;
using Mcu;
using Xunit;

/// <summary>Uses the generated code as in <c>PLAN.md</c>, section 7.</summary>
public static class MotorChecks
{
    /// <summary>Reads and writes the variables.</summary>
    /// <param name="elf">The path of the ELF file with the initial values.</param>
    public static void Run(string elf)
    {
        Firmware mcu = new Firmware(MemoryImage.FromElf(elf));

        // Initial values.
        Assert.Equal(1.5f, mcu.Motor.Speed);
        Assert.Equal(4, mcu.Motor.PolePairs);
        Assert.Equal(Mode.ModeRun, mcu.Motor.Mode);
        Assert.Equal(0.1f, mcu.Motor.Pid.Ki);
        Assert.Equal("motor0", mcu.Motor.Name.ReadCString());
        Assert.Equal(-5, mcu.Big);
        Assert.Equal(0.25, mcu.Ratio);
        Assert.True(mcu.Ready);
        Assert.Equal('x', (char)mcu.Letter);
        Assert.Equal(Led.LedBlue, mcu.Led);
        Assert.Equal(new byte[] { 1, 2, 3, 4 }, mcu.Table.ReadAll());
        Assert.Equal(7, mcu.Main.StaticCounter);
        Assert.Equal(3u, mcu.Main.MainFunction.LocalStatic);
        Assert.Equal(1.0f, mcu.PidPtr.Dereference().Kp);
        Assert.Equal(mcu.Motor.Pid.Address, mcu.PidPtr.TargetAddress);

        // Members, bit fields, arrays and pointers.
        mcu.Motor.Pid.Kp = 1.2f;
        mcu.Motor.Flags.Prescaler = 5;
        mcu.Motor.Flags.Trim = -3;
        mcu.Motor.Samples[3] = 100;
        mcu.Motor.Matrix[1][2] = -7;
        mcu.Grid[1][2] = 0.5f;
        mcu.Motors[1].Speed = 2;
        mcu.Led = Led.LedGreen;
        mcu.Main.StaticCounter = 0;
        mcu.MotorRef.TargetAddress = mcu.Motors.Address;
        Assert.Equal(1.2f, mcu.PidPtr.Dereference().Kp);
        Assert.Equal(5u, mcu.Motor.Flags.Prescaler);
        Assert.Equal(-3, mcu.Motor.Flags.Trim);
        Assert.Equal(new ushort[] { 0, 0, 0, 100, 0, 0, 0, 0 }, mcu.Motor.Samples.ReadAll());
        Assert.Equal(0.5f, mcu.Grid.ReadAll()[1][2]);
        Assert.Equal(2, mcu.MotorRef[1].Speed);
        Assert.Equal(Led.LedGreen, mcu.Led);
        Assert.Equal(0, mcu.Main.StaticCounter);
        Assert.Throws<NotSupportedException>(() => mcu.Table[0] = 1);

        // Snapshots.
        MotorValue motor = mcu.Motor.Read();
        Assert.Equal(1.5f, motor.Speed);
        Assert.Equal(4, motor.PolePairs);
        Assert.Equal(-7, motor.Matrix[1][2]);
        Assert.Equal(-3, motor.Flags.Trim);
        motor.Pid.Kd = 9;
        motor.Raw.F = 1.0f;
        Assert.Equal(0x3F800000u, motor.Raw.Word);
        mcu.Motors[0].Write(motor);
        Assert.Equal(9, mcu.Motors[0].Pid.Kd);
        Assert.Equal(4, mcu.Motors[0].PolePairs);
        Assert.Equal(1.0f, mcu.Motors[0].Raw.F);
        Assert.Equal(-7, mcu.Motors[0].Matrix[1][2]);
        mcu.Motors.WriteAll(new[] { new MotorValue(), motor });
        Assert.Equal(0, mcu.Motors[0].PolePairs);
        Assert.Equal(1.5f, mcu.Motors[1].Speed);

        // Unions: the last member that was written counts.
        RawValue raw = new RawValue { Word = 1 };
        raw.F = 2.0f;
        mcu.RawValue.Write(raw);
        Assert.Equal(0x40000000u, mcu.RawValue.Word);
        Assert.Equal(new byte[] { 0, 0, 0, 0x40 }, raw.Bytes);

        // Symbols.
        SymbolInfo speed = Firmware.Symbols["main.motor.speed"];
        Assert.Equal(mcu.Motor.Address, speed.Address);
        Assert.Equal((4, "volatile float", 0), (speed.Size, speed.TypeName, speed.BitSize));
        Assert.Equal(6, Firmware.Symbols["main.motor.flags.prescaler"].BitSize);
        Assert.Equal(Firmware.Symbols.Count, Firmware.Symbols.Select(symbol => symbol.Path).Distinct().Count());
    }
}
