using DwarfLink.Runtime;
using Mcu;
using Xunit;

/// <summary>Uses the code generated with <c>writableConst</c>.</summary>
public static class WritableConstChecks
{
    /// <summary>Writes <c>const</c> data.</summary>
    /// <param name="elf">The path of the ELF file with the initial values.</param>
    public static void Run(string elf)
    {
        Firmware mcu = new Firmware(MemoryImage.FromElf(elf));

        mcu.Motor.PolePairs = 8;
        mcu.Table[0] = 10;
        mcu.Table.WriteAll(new byte[] { 10, 20, 30, 40 });

        Assert.Equal(8, mcu.Motor.PolePairs);
        Assert.Equal(20, mcu.Table[1]);
    }
}
