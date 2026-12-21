#!/bin/sh
# Rebuilds the test ELF files from the sources in this folder.
# Needs clang and ld.lld (Cortex-M images) and gcc (x86-64 image with DWARF 3).
set -e
cd "$(dirname "$0")"
SRC="Application/main.c Application/control.c Drivers/hal.c"
for v in 4 5; do
  clang --target=thumbv7em-none-eabi -mcpu=cortex-m4 -mfloat-abi=hard -O0 -g -gdwarf-$v \
        -ffreestanding -nostdlib -fuse-ld=lld -Wl,-T,link.ld $SRC -o fw_cm4_dwarf$v.elf
done
gcc -O0 -g -gdwarf-3 -gstrict-dwarf -fno-pie -no-pie -nostdlib -ffreestanding \
    -Wl,-e,_start -Wl,--no-warn-rwx-segments $SRC -o fw_x64_dwarf3.elf
