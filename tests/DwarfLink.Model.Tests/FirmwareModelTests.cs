using System.IO;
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

    /// <summary>A file that is not an ELF file is reported with the exception of the model.</summary>
    [Fact]
    public void OtherFilesAreRejected()
    {
        string path = TestFirmware.GetPath(Path.Combine("expected", "fw_cm4_dwarf5.json"));

        ModelException exception = Assert.Throws<ModelException>(() => FirmwareModel.Load(path));

        Assert.Contains(path, exception.Message, System.StringComparison.Ordinal);
    }
}
