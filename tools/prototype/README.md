# Model builder prototype

Python prototype of the DwarfLink model builder (`PLAN.md`, section 6), on
[pyelftools](https://github.com/eliben/pyelftools) 0.31 or later. It is the
reference for the C# port in `src/DwarfLink.Model/`, not part of the product.

- `model.py` builds the model of an ELF file: units, variables, static
  locals and types.
- `golden.py` writes the model of one ELF file as JSON, the reference for the
  C# tests:

  ```sh
  pip install pyelftools
  python tools/prototype/golden.py testfirmware/fw_cm4_dwarf5.elf testfirmware/expected/fw_cm4_dwarf5.json
  ```

  Unit and declaration paths are written relative to the unit's compilation
  directory, so the output does not depend on where the ELF file is stored.

- `rpc/` has the PC side of the remote procedure calls in Python (`docs/rpc.md`) with its test,
  and `serve.py`, which runs a firmware in an emulator for the test of the generated C#. That test is
  skipped unless `DWARFLINK_EMULATOR_PYTHON` names a Python with the packages `unicorn` and `pyelftools`.

When a model rule changes, change `model.py` and regenerate all files in
`testfirmware/expected/` (`CLAUDE.md`).
