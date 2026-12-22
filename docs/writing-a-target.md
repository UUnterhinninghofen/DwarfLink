# Writing a target

A target is a folder with data. DwarfLink itself does not know any language, so a new
one needs no change to its code and no build:

```text
<target>/
├─ target.json         what the language dictates
├─ profiles/*.json     shapes of the output to choose from
└─ templates/*.sbn     templates, starting with file.sbn
```

DwarfLink looks for each file in this order and takes the first it finds:

1. `.dwarflink/targets/<target>/` next to the project file,
2. `<folder>/<target>/` with `--target-dir <folder>`,
3. the targets that are part of DwarfLink.

## Change an existing target

`dwarflink target export csharp .dwarflink/targets` copies the C# target into the
project. Delete what you do not change: missing files come from DwarfLink, so you
profit from later versions. Keep `target.json` next to changed templates, because it
states the version of the view model for which they were written; DwarfLink refuses
them if a later version is not compatible.

## A small target

This target writes a table of all variables in Markdown.

`.dwarflink/targets/markdown/target.json`:

```json
{
  "displayName": "Markdown",
  "viewModelVersion": 1,
  "defaultProfile": "table",
  "fileExtension": ".md",
  "identifiers": { "caseSensitive": true, "keywords": [], "escape": "{0}" },
  "types": { "float32": "float", "uint32": "unsigned", "int32": "signed" },
  "layout": { "files": ["single"] }
}
```

`.dwarflink/targets/markdown/profiles/table.json`:

```json
{ "rootName": "Variables", "files": "single", "grouping": "flat", "generateSnapshots": false }
```

A profile without `extends` starts without any change of names. Without snapshots the
types need no suffixes to tell views and snapshots apart.

`.dwarflink/targets/markdown/templates/file.sbn`:

```text
# Variables of {{ firmware.source_name }}

| Name | Type | Address | Size |
|---|---|---|---|
{{~ for variable in firmware.root.variables ~}}
{{ include 'row.sbn' variable }}
{{~ end ~}}
```

`.dwarflink/targets/markdown/templates/row.sbn`:

```text
| {{ $1.name }} | `{{ $1.c_type }}` | 0x{{ hex $1.address }} | {{ $1.type.size }} |
```

`dwarflink --elf firmware.elf --target markdown --out doc` writes `doc/Variables.md`.

## Target definition

| Property | Meaning |
|---|---|
| `displayName` | name for messages |
| `viewModelVersion` | version of the view model, now 1 |
| `defaultProfile` | profile if the project names none |
| `fileExtension` | extension with its dot |
| `identifiers.caseSensitive` | whether names that differ only in case are different |
| `identifiers.keywords`, `identifiers.escape` | keywords, and how one is written as a name, for example `@{0}` |
| `identifiers.invalidCharacter`, `identifiers.digitPrefix` | replacement of characters that names cannot have, and text before a leading digit |
| `identifiers.underscorePrefix` | text before a leading underscore, if the language does not allow it |
| `identifiers.typesCaseSensitive` | the same as `caseSensitive` for the names of types; `false` if each type has its own file, because Windows does not distinguish `Motor` and `motor` |
| `identifiers.reserved` | names that the runtime or the templates use: `types`, `variables`, `members`, `enumItems`, `functions`, `parameters`; elements with these names get `suffix`. `{type}` in `enumItems` is the name of the enum |
| `types` | type of the language for `bool`, `int8` to `int128`, `uint8` to `uint128`, `float16` to `float128`, `char16`, `char32`; data of a missing type can only be accessed as bytes |
| `layout.files`, `layout.folders`, `layout.typePlacement` | values that the language allows |
| `layout.namespaceFolder` | folder for each part of a namespace, for example `+{0}`; if missing, namespaces have no folders |
| `layout.symbolsType` | name of the type with the symbol table, for example `{0}Symbols` for the root class `{0}`; if missing, the table belongs to the root class |

## Templates

The templates are written in [Scriban](https://github.com/scriban/scriban). DwarfLink
renders `file.sbn` once per file, with two variables:

- `firmware`: the whole firmware (`FirmwareView`),
- `file`: the file to write (`FileView`), with its namespaces and their items.

The members are those of the classes in `src/DwarfLink.Projection/ViewModel/`, in snake
case: `CType` is `c_type`. All names are final: converted, escaped and unique.
Unknown variables and members are errors, which DwarfLink reports with file and line.

The `kind` of an item tells what it is; the C# target has a template for each:

| `item.kind` | Data | Meaning |
|---|---|---|
| `root` | `item.group` | class through which the firmware is accessed |
| `symbols` | `firmware.symbols` | table of all variables and members; its name is `firmware.symbols_name`, or null if it belongs to the root class |
| `group` | `item.group` | folder, compile unit or function with its variables |
| `functions` | `item.functions` | functions that can be called; only if the profile sets `functions` and the firmware has an RPC server |
| `struct` | `item.composite` | view of a struct or union |
| `snapshot` | `item.composite` | values of a struct or union |
| `enum` | `item.enumeration` | enum |

The type of a variable, member, element or pointer target has a `kind` too:

| `type.kind` | Data |
|---|---|
| `scalar`, `enum` | `name`: type of the language; for an enum also `enumeration` |
| `composite` | `composite` |
| `array` | `element`, `length` (0 for a flexible array); further dimensions are arrays as elements |
| `pointer` | `element`, or null if only the address can be used; `is_target_const` |
| `opaque` | only `size` |

The parameters of a function have `parts` with `offset` and `length`: where the argument is in the
frame that the runtime writes for the RPC server ([concept](rpc.md)). The result is in the frame at
`offset`, or in the buffer if `is_through_memory` is set. `functions.sbn` of the C# target shows the use.

In functions, write the names of variables with `$` (`$start = ...`). Without it, a variable replaces a function or a
variable of the template that has the same name.

Functions in addition to those of Scriban: `hex number` (at least eight digits),
`xml text` (escapes text for XML documentation), `convert_case name 'snake'` (the cases of
a profile).

`include 'name.sbn' argument` renders another template, which finds the argument in
`$1`. The line break at the end of an included file is not part of the text. DwarfLink also removes white space at the end of lines.

## Runtime

The generated code should be thin and leave decoding to a runtime library. `PLAN.md`,
section 7, describes what a runtime offers; `runtimes/dotnet/DwarfLink.Runtime` is the
one for .NET, `runtimes/matlab` the one for MATLAB.
