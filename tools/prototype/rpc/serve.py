"""Runs a firmware on an emulated Cortex-M and gives another program access to its memory over standard input and
output, for the test of the generated C# (tests/DwarfLink.Generator.Tests). Usage: python serve.py firmware.elf cm0|cm4

Requests, little endian: 'R' address:u32 count:u32 -> the bytes; 'W' address:u32 count:u32 bytes -> one zero byte.
The firmware runs a little with every request. The end of the input ends the program."""
import struct, sys
from unicorn.arm_const import UC_CPU_ARM_CORTEX_M0, UC_CPU_ARM_CORTEX_M4
from emulator import Target


def main():
    target = Target(sys.argv[1], {'cm0': UC_CPU_ARM_CORTEX_M0, 'cm4': UC_CPU_ARM_CORTEX_M4}[sys.argv[2]])
    source, destination = sys.stdin.buffer, sys.stdout.buffer
    while len(header := source.read(9)) == 9:
        kind, address, count = struct.unpack('<cII', header)
        if kind == b'R':
            destination.write(target.read(address, count))
        else:
            target.write(address, source.read(count))
            destination.write(b'\0')
        destination.flush()


main()
