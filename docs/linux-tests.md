# Tests with programs for Linux

`tests/linux` tests DwarfLink without a microcontroller: a small C program for x86 takes the place of the firmware, and
its memory, which Linux offers as `/proc/<pid>/mem`, that of the debug probe. ELF and DWARF are the same as in a firmware.

```sh
sudo apt install dotnet-sdk-10.0 gcc gcc-multilib clang gdb python3
git submodule update --init
python3 tests/linux/run.py
```

The packages are those of Ubuntu 24.04. `run.py --list` prints the variants, and `run.py Gcc64Dwarf5O0` runs a single one.
Variants whose compiler is not installed are skipped.
The programs and the generated code stay in `tests/linux/out`.

For each variant (gcc and clang, 32 and 64 bits, DWARF 2 to 5, with and without optimization) the script

1. compiles `program/*.c` and generates the C# code,
2. compares the generated symbol table with gdb: names, addresses, sizes, types and the positions of bit fields. The
   comparison goes in both directions, so it also finds variables that are missing,
3. starts the program and checks the generated code with the running process (`LiveCheck`): addresses and sizes as the
   program itself prints them, initial values, values that the program changes, and written values, which the program
   compares with its own code.

The tests are not part of `DwarfLink.sln`, and CI does not run them, because they need compilers and gdb.

## Addresses

The programs are linked with `-no-pie`. Otherwise Linux loads a program at another address each time, and the addresses in
the ELF file, which the generated code uses, are only offsets.

## Known problems

`KNOWN` in `run.py` lists what does not work yet. The script checks that each problem still exists, so that a solved one is
moved to the variants.

| Options | Problem |
|---|---|
| gcc, `-gdwarf-4` or older | A bit field of a packed struct that crosses its storage unit is found at the right position, but reading and writing it throws an `ArgumentOutOfRangeException`: the storage is too small. gcc describes it with a negative `DW_AT_bit_offset`. |
| `-gdwarf-4 -fdebug-types-section` | Variables are left out ("its size is unknown") if their type is an entry that only refers to a type unit with `DW_AT_signature`. |
| `-gdwarf-5 -fdebug-types-section` | The file cannot be read (`PLAN.md`, open questions). |
| gcc, `-flto` | Addresses and types are right, but all variables belong to a unit `<artificial>` instead of their source files. |

Files with debug sections compressed by Zstandard (`-gz=zstd`) cannot be read either; `-gz=zlib` works.
