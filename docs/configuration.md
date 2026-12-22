# Configuration

There are three kinds of files, all JSON; comments and trailing commas are allowed,
unknown properties are errors. The schemas in `schemas/` give completion and
descriptions in editors that support `$schema`.

| File | Content |
|---|---|
| `dwarflink.json` | the project: ELF file and outputs |
| `targets/<target>/profiles/<name>.json`, or an own file | profile: the shape of the generated code |
| `targets/<target>/target.json` | target definition: what the language dictates, see [Writing a target](writing-a-target.md) |

## Project

Paths are relative to the project file.

| Property | Meaning |
|---|---|
| `elf` | the ELF file |
| `include` | patterns for the paths of compile units; if empty, all units |
| `exclude` | patterns for units to leave out; stronger than `include` |
| `outputs` | list of outputs |
| `outputs[].target` | target: `csharp`, `matlab`, or an own one |
| `outputs[].profile` | name of a profile of the target, or path of a `.json` file; if missing, the default of the target |
| `outputs[].out` | output folder |
| `outputs[].options` | settings of the profile to change for this output |

In patterns `*` stands for any text within a folder name, `?` for one character
and `**` for any number of folders. Excluding units does not change the names of the
remaining elements. The patterns also select the functions, by the unit that defines them.

## Profile

`idiomatic` follows the habits of the language, `c-names` keeps the names of the C
sources. An own profile starts from another one with `extends` and contains only the
differences:

```json
{
  "extends": "idiomatic",
  "namespace": "Company.Motor",
  "naming": {
    "variable": { "stripPrefix": ["g_", "s_"] },
    "rename": { "main.motor": "MainMotor", "struct Motor.pole_pairs": "PolePairCount" }
  },
  "grouping": "perUnit"
}
```

Settings are applied in this order, the last one wins: profile, `options` of the
project, `--set` of the command line. Objects are merged; lists are replaced.

| Setting | Values (default of `idiomatic` first) | Meaning |
|---|---|---|
| `namespace` | `Mcu`, for MATLAB `mcu` | namespace of the generated code, in MATLAB the package |
| `rootName` | `Firmware` | class through which the firmware is accessed |
| `grouping` | `hybrid` | external variables at the root, the others in a group for their unit |
| | `perUnit` | one group per compile unit |
| | `flat` | all variables at the root |
| | `sourceTree` | nested groups for source folders and units |
| `typePlacement` | `common` | all types in one namespace |
| | `byHeader` | a nested namespace for each file that declares types |
| `files` | `perType` | one file per type or group |
| | `perUnit` | one file per source file |
| | `single` | one file |
| `folders` | `flat` | no folders |
| | `sourceTree` | the folders of the sources |
| | `byKind` | one folder per kind of element |
| `includeStaticLocals` | `true`, `false` | whether static local variables are generated |
| `functions` | `external` | functions that can be [called](getting-started.md#4-call-functions): those that other units can refer to |
| | `all` | also `static` functions and those with `_` in front, for example of the compiler library |
| | `none` | no functions |
| `generateSnapshots` | `true`, `false` | whether there are classes for the values of a whole struct |
| `writableConst` | `false`, `true` | whether `const` data can be written |
| `collisions` | `error` | two elements with the same name are an error |
| | `suffix` | all but the first get a number |
| `naming` | see below | how C names are converted |

A target can restrict `files`, `folders` and `typePlacement`. MATLAB only allows `perType` and `flat`.

### Naming

`naming` has a rule for each kind of element: `folder`, `unit`, `function` (group of
static locals), `type`, `view`, `snapshot`, `member`, `variable`, `enumItem`, `call`
(function that can be called) and `parameter`. `view` and `snapshot` are applied to the
result of `type`. `folder` and `unit` use prefix and suffix only for the name of the class.

The parts of a rule are applied in this order:

| Property | Meaning |
|---|---|
| `stripPrefix`, `stripSuffix` | lists of texts to remove; the first that matches |
| `case` | `Pascal`, `camel`, `snake`, `UpperSnake`, or `Keep` for no change |
| `prefix`, `suffix` | texts to add |

`rename` gives single elements a name of your choice. Its keys are C paths:

| Key | Element |
|---|---|
| `main.c` | compile unit |
| `main.motor` | variable `motor` in `main.c` |
| `main.set_limit` | function `set_limit` in `main.c`, also as the group of its static locals |
| `main.main.counter` | static local `counter` of the function `main` |
| `struct Motor`, `enum Led_t` | type |
| `struct Motor.speed`, `enum Led_t.LED_RED` | member, enumerator |

Keywords of the language are escaped (`@class` in C#, `end_` in MATLAB), and names that the runtime needs get a suffix
(`size` becomes `Size_`).

## Command line

```text
dwarflink [options]                          generate the outputs of the project
dwarflink target list                        list the targets and their profiles
dwarflink target export <target> <folder>    copy the files of a target to change them
```

| Option | Meaning |
|---|---|
| `--project <file>` | project file; `dwarflink.json` in the current folder if missing |
| `--elf <file>` | ELF file, instead of the one of the project |
| `--target <name>` | generate only this output |
| `--profile <name>` | profile of the target, or the path of a `.json` file |
| `--out <folder>` | output folder |
| `--set <name>=<value>` | setting of the profile, for example `--set naming.unit.suffix=Module` |
| `--target-dir <folder>` | folder with own targets or templates |
| `--help`, `--version` | help and version |
