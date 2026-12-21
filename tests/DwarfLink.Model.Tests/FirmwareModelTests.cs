using System.IO;
using System.Linq;
using Xunit;

namespace DwarfLink.Model.Tests;

/// <summary>Tests loading and the properties of the target.</summary>
public sealed class FirmwareModelTests
{
    /// <summary>The model states byte order and address size of the target.</summary>
    /// <param name="name">The name of the ELF file.</param>
    /// <param name="isLittleEndian">The expected byte order.</param>
    /// <param name="addressSize">The expected address size.</param>
    [Theory]
    [InlineData("fw_cm4_dwarf5", true, 4)]
    [InlineData("fw_x64_dwarf3", true, 8)]
    [InlineData("edge_ppc_dwarf4", false, 4)]
    public void TargetPropertiesAreRead(string name, bool isLittleEndian, int addressSize)
    {
        FirmwareModel model = TestFirmware.Load(name);

        Assert.Equal(isLittleEndian, model.IsLittleEndian);
        Assert.Equal(addressSize, model.AddressSize);
    }

    /// <summary>File-static variables belong to their unit, and base types are read through typedefs and qualifiers.</summary>
    [Fact]
    public void TypeChainIsFollowed()
    {
        FirmwareModel model = TestFirmware.Load("fw_cm4_dwarf5");

        Assert.Equal("Application/main.c", model.Units[0].File.Path);
        Assert.False(model.GetVariable("static_counter").IsExternal);
        BaseType tick = Assert.IsType<BaseType>(model.GetVariable("tick").Type);
        Assert.Equal(("unsigned int", BaseTypeEncoding.UnsignedInteger, 4UL), (tick.Name, tick.Encoding, tick.Size));
    }

    /// <summary>Bit fields have the same absolute position whatever the DWARF version, and enumerators keep their sign.</summary>
    /// <param name="name">The name of the ELF file.</param>
    [Theory]
    [InlineData("edge_x64_dwarf4_types")]
    [InlineData("edge_x64_dwarf5")]
    public void MembersAndEnumeratorsAreRead(string name)
    {
        FirmwareModel model = TestFirmware.Load(name);

        StructType bits = Assert.IsType<StructType>(model.GetVariable("bits").Type);
        Assert.Equal("Bits_t", bits.Name);
        Assert.Equal([0, 3, 12], bits.Members.Take(3).Select(member => ((int)member.Offset * 8) + Assert.NotNull(member.BitField).LeastSignificantBit));
        EnumType wide = Assert.IsType<EnumType>(model.GetVariable("wide").Type);
        Assert.Equal([-300, 40000], wide.Enumerators.Select(enumerator => enumerator.Value));
    }

    /// <summary>Arrays have all dimensions, and <c>const</c> elements make the variable <c>const</c>, whatever the compiler.</summary>
    /// <param name="name">The name of the ELF file.</param>
    [Theory]
    [InlineData("edge_ppc_dwarf4")]
    [InlineData("edge_x64_dwarf5")]
    public void ArraysAreNormalized(string name)
    {
        FirmwareModel model = TestFirmware.Load(name);

        Assert.Equal([4, 2, 3], Assert.IsType<ArrayType>(model.GetVariable("matrices").Type).Dimensions);
        Assert.True(model.GetVariable("declared_first").IsConst);
    }

    /// <summary>A file that is not an ELF file is reported with the exception of the model.</summary>
    [Fact]
    public void OtherFilesAreRejected()
    {
        string path = TestFirmware.GetPath(Path.Combine("expected", "fw_cm4_dwarf5.json"));

        ModelException exception = Assert.Throws<ModelException>(() => FirmwareModel.Load(path));

        Assert.Contains(path, exception.Message, System.StringComparison.Ordinal);
    }
}
