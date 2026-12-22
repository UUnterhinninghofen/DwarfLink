# RPC prototype

Prototype of the PC side of the remote procedure calls (`docs/rpc.md`), not part
of the product, and the test of the server in `runtimes/c/`.

- `rpc.py`: the PC side: functions from the debug information, placement of the
  arguments, calls. Uses the model builder in `tools/prototype/model.py`.
- `emulator.py`: a Cortex-M in the Unicorn emulator.
- `demo.c`, `demo.cpp`, `link.ld`: firmware for the test.
- `test_rpc.py`: builds the firmware with clang and gcc and calls its functions,
  also functions with random signatures.

```sh
apt install clang gcc-arm-none-eabi
pip install pyelftools unicorn
python tools/prototype/rpc/test_rpc.py 1 2 3   # seeds for the random signatures
```
