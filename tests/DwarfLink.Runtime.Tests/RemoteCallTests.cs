using System;
using Xunit;

namespace DwarfLink.Runtime.Tests;

/// <summary>Tests of <see cref="RemoteCaller"/>, <see cref="RemoteCall"/> and <see cref="PointerArgument{T}"/>.</summary>
public sealed class RemoteCallTests
{
    private readonly FakeServer server = new FakeServer();
    private readonly RemoteCaller caller;

    /// <summary>Creates a caller for a server that answers at once.</summary>
    public RemoteCallTests()
    {
        TargetMemory memory = new TargetMemory(server, isLittleEndian: true, addressSize: 4);
        caller = new RemoteCaller(memory, FakeServer.Address, FakeServer.RegistersSize) { Timeout = TimeSpan.FromMilliseconds(20) };
    }

    /// <summary>Small integers are extended to a register, the result comes back in the first register.</summary>
    [Fact]
    public void PassesValuesInRegisters()
    {
        server.Function = (function, stackSize) =>
        {
            Assert.Equal(0x101u, function);
            Assert.Equal(8u, stackSize);
            Assert.Equal([-3, 200, 1, 0], server.Memory.ReadArray<int>(FakeServer.Frame, 4));
            Assert.Equal(1.5, server.Memory.Read<double>(FakeServer.Frame + 16));
            server.Memory.Write(FakeServer.Frame, 0xFFFF_FFFEu);
        };

        RemoteCall call = caller.Prepare("f", 0x101, stackSize: 8, returnedSize: 0);
        call.Pass<sbyte>(0, -3);
        call.Pass<byte>(4, 200);
        call.Pass(8, true);
        call.Pass(16, 1.5);
        call.Execute();

        Assert.Equal((short)-2, call.Memory.Read<short>(call.GetAddress(0)));
    }

    /// <summary>A call takes six transfers, plus one that checks the server at the first call. The request number wraps around.</summary>
    [Fact]
    public void RepeatsCalls()
    {
        for (int i = 0; i < 300; i++)
        {
            caller.Prepare("f", 1, 0, 0).Execute();
        }

        Assert.Equal((300 * 6) + 1, server.TransferCount);
    }

    /// <summary>Arrays are copied to the target and back, constant ones only to the target.</summary>
    /// <param name="isTargetConst">Whether the function cannot change the data.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CopiesArrays(bool isTargetConst)
    {
        server.Function = (_, _) =>
        {
            uint address = server.Memory.Read<uint>(FakeServer.Frame);
            Assert.Equal([1, 2, 3], server.Memory.ReadArray<ushort>(address, 3));
            server.Memory.WriteArray<ushort>(address, [4, 5, 6]);
        };
        ushort[] values = [1, 2, 3];

        RemoteCall call = caller.Prepare("f", 1, 0, 0);
        call.PassPointer<ushort>(0, values, isTargetConst);
        call.Execute();

        Assert.Equal(isTargetConst ? [1, 2, 3] : [4, 5, 6], values);
    }

    /// <summary>Strings, single values, views, addresses and null are accepted for pointers.</summary>
    [Fact]
    public void ConvertsPointerArguments()
    {
        ValueArrayView<float> view = new ValueArrayView<float>(server.Memory, 0x1234, 2);
        PairView pair = new PairView(server.Memory, 0x4321);
        server.Function = (_, stackSize) =>
        {
            uint[] pointers = server.Memory.ReadArray<uint>(FakeServer.Frame, 6);
            Assert.Equal("Grüße", server.Memory.ReadCString(pointers[0], 20));
            Assert.Equal(2.5f, server.Memory.Read<float>(pointers[1]));
            Assert.Equal([0x1234u, 0x4321u, 0x77u, 0u], pointers[2..]);
        };

        RemoteCall call = caller.Prepare("f", 1, stackSize: 8, 0);
        call.PassPointer<byte>(0, "Grüße", true);
        call.PassPointer<float>(4, 2.5f, true);
        call.PassPointer<float>(8, view, false);
        call.PassStructPointer<int[]>(12, pair, 8, static (memory, address) => new PairView(memory, address), false);
        call.PassPointer(16, PointerArgument.At<int>(0x77), false);
        call.PassPointer<int>(20, null, false);
        call.Execute();

        Assert.Throws<NotSupportedException>(() => call.PassPointer<int>(0, "text", true));
    }

    /// <summary>A struct is split between registers and stack, and a large result is written to memory.</summary>
    [Fact]
    public void PassesAndReturnsStructs()
    {
        server.Function = (_, _) =>
        {
            uint returned = server.Memory.Read<uint>(FakeServer.Frame);
            Assert.Equal([7, 8], server.Memory.ReadArray<int>(FakeServer.Frame + 12, 2));
            server.Memory.WriteArray<int>(returned, [9, 10]);
        };

        RemoteCall call = caller.Prepare("f", 1, stackSize: 8, returnedSize: 8);
        call.PassStruct<int[]>([7, 8], 8, static (memory, address) => new PairView(memory, address), (12, 4), (16, 4));
        call.Execute();

        Assert.Equal([9, 10], new PairView(call.Memory, call.ReturnedAddress).Read());
    }

    /// <summary>Failures are reported with their reason.</summary>
    [Fact]
    public void ReportsErrors()
    {
        Assert.Equal(RemoteCallError.TooMuchData, GetError(() => caller.Prepare("f", 1, 0, 0).PassPointer<int>(0, new int[17], true)));

        server.Status = 3;
        Assert.Equal(RemoteCallError.Rejected, GetError(() => caller.Prepare("f", 1, 0, 0).Execute()));

        server.Function = (_, _) => server.Memory.Write(FakeServer.Address + 8, (ushort)0);
        server.IsAnswering = false;
        Assert.Equal(RemoteCallError.TargetReset, GetError(() => caller.Prepare("f", 1, 0, 0).Execute()));

        server.Function = null;
        server.Status = 0;
        Assert.Equal(RemoteCallError.NotStarted, GetError(() => caller.Prepare("f", 1, 0, 0).Execute()));
        Assert.Equal(RemoteCallError.Busy, GetError(() => caller.Prepare("f", 1, 0, 0).Execute()));

        server.Memory.Write(FakeServer.Address + 8, (ushort)0);
        server.Status = 1;
        Assert.Equal(RemoteCallError.NotReturned, GetError(() => caller.Prepare("f", 1, 0, 0).Execute()));

        server.Memory.Write(FakeServer.Address, 0u);
        RemoteCaller other = new RemoteCaller(server.Memory, FakeServer.Address, FakeServer.RegistersSize);
        Assert.Equal(RemoteCallError.NoServer, GetError(() => other.Prepare("f", 1, 0, 0)));
    }

    private static RemoteCallError GetError(Action action)
    {
        return Assert.Throws<RemoteCallException>(action).Error;
    }

    /// <summary>A view of a struct of two integers, as the generator writes it.</summary>
    private sealed class PairView(TargetMemory memory, ulong address) : StructView<int[]>(memory, address, 8)
    {
        /// <inheritdoc/>
        protected override int[] ReadMembers(TargetMemory block)
        {
            return block.ReadArray<int>(Address, 2);
        }

        /// <inheritdoc/>
        protected override void WriteMembers(TargetMemory block, int[] value)
        {
            block.WriteArray(Address, value);
        }
    }
}
