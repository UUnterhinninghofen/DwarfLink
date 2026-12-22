# RPC prototype

Prototype of the PC side of the remote procedure calls (`docs/rpc.md`), not part
of the product, and the test of the server in `runtimes/c/`.

- `rpc.py`: the PC side: placement of the arguments, calls. The functions come
  from the model builder in `tools/prototype/model.py`.
- `emulator.py`: a Cortex-M in the Unicorn emulator.
- `demo.cpp`: C++ firmware for the test; the C firmware is
  `testfirmware/Functions/`.
- `test_rpc.py`: builds the firmware with clang and gcc and calls its functions,
  also functions with random signatures.

```sh
apt install clang gcc-arm-none-eabi
pip install pyelftools unicorn
python tools/prototype/rpc/test_rpc.py 1 2 3   # seeds for the random signatures
```
