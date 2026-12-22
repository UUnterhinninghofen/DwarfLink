# Getting started

DwarfLink reads the debug information of a firmware (ELF file with DWARF) and
generates classes for a program on the PC, with one property per global
variable. The transport to the target is yours: a debug probe, a serial
protocol, a simulation.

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
