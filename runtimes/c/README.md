# RPC server for the firmware

With this server the PC calls functions of the firmware. The server is generic:
it needs no list of functions and no generated code. How it works is described in
`docs/rpc.md`.

Supported: little-endian Cortex-M, with and without FPU; gcc, clang and Arm
Compiler 6 (the last one is not tested).

## Setup

1. Add `dwarflink_rpc.c` and `dwarflink_rpc.h` to the project.
2. Define a server and call its poll function regularly:

   ```c
   #include "dwarflink_rpc.h"

   DWARFLINK_RPC_SERVER(rpc);

   for (;;) {
       control();
       dwarflink_rpc_poll(&rpc);
   }
   ```

   Examples: [main loop](examples/main_loop.c), [FreeRTOS task](examples/freertos_task.c).
3. Compile with debug information (`-g`).
4. Mark functions that only the PC calls with `DWARFLINK_RPC_KEEP(name);` after the
   function. Otherwise the linker removes them with `--gc-sections`. (gcc together with lld is not
   supported here; use the linker option `--undefined=name` instead.)

## Notes

- A called function runs in the context of the poll, with its priority and on its
  stack. Never poll one server from two contexts; define several servers instead.
- `DWARFLINK_RPC_BUFFER_SIZE` (default 512) limits the data of one call: stack
  arguments, a large result, and the arrays and strings for pointer parameters.
  Define it for the whole project, not only in one file.
- If the poll runs in an interrupt, called functions must be allowed there.
- The mailbox must be initialized at startup (section `.data`). On a Cortex-M7
  with data cache, put it into memory that is not cached if the transport uses DMA.
- **Security:** the server executes every address that it is given. Leave it out
  of products, or protect the transport.
