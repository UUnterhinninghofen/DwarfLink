# MATLAB

The target `matlab` generates a package with the variables and functions of the firmware.
It needs MATLAB R2019b or later, or GNU Octave 8 or later, and no toolbox.

## Generate

```sh
dwarflink --elf firmware.elf --target matlab --out matlab
```

This writes the package `matlab/+mcu`. In a project file:

```json
{ "target": "matlab", "out": "../matlab", "options": { "namespace": "mcu" } }
```

Add the output folder, not `+mcu` itself, and the [runtime](../runtimes/matlab/README.md) to the path:

```text
addpath('matlab', 'DwarfLink/runtimes/matlab')
```

## Use

```matlab
link = dwarflink.MemoryImage.fromElf('firmware.elf');   % or your transport, see below
fw = mcu.Firmware(link);

speed = fw.Motor.Speed;                   % one transfer; a single, like the float in C
fw.Motor.Pid.Kp = 1.2;                    % member of a nested struct
fw.Motor.Flags.Prescaler = 5;             % bit field: read, change, write
fw.Motor.Mode = mcu.Mode.ModeRun;         % enum
name = mcu.Mode.nameOf(fw.Motor.Mode);    % 'MODE_RUN'

samples = fw.Motor.Samples(:);            % whole array in one transfer
fw.Motor.Samples(4) = 100;                % samples[3] in C; writes only this element
fw.Motor.Samples = 1:8;                   % whole array
fw.Grid(2, 3) = 0.5;                      % grid[1][2] in C
fw.Motors(2).Speed = 3;                   % array of structs
text = fw.Motor.Name.readCString();       % char array

ki = fw.PidPtr.Target.Ki;                 % pid_ptr->ki in C
address = fw.PidPtr.TargetAddress;        % the pointer itself
fw.Main.StaticCounter = 0;                % file-static variable: in its unit
calls = fw.Main.MainFunction.LocalStatic; % static local variable

pid = fw.SpeedPid.read();                 % all members in one transfer, as a struct of MATLAB
pid.Ki = 0;
fw.SpeedPid.write(pid);                   % or fw.SpeedPid = pid
all = fw.Motors.read();                   % struct array

symbols = mcu.FirmwareSymbols();
info = symbols.find('main.motor.speed');  % address, size, type
```

Name the variable for the firmware differently from the package: after `mcu = mcu.Firmware(link)` MATLAB no longer
finds `mcu.Mode`.

Some things to know:

- **Indices start at 1**, as always in MATLAB: `samples[0]` in C is `Samples(1)`. Only `at` of a pointer
  counts as C: `ptr.at(0)` is `ptr[0]`. Arrays with several dimensions have the same order of indices as in C.
- **An array stays in the target.** `x = fw.Motor.Samples` is a view and no copy; `fw.Motor.Samples(:)` or `read()` reads the
  data. An array with one dimension is a column.
- **Types**: values have the class that corresponds to the C type. When a value is written, fractions are rounded; a value
  outside the range of the type is an error and not saturated. `char` is `uint8` or `int8`; convert it with `char`.
- **Display**: when MATLAB displays a struct or `fw` itself, it reads its variables, with a transfer for each.
- **`write`** writes the whole struct back, including members that the firmware has changed in the meantime. To
  change one member, assign to the view. `mcu.PidValue()` creates a struct with zeros for all members.
- **Unions**: the result of `read` has all members and the original bytes in `RawBytes`. Change one member; `write` finds out
  which one it is. Changing two members that contradict each other is an error.
- **Enums** are classes with constants of the integer type and no MATLAB enumerations, because the memory
  of the target can contain other values.
- **`const` data** cannot be written, unless the setting `writableConst` is set.
- Names that MATLAB does not allow are changed: `end` becomes `end_`, and with the profile `c-names` `_count` becomes `x_count`.
  MATLAB cuts off names after 63 characters (`namelengthmax`); use `naming.rename` for longer ones.
- `files` and `folders` cannot be changed: MATLAB finds a class by its folder and file.
- 128 bit integers, `long double` and complex numbers can only be accessed as bytes.

## Access a running Linux program (WSL)

A Linux program can take the place of the firmware, for example in WSL while MATLAB runs in Windows. `gdbserver`
gives access to its memory. This part needs MATLAB R2020b or later.

1. In WSL, install gdbserver, build the program with debug information and at fixed addresses, and start it:

   ```sh
   sudo apt install gdbserver
   gcc -g -no-pie main.c -o firmware
   gdbserver :3333 ./firmware
   ```

   For a program that already runs: `sudo gdbserver --attach :3333 <process id>`.
2. Generate the MATLAB code from exactly this file `firmware`, as described above. Repeat this after every build.
3. In MATLAB:

   ```text
   clear fw link                                        % closes the connection of an earlier run
   link = dwarflink.GdbServerAccess('127.0.0.1', 3333);
   fw = mcu.Firmware(link);
   fw.Tick                                              % the program runs; read again for the next value
   ```

- The program waits at its start until MATLAB connects. After that it keeps running, also during accesses and after
  the connection is closed.
- gdbserver serves one connection at a time: a second one fails with `dwarflink:gdb:noAnswer`.
- Every transfer is a request over the network. Use `read()` and `(:)` for structs and arrays.
- If MATLAB cannot connect to `127.0.0.1`, use the address that `hostname -I` prints in WSL.
- gdbserver has no access control and also listens for other computers, whatever address it is given. Use it only in
  a network that you trust.
- Functions of the program cannot be called: calls support only Cortex-M.

## Transport

The runtime needs two functions that transfer bytes. For an existing proxy, pass function handles:

```text
link = dwarflink.FunctionAccess( ...
    @(address, count) proxy.readMemory(address, count), ...
    @(address, bytes) proxy.writeMemory(address, bytes));
```

`address` is a `uint64`, `count` a `double`, and `bytes` a vector of `uint8` in the order of the addresses. Both functions
report a failed transfer with `error`. For a transport with a state of its own, derive a class from
`dwarflink.MemoryAccess` and implement `read` and `write`.

## Call functions

If the firmware contains the [RPC server](getting-started.md#4-call-functions), its functions are methods of
`fw.Functions`:

```text
fw.Functions.Caller.Timeout = 2;                      % seconds; default: 1

sum = fw.Functions.add(2, 3);
half = fw.Functions.scale(fw.Pid.read(), 0.5);        % struct by value
fw.Functions.setPid(fw.Pid);                          % pointer to data of the firmware
fw.Functions.setPid(half);                            % pointer to a copy of data of the PC
values = fw.Functions.sort([5, -1, 3], 3);            % array: copied there and back
record = fw.Functions.makeRecord(42, 2.5, 'motor');   % text for const char *
```

- **Pointer parameters** take an array, a struct, a text, a view, or an address with `dwarflink.At(address)`; `[]` is the null
  pointer. Copied data exists only during the call.
- **Results**: first the result of the function, then the data of each pointer parameter that is not `const`, with the
  changes of the function: `[result, values] = fw.Functions.filter(values, 3)`.
- **Errors** have identifiers such as `dwarflink:rpc:notReturned`; `help dwarflink.RemoteCaller` lists them.
