using System.IO;
using System.Linq;
using Xunit;

namespace DwarfLink.Model.Tests;

/// <summary>Tests what the comparison with the reference files does not show: options, errors and the identity of types.</summary>
public sealed class FirmwareModelTests
{
    /// <summary>A type from a header is one object in all units that include it.</summary>
    /// <param name="name">The name of the ELF file.</param>
    [Theory]
    [InlineData("fw_cm4_dwarf4")]
    [InlineData("fw_cm4_dwarf5")]
    [InlineData("fw_x64_dwarf3")]
    public void TypesOfHeadersAreMerged(string name)
    {
        FirmwareModel model = TestFirmware.Load(name);

        StructType motor = Assert.IsType<StructType>(model.GetVariable("motor").Type);
        PointerType motorReference = Assert.IsType<PointerType>(model.GetVariable("motor_ref").Type);
        Assert.Same(motor, motorReference.Target);
        Assert.Same(motor.Members.Single(member => member.Name == "pid").Type, model.GetVariable("speed_pid").Type);
        Assert.Same(model.GetVariable("tick").Type, model.GetVariable("hal_tick").Type);
        Assert.Equal(model.Types.Count, model.Types.Select(type => type.Name).Distinct().Count());
    }

    /// <summary>A recursive type is merged, and a type that one unit only declares is the definition of the other unit.</summary>
    /// <param name="name">The name of the ELF file.</param>
    [Theory]
    [InlineData("edge_ppc_dwarf2")]
    [InlineData("edge_ppc_dwarf4")]
    [InlineData("edge_x64_dwarf4_types")]
    [InlineData("edge_x64_dwarf5")]
    public void DeclarationsAreCompleted(string name)
    {
        FirmwareModel model = TestFirmware.Load(name);

        StructType node = Assert.IsType<StructType>(model.GetVariable("second_node").Type);
        Assert.Same(node, model.GetVariable("first_node").Type);
        Assert.Same(node, Assert.IsType<PointerType>(node.Members[1].Type).Target);
        ModelType owner = model.GetVariable("owner").Type;
        Assert.Same(owner, Assert.IsType<PointerType>(node.Members[2].Type).Target);
        Assert.Same(owner, Assert.IsType<PointerType>(model.GetVariable("owner_ref").Type).Target);
        Assert.DoesNotContain(model.Types, type => type.IsIncomplete);
    }

    /// <summary>Types of the same name with different members stay separate.</summary>
    [Fact]
    public void DifferentTypesOfOneNameStaySeparate()
    {
        FirmwareModel model = TestFirmware.Load("edge_x64_dwarf5");

        Assert.NotSame(model.GetVariable("local_first").Type, model.GetVariable("local_second").Type);
        Assert.Equal(2, model.Types.Count(type => type.Name == "Local"));
    }

    /// <summary>Functions and the types that only they use are read on request.</summary>
    [Fact]
    public void FunctionsAreOptional()
    {
        FirmwareModel without = TestFirmware.Load("functions_cm4_dwarf5");
        FirmwareModel with = TestFirmware.Load("functions_cm4_dwarf5", new ModelOptions { IncludeFunctions = true });

        Assert.All(without.Units, unit => Assert.Empty(unit.Subprograms));
        Assert.DoesNotContain(without.Types, type => type.Name == "Record_t");
        FirmwareFunction scale = with.Units.SelectMany(unit => unit.Subprograms).Single(function => function.Name == "scale");
        Assert.Same(with.GetVariable("pid").Type, scale.ResultType);
        Assert.Same(scale.ResultType, scale.Parameters[0].Type);
        Assert.Contains(with.Types, type => type.Name == "Record_t");
        Assert.DoesNotContain(with.Units.SelectMany(unit => unit.Subprograms), function => function.Name == "removed");
    }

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

    /// <summary>Static locals can be left out.</summary>
    [Fact]
    public void StaticLocalsAreOptional()
    {
        FirmwareModel model = FirmwareModel.Load(TestFirmware.GetPath("fw_cm4_dwarf5.elf"), new ModelOptions { IncludeStaticLocals = false });

        Assert.All(model.Units, unit => Assert.Empty(unit.Functions));
        Assert.NotEmpty(model.Units[0].Variables);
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

    /// <summary>Variables that the linker removed are left out, but not one at the address 0 that they get, or without a symbol.</summary>
    /// <param name="name">The name of the ELF file.</param>
    [Theory]
    [InlineData("removed_cm4_dwarf5")]
    [InlineData("removed_x64_dwarf4")]
    public void RemovedVariablesAreLeftOut(string name)
    {
        FirmwareModel model = TestFirmware.Load(name);

        FirmwareUnit unit = Assert.Single(model.Units);
        Assert.Equal(["used_at_zero", "used_static", "used_static_bss"], unit.Variables.Select(variable => variable.Name).Order());
        Assert.Equal(0UL, model.GetVariable("used_at_zero").Address);
        Assert.Equal("used_local", Assert.Single(Assert.Single(unit.Functions).StaticLocals).Name);
        Assert.Equal(["removed_array", "removed_global", "removed_local"], model.RemovedVariables.Order());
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
