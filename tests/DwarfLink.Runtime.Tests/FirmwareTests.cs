using System;
using System.IO;
using System.Linq;
using DwarfLink.Model;
using Xunit;

namespace DwarfLink.Runtime.Tests;

/// <summary>
/// Reads the initial values of the test firmware from its ELF files, with addresses, offsets and bit positions from
/// the model: the runtime and the model must agree for every compiler, byte order and address size.
/// </summary>
public sealed class FirmwareTests
{
    private enum Mode
    {
        Off,
        Run = 2,
        Fault = -1,
    }

    private enum Led : byte
    {
        Blue = 200,
    }

    private enum Wide
    {
        Positive = 40000,
        Negative = -300,
    }

    /// <summary>Variables of base types and enumerations have their initial values.</summary>
    /// <param name="name">The name of the ELF file.</param>
    [Theory]
    [InlineData("fw_cm4_dwarf4")]
    [InlineData("fw_cm4_dwarf5")]
    [InlineData("fw_x64_dwarf3")]
    public void ScalarVariables(string name)
    {
        Firmware firmware = Firmware.Load(name);
        TargetMemory memory = firmware.Memory;

        Assert.Equal(-5L, memory.Read<long>(firmware.GetAddress("big")));
        Assert.Equal(0.25, memory.Read<double>(firmware.GetAddress("ratio")));
        Assert.True(memory.Read<bool>(firmware.GetAddress("ready")));
        Assert.Equal((byte)'x', memory.Read<byte>(firmware.GetAddress("letter")));
        Assert.Equal(0U, memory.Read<uint>(firmware.GetAddress("tick")));
        Assert.Equal(7, memory.Read<ushort>(firmware.GetAddress("static_counter")));
        Assert.Equal([1, 2, 3, 4], new ValueArrayView<byte>(memory.AsReadOnly(), firmware.GetAddress("table"), 4).ReadAll());

        // The size of an enumeration depends on the compiler: 1 byte with clang for ARM, 4 bytes with gcc.
        Variable led = firmware.GetVariable("led");
        Assert.Equal(200, led.Type.Size == 1 ? (int)memory.Read<Led>(led.Address) : memory.Read<int>(led.Address));
    }

    /// <summary>A struct is read through its members, a nested struct, an array and a pointer to one of its members.</summary>
    /// <param name="name">The name of the ELF file.</param>
    [Theory]
    [InlineData("fw_cm4_dwarf4")]
    [InlineData("fw_cm4_dwarf5")]
    [InlineData("fw_x64_dwarf3")]
    public void StructVariable(string name)
    {
        Firmware firmware = Firmware.Load(name);
        TargetMemory memory = firmware.Memory;
        Variable motor = firmware.GetVariable("motor");
        PidView pid = new PidView(memory, GetAddress(motor, "pid"));
        PointerView<PidView> pointer = new PointerView<PidView>(memory, firmware.GetAddress("pid_ptr"), 16, (m, a) => new PidView(m, a), isTargetConst: false);
        ulong mode = GetAddress(motor, "mode");

        Assert.Equal(1.5f, memory.Read<float>(GetAddress(motor, "speed")));
        Assert.Equal(4, memory.Read<short>(GetAddress(motor, "pole_pairs")));
        Assert.Equal(Mode.Run, GetMember(motor, "mode").Type.Size == 1 ? (Mode)memory.Read<sbyte>(mode) : memory.Read<Mode>(mode));
        Assert.Equal("motor0", new ValueArrayView<byte>(memory, GetAddress(motor, "name"), 12).ReadCString());
        Assert.Equal([1.0f, 0.1f, 0.0f, 0.0f], pid.Read());

        Assert.Equal(pid.Address, pointer.TargetAddress);
        pointer.Dereference().Kp = 1.2f;
        Assert.Equal(1.2f, pid.Kp);
        pid.Write([1, 2, 3, 4]);
        Assert.Equal([1f, 2f, 3f, 4f], pointer.Dereference().Read());
        Assert.Equal(4, memory.Read<short>(GetAddress(motor, "pole_pairs")));
    }

    /// <summary>The bit fields of a little-endian firmware are written without a change to their neighbors.</summary>
    /// <param name="name">The name of the ELF file.</param>
    [Theory]
    [InlineData("fw_cm4_dwarf4")]
    [InlineData("fw_cm4_dwarf5")]
    [InlineData("fw_x64_dwarf3")]
    public void LittleEndianBitFields(string name)
    {
        Firmware firmware = Firmware.Load(name);
        Variable motor = firmware.GetVariable("motor");
        ulong flags = GetAddress(motor, "flags");
        StructType type = (StructType)GetMember(motor, "flags").Type;

        WriteBits(firmware.Memory, flags, type, "enable", 1U);
        WriteBits(firmware.Memory, flags, type, "prescaler", 5U);
        WriteBits(firmware.Memory, flags, type, "trim", -3);
        WriteBits(firmware.Memory, flags, type, "count", 0xABCDU);

        // enable: bit 0, prescaler: bits 2 to 7, trim: bits 8 to 12, count: bits 16 to 31.
        Assert.Equal(1U | (5U << 2) | (0b11101U << 8) | (0xABCDU << 16), firmware.Memory.Read<uint>(flags));
        Assert.Equal(-3, ReadBits<int>(firmware.Memory, flags, type, "trim"));
        Assert.Equal(0U, ReadBits<uint>(firmware.Memory, flags, type, "dir"));
    }

    /// <summary>Bit fields that the compiler initialized are read in both byte orders; written values are read back.</summary>
    /// <param name="name">The name of the ELF file.</param>
    [Theory]
    [InlineData("edge_ppc_dwarf2")]
    [InlineData("edge_ppc_dwarf4")]
    [InlineData("edge_x64_dwarf4_types")]
    [InlineData("edge_x64_dwarf5")]
    public void InitializedBitFields(string name)
    {
        Firmware firmware = Firmware.Load(name);
        TargetMemory memory = firmware.Memory;
        Variable bits = firmware.GetVariable("bits");
        StructType type = (StructType)bits.Type;

        Assert.Equal(5, ReadBits<ushort>(memory, bits.Address, type, "low"));
        Assert.Equal(300, ReadBits<ushort>(memory, bits.Address, type, "middle"));
        Assert.Equal(-3, ReadBits<short>(memory, bits.Address, type, "high"));
        Assert.Equal(7, memory.Read<byte>(GetAddress(bits, "after")));

        WriteBits<ushort>(memory, bits.Address, type, "middle", 0b1_0101_0101);

        Assert.Equal(5, ReadBits<ushort>(memory, bits.Address, type, "low"));
        Assert.Equal(0b1_0101_0101, ReadBits<ushort>(memory, bits.Address, type, "middle"));
        Assert.Equal(-3, ReadBits<short>(memory, bits.Address, type, "high"));
        Assert.Equal(7, memory.Read<byte>(GetAddress(bits, "after")));
    }

    /// <summary>Numbers, arrays, pointers and strings are read in both byte orders.</summary>
    /// <param name="name">The name of the ELF file.</param>
    [Theory]
    [InlineData("edge_ppc_dwarf2")]
    [InlineData("edge_ppc_dwarf4")]
    [InlineData("edge_x64_dwarf4_types")]
    [InlineData("edge_x64_dwarf5")]
    public void VariablesInBothByteOrders(string name)
    {
        Firmware firmware = Firmware.Load(name);
        TargetMemory memory = firmware.Memory;
        Variable owner = firmware.GetVariable("owner");
        Variable tagged = firmware.GetVariable("tagged");
        CompositeMember label = ((CompositeType)tagged.Type).Members.Single(member => member.Name == "label");
        byte[] word = memory.ReadBytes(tagged.Address, 4);

        Assert.Equal(0x01020304U, memory.Read<uint>(tagged.Address));
        Assert.Equal(memory.IsLittleEndian ? 4 : 1, word[0]);
        Assert.Equal("label", new ValuePointerView<byte>(memory, tagged.Address + label.Offset, isTargetConst: true).ReadCString(100));
        Assert.Equal([1U, 2U, 3U, 4U, 5U], memory.ReadArray<uint>(firmware.GetAddress("declared_first"), 5));
        Assert.Equal(firmware.GetAddress("first_node"), new PointerView(memory, GetAddress(owner, "first")).TargetAddress);
        Assert.Equal(0UL, new PointerView(memory, firmware.GetAddress("handler")).TargetAddress);

        ulong wide = firmware.GetAddress("wide");
        memory.Write(wide, Wide.Negative);
        Assert.Equal(Wide.Negative, memory.Read<Wide>(wide));
        memory.Write(wide, Wide.Positive);
        Assert.Equal(Wide.Positive, memory.Read<Wide>(wide));
    }

    private static CompositeMember GetMember(Variable variable, string name)
    {
        return ((CompositeType)variable.Type).Members.Single(member => member.Name == name);
    }

    private static ulong GetAddress(Variable variable, string member)
    {
        return variable.Address + GetMember(variable, member).Offset;
    }

    private static T ReadBits<T>(TargetMemory memory, ulong address, StructType type, string name)
        where T : struct
    {
        CompositeMember member = type.Members.Single(member => member.Name == name);
        BitField bits = member.BitField ?? throw new InvalidOperationException($"'{name}' is not a bit field.");
        return memory.ReadBitField<T>(address + member.Offset, bits.StorageSize, bits.LeastSignificantBit, bits.BitSize);
    }

    private static void WriteBits<T>(TargetMemory memory, ulong address, StructType type, string name, T value)
        where T : struct
    {
        CompositeMember member = type.Members.Single(member => member.Name == name);
        BitField bits = member.BitField ?? throw new InvalidOperationException($"'{name}' is not a bit field.");
        memory.WriteBitField(address + member.Offset, bits.StorageSize, bits.LeastSignificantBit, bits.BitSize, value);
    }

    /// <summary>A test firmware: its model and the memory with its initial values.</summary>
    /// <param name="model">The model.</param>
    /// <param name="memory">The memory.</param>
    private sealed class Firmware(FirmwareModel model, TargetMemory memory)
    {
        /// <summary>The memory.</summary>
        internal TargetMemory Memory { get; } = memory;

        /// <summary>Loads a test firmware.</summary>
        /// <param name="name">The name of the ELF file without extension.</param>
        /// <returns>The firmware.</returns>
        internal static Firmware Load(string name)
        {
            string path = Path.Combine(AppContext.BaseDirectory, "testfirmware", name + ".elf");
            FirmwareModel model = FirmwareModel.Load(path);
            return new Firmware(model, new TargetMemory(MemoryImage.FromElf(path), model.IsLittleEndian, model.AddressSize));
        }

        /// <summary>Finds a variable that is defined at file level.</summary>
        /// <param name="name">The C name.</param>
        /// <returns>The variable.</returns>
        internal Variable GetVariable(string name)
        {
            return model.Units.SelectMany(unit => unit.Variables).Single(variable => variable.Name == name);
        }

        /// <summary>Finds the address of a variable that is defined at file level.</summary>
        /// <param name="name">The C name.</param>
        /// <returns>The address.</returns>
        internal ulong GetAddress(string name)
        {
            return GetVariable(name).Address;
        }
    }

    /// <summary>What the generator will write for <c>Pid_t</c>, reduced to one property and with an array as snapshot.</summary>
    private sealed class PidView(TargetMemory memory, ulong address) : StructView<float[]>(memory, address, 16)
    {
        internal float Kp
        {
            get => Memory.Read<float>(Address);
            set => Memory.Write(Address, value);
        }

        protected override float[] ReadMembers(TargetMemory block)
        {
            return block.ReadArray<float>(Address, 4);
        }

        protected override void WriteMembers(TargetMemory block, float[] value)
        {
            block.WriteArray(Address, value);
        }
    }
}
