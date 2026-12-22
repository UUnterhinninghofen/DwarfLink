"""A Cortex-M in the Unicorn emulator. The PC side only reads and writes its memory, as a debug probe does."""
import sys, os
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
from model import ELFFile
from unicorn import Uc, UC_ARCH_ARM, UC_MODE_THUMB, UC_MODE_MCLASS
from unicorn.arm_const import *


class Target:
    def __init__(self, path, cpu=UC_CPU_ARM_CORTEX_M4):
        # Unicorn's M7 lacks double-precision instructions; the Cortex-A15 runs the same Thumb code.
        stand_in = cpu == UC_CPU_ARM_CORTEX_M7
        self.uc = Uc(UC_ARCH_ARM, UC_MODE_THUMB if stand_in else UC_MODE_THUMB | UC_MODE_MCLASS)
        self.uc.ctl_set_cpu_model(UC_CPU_ARM_CORTEX_A15 if stand_in else cpu)
        if stand_in:
            self.uc.reg_write(UC_ARM_REG_C1_C0_2, 0xF00000)
            self.uc.reg_write(UC_ARM_REG_FPEXC, 0x40000000)
        self.uc.mem_map(0x08000000, 0x80000)
        self.uc.mem_map(0x20000000, 0x40000)
        self.uc.mem_map(0xE000E000, 0x1000)
        with open(path, 'rb') as f:
            elf = ELFFile(f)
            for s in elf.iter_segments():
                if s['p_type'] == 'PT_LOAD' and s['p_filesz']:
                    self.uc.mem_write(s['p_vaddr'], s.data())
            self.pc = elf['e_entry'] | 1
        self.uc.reg_write(UC_ARM_REG_SP, 0x20040000)
        self.transfers = 0
        self.stopped = False

    def run(self, instructions=2000):
        if not self.stopped:
            self.uc.emu_start(self.pc, 0xFFFFFFFE, count=instructions)
            self.pc = self.uc.reg_read(UC_ARM_REG_PC) | 1

    def read(self, address, count):
        self.transfers += 1
        self.run()   # the firmware goes on between two accesses
        return bytes(self.uc.mem_read(address, count))

    def write(self, address, data):
        self.transfers += 1
        self.uc.mem_write(address, bytes(data))
        self.run(37)   # also in the middle of a request
