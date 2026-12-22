#include <stdint.h>
/* Linked with --gc-sections: only what _start uses remains, but the debug information describes everything.
   The RAM starts at address 0, so that a remaining variable has the address that removed ones get. */
uint32_t used_at_zero = 1;
uint32_t removed_global = 2;
uint8_t removed_array[16];
static volatile uint16_t used_static = 3;
static volatile uint16_t used_static_bss;
void removed_function(void) {
    static volatile uint32_t removed_local;
    removed_local++;
}
void _start(void) {
    static volatile uint8_t used_local;
    for (;;) { used_at_zero++; used_static++; used_static_bss++; used_local++; }
}
