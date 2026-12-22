SECTIONS {
  .data 0x0 : { *(.data.used_at_zero) *(.data*) *(.bss*) *(COMMON) }
  .text 0x08000000 : { *(.text*) *(.rodata*) }
}
