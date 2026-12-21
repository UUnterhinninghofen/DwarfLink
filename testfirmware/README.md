# Test firmware

A small C firmware whose globals cover the type scope of version 1
(`PLAN.md`, decision D8), built three times:

| File | Compiler | Target | DWARF |
|---|---|---|---|
| `fw_cm4_dwarf4.elf` | clang, ld.lld | Cortex-M4 (Thumb, hard float), little endian | 4 |
| `fw_cm4_dwarf5.elf` | clang, ld.lld | Cortex-M4 (Thumb, hard float), little endian | 5 (`DW_OP_addrx`) |
| `fw_x64_dwarf3.elf` | gcc | x86-64 | 3 (`DW_AT_bit_offset`) |

- `Application/`, `Drivers/`: the sources; `link.ld`: the Cortex-M memory
  layout (flash at `0x08000000`, RAM at `0x20000000`).
- `build.sh` rebuilds the ELF files. CI does not run it: the ELF files are
  committed, so no ARM toolchain is needed.
- `expected/*.json`: the model of each ELF file, written by
  `tools/prototype/golden.py`; the reference for the C# model tests.
