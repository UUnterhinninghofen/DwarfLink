# CLAUDE.md

DwarfLink generates PC-side remote interfaces (C#, MATLAB, Python, VB.NET,
JavaScript, ...) for the global variables of a microcontroller firmware from
its ELF/DWARF file, using ElfTools.NET (submodule `external/ElfTools.NET`).

Before doing any work, read `PLAN.md` completely. The decisions in its
section 1 are agreed with the user; do not change them without asking.

Rules (`PLAN.md`, section 8):

- English only: file names, identifiers, comments, XML docs, commit messages,
  pull requests and documentation. Conversation with the user is in German.
- No `var`, no target-typed `new()`, no relaxing of `.editorconfig` or
  `Directory.Build.props`; XML docs on all public and internal members.
- Templates are data under `targets/`; adding a target language must not need
  changes to the generator code.
- The model rules of `PLAN.md`, section 6, are checked against
  `testfirmware/expected/*.json`; when a rule changes, update
  `tools/prototype/` and regenerate the expected files with it.

Workflow: one milestone task per branch, pull request, merge when the CI build
is green, never push to `main` directly. Update the status and the log in
`PLAN.md` with every task.
