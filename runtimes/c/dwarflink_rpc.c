/* DwarfLink RPC server. It knows nothing about the functions it calls: the PC places the arguments. */
#include "dwarflink_rpc.h"

/* The port: loads the registers, copies the stack arguments, calls the function, stores the registers.
   Only instructions that Armv6-M has, too. r4: registers, r5: function, r6: new stack, r7: old stack. */
#define IN_REGISTER __attribute__((unused)) /* read by the assembly code: r0 to r3 */
__attribute__((naked, noinline)) static void invoke(IN_REGISTER uint32_t *registers, IN_REGISTER const void *stack,
                                                    IN_REGISTER uint32_t stack_size, IN_REGISTER uint32_t function)
{
    __asm volatile(
        ".syntax unified\n"
        "push  {r4-r7, lr}\n"
        "sub   sp, #4\n" /* the stack stays aligned to 8 */
        "mov   r4, r0\n"
        "mov   r5, r3\n"
        "mov   r7, sp\n"
        "mov   r6, sp\n"
        "subs  r6, r6, r2\n"
        "mov   sp, r6\n"
        "1:\n"
        "subs  r2, r2, #4\n"
        "bmi   2f\n"
        "ldr   r3, [r1, r2]\n"
        "str   r3, [r6, r2]\n"
        "b     1b\n"
        "2:\n"
#ifdef __ARM_PCS_VFP
        "mov   r0, r4\n"
        "adds  r0, #16\n"
        "vldmia r0, {s0-s15}\n"
#endif
        "ldmia r4!, {r0-r3}\n"
        "blx   r5\n"
        "subs  r4, #16\n"
        "stmia r4!, {r0-r3}\n"
#ifdef __ARM_PCS_VFP
        "vstmia r4, {s0-s15}\n"
#endif
        "mov   sp, r7\n"
        "add   sp, #4\n"
        "pop   {r4-r7, pc}\n"
        /* Not used by the code: makes the linker keep the section of DWARFLINK_RPC_KEEP. */
        ".weak __start_dwarflink_rpc_keep\n"
        ".align 2\n"
        ".word __start_dwarflink_rpc_keep\n");
}

static void barrier(void)
{
    __asm volatile("dmb" ::: "memory");
}

int dwarflink_rpc_poll(dwarflink_rpc_server_t *server)
{
    uint8_t request = server->request;
    if (request == server->response || server->status == DWARFLINK_RPC_RUNNING) {
        return 0;
    }
    barrier(); /* the call is read after the request */
    if (server->function == 0 || server->stack_size > DWARFLINK_RPC_BUFFER_SIZE || (server->stack_size & 7u) != 0) {
        server->status = DWARFLINK_RPC_REJECTED;
    } else {
        server->status = DWARFLINK_RPC_RUNNING;
        invoke(server->registers, server->buffer, server->stack_size, server->function);
        server->status = DWARFLINK_RPC_DONE;
    }
    barrier(); /* the results are visible before the response */
    server->response = request;
    return 1;
}
