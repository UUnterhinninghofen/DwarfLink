using System;
using DwarfLink.Runtime;
using Mcu;
using Xunit;

/// <summary>Uses the code generated from the special cases, with both byte orders.</summary>
public static class EdgeCaseChecks
{
    /// <summary>Reads and writes the variables.</summary>
    /// <param name="elf">The path of the ELF file with the initial values.</param>
    public static void Run(string elf)
    {
        MemoryImage image = MemoryImage.FromElf(elf);
        Firmware mcu = new Firmware(image);

        // Bit fields across byte borders.
        Assert.Equal((5, 300, -3, 7), (mcu.Bits.Low, mcu.Bits.Middle, mcu.Bits.High, mcu.Bits.After));
        BitsValue bits = mcu.Bits.Read();
        Assert.Equal((5, 300, -3, 7), (bits.Low, bits.Middle, bits.High, bits.After));
        bits.Middle = 511;
        mcu.Bits.Write(bits);
        Assert.Equal((5, 511, -3, 7), (mcu.Bits.Low, mcu.Bits.Middle, mcu.Bits.High, mcu.Bits.After));
        Assert.Throws<ArgumentOutOfRangeException>(() => mcu.Bits.Middle = 512);

        // The members of the unnamed union; the snapshot keeps the pointer next to it.
        Assert.Equal(0x01020304u, mcu.Tagged.Word);
        Assert.Equal("label", mcu.Tagged.Label.ReadCString(100));
        TaggedValue tagged = mcu.Tagged.Read();
        byte[] bytes = tagged.Bytes;
        Array.Reverse(bytes);
        tagged.Bytes = bytes;
        mcu.Tagged.Write(tagged);
        Assert.Equal(0x04030201u, mcu.Tagged.Word);
        Assert.Equal("label", mcu.Tagged.Label.ReadCString(100));

        // Recursive types, three dimensions, and a flexible array.
        Assert.Equal(mcu.FirstNode.Address, mcu.Owner.First.Dereference().Address);
        mcu.Matrices[3][1][2] = 9;
        Assert.Equal(9, mcu.Matrices.ReadAll()[3][1][2]);
        mcu.Packet.TargetAddress = mcu.Matrices.Address;
        PacketView packet = mcu.Packet.Dereference();
        packet.Data.WithLength(4)[3] = 0x0102;
        Assert.Equal(0x0102, packet.Data.WithLength(4).ReadAll()[3]);
        Assert.Equal(0, packet.Read().Length);

        // Two types of one name.
        mcu.LocalFirst.B = 1;
        mcu.LocalSecond.C = 2;
        Assert.Equal((2, 4), (mcu.LocalFirst.Size, mcu.LocalSecond.Size));
        Assert.Equal(new uint[] { 1, 2, 3, 4, 5 }, mcu.DeclaredFirst.ReadAll());
        Assert.Equal(0ul, mcu.Handler.TargetAddress);
    }
}
