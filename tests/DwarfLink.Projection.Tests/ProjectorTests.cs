using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using DwarfLink.Model;
using Xunit;

namespace DwarfLink.Projection.Tests;

/// <summary>Tests of <see cref="Projector"/> with the test firmware and the C# target.</summary>
public sealed class ProjectorTests
{
    private static readonly BaseType number = new BaseType("int", BaseTypeEncoding.SignedInteger, 4);

    /// <summary>The access paths of <c>PLAN.md</c>, section 4, for every grouping.</summary>
    /// <param name="grouping">The grouping.</param>
    /// <param name="expected">Some of the paths.</param>
    [Theory]
    [InlineData("hybrid", "Motor;Main.StaticCounter;Main.MainFunction.LocalStatic;HalTick")]
    [InlineData("perUnit", "Main.Motor;Main.StaticCounter;Main.MainFunction.LocalStatic;Hal.HalTick")]
    [InlineData("flat", "Motor;StaticCounter;Main.MainFunction.LocalStatic;HalTick")]
    [InlineData("sourceTree", "Application.Main.Motor;Application.Main.MainFunction.LocalStatic;Drivers.Hal.HalTick")]
    public void Groupings(string grouping, string expected)
    {
        FirmwareView view = Project("fw_cm4_dwarf5", $$"""{ "grouping": "{{grouping}}" }""");

        List<string> paths = GetVariables(view.Root, string.Empty).Select(variable => variable.Path).ToList();

        Assert.Equal(20, paths.Count);
        Assert.Subset(paths.ToHashSet(), expected.Split(';').ToHashSet());
    }

    /// <summary>Names, types and offsets of the members of a struct.</summary>
    [Fact]
    public void Members()
    {
        FirmwareView view = Project("fw_cm4_dwarf5");

        CompositeView motor = view.Composites.Single(composite => composite.Path == "struct Motor");
        Assert.Equal(("MotorView", "MotorValue", "Mcu", false), (motor.ViewName, motor.SnapshotName, motor.Namespace, motor.HasOverlappingMembers));
        MemberView speed = motor.Members[0];
        Assert.Equal(("Speed", "speed", "volatile float", 0, "float", true), (speed.Name, speed.CName, speed.CType, speed.Offset, speed.Type.Name, speed.IsWritable));
        Assert.StartsWith("Application/types.h:", speed.Location, StringComparison.Ordinal);
        MemberView polePairs = motor.Members[1];
        Assert.Equal((true, false), (polePairs.IsConst, polePairs.IsWritable));
        TypeView matrix = motor.Members.Single(member => member.Name == "Matrix").Type;
        Assert.Equal((2, 6, 3, "sbyte"), (matrix.Length, matrix.Size, matrix.Element?.Length, matrix.Element?.Element?.Name));
        TypeView activePid = motor.Members.Single(member => member.Name == "ActivePid").Type;
        Assert.Equal((TypeKind.PointerTo, "PidView"), (activePid.Kind, activePid.Element?.Composite?.ViewName));
        Assert.Null(motor.Members.Single(member => member.Name == "Callback").Type.Element);
        Assert.Equal("MotorAnonView", motor.Members.Single(member => member.Name == "Anon").Type.Composite?.ViewName);
        Assert.True(view.Composites.Single(composite => composite.Path == "union Raw_t").HasOverlappingMembers);
    }

    /// <summary>With <see cref="Profile.WritableConst"/> <c>const</c> data gets setters, but is still marked as <c>const</c>.</summary>
    [Fact]
    public void WritableConst()
    {
        FirmwareView view = Project("fw_cm4_dwarf5", """{ "writableConst": true }""");

        Assert.True(view.IsConstWritable);
        MemberView polePairs = view.Composites.Single(composite => composite.ViewName == "MotorView").Members[1];
        Assert.Equal((true, true), (polePairs.IsConst, polePairs.IsWritable));
    }

    /// <summary>Enums have the integer type of their size and sign.</summary>
    [Fact]
    public void Enums()
    {
        FirmwareView view = Project("fw_cm4_dwarf5");

        EnumView mode = view.Enums.Single(enumeration => enumeration.Name == "Mode");
        Assert.Equal("int", mode.UnderlyingType);
        Assert.Equal("uint", view.Enums.Single(enumeration => enumeration.Name == "Led").UnderlyingType);
        Assert.Equal(["ModeOff=0", "ModeIdle=1", "ModeRun=2", "ModeFault=-1"], mode.Items.Select(item => $"{item.Name}={item.Value}"));
    }

    /// <summary>Different types of one name get the name of their file, and repeated static locals a number.</summary>
    [Fact]
    public void EqualNamesInC()
    {
        FirmwareView view = Project("edge_x64_dwarf5");

        Assert.Contains("FirstLocalView", view.Composites.Select(composite => composite.ViewName));
        Assert.Contains("struct second.Local", view.Composites.Select(composite => composite.Path));
        GroupView use = view.Root.Groups.Single(group => group.Name == "First").Groups.Single(group => group.Name == "UseFunction");
        Assert.Equal(["first.use.repeated", "first.use.repeated#2"], use.Variables.Select(variable => variable.Path));
        Assert.Equal(["Repeated", "Repeated2"], use.Variables.Select(variable => variable.Name));
    }

    /// <summary>The members of an unnamed union belong to the struct around it, which then keeps the bytes in snapshots.</summary>
    [Fact]
    public void UnnamedMembers()
    {
        FirmwareView view = Project("edge_ppc_dwarf4");

        CompositeView tagged = view.Composites.Single(composite => composite.Path == "struct Tagged_t");
        Assert.Equal(["Word:0", "Bytes:0", "Label:4"], tagged.Members.Select(member => $"{member.Name}:{member.Offset}"));
        Assert.True(tagged.HasOverlappingMembers);
        MemberView data = view.Composites.Single(composite => composite.Path == "struct Packet_t").Members[1];
        Assert.Equal((0, 2, false), (data.Type.Length, data.Offset, data.IsInSnapshot));
        Assert.DoesNotContain(view.Composites, composite => composite.Path.Contains("anon ", StringComparison.Ordinal));
    }

    /// <summary>Symbols have the C path of variables and members, whatever the grouping.</summary>
    [Fact]
    public void Symbols()
    {
        FirmwareView view = Project("fw_cm4_dwarf5", """{ "grouping": "flat", "naming": { "rename": { "main.motor": "Drive" } } }""");

        Dictionary<string, SymbolView> symbols = view.Symbols.ToDictionary(symbol => symbol.Path);
        Assert.Equal(symbols["main.motor"].Address + 16, symbols["main.motor.pid.ki"].Address);
        Assert.Equal((4, "float"), (symbols["main.motor.pid.ki"].Size, symbols["main.motor.pid.ki"].CType));
        Assert.Equal(6, symbols["main.motor.flags.prescaler"].BitField?.BitSize);
        Assert.True(symbols.ContainsKey("main.main.local_static"));
        Assert.Contains(view.Root.Variables, variable => variable.Name == "Drive");
    }

    /// <summary>The files and folders of every layout.</summary>
    /// <param name="files">The value of <c>files</c>.</param>
    /// <param name="folders">The value of <c>folders</c>.</param>
    /// <param name="expected">Some of the files.</param>
    [Theory]
    [InlineData("perType", "flat", "Firmware.cs;Firmware.Symbols.cs;MainUnit.cs;MainMainFunction.cs;MotorView.cs;MotorValue.cs;Mode.cs")]
    [InlineData("perType", "byKind", "Firmware.cs;Groups/MainUnit.cs;Structs/MotorView.cs;Snapshots/MotorValue.cs;Enums/Mode.cs")]
    [InlineData("perType", "sourceTree", "Firmware.cs;Application/MainUnit.cs;Application/MotorView.cs;Application/Mode.cs")]
    [InlineData("perUnit", "flat", "Firmware.cs;Main.cs;Types.cs;Control.cs")]
    [InlineData("perUnit", "sourceTree", "Firmware.cs;Application/Main.cs;Application/Types.cs;Application/Control.cs")]
    [InlineData("single", "byKind", "Firmware.cs")]
    public void Files(string files, string folders, string expected)
    {
        FirmwareView view = Project("fw_cm4_dwarf5", $$"""{ "files": "{{files}}", "folders": "{{folders}}" }""");

        HashSet<string> paths = view.Files.Select(file => file.Path).ToHashSet();
        Assert.Equal(view.Files.Count, paths.Count);
        Assert.Subset(paths, expected.Split(';').ToHashSet());
        if (files != "perType")
        {
            Assert.Equal(expected.Split(';').Length, paths.Count);
        }

        int items = 2 + CountGroups(view.Root) + (2 * view.Composites.Count) + view.Enums.Count;
        Assert.Equal(items, view.Files.Sum(file => file.Namespaces.Sum(part => part.Items.Count)));
    }

    /// <summary>Types can be in a namespace for the file that declares them.</summary>
    [Fact]
    public void TypesByHeader()
    {
        FirmwareView view = Project("fw_cm4_dwarf5", """{ "typePlacement": "byHeader", "files": "single" }""");

        Assert.Equal(["Mcu", "Mcu.Types", "Mcu.Control"], view.Namespaces);
        Assert.Equal("Mcu.Types", view.Enums[0].Namespace);
        Assert.Equal("Mcu.Control", view.Composites.Single(composite => composite.ViewName == "PairView").Namespace);
        Assert.Equal(["Mcu", "Mcu.Types", "Mcu.Control"], view.Files.Single().Namespaces.Select(part => part.Name));
    }

    /// <summary>Only what the selected units use is generated.</summary>
    [Fact]
    public void Filter()
    {
        FirmwareView view = Project("fw_cm4_dwarf5", "{}", new SourceFilter(["**/control.c"], []));

        Assert.Equal(["MotorRef", "Pair", "SharedCounter", "SpeedPid"], view.Root.Variables.Select(variable => variable.Name).Order());
        Assert.Contains(view.Composites, composite => composite.ViewName == "MotorView");
        Assert.Contains("include", Assert.Single(Project("fw_cm4_dwarf5", "{}", new SourceFilter(["x"], [])).Warnings), StringComparison.Ordinal);
    }

    /// <summary>Static locals and snapshots can be left out.</summary>
    [Fact]
    public void Switches()
    {
        FirmwareView view = Project("fw_cm4_dwarf5", """{ "includeStaticLocals": false, "generateSnapshots": false }""");

        Assert.Empty(view.Root.Groups.Single(group => group.Name == "Main").Groups);
        Assert.False(view.HasSnapshots);
        Assert.DoesNotContain(view.Files, file => file.Path == "MotorValue.cs");
    }

    /// <summary>Keywords are escaped, and names that the runtime uses get a suffix.</summary>
    [Fact]
    public void KeywordsAndReservedNames()
    {
        FirmwareModel model = CreateModel(("a.c", ["class", "Memory", "my$name", "Symbols"]));

        FirmwareView view = Projector.Project(model, "test.elf", TestTargets.ReadTarget("csharp"), TestTargets.ReadProfile("csharp", "c-names"));

        Assert.Equal(["@class", "Memory_", "my_name", "Symbols_"], view.Root.Variables.Select(variable => variable.Name));
    }

    /// <summary>Two C names that become equal are an error that names both, or get a number.</summary>
    [Fact]
    public void Collisions()
    {
        FirmwareModel model = CreateModel(("a.c", ["motor_speed", "motorSpeed", "motor_speed_"]));

        string message = Assert.Throws<ProjectionException>(() => Project(model)).Message;
        Assert.Equal(2, message.Split('\n').Length);
        Assert.Contains("'a.motor_speed' and 'a.motorSpeed' both get the name 'MotorSpeed'", message, StringComparison.Ordinal);

        FirmwareView numbered = Project(model, """{ "collisions": "suffix" }""");
        Assert.Equal(["MotorSpeed", "MotorSpeed2", "MotorSpeed3"], numbered.Root.Variables.Select(variable => variable.Name));

        FirmwareView renamed = Project(model, """{ "naming": { "rename": { "a.motorSpeed": "Second", "a.motor_speed_": "Third", "a.x": "X" } } }""");
        Assert.Equal(["MotorSpeed", "Second", "Third"], renamed.Root.Variables.Select(variable => variable.Name));
        Assert.Contains("'a.x'", Assert.Single(renamed.Warnings), StringComparison.Ordinal);
    }

    /// <summary>In a language without upper and lower case, names that only differ in it collide.</summary>
    [Fact]
    public void CaseInsensitiveLanguage()
    {
        TargetDefinition target = TestTargets.ReadTarget("csharp");
        target = target with { Identifiers = target.Identifiers with { CaseSensitive = false } };
        FirmwareModel model = CreateModel(("a.c", ["speed", "Speed"]));

        Assert.Throws<ProjectionException>(() => Projector.Project(model, "test.elf", target, TestTargets.ReadProfile("csharp", "c-names")));
        Assert.NotNull(Projector.Project(model, "test.elf", TestTargets.ReadTarget("csharp"), TestTargets.ReadProfile("csharp", "c-names")));
    }

    /// <summary>In MATLAB a name cannot start with an underscore, and the escaped keyword can be the name of another element.</summary>
    [Fact]
    public void NamesOfMatlab()
    {
        FirmwareModel model = CreateModel(("a.c", ["_count", "end", "1x", "speed", "Speed", "delete"]));

        Assert.Equal(["x_count", "end_", "x1x", "speed", "Speed", "delete_"], ProjectForMatlab(model, "c-names").Root.Variables.Select(variable => variable.Name));
        Assert.Throws<ProjectionException>(() => ProjectForMatlab(CreateModel(("a.c", ["end", "end_"])), "c-names"));
    }

    /// <summary>In MATLAB each type has its own file in the folder of its package, and the file has the name of the type.</summary>
    [Fact]
    public void FilesOfMatlab()
    {
        EnumType error = new EnumType("Error", 1, false, [new Enumerator("Error", 1)], false, null);
        EnumType other = new EnumType("error", 1, false, [], false, null);

        FirmwareView view = ProjectForMatlab(CreateModel([error]), "c-names", """{ "namespace": "company.mcu" }""");

        Assert.Equal(["+company/+mcu/Firmware.m", "+company/+mcu/FirmwareSymbols.m", "+company/+mcu/Error.m"], view.Files.Select(file => file.Path));
        Assert.Equal("FirmwareSymbols", view.SymbolsName);
        Assert.Equal("Error_", view.Enums[0].Items[0].Name);
        Assert.Same(view.Enums[0], view.Root.Variables[0].Type.Enumeration);
        Assert.Throws<ProjectionException>(() => ProjectForMatlab(CreateModel([error, other]), "c-names"));
    }

    /// <summary>Units of the same file name get the name of their folder; a unit with the name of a variable gets its suffix.</summary>
    [Fact]
    public void UnitNames()
    {
        FirmwareModel model = CreateModel(("left/main.c", ["-counter"]), ("right/main.c", ["-counter"]), ("motor.c", ["motor", "-state"]));

        FirmwareView view = Project(model);

        Assert.Equal(["LeftMain", "RightMain", "MotorUnit"], view.Root.Groups.Select(group => group.Name));
        Assert.Equal(["LeftMainUnit", "RightMainUnit", "MotorUnit"], view.Root.Groups.Select(group => group.TypeName));
        Assert.Equal("left/main.counter", view.Root.Groups[0].Variables[0].Path);
        FirmwareView flat = Project(model, """{ "grouping": "flat" }""");
        Assert.Equal(["LeftMainCounter", "RightMainCounter", "Motor", "State"], flat.Root.Variables.Select(variable => variable.Name));
    }

    /// <summary>A variable that several units define (<c>-fcommon</c>) is generated once.</summary>
    [Fact]
    public void CommonVariables()
    {
        FirmwareModel model = CreateModel(("a.c", ["x"]), ("b.c", ["x"]));

        Assert.Equal("a.x", Assert.Single(Project(model).Root.Variables).Path);
    }

    /// <summary>A profile is checked against what the language allows.</summary>
    [Fact]
    public void LayoutRules()
    {
        TargetDefinition target = TestTargets.ReadTarget("csharp") with { Layout = new LayoutRules { Files = [FileLayout.PerType] } };
        Profile profile = TestTargets.ReadProfile("csharp", "idiomatic", """{ "files": "single" }""");

        ProjectionException exception = Assert.Throws<ProjectionException>(() => Projector.Project(CreateModel(), "test.elf", target, profile));

        Assert.Contains("'files'", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>Data of a type that the language does not have can be accessed as bytes.</summary>
    [Fact]
    public void OpaqueData()
    {
        BaseType complex = new BaseType("_Complex float", BaseTypeEncoding.Other, 8);
        FirmwareModel model = CreateModel([complex, new PointerType(complex, false, 4), new ArrayType(complex, [2]), new OpaqueType("reference", null)]);

        FirmwareView view = Project(model);

        Assert.Equal([TypeKind.Opaque, TypeKind.PointerTo, TypeKind.Array], view.Root.Variables.Select(variable => variable.Type.Kind));
        Assert.Null(view.Root.Variables[1].Type.Element);
        Assert.Contains("a.v3", Assert.Single(view.Warnings), StringComparison.Ordinal);
    }

    /// <summary>The functions with their parameters; what belongs to the RPC server is hidden.</summary>
    [Fact]
    public void Functions()
    {
        FirmwareView view = ProjectFunctions("functions_cm4_dwarf5", """{ "naming": { "rename": { "functions.add": "Sum2" } } }""");

        FunctionGroupView group = Assert.IsType<FunctionGroupView>(view.Functions);
        Assert.Equal(("FirmwareFunctions", "functions.rpc", 80), (group.TypeName, group.ServerPath, group.RegistersSize));
        Assert.Equal(["Sum2", "Count", "Negate"], group.Functions.Take(3).Select(function => function.Name));
        FunctionView apply = group.Functions.Single(function => function.CName == "apply");
        Assert.Equal("int32_t apply(int32_t (*f)(int32_t, int32_t), int32_t a, int32_t b)", apply.Signature);
        Assert.Equal(1ul, apply.Address & 1);
        Assert.Equal(["f", "a", "b"], apply.Parameters.Select(parameter => parameter.Name));
        Assert.Null(apply.Parameters[0].Type.Element);
        Assert.Equal(2, group.Functions.Single(function => function.CName == "spread").Parameters[5].Parts.Count);
        Assert.True(group.Functions.Single(function => function.CName == "make_record").Result?.IsThroughMemory);
        Assert.Null(group.Functions.Single(function => function.CName == "count").Result);
        Assert.DoesNotContain(group.Functions, function => function.CName is "main" or "twice" or "_start" or "dwarflink_rpc_poll");
        string note = Assert.Single(view.Notes);
        Assert.Contains("functions.print (variable arguments), functions.halt (does not return)", note, StringComparison.Ordinal);
        Assert.Equal(["Calls", "Idle", "Pid"], view.Root.Variables.Select(variable => variable.Name).Order());
        Assert.Empty(view.Root.Groups);
    }

    /// <summary>The profile and the filter for units decide about the functions.</summary>
    [Fact]
    public void FunctionSelections()
    {
        FirmwareView all = ProjectFunctions("functions_cm0_dwarf4", """{ "functions": "all" }""");
        Assert.Contains(all.Functions?.Functions ?? [], function => function.CName == "twice");
        FirmwareView none = ProjectFunctions("functions_cm0_dwarf4", """{ "functions": "none" }""");
        Assert.Null(none.Functions);
        Assert.Empty(none.Notes);
        Assert.DoesNotContain(none.Composites, composite => composite.ViewName == "RecordView");
        Assert.Null(ProjectFunctions("functions_cm0_dwarf4", "{}", new SourceFilter([], ["**/functions.c"])).Functions);
        Assert.Null(ProjectFunctions("signatures_cm0_dwarf4", "{}").Functions);

        FirmwareView withoutSnapshots = ProjectFunctions("functions_cm0_dwarf4", """{ "generateSnapshots": false }""");
        Assert.DoesNotContain(withoutSnapshots.Functions?.Functions ?? [], function => function.CName == "scale");
        Assert.Contains("functions.scale (struct by value needs 'generateSnapshots')", Assert.Single(withoutSnapshots.Notes), StringComparison.Ordinal);
    }

    /// <summary>Every test ELF can be projected with both profiles without a warning.</summary>
    /// <param name="target">The name of the target.</param>
    /// <param name="profile">The name of the profile.</param>
    [Theory]
    [InlineData("csharp", "idiomatic")]
    [InlineData("csharp", "c-names")]
    [InlineData("matlab", "idiomatic")]
    [InlineData("matlab", "c-names")]
    public void AllTestFirmware(string target, string profile)
    {
        foreach (string path in Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "testfirmware"), "*.elf"))
        {
            FirmwareView view = Projector.Project(FirmwareModel.Load(path, new ModelOptions { IncludeFunctions = true }), Path.GetFileName(path), TestTargets.ReadTarget(target), TestTargets.ReadProfile(target, profile));

            Assert.Empty(view.Warnings);
            Assert.NotEmpty(view.Root.Variables);
        }
    }

    private static FirmwareView Project(string name, string options = "{}", SourceFilter? filter = null)
    {
        FirmwareModel model = FirmwareModel.Load(Path.Combine(AppContext.BaseDirectory, "testfirmware", name + ".elf"));
        return Projector.Project(model, name + ".elf", TestTargets.ReadTarget("csharp"), TestTargets.ReadProfile("csharp", "idiomatic", options), filter);
    }

    private static FirmwareView ProjectFunctions(string name, string options, SourceFilter? filter = null)
    {
        FirmwareModel model = FirmwareModel.Load(Path.Combine(AppContext.BaseDirectory, "testfirmware", name + ".elf"), new ModelOptions { IncludeFunctions = true });
        return Projector.Project(model, name + ".elf", TestTargets.ReadTarget("csharp"), TestTargets.ReadProfile("csharp", "idiomatic", options), filter);
    }

    private static FirmwareView Project(FirmwareModel model, string options = "{}")
    {
        return Projector.Project(model, "test.elf", TestTargets.ReadTarget("csharp"), TestTargets.ReadProfile("csharp", "idiomatic", options));
    }

    private static FirmwareView ProjectForMatlab(FirmwareModel model, string profile, string options = "{}")
    {
        return Projector.Project(model, "test.elf", TestTargets.ReadTarget("matlab"), TestTargets.ReadProfile("matlab", profile, options));
    }

    // A name with "-" in front is static.
    private static FirmwareModel CreateModel(params (string Path, string[] Names)[] units)
    {
        ulong address = 0x1000;
        return new FirmwareModel
        {
            IsLittleEndian = true,
            AddressSize = 4,
            Units = units.Select(unit => new FirmwareUnit
            {
                File = new SourceFile(unit.Path, "/" + unit.Path),
                Variables = unit.Names.Select(name => CreateVariable(name.TrimStart('-'), number, !name.StartsWith('-'), name.StartsWith('-') ? address += 4 : 0)).ToList(),
                Functions = [],
            }).ToList(),
            Types = [],
            RemovedVariables = [],
        };
    }

    private static FirmwareModel CreateModel(IEnumerable<ModelType> types)
    {
        FirmwareUnit unit = new FirmwareUnit
        {
            File = new SourceFile("a.c", "/a.c"),
            Variables = types.Select((type, i) => CreateVariable(string.Create(CultureInfo.InvariantCulture, $"v{i}"), type, true, 0)).ToList(),
            Functions = [],
        };
        return new FirmwareModel { IsLittleEndian = true, AddressSize = 4, Units = [unit], Types = [], RemovedVariables = [] };
    }

    private static Variable CreateVariable(string name, ModelType type, bool isExternal, ulong address)
    {
        return new Variable { Name = name, Address = address, Type = type, TypeName = "T", IsConst = false, IsExternal = isExternal, Location = null };
    }

    private static IEnumerable<(string Path, VariableView Variable)> GetVariables(GroupView group, string path)
    {
        return group.Variables.Select(variable => (path + variable.Name, variable)).Concat(group.Groups.SelectMany(child => GetVariables(child, path + child.Name + ".")));
    }

    private static int CountGroups(GroupView group)
    {
        return group.Groups.Sum(child => 1 + CountGroups(child));
    }
}
