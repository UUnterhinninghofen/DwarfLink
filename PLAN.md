# PLAN.md: DwarfLink

DwarfLink generates a PC-side remote interface for a microcontroller firmware
from its ELF file. The DWARF debug information yields every global variable
with its address and type; from that the generator writes an API in a target
language (C#, MATLAB, Python, VB.NET, JavaScript, ...) through which the
variables are read and written over an exchangeable transport (debug probe,
RPC protocol, simulation).

ELF and DWARF are read with ElfTools.NET (C# port of pyelftools,
`UUnterhinninghofen/ElfTools.NET`, branch `port`), included as a git submodule.

This file records the design decisions taken on 2026-12-21, the repository
layout, the milestones and the open questions. Every session reads it first
and updates the status and the log at the end.

---

## 1. Decisions

| # | Topic | Decision |
|---|-------|----------|
| D1 | Generator form | CLI tool (`dwarflink`) plus templates; no Roslyn source generator. |
| D2 | Template storage | Individual Scriban files (`.sbn`) under `targets/<language>/`, embedded into the CLI as embedded resources, overridable per file in layers (section 5). No `.resx`. |
| D3 | Configuration format | JSON with comments and trailing commas (`System.Text.Json`, `JsonCommentHandling.Skip`, `AllowTrailingCommas`), one JSON Schema per file kind in `schemas/`. The loader sits behind an interface so YAML can be added later. Command-line options override file values. |
| D4 | Transport contract | Byte contract only: `read(address, count) -> bytes`, `write(address, bytes)`. Decoding (byte order, types, bit fields, pointers) is done by one runtime per language, not by the transport. An access-width hint may be added later as an optional extension. |
| D5 | Order of targets | C# (reference), MATLAB, Python, VB.NET, JavaScript. Whether JavaScript is emitted as TypeScript is decided when that milestone starts. The order may be revisited. |
| D6 | Grouping and files | Grouping `perUnit`, `flat`, `sourceTree`, `hybrid` (default). Types in one common namespace (default) or grouped by declaring header (option). Files `perType` (default), `perUnit`, `single`. Folders `flat` (default), `sourceTree`, `byKind`. Custom grouping rules (glob -> group) are foreseen in the configuration, implemented later. |
| D7 | Static locals and snapshots | Both included, both optional via profile switches `includeStaticLocals` and `generateSnapshots`, both default `true`. Static locals form their own level below their unit (`mcu.Main.main.local_static`). |
| D8 | Type scope of version 1 | Base types, structs, unions, typedef/const/volatile/restrict/atomic, arrays (multi-dimensional, indexers, bulk read), enums, bit fields, pointers (dereferenceable, pointer arithmetic). |
| D9 | Idiomatic C# profile | Designed from scratch (the user's earlier C# interface came from an ActifSource model, not from an ELF file, and is not a template). |
| D10 | Conventions | The rules of ElfTools.NET (`PORTING.md` there, section 3) apply to all C# of this repository; the analyzer is referenced from the submodule. Generated code follows section 8. |
| D11 | Repository and CI | Private repo `UUnterhinninghofen/DwarfLink`; GitHub Actions builds and tests on Windows and Linux; work on branches, pull requests, merge when green; never push to `main` directly. |
| D12 | Writable `const` data | Profile switch `writableConst`, default `false`: all `const` variables, members and pointer targets can be written (section 7). |
| D13 | Remote procedure calls | Marshalling on the PC: the generator places the arguments by the calling convention of the CPU; the server in the firmware is generic and knows no signatures; no generated stubs (`docs/rpc.md`). First architecture: Cortex-M only (M0 to M7, with and without FPU). Agreed on 2026-12-22. |

---

## 2. Architecture

```
ELF/DWARF ──► Model ──► Projection ──► Rendering ──► files
             (neutral)  (target definition  (Scriban
                         + profile)          templates)
```

- **Model** (`DwarfLink.Model`): facts from DWARF only: units, variables,
  static locals, types, addresses, member offsets, bit fields, enumerators,
  source file of each declaration. Original C names, no naming or file
  decisions. Only project that references ElfTools.
- **Projection** (`DwarfLink.Projection`): turns the model plus a target
  definition plus a profile into a view model for one target: name
  conversion, keyword escaping, type mapping, grouping, file and folder
  assignment, collision checks. Every view element keeps the C name, the C
  type spelling, the address or offset and the source location.
- **Rendering** (`DwarfLink.Rendering`): loads templates through the layered
  loader and renders the view model with Scriban. Templates receive final
  names and types and contain syntax only.
- **CLI** (`DwarfLink.Cli`, command `dwarflink`): reads `dwarflink.json` and
  the command line, runs all outputs.
- **Runtimes** (`runtimes/`): what the generated code calls. One per
  ecosystem; C#, VB.NET and F# share `DwarfLink.Runtime` for .NET. All
  runtimes implement the same language-neutral contract (section 7).

The view model carries a version number. `target.json` states the view model
version its templates were written for; on a mismatch the generator warns and
names the affected template files (protects overridden templates).

The view model must also allow asynchronous targets (JavaScript transports are
asynchronous, getters cannot be `async`); no synchronous-only assumption in the
projection.

---

## 3. Repository layout

```
DwarfLink/
├─ external/ElfTools.NET/        git submodule (branch port)
├─ src/
│  ├─ DwarfLink.Model/           namespace DwarfLink.Model
│  ├─ DwarfLink.Projection/      namespace DwarfLink.Projection
│  ├─ DwarfLink.Rendering/       namespace DwarfLink.Rendering
│  └─ DwarfLink.Cli/             namespace DwarfLink.Cli, command dwarflink
├─ targets/                      one folder per target language, data only
│  ├─ matlab/                   as csharp/
│  └─ csharp/
│     ├─ target.json             target definition (section 4)
│     ├─ profiles/               idiomatic.json, c-names.json
│     └─ templates/              file.sbn, root.sbn, group.sbn, struct.sbn,
│                                enum.sbn, snapshot.sbn, symbols.sbn,
│                                types.sbn (functions for all kinds of types),
│                                member/{variables,const}.sbn
├─ runtimes/
│  ├─ c/                        RPC server for the firmware (D13)
│  ├─ matlab/+dwarflink/        package dwarflink for MATLAB
│  └─ dotnet/DwarfLink.Runtime/  namespace DwarfLink.Runtime
├─ schemas/                      JSON Schemas: project, profile, target
├─ tests/
│  ├─ DwarfLink.Model.Tests/
│  ├─ DwarfLink.Projection.Tests/
│  ├─ DwarfLink.Runtime.Tests/
│  └─ DwarfLink.Generator.Tests/ renders every built-in template against the
│                                test firmware; compiles the generated C#
│  ├─ matlab/                    checks of the MATLAB code, run by Generator.Tests in Octave
│  └─ linux/                     programs for x86 Linux, checked with gdb and in the running process; run by hand
├─ testfirmware/                 sources, build.sh, test ELFs, expected/*.json
├─ tools/prototype/              Python prototype of the model builder
├─ docs/
├─ Directory.Build.props, .editorconfig, global.json, DwarfLink.sln
├─ CLAUDE.md
└─ PLAN.md
```

A new target language is a folder under `targets/` plus a runtime under
`runtimes/`; no change to the generator code.

---

## 4. Target definitions and profiles

### Target definition (`targets/<language>/target.json`)

What the language dictates; users do not change it:

- keywords and the escaping rule (`@class` in C#, `[Class]` in VB.NET,
  `class_` in Python and MATLAB);
- identifier rules, case sensitivity (VB.NET: insensitive, so collision checks
  compare case-insensitively), file extension;
- mapping of model base types to language types (`int32` -> `int` / `Integer`
  / `int32` / `number`; 64-bit -> `long` / `Long` / `int64` / `bigint`);
- file layout constraints (MATLAB: one `classdef` per file, file name equals
  class name, packages are `+folders`; Python: modules and packages with
  `__init__.py`; C#: free), against which profiles are validated;
  `layout.namespaceFolder` puts each part of a namespace into a folder (`+mcu`);
- default profile and view model version.

### Profile (`targets/<language>/profiles/*.json`, or a user file)

The shape of the output within a language; profiles inherit with `extends`:

```jsonc
{
  "extends": "idiomatic",
  "namespace": "Mcu.Firmware",
  "rootName": "Firmware",        // class through which the firmware is accessed
  "naming": {
    "unit":     { "case": "Pascal", "suffix": "Unit" },
    "type":     { "case": "Pascal", "stripSuffix": ["_t", "_T"] },
    "view":     { "suffix": "View" },                        // applied to the name of the type
    "snapshot": { "suffix": "Value" },                       // likewise
    "member":   { "case": "Pascal" },
    "variable": { "case": "Pascal", "stripPrefix": ["g_"] },
    "function": { "case": "Pascal", "suffix": "Function" },  // level of static locals
    "enumItem": { "case": "Keep" },
    "rename":   { "main.motor": "Motor0", "struct Motor.pole_pairs": "PolePairs" }
  },
  "grouping": "hybrid",          // perUnit | flat | sourceTree | hybrid
  "typePlacement": "common",     // common | byHeader
  "files": "perType",            // perType | perUnit | single
  "folders": "flat",             // flat | sourceTree | byKind
  "includeStaticLocals": true,
  "generateSnapshots": true,
  "writableConst": false,        // true: const data can be written
  "collisions": "error"          // error | suffix
}
```

Name conversion is a pipeline: strip prefixes and suffixes, split into words
(underscores, case changes, digits), join in the requested case (`Pascal`,
`camel`, `snake`, `UpperSnake`, `Keep`), apply individual renames, escape
keywords. Collisions after conversion (`motor_speed` and `motorSpeed` both
becoming `MotorSpeed`) are an error with a precise message, or get a suffix if
the profile says so.

Digits belong to the word before them (`i2c_bus` -> `I2cBus`), and `adc_1_2`
keeps an underscore between the digits (`Adc1_2`), so that it differs from
`adc_12`. These cases are no collisions and are solved without an error:

- Names that the runtime or the templates use (`identifiers.reserved` in
  `target.json`) get a suffix: a member `size` becomes `Size_`.
- Different types of one C name get the file that declares them in front
  (`FirstLocal`, `SecondLocal`), or the unit that uses them if that does not
  tell them apart.
- Units of the same file name get as many folders in front as needed.
- A unit with the name of a variable (`motor.c` with `motor`) gets the prefix
  and suffix of its type (`MotorUnit`), which it otherwise does not have.
- Static locals of one name in nested blocks get a number.

Elements are named in `rename`, in messages and in the symbol table by their C
path: `main.motor` (unit and variable), `main.main.counter` (static local),
`main.c` (unit), `struct Motor.speed`, `enum Led_t.LED_RED`.

The members of unnamed structs and unions become members of the outer type, as
in C. Data that the language has no type for (`types` in `target.json`) can only
be accessed as bytes; a pointer to it only has its address.

Grouping:

| Value | Access path | Notes |
|---|---|---|
| `perUnit` | `mcu.Main.motor` | one level per compile unit |
| `flat` | `mcu.motor` | unit prefix only on collision |
| `sourceTree` | `mcu.Application.Main.motor` | levels follow the source folders |
| `hybrid` | `mcu.motor`, `mcu.Main.static_counter` | externally linked variables (`DW_AT_external`) flat at the root, file-static ones in their unit; default |

### Project file (`dwarflink.json`, next to the firmware)

```jsonc
{
  "$schema": "https://.../schemas/project.schema.json",
  "elf": "build/firmware.elf",
  "include": ["**/Application/**"],   // compile unit path globs
  "exclude": [],
  "outputs": [
    { "target": "csharp", "profile": "idiomatic", "out": "../pc/Generated", "options": { "namespace": "Mcu" } },
    { "target": "matlab", "profile": "c-names",   "out": "../matlab" }
  ]
}
```

Unknown properties are errors in all three files. In `extends` and `options` objects
are merged; other values and arrays are replaced. The schemas are written by a
test from the configuration classes and their XML documentation
(`SchemaTests`).

---

## 5. Templates

- Stored as individual `.sbn` files, one per element kind, combined with
  Scriban `include` through a custom `ITemplateLoader`.
- Embedded into `DwarfLink.Cli` as embedded resources (csproj glob over
  `targets/**`), logical names derived from the relative path.
- Lookup per template file, first hit wins:
  1. project: `<firmware>/.dwarflink/targets/<language>/templates/...`
  2. `--target-dir <folder>`
  3. embedded
- A folder `targets/<new-language>/` with `target.json` and templates in
  layer 1 or 2 makes a new target available without rebuilding.
- The entry point is `file.sbn`, rendered once per generated file with the
  variables `firmware` (`FirmwareView`) and `file` (`FileView`); it includes the
  others. Unknown variables and members are errors with file and line.
- The generated files are listed in `.dwarflink-files` in the output folder. The
  next run removes those that are no longer generated, writes only changed ones
  and never replaces a file that is not in the list.
- `dwarflink target export <language> <folder>` copies an embedded target to
  disk as a starting point.
- The naming functions of the projection are also exposed to templates for
  special cases.

---

## 6. Model rules (verified with the Python prototype)

`tools/prototype/model.py` (pyelftools) implements these rules;
`testfirmware/expected/*.json` is its output for the test ELFs and the
reference for the C# tests.

- **Variables:** `DW_TAG_variable` children of the unit's top DIE, and, with
  `includeStaticLocals`, `DW_TAG_variable` inside `DW_TAG_subprogram` and
  nested `DW_TAG_lexical_block`. Taken only if `DW_AT_location` is a single
  address operation:
  - `DW_OP_addr` (0x03) followed by an address of the unit's address size in
    the file's byte order (DWARF 2-4, gcc);
  - `DW_OP_addrx` (0xa1) / `DW_OP_GNU_addr_index` (0xfb) followed by a ULEB128
    index into `.debug_addr` (`DwarfInfo.GetAddress(unit, index)`). clang uses
    this for DWARF 5: without it the DWARF 5 test ELF yields no variables.
  Anything else (location lists, TLS, register locations) is skipped, and so
  are variables without a name (clang describes string literals this way).
- **Variables removed by the linker** (`--gc-sections`) are still in the debug
  information, usually with address 0. They are left out and listed by name in
  `FirmwareModel.RemovedVariables`. A variable is kept if the symbol table has
  its name (or `DW_AT_linkage_name`) at its address; a part of a symbol name
  between dots counts, because gcc writes `local.0` and clang `main.local`.
  Without such a symbol, a variable that is not external is kept if its address
  is not 0 and in an allocated section, because `--discard-all` drops the
  symbols of such variables. Without a symbol table, the variables in allocated
  sections are kept.
- **Type spelling:** variables and members also have the type as written in C,
  with typedef names and qualifiers (`const uint8_t[4]`, `void (*)(int)`), for
  documentation. It does not distinguish types when they are merged.
- **Static locals of unnamed functions:** clang puts the static locals of a
  function that is inlined everywhere into a `DW_TAG_subprogram` without name
  or link to the function. They become file-static variables of the unit.
- **Declarations:** with `DW_AT_specification`, name and type come from the
  declaration DIE; with `DW_AT_abstract_origin` (inlined instances) likewise.
  An attribute of the DIE itself comes first (`extern int a[]; int a[5];`). A
  variable that both instances of an inlined function describe is taken once.
  Declarations without location (`extern`) are ignored; the defining unit
  provides the variable.
- **Type chain:** `typedef`, `volatile`, `restrict`, `atomic` are skipped;
  `const` sets `IsConst` (no setter, unless `writableConst` is set); the first typedef name on the way names
  an anonymous struct, union or enum. No `DW_AT_type` means `void`.
- **Struct and union members:** `DW_AT_data_member_location` as constant or,
  in DWARF 2, as block `DW_OP_plus_uconst` (0x23) + ULEB128. Anonymous nested
  types are named `<Parent>_<member>`. Self-referencing structs: register the
  type before reading its members.
- **Bit fields:** normalized to (byte offset, storage size, LSB position, bit
  size):
  - `DW_AT_data_bit_offset` (DWARF 4+): start byte `dbo / 8`, shift `dbo % 8`,
    storage `ceil((shift + size) / 8)` bytes, LSB `shift` (little endian) or
    `storage * 8 - shift - size` (big endian);
  - `DW_AT_bit_offset` (DWARF 2/3, counted from the MSB of a storage unit of
    `DW_AT_byte_size` or the type size): LSB `storage * 8 - bit_offset - size`.
  All three test ELFs give identical absolute positions for `Flags_t`
  (enable 0/1, dir 1/1, prescaler 2/6, trim 8/5 signed, count 16/16).
  Writes are read-modify-write of the storage bytes; signed fields are
  sign-extended on read.
- **Arrays:** one dimension per `DW_TAG_subrange_type`: `DW_AT_count`, else
  `DW_AT_upper_bound - DW_AT_lower_bound + 1` (lower bound default 0 for C);
  no bound means a flexible array (length 0, pointer-like access only).
  An array of arrays (clang, for an array of an array typedef) is joined into
  one array with all dimensions, as gcc writes it. `const` on the elements
  (clang) counts as `const` of the variable, member or pointer target that
  uses the array, as gcc writes it.
- **Functions** (optional, `IncludeFunctions`): `DW_TAG_subprogram` children of
  the unit's top DIE with `DW_AT_low_pc` that have a function symbol of exactly
  their name (or `DW_AT_linkage_name`) at that address; on Arm, bit 0 of the
  symbol (Thumb) is ignored. This leaves out functions that the linker removed and
  copies with other parameters (`f.constprop.0`). Without `DW_AT_low_pc` a
  function is taken if no other DIE of the name has one and there is a global
  symbol: gcc `-O2` merges equal functions and describes only one with an
  address. Without a symbol table, functions in allocated sections are kept.
  `DW_CC_nocall`, `DW_AT_noreturn` and `DW_TAG_unspecified_parameters` are
  obstacles to calling a function; it is listed with the first that applies.
- **Calls** (32-bit Arm, little endian): arguments and results are placed by
  AAPCS32; flag `0x400` of the ELF header selects the variant with VFP registers.
  "Packed" is not in the debug information; it is concluded from a member or a
  size that is not aligned. Complex and half-precision numbers, empty and
  incomplete structs and other CPUs give the obstacle `UnsupportedSignature`.
- **Enums:** underlying size from `DW_AT_byte_size`, signedness from the
  `DW_AT_type` base type or a negative enumerator. ElfTools reads
  `DW_FORM_dataN` as unsigned: when the enum is signed, a value beyond its
  signed range was negative, so subtract 2^(8 * size). Do not sign-extend from
  N bytes: gcc stores 40000 of a signed 4-byte enum as `DW_FORM_data2`.
- **Pointers:** size from `DW_AT_byte_size`, else the unit's address size;
  target type or `void`; pointers to `DW_TAG_subroutine_type` are opaque
  (address only).
- **Base types:** encoding from `DW_AT_encoding` (`DwarfBaseTypeEncoding`).
  Note that `char` is unsigned on ARM (`DW_ATE_unsigned_char` in the test
  ELFs).
- **Deduplication:** the same struct appears in every unit that includes its
  header; types are merged by structural signature (kind, name, size, members
  with offsets, bit fields and member types, enumerators). Equal names with
  different layouts keep separate types; the projection resolves the name
  clash.
- **Incomplete types:** a struct or union that one unit only declares
  (`struct Foo;`) is replaced by its definition from another unit if all
  definitions of that name are equal; otherwise a struct with a
  `struct Foo *` member would appear twice. For this comparison pointers to
  named structs and unions count by name. Without a definition the type stays
  incomplete.
- **Source location:** `DW_AT_decl_file` (through the line program's file
  table) and `DW_AT_decl_line` of every variable, member and type, for
  `typePlacement: byHeader`. Paths use `/` and are relative to
  `DW_AT_comp_dir`, or absolute if only the root is common (compiler headers).
  Types in type units have no location.

---

## 7. Runtime contract

Transport (identical in every language):

```csharp
public interface IMemoryAccess
{
    void Read(ulong address, Span<byte> destination);
    void Write(ulong address, ReadOnlySpan<byte> source);
}
```

The runtime of each language provides on top of it:

- `TargetMemory`: wraps a transport with byte order and address size; typed
  reads and writes of all base types; bit field read-modify-write. A value that
  does not fit into a bit field is an error, it is not cut off as in C.
- `const` data: `TargetMemory.AsReadOnly()` is the same memory, but its writes
  throw. The generated code creates the views of `const` arrays, structs and
  pointer targets with it, so one view class serves both; for scalars there is
  no setter.
- Writable `const` data (D12): with the profile switch `writableConst` the
  projection also creates setters for `const` scalars, and the generated root
  class creates its `TargetMemory` with `isConstWritable: true`, so that
  `AsReadOnly()` returns the writable memory. The generated views are otherwise
  the same. The XML docs of `const` data keep the `const` in the C type and warn
  that a write can fail or have no effect: the data may be in flash, or the
  compiler may have put the old value into the code.
- Views: struct and union views (`Address`, `Size`, `ReadRaw`, `WriteRaw`,
  and with `generateSnapshots` `Read()`/`Write()` of a value object), array
  views (indexer, `Length`, `ReadAll()` as one transfer, `WriteAll()`),
  nested arrays for further dimensions, pointer views (`TargetAddress` get/set,
  `Dereference()`, indexer for pointer arithmetic, `AsArray(length)`,
  `ReadCString(max)` for character pointers), opaque pointers. `Address` is in
  every view the place of the data itself, also for a pointer. Flexible arrays
  have the length 0 and get the real one with `WithLength(length)`.
- `SymbolInfo` table (`SymbolCollection`): C path, address, size, C type and the
  position of bit fields, for recorders and scopes (successor of the `ID_*` constants of the MATLAB prototype).
- `MemoryImage`: an in-memory `IMemoryAccess`, optionally initialized from
  the loadable segments of the ELF file (`.data` initial values), for tests
  and offline use. The runtime reads the segments itself, so that it does not
  depend on ElfTools.NET. Only mapped memory can be accessed.

A snapshot of a union, or of a struct with an unnamed union, keeps the raw bytes,
and its properties decode and encode them (`RawSnapshot`). As in C, writing one member changes
the others, and `Write` stores exactly these bytes.

Snapshot write-back writes the whole struct, including fields the MCU may have
changed since the read, `const` members and padding; documented in the
generated XML docs.

What is different in MATLAB (`docs/matlab.md`):

- Views are handle classes and hold no data, as in .NET. Every property with a view also has a setter: MATLAB can end
  `fw.Motor.Speed = 1` with an assignment of the view to itself, which does nothing; any other value is written.
- Snapshots are structs of MATLAB, for the usual struct arrays. For a union they have the field `RawBytes`; `write` finds the
  changed members by comparing with it, and refuses contradicting changes.
- Arrays are indexed like those of MATLAB: from 1, with slices and `end`, several dimensions as one array. Offsets to a
  pointer (`at`) count from 0.
- Enumerators are integer constants, because the class of an enumeration cannot hold other values.
- A value outside the range of its type is an error; MATLAB would saturate it.
- Data that a function changes through a pointer is returned as a further result.
- The code avoids what Octave does not support (abstract methods, `enumeration`, `arguments` blocks), so that it can be tested
  without a license.

Sketch of the generated C# with the idiomatic profile and `hybrid` grouping:

```csharp
IMemoryAccess link = /* probe, RPC, simulation */;
Firmware mcu = new Firmware(link);

float s = mcu.Motor.Speed;                    // one transfer
mcu.Motor.Pid.Kp = 1.2f;                      // struct member through a view
mcu.Motor.Flags.Prescaler = 5;                // bit field, read-modify-write
mcu.Motor.Samples[3] = 100;                   // array indexer
ushort[] all = mcu.Motor.Samples.ReadAll();   // one bulk transfer
mcu.Grid[1][2] = 0.5f;                        // multi-dimensional
PidView p = mcu.PidPtr.Dereference();         // follow a pointer
mcu.Led = Led.LedGreen;                       // generated enum
PidValue v = mcu.SpeedPid.Read();             // snapshot, one transfer
mcu.Main.StaticCounter = 0;                   // file-static: in its unit
uint n = mcu.Main.MainFunction.LocalStatic;   // static local
SymbolInfo info = Firmware.Symbols["main.motor.speed"];
```

---

## 8. Conventions

- C# of generator, runtime and tests: the rules of ElfTools.NET
  (`external/ElfTools.NET/PORTING.md`, section 3): English only; no `var`; no
  target-typed `new()`; XML docs on all public and internal members; nullable
  enabled; warnings as errors; `.editorconfig` and `Directory.Build.props`
  are not relaxed. The ElfTools analyzer is referenced from the submodule
  (`external/ElfTools.NET/tools/analyzers/ElfTools.Analyzers.csproj`).
- Generated C#/VB.NET: `// <auto-generated/>` header, `#nullable enable`,
  compiles without warnings under any project settings; XML docs on every
  member with C name, C type, address or offset and source location.
- Python runtime: PEP 8, type hints. MATLAB runtime: package `+dwarflink`.

---

## 9. CI

- GitHub Actions on `windows-latest` and `ubuntu-latest`: checkout with
  submodules, `dotnet build`, `dotnet test`.
- ElfTools.NET is private: the workflow needs read access to it, preferably
  a deploy key with read access on ElfTools.NET whose private key is stored
  as a secret (for example `ELFTOOLS_DEPLOY_KEY`) in DwarfLink, used by
  `actions/checkout` with `ssh-key`; alternatively a fine-grained token with
  read access. The user sets this up; the first session writes exact steps.
- The generated MATLAB code runs in GNU Octave, on Linux only. MATLAB itself needs a license in the CI of a private
  repository.
- The test ELFs are committed; CI needs no ARM toolchain.
  `testfirmware/build.sh` reproduces them (clang + ld.lld, gcc).

---

## 10. Milestones

### M0 – Repository
- [x] 0.1 Solution, `Directory.Build.props`, `.editorconfig`, `global.json`
  (.NET 10, as ElfTools.NET), `.gitignore`, submodule `external/ElfTools.NET`
  on branch `port`, analyzer reference, empty projects of section 3,
  placeholder test.
- [x] 0.2 GitHub Actions workflow (section 9) and the setup steps for the
  submodule access; build green.
- [x] 0.3 `testfirmware/` and `tools/prototype/` from the handoff package,
  `CLAUDE.md`.

### M1 – Model
- [x] 1.1 Model types (units, variables, static locals, type hierarchy) with
  XML docs; UML class diagram in `docs/`.
- [x] 1.2 Model builder over ElfTools: variables and locations (`DW_OP_addr`,
  `DW_OP_addrx`), specification and abstract origin, type chain.
- [x] 1.3 Structs, unions, bit fields (both encodings), arrays, enums
  (sign extension), pointers, function pointers.
- [x] 1.4 Static locals; deduplication; declaring file of types.
- [x] 1.5 Tests against `testfirmware/expected/*.json` for all test ELFs.

### M2 – .NET runtime
- [x] 2.1 `IMemoryAccess`, `TargetMemory` (byte order, base types, bit
  fields), `MemoryImage` (including initialization from ELF segments).
- [x] 2.2 Views: struct/union, arrays (multi-dimensional, bulk), pointers,
  opaque pointers; `SymbolInfo`.
- [x] 2.3 Tests, including bit fields and big-endian byte order.
- [x] 2.4 Option for writable `const` data (D12) in the runtime.

### M3 – Projection, rendering, CLI, C# target
- [x] 3.0 Model: leave out variables that the linker removed; type spelling.
- [x] 3.1 Configuration loading (project, profile with `extends`, target
  definition), JSON Schemas.
- [x] 3.2 Projection: naming pipeline, keyword escaping, type mapping,
  grouping, type placement, files and folders, collision checks, profile
  validation against target constraints; setters for `const` data with
  `writableConst` (D12).
- [x] 3.3 Rendering: layered template loader, embedded resources, view model
  version check, command line, `target export`.
- [x] 3.4 C# target: `target.json`, profiles `idiomatic` and `c-names`,
  templates, snapshots.
- [x] 3.5 End-to-end test: generate C# for the test firmware, compile it in
  the test, run it against `MemoryImage` initialized from the ELF and check
  initial values (`motor.speed == 1.5f`, `motor.mode == MODE_RUN`, ...).
- [x] 3.6 Documentation: getting started, configuration reference, writing a
  target.

### M4 – MATLAB target
- [x] 4.1 MATLAB runtime `+dwarflink`: handle classes for views, `FunctionAccess` as the adapter for an existing proxy,
  calls of functions.
- [x] 4.2 Target definition, profiles, templates; tests in Octave; documentation.
- [ ] 4.3 Run the checks in MATLAB itself (`runtimes/matlab/README.md`); so far only in Octave (8.4, 9.4, 10.3 and 11).
- [ ] 4.4 Optional: `legacy-proxy` profile emitting the prototype's `get_<type>`/`set_<type>` form. Needs the prototype,
  which is not in the repository.

### M5 – Python target, M6 – VB.NET target, M7 – JavaScript target
- Defined when the previous milestone is complete.

### M8 – Remote procedure calls (after M3, before M4)
Calls of firmware functions from the PC through a generic server in the
firmware (D13). Concept: `docs/rpc.md`.
- [x] 8.0 Concept and prototype (`tools/prototype/rpc/`).
- [x] 8.1 Server for the firmware: `runtimes/c/` with the Cortex-M port,
  examples for a main loop and a thread.
- [x] 8.2 Model: functions with parameters, result and the reason why one cannot
  be called; expected files.
- [x] 8.3 Placement of arguments (AAPCS with and without VFP registers), tested
  against placements written by the prototype.
- [x] 8.4 .NET runtime: `RemoteCaller`, pointer arguments, timeout, errors.
- [x] 8.5 Projection and C# templates for functions; end-to-end test.
- [x] 8.6 Documentation.
- [ ] 8.7 Test on hardware.

### M9 – C++
- Model: inheritance, namespaces, references, templates, static members; then
  calls of member functions, also virtual ones (`docs/rpc.md`). Defined after M8.

### Later
- Transports: GDB Remote Serial Protocol (OpenOCD, ST-LINK GDB server,
  J-Link GDB server, pyOCD), own protocol over UART/USB with a C counterpart,
  which carries memory accesses and thereby calls, too.
- Custom grouping rules; YAML configuration; access-width hint.

---

## Open questions

- 2026-12-21 – Type units in DWARF 5 (`-fdebug-types-section`) are not
  supported by ElfTools.NET, as in pyelftools; DWARF 4 type units are.
- 2026-12-23 – Problems found by `tests/linux` (`docs/linux-tests.md`), not solved yet: the storage of bit fields in packed
  structs with `DW_AT_bit_offset` (gcc, DWARF 4 and older) is too small, so access throws; struct entries that only have
  `DW_AT_signature` (type units, DWARF 4) are not followed, so their variables are left out; with gcc `-flto` all variables
  are in a unit `<artificial>`, although `DW_AT_abstract_origin` leads to the unit of the source file.
- 2026-12-21 – License of DwarfLink (MIT if published, otherwise none for
  now); ElfTools.NET has no `LICENSE` file either.
- 2026-12-21 – JavaScript target as TypeScript? Decide at M7.

---

## Log

- 2026-12-21 – planning – Design decisions D1 to D11 agreed in a chat
  session; test firmware built (clang/lld Cortex-M4 DWARF 4 and 5, gcc x86-64
  DWARF 3); model rules verified with the Python prototype; found that clang's
  DWARF 5 output locates variables with `DW_OP_addrx`.
- 2026-12-21 – 0.1 – Solution `DwarfLink.sln`, `Directory.Build.props`,
  `.editorconfig` and `global.json` as in ElfTools.NET (SDK 10.0.100,
  `latestFeature`, Microsoft.Testing.Platform), `.gitignore`,
  `.gitattributes`; submodule `external/ElfTools.NET` on branch `port` with
  the relative URL `../ElfTools.NET.git`, so it is fetched over the same
  protocol (HTTPS or SSH) as DwarfLink itself; analyzer referenced from the
  submodule (ET0001 and IDE0008 checked to fire); empty projects of
  section 3; every test project has one placeholder test that loads the
  project under test, because Microsoft.Testing.Platform fails a test run
  without tests.
- 2026-12-21 – 0.2 – Workflow `.github/workflows/build.yml` (Windows and
  Linux, build and test in Release). A deploy key only grants access to its
  own repository, so DwarfLink is checked out with the `GITHUB_TOKEN` and the
  submodule in a second `actions/checkout` step at the pinned commit with the
  secret `ELFTOOLS_DEPLOY_KEY`. Setup steps for the user in
  `docs/ci-setup.md`.
- 2026-12-21 – 0.3 – Handoff package committed: `testfirmware/` (sources in
  `Application/` and `Drivers/` as `build.sh` expects, ELF files, `expected/`),
  `tools/prototype/`, `CLAUDE.md`. `golden.py` wrote unit paths relative to
  the folder of the ELF file, which only gave `Application/main.c` in the
  folder the ELFs were built in; it now writes them relative to
  `DW_AT_comp_dir` (`model.py` keeps it per unit). With pyelftools 0.33 all
  three expected files are regenerated byte for byte.
- 2026-12-21 – 1.1 – Model types in `src/DwarfLink.Model/` and the class
  diagram `docs/model-classes.md`, which `ClassDiagramTests` compares with the
  library. The root of the type hierarchy is `ModelType`, because `CType` is a
  keyword of VB.NET (CA1716). Types are compared by reference; `const` is a
  property of the variable, member or pointer target that uses a type. The
  model has its own `BaseTypeEncoding`, so its users need no reference to
  ElfTools.
- 2026-12-21 – 1.2 – `FirmwareModel.Load`, `ModelBuilder`, `VariableLocation`,
  `TypeBuilder` (type chain and base types; other types are opaque until 1.3).
  Prototype completed first, because the expected files had no static locals,
  source locations or merged types: section 6 now has the rules it was missing
  (precedence of own attributes, variables without a name, joined arrays,
  `const` of arrays, incomplete types). One rule was wrong: sign-extending
  enumerators from N bytes turns gcc's 40000 in a signed enum into -25536.
  New test ELFs `edge_*` for these cases; in the old expected files the only
  changed fact is `table`, now `const`. Units have the source file as written
  by the compiler, with paths computed independently of the platform.
- 2026-12-21 – 1.3 – Structs, unions, bit fields (`BitFieldLayout`), arrays,
  enums and pointers in `TypeBuilder`. The sizes of all external variables are
  compared with the ELF symbol tables, which do not depend on DWARF.
- 2026-12-21 – 1.4 – Static locals with `ModelOptions.IncludeStaticLocals`,
  `SourceLocationReader`, and `TypeMerger`, which finds equal types by
  partition refinement, because types can be recursive. All variables,
  including static locals, now equal the data symbols of the ELF files.
- 2026-12-21 – 1.5 – `ExpectedModelTests` compares the complete model of all
  seven test ELFs with the output of the prototype. Milestone M1 is complete.
- 2026-12-22 – 2.1 – `IMemoryAccess`, `TargetMemory`, `MemoryImage`. Values are
  read and written with generic methods (`Read<float>(address)`), whose type
  has the size of the C type, including enumerations with a matching underlying
  type. Strings are read in transfers aligned to 32 bytes, so that no transfer
  reaches into memory that does not exist.
- 2026-12-22 – 2.2 – Views and `SymbolCollection`. A snapshot is decoded by the
  same views as live data: `Read` copies the struct in one transfer and runs the
  generated properties on the copy, so the templates need no second decoder. In
  the copy `const` members can be written, as section 7 requires for snapshots.
  The address in a pointer is `TargetAddress`, not `Address` as planned, because
  every view already has an `Address`. Checked with a VB.NET program that the
  views can be used and derived from there; implementing `IMemoryAccess` needs
  C# or F#, because VB.NET does not support `Span`.
- 2026-12-22 – 2.3 – `FirmwareTests` reads the initial values of all seven test
  ELFs through `MemoryImage`, with addresses and bit positions from the model:
  both byte orders, both DWARF descriptions of bit fields, 4 and 8 byte
  addresses. Class diagram `docs/runtime-classes.md`, compared with the library
  by a test. Milestone M2 is complete.
- 2026-12-22 – 2.4 – Decision D12, requested by the user: an option to make all
  `const` data writable. In the runtime it is `TargetMemory.IsConstWritable`,
  which snapshots now use for their copies too; the profile switch
  `writableConst` follows with the projection and the C# target in M3.
- 2026-12-22 – 3.0 – Two open questions decided. The user wants variables that
  the linker removed to be filtered with the symbol table. New test ELFs
  `removed_*` have RAM at address 0, so that a remaining variable has the address
  of the removed ones; one is linked with `--discard-all`, which showed that a
  missing symbol alone does not prove that a file-static variable was removed.
  The model now records the C spelling of types, also in the prototype.
- 2026-12-22 – 3.1 – `ConfigurationReader` with the classes for the three kinds
  of files, `targets/csharp/target.json` and both C# profiles. The schemas are
  written from the classes, so that they cannot differ. New compared to
  section 4: `rootName` and the naming rules `folder`, `view` and `snapshot`.
  The idiomatic profile writes enumerators in Pascal case, as in the sketch of
  section 7. The command line moved to 3.3, where there is something to run.
- 2026-12-22 – 8.0 – Concept for remote procedure calls (`docs/rpc.md`) and
  prototype: a generic server in C for Cortex-M and the PC side in Python,
  tested in an emulator with random signatures (clang and gcc, hard and soft
  float); virtual C++ functions work with the same server.
- 2026-12-22 – 8.1 – RPC server in `runtimes/c/` with examples for a main loop
  and a FreeRTOS task; tested by `tools/prototype/rpc/test_rpc.py`. gcc for
  bare-metal Arm has no attribute `retain`, so `DWARFLINK_RPC_KEEP` puts a
  pointer into a section that the server refers to.
- 2026-12-22 – 8.2 – `FirmwareUnit.Subprograms` has the functions with parameters,
  result and obstacle (rule in section 6), off by default, so that generated code
  does not get the types that only functions use. New test firmware `Functions/`.
- 2026-12-22 – 8.3 – `ArmCallingConvention` computes the `CallLayout` of a
  function; the prototype has the same rules in `calls.py`. The placement is part
  of the expected files, also for 63 random signatures per float variant.
- 2026-12-22 – 8.4 – `RemoteCaller` and `RemoteCall` in the .NET runtime. The
  generated code writes the arguments with the existing views into a copy of the
  frame. `PointerArgument<T>` takes arrays, values, strings, views and addresses.
- 2026-12-22 – 8.5, 8.6 – `mcu.Functions` has the functions, if the firmware has a
  server (`FunctionProjector`, `functions.sbn`). The setting `functions` selects external
  functions, all or none; patterns for single functions were not needed, because `include` and
  `exclude` select units. Functions that cannot be called are listed by the command line. The
  generated code is tested against the real server in the emulator, also in CI. The test on
  hardware is a task of its own (8.7).
- 2026-12-22 – 3.2 – `Projector` turns the model into the view model
  (`FirmwareView`): names, types, groups, symbols and files. Section 4 now has
  the rules for equal names. Decided the open question about unions: their
  snapshots keep the raw bytes, because a snapshot of the members could not
  tell which one to write back. A variable that several units define
  (`-fcommon`) is generated once. The names do not depend on `include` and
  `exclude`.
- 2026-12-22 – 3.3 – `TargetLibrary` (layers per file), `TemplateRenderer`
  (Scriban 7.7.0, BSD-2-Clause), `OutputFolder` and the command line. The command
  line is parsed by a small class of our own, which needs no package. Members in
  templates are the property names in snake case (`c_type`). The version check
  needs the exported `target.json` next to the changed templates, because it
  states their version.
- 2026-12-22 – 3.4 – The C# templates. `types.sbn` has one function for each
  question about a type (type of the view, how to create, read and write it),
  because live data, snapshots and nested arrays need the same answers; therefore
  there is no template for each kind of member. New in the runtime:
  `VariableGroup`, `OpaqueView`, `RawSnapshot`, `SnapshotArray`, and the bit
  position in `SymbolInfo`. A test compiles the code for all test ELFs with both
  profiles, and for all groupings, files and folders, with warnings as errors.
- 2026-12-22 – 3.5 – `CSharpTargetTests` runs the generated code against the
  memory images of the test ELFs: `MotorChecks` follows the sketch of section 7,
  `EdgeCaseChecks` covers both byte orders, bit fields across byte borders,
  unnamed unions, recursive types and flexible arrays, `WritableConstChecks`
  decision D12. The checks are C# files compiled together with the generated
  code, so they show how it is used.
- 2026-12-22 – 3.6 – `README.md`, `docs/getting-started.md`,
  `docs/configuration.md`, `docs/writing-a-target.md`. `DocumentationTests` runs
  their examples, and checks that the reference names every setting. Milestone
  M3 is complete.
- 2026-12-22 – 4.1 – `runtimes/matlab/+dwarflink`. Decided the open question: handle classes, because a view refers to
  memory of the target and contains no data; values are ordinary arrays and structs. The user's proxy is connected with two
  function handles (`FunctionAccess`), so no example for one special proxy is needed. The differences from the .NET runtime
  are in section 7. MATLAB is not available for development or CI; everything runs in Octave.
  `ismethod` does not know hidden methods in MATLAB and in Octave 9 or later, but it does in Octave 8: generated code calls
  hidden methods as functions, `assign(view, value)`.
- 2026-12-22 – 4.2 – `targets/matlab`. The target definition got `underscorePrefix`, `typesCaseSensitive`, `namespaceFolder` and
  `symbolsType`, which describe other languages, too; the view model got `TypeView.Enumeration` and `FirmwareView.SymbolsName`,
  which does not break templates. New rule: a name that is equal to an escaped keyword (`end_` and `end`) is a collision. The
  checks in `tests/matlab` follow those of C#; `packageChecks` also reads and writes all data of all test ELFs.
- 2026-12-23 – tests on Linux – Requested by the user: tests without embedded hardware. `tests/linux` compiles a C program for
  x86 in 20 variants, compares the symbol table with gdb, and reads and writes the variables of the running process with the
  generated C#. All variants pass; the problems found are in the open questions. Not in CI, because it needs compilers and gdb.
