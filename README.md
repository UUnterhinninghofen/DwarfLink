# DwarfLink

DwarfLink generates PC-side interfaces for the global variables of a microcontroller
firmware from its ELF file. Instead of addresses and casts, a test bench or a tuning
tool uses the names and types of the C sources:

```csharp
Firmware mcu = new Firmware(link);     // your transport: debug probe, serial protocol, simulation

mcu.Motor.Pid.Kp = 1.2f;
ushort[] samples = mcu.Motor.Samples.ReadAll();
int sum = mcu.Functions.Add(2, 3);     // calls a function of the firmware
```

The same in MATLAB:

```matlab
fw.Motor.Pid.Kp = 1.2;
samples = fw.Motor.Samples(:);
sum = fw.Functions.add(2, 3);
```

```sh
dwarflink --elf firmware.elf --target csharp --out Generated
```

It supports structs, unions, bit fields, enums, arrays, pointers and static locals, DWARF 2
to 5, and both byte orders. Functions can be called on Cortex-M, with a small
[server](runtimes/c/README.md) in the firmware. The target languages are C# and MATLAB; Python, VB.NET and
JavaScript are planned. Targets are templates that can be changed or added without
building DwarfLink.

- [Getting started](docs/getting-started.md)
- [MATLAB](docs/matlab.md)
- [Remote procedure calls](docs/rpc.md)
- [Configuration](docs/configuration.md)
- [Writing a target](docs/writing-a-target.md)
- Class diagrams: [model](docs/model-classes.md), [.NET runtime](docs/runtime-classes.md)
- [Tests with programs for Linux](docs/linux-tests.md)
- [CI setup](docs/ci-setup.md)
- [Plan and design decisions](PLAN.md)
