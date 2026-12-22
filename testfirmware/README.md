# Test firmware

A small C firmware whose globals cover the type scope of version 1
(`PLAN.md`, decision D8), built three times, the special cases of
`EdgeCases/`, built four times, and `Removed/` and `Functions/`, built
twice each:

| File | Compiler | Target | DWARF |
|---|---|---|---|
| `fw_cm4_dwarf4.elf` | clang, ld.lld | Cortex-M4 (Thumb, hard float), little endian | 4 |
| `fw_cm4_dwarf5.elf` | clang, ld.lld | Cortex-M4 (Thumb, hard float), little endian | 5 (`DW_OP_addrx`) |
| `fw_x64_dwarf3.elf` | gcc | x86-64 | 3 (`DW_AT_bit_offset`) |
| `edge_ppc_dwarf2.elf` | clang, ld.lld | PowerPC, big endian | 2 (`DW_AT_bit_offset`) |
| `edge_ppc_dwarf4.elf` | clang, ld.lld | PowerPC, big endian | 4 (`DW_AT_data_bit_offset`) |
| `edge_x64_dwarf4_types.elf` | gcc `-O2` | x86-64 | 4 with type units |
| `edge_x64_dwarf5.elf` | gcc `-O2` | x86-64 | 5 |
| `removed_cm4_dwarf5.elf` | clang, ld.lld `--gc-sections` | Cortex-M4, RAM at address 0 | 5 |
| `removed_x64_dwarf4.elf` | gcc, GNU ld `--gc-sections --discard-all` | x86-64, RAM at address 0 | 4 |
| `functions_cm4_dwarf5.elf` | gcc `-O2`, GNU ld `--gc-sections` | Cortex-M4 (Thumb, hard float) | 5 |
| `functions_cm0_dwarf4.elf` | clang, GNU ld `--gc-sections` | Cortex-M0 (Thumb, soft float) | 4 |
| `signatures_cm4_dwarf4.elf` | gcc | Cortex-M4 (Thumb, hard float) | 4 |
| `signatures_cm0_dwarf4.elf` | gcc | Cortex-M0 (Thumb, soft float) | 4 |

- `EdgeCases/`: the sources of the `edge_*` files, special cases of the model
  rules: types that one unit only declares, types of one name with different
  layouts, static locals of inlined functions and of nested blocks, bit fields
  across byte borders, thread-local variables, unnamed members.
- `Removed/`: variables that the linker removes, because nothing uses them;
  `removed.ld` puts the RAM at address 0, which removed variables get, too.
- `Functions/`: functions for the remote procedure calls, together with the
  server of `runtimes/c/`; also the firmware of `tools/prototype/rpc/`.
  `signatures.c` has random signatures, to test the placement of arguments.
- `Application/`, `Drivers/`: the sources; `link.ld`: the Cortex-M memory
  layout (flash at `0x08000000`, RAM at `0x20000000`).
- `build.sh` rebuilds the ELF files. CI does not run it: the ELF files are
  committed, so no ARM toolchain is needed.
- `expected/*.json`: the model of each ELF file, written by
  `tools/prototype/golden.py`; the reference for the C# model tests.
