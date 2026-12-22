using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace DwarfLink.Runtime.Tests;

/// <summary>Tests of the views and of <see cref="SymbolCollection"/>.</summary>
public sealed class ViewTests
{
    private const ulong Base = 0x1000;

    private readonly RecordingAccess access = RecordingAccess.Create(Base, new byte[0x100]);
    private readonly TargetMemory memory;

    /// <summary>Creates 256 bytes of little-endian memory.</summary>
    public ViewTests()
    {
        memory = new TargetMemory(access, isLittleEndian: true, addressSize: 4);
    }

    /// <summary>Each element is one transfer, all elements together are one transfer.</summary>
    [Fact]
    public void ValueArray()
    {
        ValueArrayView<ushort> array = new ValueArrayView<ushort>(memory, Base, 4);

        array.WriteAll([1, 2, 3, 4]);
        array[2] = 30;

        Assert.Equal(30, array[2]);
        Assert.Equal([1, 2, 30, 4], array.ReadAll());
        Assert.Equal(["W 0x1000 8", "W 0x1004 2", "R 0x1004 2", "R 0x1000 8"], access.Transfers);
        Assert.Equal(8, array.Size);
        Assert.Throws<ArgumentOutOfRangeException>(() => array[4]);
        Assert.Throws<ArgumentOutOfRangeException>(() => array[-1] = 0);
        Assert.Throws<ArgumentException>(() => array.WriteAll([1, 2, 3]));
    }

    /// <summary>A flexible array has no elements until its length is given.</summary>
    [Fact]
    public void FlexibleArrays()
    {
        memory.WriteArray<ushort>(Base, [1, 2, 3, 4]);
        ValueArrayView<ushort> values = new ValueArrayView<ushort>(memory, Base, 0);
        ArrayView<PairView, PairValue> pairs = new ArrayView<PairView, PairValue>(memory, Base, 0, 4, (m, a) => new PairView(m, a));

        Assert.Throws<ArgumentOutOfRangeException>(() => values[0]);
        Assert.Throws<ArgumentOutOfRangeException>(() => pairs[0]);
        Assert.Equal([1, 2, 3], values.WithLength(3).ReadAll());
        Assert.Equal([new PairValue(1, 2), new PairValue(3, 4)], pairs.WithLength(2).ReadAll());
        Assert.Equal(4, ((ArrayView<PairView>)pairs).WithLength(2)[1].B);
    }

    /// <summary>Data without a .NET type is available as bytes.</summary>
    [Fact]
    public void Opaque()
    {
        OpaqueView view = new OpaqueView(memory, Base + 2, 3);

        view.Write([1, 2, 3]);

        Assert.Equal([1, 2, 3], view.Read());
        Assert.Equal(["W 0x1002 3", "R 0x1002 3"], access.Transfers);
        Assert.Throws<ArgumentException>(() => view.Write([1, 2]));
    }

    /// <summary>The members of a union snapshot share its bytes, which are a copy.</summary>
    /// <param name="isLittleEndian">The byte order.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void UnionSnapshot(bool isLittleEndian)
    {
        byte[] bytes = isLittleEndian ? [4, 3, 2, 1] : [1, 2, 3, 4];
        UnionValue value = new UnionValue(bytes, isLittleEndian);
        bytes[0] = 99;

        Assert.Equal(0x01020304u, value.Word);
        value.Word = 0x05060708;
        byte[] copy = value.GetBytes();
        Assert.Equal(isLittleEndian ? [8, 7, 6, 5] : [5, 6, 7, 8], copy);
        copy[0] = 99;
        Assert.Equal(0x05060708u, value.Word);
        Assert.Equal(0u, new UnionValue(null, isLittleEndian).Word);
        Assert.Throws<ArgumentException>(() => new UnionValue([1, 2, 3], isLittleEndian));
    }

    /// <summary>Every element of a new array is an object of its own.</summary>
    [Fact]
    public void NewSnapshotArray()
    {
        int[][] rows = SnapshotArray.Create(3, () => new int[2]);

        Assert.Equal(3, rows.Length);
        Assert.All(rows, row => Assert.Equal(2, row.Length));
        Assert.NotSame(rows[0], rows[1]);
    }

    /// <summary>The rows of a two-dimensional array are arrays, and the whole array is one transfer.</summary>
    [Fact]
    public void MultiDimensionalArray()
    {
        ArrayView<ValueArrayView<short>, short[]> grid = new ArrayView<ValueArrayView<short>, short[]>(
            memory, Base, 2, 6, (m, a) => new ValueArrayView<short>(m, a, 3));

        grid.WriteAll([[1, 2, 3], [4, 5, 6]]);
        grid[1][2] = -6;

        Assert.Equal(["W 0x1000 12", "W 0x100A 2"], access.Transfers);
        Assert.Equal([4, 5, -6], grid[1].ReadAll());
        Assert.Equal([[1, 2, 3], [4, 5, -6]], grid.ReadAll());
        Assert.Throws<ArgumentException>(() => grid.WriteAll([[1, 2, 3], [4, 5]]));
        Assert.Equal([[1, 2, 3], [4, 5, -6]], grid.ReadAll());
    }

    /// <summary>A snapshot is one transfer; writing it includes <c>const</c> members and clears the padding.</summary>
    [Fact]
    public void StructSnapshot()
    {
        memory.WriteBytes(Base, [0xEE, 0xEE, 0xEE, 0xEE]);
        access.Transfers.Clear();
        PairView pair = new PairView(memory, Base);

        pair.Write(new PairValue(1, 0x0203));

        Assert.Equal([1, 0, 3, 2], pair.ReadRaw());
        Assert.Equal(new PairValue(1, 0x0203), pair.Read());
        Assert.Equal(["W 0x1000 4", "R 0x1000 4", "R 0x1000 4"], access.Transfers);
        pair.WriteRaw([5, 0, 6, 0]);
        Assert.Equal(5, pair.A);
        Assert.Equal(6, pair.B);
        Assert.Throws<ArgumentException>(() => pair.WriteRaw([1]));
    }

    /// <summary>Data that is <c>const</c> cannot be written, neither as a whole nor through its parts.</summary>
    [Fact]
    public void ConstDataIsReadOnly()
    {
        ArrayView<PairView, PairValue> array = new ArrayView<PairView, PairValue>(memory.AsReadOnly(), Base, 2, 4, (m, a) => new PairView(m, a));

        Assert.Throws<NotSupportedException>(() => array[0].A = 1);
        Assert.Throws<NotSupportedException>(() => array[0].Write(new PairValue(1, 2)));
        Assert.Throws<NotSupportedException>(() => array[0].WriteRaw(new byte[4]));
        Assert.Throws<NotSupportedException>(() => array.WriteAll(new PairValue[2]));
        Assert.Empty(access.Transfers);
        Assert.Equal(new PairValue[2], array.ReadAll());
    }

    /// <summary>With the option for writable <c>const</c> data, arrays, structs, pointers and pointer targets can be written.</summary>
    [Fact]
    public void ConstDataIsWritableWithOption()
    {
        TargetMemory unlocked = new TargetMemory(access, isLittleEndian: true, addressSize: 4, isConstWritable: true);
        TargetMemory constMemory = unlocked.AsReadOnly();
        ArrayView<PairView, PairValue> array = new ArrayView<PairView, PairValue>(constMemory, Base, 2, 4, (m, a) => new PairView(m, a));
        PointerView<PairView> pointer = new PointerView<PairView>(constMemory, Base + 0x10, 4, (m, a) => new PairView(m, a), isTargetConst: true);
        ValuePointerView<ushort> valuePointer = new ValuePointerView<ushort>(constMemory, Base + 0x10, isTargetConst: true);

        array.WriteAll([new PairValue(1, 2), new PairValue(3, 4)]);
        array[0].A = 10;
        pointer.TargetAddress = array[1].Address;
        pointer.Dereference().A = 30;
        valuePointer[1] = 40;

        Assert.True(unlocked.IsConstWritable);
        Assert.False(constMemory.IsReadOnly);
        Assert.Equal([new PairValue(10, 2), new PairValue(30, 40)], array.ReadAll());
        Assert.False(memory.IsConstWritable);
    }

    /// <summary>A pointer to a struct is followed, indexed in both directions and changed.</summary>
    [Fact]
    public void PointerToStruct()
    {
        memory.WriteArray<ushort>(Base + 0x10, [1, 2, 3, 4, 5, 6]);
        PointerView<PairView> pointer = new PointerView<PairView>(memory, Base, 4, (m, a) => new PairView(m, a), isTargetConst: false);

        Assert.Throws<InvalidOperationException>(() => pointer.Dereference());
        Assert.Throws<InvalidOperationException>(() => pointer[1]);

        pointer.TargetAddress = Base + 0x14;
        PairView target = pointer.Dereference();

        Assert.Equal(Base, pointer.Address);
        Assert.Equal(Base + 0x14, pointer.Read());
        Assert.Equal(4, target.B);
        Assert.Equal(2, pointer[-1].B);
        Assert.Equal(6, pointer[1].B);
        Assert.Equal(6, pointer.AsArray(2)[1].B);
        pointer.Write(0);
        Assert.Equal(4, target.B);
    }

    /// <summary>A pointer to a number is followed, indexed and written through.</summary>
    [Fact]
    public void PointerToValue()
    {
        memory.WriteArray<int>(Base + 0x10, [1, 2, 3]);
        ValuePointerView<int> pointer = new ValuePointerView<int>(memory, Base, isTargetConst: false);
        Assert.Throws<InvalidOperationException>(() => pointer.Dereference());
        pointer.TargetAddress = Base + 0x14;

        pointer[0] = 20;
        pointer[-1]--;

        Assert.Equal(20, pointer.Dereference());
        Assert.Equal([0, 20, 3], memory.ReadArray<int>(Base + 0x10, 3));
        Assert.Equal([20, 3], pointer.AsArray(2).ReadAll());
        Assert.Throws<InvalidOperationException>(() => pointer.ReadCString(10));
    }

    /// <summary>Whether the pointer is <c>const</c> and whether its target is <c>const</c> are independent, as in C.</summary>
    [Fact]
    public void ConstPointersAndConstTargets()
    {
        memory.WriteAddress(Base, Base + 0x10);
        ValuePointerView<int> constPointer = new ValuePointerView<int>(memory.AsReadOnly(), Base, isTargetConst: false);
        ValuePointerView<int> pointerToConst = new ValuePointerView<int>(memory, Base, isTargetConst: true);
        PointerView<PairView> structToConst = new PointerView<PairView>(memory, Base, 4, (m, a) => new PairView(m, a), isTargetConst: true);

        Assert.Throws<NotSupportedException>(() => constPointer.TargetAddress = 0);
        constPointer[0] = 5;
        Assert.Equal(5, pointerToConst[0]);
        Assert.Throws<NotSupportedException>(() => pointerToConst[0] = 6);
        Assert.Throws<NotSupportedException>(() => pointerToConst.AsArray(1)[0] = 6);
        Assert.Throws<NotSupportedException>(() => structToConst.Dereference().A = 6);
        pointerToConst.TargetAddress = Base + 0x20;
        Assert.Equal(Base + 0x20, constPointer.TargetAddress);
    }

    /// <summary>Pointer arithmetic wraps around at the address size of the target.</summary>
    [Fact]
    public void PointerArithmeticWrapsAround()
    {
        PointerView<PairView> pointer = new PointerView<PairView>(memory, Base, 4, (m, a) => new PairView(m, a), isTargetConst: false);
        pointer.TargetAddress = 0xFFFF_FFFC;

        Assert.Equal(Base, pointer[(long)(Base + 4) / 4].Address);
        pointer.TargetAddress = 4;
        Assert.Equal(0xFFFF_FFFCUL, pointer[-2].Address);
    }

    /// <summary>Arrays of pointers and pointers to pointers are combined from the same views.</summary>
    [Fact]
    public void PointersToPointers()
    {
        PointerView<PairView> CreatePointer(TargetMemory m, ulong a)
        {
            return new PointerView<PairView>(m, a, 4, (m2, a2) => new PairView(m2, a2), isTargetConst: false);
        }

        ArrayView<PointerView<PairView>, ulong> table = new ArrayView<PointerView<PairView>, ulong>(memory, Base, 2, 4, CreatePointer);
        PointerView<PointerView<PairView>> pointer = new PointerView<PointerView<PairView>>(memory, Base + 8, 4, CreatePointer, isTargetConst: false);

        table.WriteAll([Base + 0x20, Base + 0x30]);
        pointer.TargetAddress = table.Address;
        pointer[1].Dereference().B = 7;

        Assert.Equal([Base + 0x20, Base + 0x30], table.ReadAll());
        Assert.Equal(7, memory.Read<ushort>(Base + 0x32));
    }

    /// <summary>Strings are read from character pointers and character arrays.</summary>
    [Fact]
    public void Strings()
    {
        memory.WriteBytes(Base + 0x10, [.. "motor0\0xyz"u8]);
        memory.WriteAddress(Base, Base + 0x10);

        Assert.Equal("motor0", new ValuePointerView<byte>(memory, Base, isTargetConst: true).ReadCString(100));
        Assert.Equal("motor0", new ValuePointerView<sbyte>(memory, Base, isTargetConst: true).ReadCString(100));
        Assert.Equal("motor0", new ValueArrayView<sbyte>(memory, Base + 0x10, 10).ReadCString());
        Assert.Equal("mot", new ValueArrayView<byte>(memory, Base + 0x10, 3).ReadCString());
        Assert.Throws<InvalidOperationException>(() => new ValueArrayView<short>(memory, Base, 3).ReadCString());
    }

    /// <summary>Symbols are found by path and keep their order.</summary>
    [Fact]
    public void Symbols()
    {
        SymbolInfo speed = new SymbolInfo("main.motor.speed", 0x20000000, 4, "float");
        SymbolInfo tick = new SymbolInfo("hal.tick", 0x20000100, 4, "uint32_t");
        SymbolCollection symbols = new SymbolCollection([speed, tick]);

        Assert.Equal([speed, tick], symbols.ToArray());
        Assert.Equal(2, symbols.Count);
        Assert.Same(speed, symbols["main.motor.speed"]);
        Assert.False(symbols.TryGetSymbol("main.motor.Speed", out _));
        Assert.Contains("nothing", Assert.Throws<KeyNotFoundException>(() => symbols["nothing"]).Message, StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(() => new SymbolCollection([speed, speed]));
    }

    private readonly record struct PairValue(byte A, ushort B);

    /// <summary>What the generator will write for <c>struct { uint8_t a; const uint16_t b; }</c>, but with a setter for <c>b</c>.</summary>
    private sealed class PairView(TargetMemory memory, ulong address) : StructView<PairValue>(memory, address, 4)
    {
        internal byte A
        {
            get => Memory.Read<byte>(Address);
            set => Memory.Write(Address, value);
        }

        internal ushort B
        {
            get => Memory.Read<ushort>(Address + 2);
            set => Memory.Write(Address + 2, value);
        }

        protected override PairValue ReadMembers(TargetMemory block)
        {
            PairView view = new PairView(block, Address);
            return new PairValue(view.A, view.B);
        }

        protected override void WriteMembers(TargetMemory block, PairValue value)
        {
            // Data of const members is const for the view, but not for the copy.
            PairView view = new PairView(block.AsReadOnly(), Address);
            view.A = value.A;
            view.B = value.B;
        }
    }

    private sealed class UnionValue : RawSnapshot
    {
        internal UnionValue(byte[]? bytes, bool isLittleEndian)
            : base(bytes, 4, isLittleEndian, 4)
        {
        }

        internal uint Word
        {
            get => Memory.Read<uint>(0);
            set => Memory.Write(0, value);
        }
    }
}
