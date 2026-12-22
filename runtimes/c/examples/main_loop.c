/* RPC server in the main loop. The called functions run between two passes, so they need no locks. */
#include "dwarflink_rpc.h"

DWARFLINK_RPC_SERVER(rpc);

static float limit = 1.0f;

float set_limit(float value)
{
    float old = limit;
    limit = value;
    return old;
}
DWARFLINK_RPC_KEEP(set_limit); /* nothing in the firmware calls it, only the PC */

int main(void)
{
    for (;;) {
        /* ... the work of the firmware ... */
        dwarflink_rpc_poll(&rpc);
    }
}
