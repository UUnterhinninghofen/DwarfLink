#!/bin/sh
# Rebuilds the test ELF files from the sources in this folder.
# Needs clang and ld.lld (Cortex-M and PowerPC images) and gcc (x86-64 images).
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
