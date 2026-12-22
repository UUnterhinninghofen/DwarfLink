/* DwarfLink RPC server: calls any function of the firmware for the PC. See README.md.

   The server executes every address that it is given. Do not leave it in a product without access control. */
#ifndef DWARFLINK_RPC_H
#define DWARFLINK_RPC_H

#include <stdint.h>

#ifdef __cplusplus
extern "C" {
#endif

/* Bytes for the stack arguments, a large return value and the data that pointer arguments refer to; multiple of 8. */
#ifndef DWARFLINK_RPC_BUFFER_SIZE
#define DWARFLINK_RPC_BUFFER_SIZE 512
#endif

#if DWARFLINK_RPC_BUFFER_SIZE < 8 || DWARFLINK_RPC_BUFFER_SIZE > 65528 || DWARFLINK_RPC_BUFFER_SIZE % 8 != 0
#error "DWARFLINK_RPC_BUFFER_SIZE must be a multiple of 8, from 8 to 65528"
#endif

#define DWARFLINK_RPC_MAGIC 0x50524C44u /* "DLRP" */
#define DWARFLINK_RPC_VERSION 1

/* Calling convention of the firmware, checked by the PC. */
#define DWARFLINK_RPC_ABI_AAPCS 1     /* Arm, floating point in core registers */
#define DWARFLINK_RPC_ABI_AAPCS_VFP 2 /* Arm, floating point in VFP registers */

#if !defined(__GNUC__) || !defined(__arm__) || !defined(__ARM_ARCH_PROFILE) || __ARM_ARCH_PROFILE != 'M' || defined(__ARMEB__)
#error "DwarfLink RPC: only little-endian Cortex-M with gcc, clang or Arm Compiler 6 is supported"
#endif

#if defined(__ARM_PCS_VFP)
#define DWARFLINK_RPC_ABI DWARFLINK_RPC_ABI_AAPCS_VFP
#define DWARFLINK_RPC_REGISTER_COUNT 20 /* r0-r3, s0-s15 */
#else
#define DWARFLINK_RPC_ABI DWARFLINK_RPC_ABI_AAPCS
#define DWARFLINK_RPC_REGISTER_COUNT 4 /* r0-r3 */
#endif

/* Keeps a function that nothing in the firmware calls, so that the PC can call it. After the function, without extern "C":
       void set_limit(float limit) { ... }
       DWARFLINK_RPC_KEEP(set_limit);
   The linker option --gc-sections keeps the section of these pointers, because the server refers to its start
   (GNU ld), or because of the attribute 'retain' (lld). It takes 4 bytes per function. */
#define DWARFLINK_RPC_KEEP(function) \
    static void (*const dwarflink_rpc_keep_##function)(void) \
        __attribute__((section("dwarflink_rpc_keep"), used DWARFLINK_RPC_RETAIN)) = (void (*)(void))function
#if defined(__clang__) && defined(__has_attribute)
#if __has_attribute(retain)
#define DWARFLINK_RPC_RETAIN , retain
#endif
#endif
#ifndef DWARFLINK_RPC_RETAIN
#define DWARFLINK_RPC_RETAIN
#endif

/* Values of dwarflink_rpc_server_t.status. */
#define DWARFLINK_RPC_IDLE 0
#define DWARFLINK_RPC_RUNNING 1
#define DWARFLINK_RPC_DONE 2
#define DWARFLINK_RPC_REJECTED 3

/* The mailbox. The PC finds it, its members and its size in the debug information. */
typedef struct {
    uint32_t magic;
    uint16_t buffer_size;
    uint8_t version;
    uint8_t abi;
    volatile uint8_t request;  /* Written last by the PC: response + 1. One byte, so that it cannot be seen half written. */
    volatile uint8_t response; /* Written last by the server: the request it has finished. */
    volatile uint8_t status;
    uint8_t reserved;
    uint32_t function;   /* Address, for Thumb code with bit 0 set. */
    uint32_t stack_size; /* Bytes of stack arguments at the start of the buffer, multiple of 8. */
    uint32_t reserved2;
    uint32_t registers[DWARFLINK_RPC_REGISTER_COUNT]; /* In: argument registers. Out: result registers. */
    uint8_t buffer[DWARFLINK_RPC_BUFFER_SIZE];
} __attribute__((aligned(8))) dwarflink_rpc_server_t;

/* Defines a server. Several servers can exist, for example one per thread. */
#define DWARFLINK_RPC_SERVER(name) \
    dwarflink_rpc_server_t name = {DWARFLINK_RPC_MAGIC, DWARFLINK_RPC_BUFFER_SIZE, DWARFLINK_RPC_VERSION, DWARFLINK_RPC_ABI, \
                                   0, 0, 0, 0, 0, 0, 0, {0}, {0}}

/* Executes the pending call, if there is one, in the context of the caller. Returns 1 if it did, otherwise 0.
   Call it regularly from the main loop or from a thread; only ever from one context per server.
   Returns 0 at once if the running call leads here again. */
int dwarflink_rpc_poll(dwarflink_rpc_server_t *server);

#ifdef __cplusplus
}
#endif
#endif
