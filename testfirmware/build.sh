#!/bin/sh
# Rebuilds the test ELF files from the sources in this folder.
# Needs clang and ld.lld (Cortex-M and PowerPC images), gcc (x86-64 images) and arm-none-eabi-gcc (Functions/).
set -e
cd "$(dirname "$0")"
SRC="Application/main.c Application/control.c Drivers/hal.c"
for v in 4 5; do
  clang --target=thumbv7em-none-eabi -mcpu=cortex-m4 -mfloat-abi=hard -O0 -g -gdwarf-$v \
        -ffreestanding -nostdlib -fuse-ld=lld -Wl,-T,link.ld $SRC -o fw_cm4_dwarf$v.elf
done
gcc -O0 -g -gdwarf-3 -gstrict-dwarf -fno-pie -no-pie -nostdlib -ffreestanding \
    -Wl,-e,_start -Wl,--no-warn-rwx-segments $SRC -o fw_x64_dwarf3.elf

# Special cases (EdgeCases/): big endian with both descriptions of bit fields; optimized code
# with inlined functions, once with type units.
EDGE="EdgeCases/first.c EdgeCases/second.c"
for v in 2 4; do
  clang --target=powerpc-none-eabi -O0 -g -gdwarf-$v -gstrict-dwarf -ffreestanding -nostdlib -fuse-ld=lld \
        -fdebug-compilation-dir=/firmware $EDGE -o edge_ppc_dwarf$v.elf
done
edge_x64() {
  gcc -O2 -g "$@" -fno-pie -no-pie -nostdlib -ffreestanding -fdebug-prefix-map="$PWD"=/firmware \
      -Wl,-e,_start -Wl,--no-warn-rwx-segments $EDGE -o "$OUT"
}
OUT=edge_x64_dwarf4_types.elf edge_x64 -gdwarf-4 -fdebug-types-section
OUT=edge_x64_dwarf5.elf edge_x64 -gdwarf-5

# Variables that the linker removes (Removed/). In the x86-64 file the linker also drops the names of
# file-static variables (--discard-all).
clang --target=thumbv7em-none-eabi -mcpu=cortex-m4 -mfloat-abi=hard -O0 -g -gdwarf-5 -ffreestanding -nostdlib \
      -ffunction-sections -fdata-sections -fuse-ld=lld -fdebug-compilation-dir=/firmware \
      -Wl,--gc-sections -Wl,-e,_start -Wl,-T,removed.ld Removed/removed.c -o removed_cm4_dwarf5.elf
gcc -O0 -g -gdwarf-4 -fno-pie -no-pie -nostdlib -ffreestanding -fdebug-prefix-map="$PWD"=/firmware \
    -ffunction-sections -fdata-sections -Wl,--gc-sections -Wl,--discard-all -Wl,-e,_start -Wl,-T,removed.ld \
    -Wl,--no-warn-rwx-segments Removed/removed.c -o removed_x64_dwarf4.elf

# Functions (Functions/) and the RPC server that calls them; also linked with --gc-sections. The GNU toolchain
# for Arm links both files, because its library has the arithmetic that the Cortex-M0 lacks.
functions() {
  for f in Functions/functions.c ../runtimes/c/dwarflink_rpc.c; do
    "$@" -mthumb -g -std=c11 -ffreestanding -ffunction-sections -fdata-sections -I../runtimes/c \
         -ffile-prefix-map="$(dirname "$PWD")"=/dwarflink -c $f -o "$(basename $f .c).o"
  done
  arm-none-eabi-gcc $CPU -mthumb -nostartfiles -Wl,-T,Functions/link.ld -Wl,--gc-sections -Wl,--no-warn-rwx-segments \
      functions.o dwarflink_rpc.o -lgcc -o $OUT
  rm functions.o dwarflink_rpc.o
}
CPU="-mcpu=cortex-m4 -mfpu=fpv4-sp-d16 -mfloat-abi=hard"
OUT=functions_cm4_dwarf5.elf functions arm-none-eabi-gcc $CPU -O2 -gdwarf-5
CPU="-mcpu=cortex-m0 -mfloat-abi=soft"
OUT=functions_cm0_dwarf4.elf functions clang --target=arm-none-eabi $CPU -O0 -gdwarf-4

# Random signatures for both calling conventions. In .bss, gcc for Arm writes no type into the symbols of static locals.
signatures() {
  "$@" -mthumb -O0 -g -gdwarf-4 -std=gnu11 -fno-zero-initialized-in-bss -mfp16-format=ieee -ffreestanding -nostdlib -ffile-prefix-map="$PWD"=/firmware \
       -Wl,-T,link.ld -Wl,-e,_start -Wl,--no-warn-rwx-segments,-z,noexecstack Functions/signatures.c -lc -o $OUT
}
OUT=signatures_cm4_dwarf4.elf signatures arm-none-eabi-gcc -mcpu=cortex-m4 -mfpu=fpv4-sp-d16 -mfloat-abi=hard
OUT=signatures_cm0_dwarf4.elf signatures arm-none-eabi-gcc -mcpu=cortex-m0 -mfloat-abi=soft
