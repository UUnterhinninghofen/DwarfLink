/* RPC server in a FreeRTOS task of its own; other operating systems work the same way.
   The called functions run with the priority and on the stack of this task. */
#include "FreeRTOS.h"
#include "task.h"
#include "dwarflink_rpc.h"

#define RPC_STACK_WORDS 512 /* for the deepest function that the PC calls, plus its stack arguments */

DWARFLINK_RPC_SERVER(rpc);

static void rpc_task(void *argument)
{
    (void)argument;
    for (;;) {
        /* Wait only if there was no call, so that a series of calls is fast. */
        if (!dwarflink_rpc_poll(&rpc)) {
            vTaskDelay(1);
        }
    }
}

void rpc_start(void)
{
    xTaskCreate(rpc_task, "rpc", RPC_STACK_WORDS, NULL, tskIDLE_PRIORITY + 1, NULL);
}
