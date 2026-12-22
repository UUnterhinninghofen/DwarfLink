# Getting started

DwarfLink reads the debug information of a firmware (ELF file with DWARF) and
generates classes for a program on the PC, with one property per global
variable. The transport to the target is yours: a debug probe, a serial
protocol, a simulation.

This page uses C#. For MATLAB, read step 1 and then [MATLAB](matlab.md).

## 1. Build

DwarfLink needs the .NET 10 SDK. It is not published as a package yet, so clone it
with its submodule and build it:

```sh
git clone --recurse-submodules https://github.com/UUnterhinninghofen/DwarfLink.git
cd DwarfLink
dotnet publish src/DwarfLink.Cli -c Release -o publish
```

The command is `publish/dwarflink` (Windows: `publish\dwarflink.exe`).

Build the firmware with debug information (`-g`), and use the ELF file from before
it is stripped or converted to HEX. Optimization does not matter: the addresses of
global variables are always known.

## 2. Generate

Without any configuration:

```sh
dwarflink --elf firmware.elf --target csharp --out Generated
```

For regular use put a project file `dwarflink.json` next to the firmware and run
`dwarflink` there, for example after each build:

```json
{
  "elf": "build/firmware.elf",
  "include": ["**/Application/**"],
  "outputs": [
    { "target": "csharp", "out": "../pc/Generated", "options": { "namespace": "Mcu" } }
  ]
}
```

[Configuration](configuration.md) describes all settings. DwarfLink only writes files
whose content has changed, removes files that it no longer generates, and does not
touch files that it has not written. It lists its files in `.dwarflink-files`,
which belongs into version control together with them.

## 3. Use

Add the generated files to a project that references `DwarfLink.Runtime`
(`runtimes/dotnet/DwarfLink.Runtime`), and implement `IMemoryAccess` for your
transport, or start with `MemoryImage`, which contains the initial values of the
ELF file:

```csharp
using System;
using DwarfLink.Runtime;
using Mcu;

IMemoryAccess link = MemoryImage.FromElf("firmware.elf");
Firmware mcu = new Firmware(link);

float speed = mcu.Motor.Speed;                      // one transfer
mcu.Motor.Pid.Kp = 1.2f;                            // member of a nested struct
mcu.Motor.Flags.Prescaler = 5;                      // bit field: read, change, write
ushort[] samples = mcu.Motor.Samples.ReadAll();     // whole array in one transfer
mcu.Grid[1][2] = 0.5f;                              // two dimensions
PidView active = mcu.PidPtr.Dereference();          // follow a pointer
string name = mcu.Motor.Name.ReadCString();         // char array
mcu.Main.StaticCounter = 0;                         // file-static variable: in its unit
uint calls = mcu.Main.MainFunction.LocalStatic;     // static local variable

PidValue pid = mcu.SpeedPid.Read();                 // snapshot: all members in one transfer
pid.Ki = 0;
mcu.SpeedPid.Write(pid);

SymbolInfo info = Firmware.Symbols["main.motor.speed"];
Console.WriteLine($"{info.Path}: {info.TypeName} at 0x{info.Address:X8}, {speed}");
```

Every access to a property is a transfer. Read a snapshot if you need several
members of the same moment.

Some things to know:

- **Snapshots** write the whole struct back, including members that the firmware
  has changed in the meantime. To change one member, assign to the view.
- **Unions**: the snapshot of a union, or of a struct with an unnamed union, keeps the
  bytes. As in C, assigning to one member changes the others.
- **Bit fields** are written with a read and a write. If the firmware changes a
  neighbouring bit field in between, its change is lost.
- **`const` data** has no setter, or its views refuse to write. With the setting
  `writableConst` it can be written; that may still have no effect if the data is
  in flash, or if the compiler has put the value into the code.
- **Removed variables**: variables that the linker has removed (`--gc-sections`) are left
  out, which DwarfLink reports. It uses the symbol table for this, so do not strip
  the ELF file. If the linker was called with `--discard-all`, the symbols of
  file-static variables are missing, and DwarfLink keeps those of which it cannot
  tell.

## 4. Call functions

The PC can also call functions of the firmware, if it contains the small RPC server from
[`runtimes/c`](../runtimes/c/README.md) and calls its poll function regularly, in a thread or in the
main loop:

```c
#include "dwarflink_rpc.h"

DWARFLINK_RPC_SERVER(rpc);

for (;;) {
    control();
    dwarflink_rpc_poll(&rpc);
}
```

DwarfLink finds the server in the ELF file and generates a method for every function that is
not `static`. Nothing has to be listed. The transport is the same as for variables; it has to
work while the firmware runs.

```csharp
using System;
using DwarfLink.Runtime;
using Mcu;

Firmware mcu = new Firmware(link);
mcu.Functions.Caller.Timeout = TimeSpan.FromSeconds(2);   // default: 1 s

int sum = mcu.Functions.Add(2, 3);
PidValue half = mcu.Functions.Scale(mcu.Pid.Read(), 0.5f);   // structs by value: snapshots
mcu.Functions.SetPid(mcu.Pid);                               // pointer to data of the firmware
mcu.Functions.SetPid(half);                                  // pointer to a copy of data of the PC
int[] values = { 5, -1, 3 };
mcu.Functions.Sort(values, 3);                               // array: copied there and back
RecordValue record = mcu.Functions.MakeRecord(42, 2.5, "motor");
```

- **Pointer parameters** take an array, a single value, a string, a view, or an address
  (`PointerArgument.At<float>(0x20000000)`). Copied data exists only during the call. Pointers to
  functions, `void *` and pointers to pointers are passed as addresses.
- **Pointer results** are addresses; for a pointer to a struct the method returns its view, or
  `null`.
- **Errors**: a call that fails throws a `RemoteCallException`; its `Error` tells the reason. A
  function that takes longer than the timeout goes on running, and further calls fail until it returns.
- **Left out** are functions with variable arguments, functions that never return, and functions
  whose calling convention the optimizer has changed; DwarfLink lists them.
- **Removed functions**: the linker removes functions that the firmware does not call
  (`--gc-sections`). `DWARFLINK_RPC_KEEP(name);` after the function keeps it.
- **Supported** are Cortex-M controllers with little-endian byte order.

A function runs in the thread that polls the server, on its stack and with its priority. The
server executes every address that it is given, so leave it out of products or protect the
transport. [Remote procedure calls](rpc.md) describes how it works.
