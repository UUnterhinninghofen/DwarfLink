# Remote procedure calls

How the calls work, and why (`PLAN.md`, D13). How to use them is described in
[Getting started](getting-started.md#4-call-functions). The server is in
`runtimes/c/`, the PC side in the generator and the .NET runtime. Tested in an
emulator, not yet on hardware, see [Verification](#verification).

DwarfLink reads and writes the variables of a firmware. With RPC the PC also
calls its functions:

```csharp
float limit = mcu.Functions.ComputeLimit(1.5f, Mode.Run);
```

The firmware needs one small C file and a regular call of its poll function.
Nothing is written, listed or generated per function.

## Idea

The debug information describes every function completely: address, parameter
types, result type. The calling convention of the CPU (for Arm the AAPCS)
determines from the types which register or stack slot holds which argument.
So the PC can do the whole marshalling, and the server only has to

1. load the argument registers and copy the stack arguments,
2. call the address,
3. store the result registers.

```
PC                                              target
generated method: ComputeLimit(1.5f, Mode.Run)
  arguments -> frame (registers, stack, data)
  write frame, address ──── IMemoryAccess ────► mailbox (a global variable)
  write request number ───────────────────────►   │
                                                  ▼ dwarflink_rpc_poll(), in a thread
                                                    or in the main loop
                                                  load registers, call, store registers
  poll response number ◄──────────────────────  response number
  read frame ◄────────────────────────────────  results
frame -> result, changed data of pointers
```

The server is generic: it does not depend on the signature. It is about 130
bytes of code (gcc `-Os`, Cortex-M4 and M0).

### Alternative: generated stubs

The usual way is a generated C function per remote function, which unpacks a
message and makes the call. It needs no knowledge of the calling convention, and
the compiler checks the calls. But the stubs are generated from the ELF file and
have to be linked into it (two builds), every remote function costs flash, and a
new function needs a new firmware. For C++, a stub per member function and
template instance would be necessary. It stays possible for a CPU without a port,
behind the same mailbox.

## Transport: a mailbox in memory

The mailbox is a global variable, which the firmware defines and DwarfLink finds
like any other. The PC accesses it with `IMemoryAccess` only (D4 stays as it is).
So RPC works over every transport that can read and write memory while the CPU
runs: a debug probe, an existing protocol, a simulation. A transport over UART or
USB is a separate, later piece; it then carries variables and calls alike.

| Member | Written by | Meaning |
|---|---|---|
| `magic`, `version`, `abi`, `buffer_size` | initial value | Checked by the PC before the first call |
| `request` | PC, last | `response + 1` starts a call |
| `response` | server, last | Equal to `request` when the call has finished |
| `status` | both | idle, running, done, rejected |
| `function` | PC | Address |
| `stack_size` | PC | Bytes of stack arguments at the start of `buffer` |
| `registers` | both | r0-r3; with hard float also s0-s15. In: arguments, out: results |
| `buffer` | both | Stack arguments, large results, data of pointer arguments |

- `request` and `response` are single bytes, so a transport that writes byte by
  byte cannot show the server a half-written number.
- If `request` is no longer what the PC wrote, the target was reset during the call.
- `status` distinguishes a server that is not polled from a function that does
  not return. A running call cannot be cancelled; until it ends, further calls
  are refused.
- One call takes six transfers if the first poll already sees the result.

### In the firmware

```c
#include "dwarflink_rpc.h"

DWARFLINK_RPC_SERVER(rpc);               /* the mailbox */

void rpc_thread(void *argument)          /* a thread of any RTOS ... */
{
    for (;;) { dwarflink_rpc_poll(&rpc); osDelay(1); }
}

for (;;) { control(); dwarflink_rpc_poll(&rpc); }   /* ... or the main loop */
```

The function runs in the context of the poll: with its priority and on its
stack, which has to be large enough. Several servers are possible, for example
one per thread, if functions have to run in different contexts.

## Marshalling

**Placement.** The generator computes for each function where every argument is in
the frame, as a list of (offset, length), and writes this into the generated
code. The rules of a calling convention therefore exist once, in the generator;
the runtime of each language only copies bytes and converts types, which it
already does for variables. A further CPU architecture needs one class in the
generator and about 30 lines of assembly in the server.

**Types.** Everything that variables can have: base types, enums, structs and
unions by value (as snapshots), pointers. Results likewise, also large structs,
which the function writes into the buffer.

**Pointer parameters** take one of these:

- an address or a view of a variable: `SetPid(mcu.Motor.Pid)`. No data is copied.
- data of the PC: a value, an array or a string. It is copied into `buffer`,
  and after the call back, unless the target type is `const`. The debug
  information does not say how many elements a pointer refers to, so the length
  is that of the passed array. The data is only valid during the call: a function that keeps
  the pointer needs the address of a variable instead.

**Which functions.** Those with code in the image and a symbol. By default only
those with external linkage and without `_` in front; the setting `functions` of the
profile changes this. `include` and `exclude` select the units.
Reported and left out are:

- functions with variable arguments (possible later),
- functions that do not return,
- functions whose calling convention the compiler has changed
  (`DW_AT_calling_convention` is `DW_CC_nocall`), and changed copies, which gcc
  names `f.constprop.0` or `f.isra.0`. Mostly `static` functions are affected,
  hence the default.

A function that nothing calls is removed by `--gc-sections`.
`DWARFLINK_RPC_KEEP(name);` after the function keeps it.

## Generated code

The functions are methods of one class. A `static` function has the name of its unit in
front if there are several of its name.

```csharp
Firmware mcu = new Firmware(link);
int sum = mcu.Functions.Add(2, 3);
PidValue pid = mcu.Functions.Scale(mcu.Pid.Read(), 0.5f);
int[] values = { 5, -1, 3 };
mcu.Functions.Sort(values, 3);        // copied to the target and back
mcu.Functions.SetPid(mcu.Pid);        // address of a variable
```

The runtime has the class `RemoteCaller` (mailbox, timeout, errors).
Without a mailbox in the ELF file no functions are generated. With several, the functions use
the first one, and DwarfLink says so; `new FirmwareFunctions(new RemoteCaller(...))` calls them
through another one. The mailboxes themselves are not generated as variables. Asynchronous
variants (`AddAsync`) are possible, because the wait is on the PC.

## C++ later

The server stays unchanged. This is tested with the prototype for member
functions, templates and virtual functions under multiple inheritance.

| Feature | On the PC |
|---|---|
| Member function | `this` is the first argument; the generated method is on the view of the class |
| Virtual function | `DW_AT_vtable_elem_location` gives the slot; the PC reads the vtable pointer of the object and the entry, two more transfers. The entry already corrects `this` |
| Template | Every instance is a function of its own in the debug information; only instances that the firmware contains can be called |
| Reference | Like a pointer |
| Overload, namespace | Distinguished by `DW_AT_linkage_name` |
| Class with copy constructor or destructor by value | Passed by address (`DW_AT_calling_convention` of the class, DWARF 5); constructing the copy is the difficult part |
| Exception | Must not leave the called function; a C++ version of the server could catch it |

This needs the C++ part of the model first (inheritance, namespaces, member
functions). clang describes some classes only with `-fstandalone-debug`.

## Risks

- **No protection.** A wrong address or pointer can crash the firmware. The ELF
  file must belong to the running firmware; `magic` alone does not prove this. A
  build ID check would help variables, too.
- **Security.** The server executes any address. It belongs into development
  builds, or behind a transport with access control.
- **Side effects.** A function that is not thread-safe is as critical from the
  RPC thread as from any other thread.
- **Packed structs** are recognized by offsets and size. A packed struct with
  8-byte members that happens to look like a normal one is placed wrongly when
  passed by value.
- **Link-time optimization** can change calling conventions of external
  functions, too; not tested.
- **Data cache** (Cortex-M7): if the transport writes by DMA, the mailbox has to
  be in memory that is not cached.

## Verification

`tools/prototype/rpc/` has the PC side in Python and a test of the server in
`runtimes/c/`,
which compiles firmware, runs it in the Unicorn emulator and calls functions,
only by reading and writing memory while the firmware runs.

- Compilers: clang 18 and gcc 13, each `-O0` and `-O2`.
- Calling conventions: Cortex-M4 and M7 with hard float, Cortex-M3 and M0
  without. The M7 code ran on an emulated Cortex-A15, because the emulator lacks
  the double-precision instructions of the M7.
- 48,000 calls of functions with random signatures (up to 9 parameters; base
  types, enums, structs, unions, arrays in structs, pointers): each argument and
  each result compared, no difference.
- By hand: strings, arrays in both directions, function pointers, functions that
  do not return, too much data, overflow of the request number; C++ as above.
- The generated C# calls the functions of `testfirmware/Functions/` in the same emulator
  (Cortex-M4 with hard float, Cortex-M0), in CI on Windows and Linux.

Found on the way: gcc `-O2` merges equal functions and then describes only one
of them with an address. The other one has its symbol only, so the address is
taken from there.

Not tested yet: real hardware, an RTOS, debug probes, compilers other than clang
and gcc (IAR and Arm Compiler follow the same calling convention).
