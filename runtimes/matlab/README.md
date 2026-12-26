# MATLAB runtime

The package `+dwarflink` is what the code for the target `matlab` calls. Add this folder to the path of MATLAB. How
to use it is described in [docs/matlab.md](../../docs/matlab.md).

| Class | Purpose |
|---|---|
| `MemoryAccess`, `FunctionAccess` | the transport: base class, and one that calls two functions |
| `GdbServerAccess` | the memory of a running Linux program, through gdbserver |
| `MemoryImage` | memory on the PC, with the initial values of an ELF file |
| `TargetMemory` | reads and writes values with the byte order of the target |
| `StructView`, `ValueArrayView`, `ViewArrayView`, `PointerView`, `ValuePointerView`, `ViewPointerView`, `OpaqueView` | data in the target |
| `SymbolTable` | addresses and types by C path |
| `RemoteCaller`, `RemoteCall`, `At` | calls of functions |

The views are handle classes: they refer to the memory of the target and contain no data. The values that they
return are ordinary numbers, arrays and structs.

## Tests

The CI runs the checks in `tests/matlab` in GNU Octave, because MATLAB needs a license there. To run them in MATLAB:

```sh
dwarflink --elf testfirmware/fw_cm4_dwarf5.elf --target matlab --out generated
```

```text
addpath('runtimes/matlab', 'tests/matlab', 'generated')
runtimeChecks()
motorChecks('testfirmware/fw_cm4_dwarf5.elf')
```

Both functions return without output if everything works. `edgeCaseChecks` needs the code for `edge_x64_dwarf5.elf`.
`gdbServerChecks` needs the code for `fw_x64_dwarf3.elf`, which `gdbserver :3333` runs in Linux.
