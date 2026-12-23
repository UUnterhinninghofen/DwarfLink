#!/usr/bin/env python3
"""Tests DwarfLink with programs for x86 Linux (docs/linux-tests.md).

For every variant (compiler, word size, DWARF version, optimization):
  1. compiles program/*.c and generates the C# code,
  2. compares the generated symbol table with gdb: names, addresses, sizes, bit positions and types,
  3. starts the program, and reads and writes its variables in the running process with the generated code.
"""
import argparse
import collections
import concurrent.futures
import os
import pathlib
import re
import shutil
import subprocess
import sys

HERE = pathlib.Path(__file__).resolve().parent
ROOT = HERE.parent.parent
OUT = HERE / 'out'
CLI = ROOT / 'src/DwarfLink.Cli/bin/Release/net10.0/dwarflink.dll'
CHECK = HERE / 'LiveCheck/bin/Release/net10.0/LiveCheck.dll'
# Variables keep the addresses of the ELF file, as in a firmware.
FIXED = ['-no-pie', '-fno-pie']
# Avoids the first of the known problems, so that the variant can check everything else.
EVEN_BITS = ['-DEVEN_BITS']


# What DwarfLink cannot do yet: the options, and a text in its messages or in the symbol table that shows the problem.
# Reported as soon as the text is gone.
KNOWN = {
    'bit fields across bytes of packed structs, gcc with DWARF 2 to 4': (['gcc', '-gdwarf-4', *FIXED], '2, "uint16_t", 11, 11)'),
    'type units, DWARF 4': (['gcc', '-gdwarf-4', '-fdebug-types-section', *FIXED], "because its size is unknown"),
    'type units, DWARF 5': (['gcc', '-gdwarf-5', '-fdebug-types-section', *FIXED], 'not found in .debug_types'),
    'link-time optimization, units lose their names': (['gcc', '-gdwarf-5', '-O2', '-flto', *FIXED], '"<artificial>.tick"'),
}


def variants():
    """The name of each variant (a C# identifier) with its command line."""
    result = {}
    for compiler in ('gcc', 'clang'):
        for bits in ('64', '32'):
            for dwarf in ('4', '5'):
                old = EVEN_BITS if compiler == 'gcc' and dwarf == '4' else []
                for level in ('0', '2'):
                    result[f'{compiler.capitalize()}{bits}Dwarf{dwarf}O{level}'] = \
                        [compiler, f'-m{bits}', f'-gdwarf-{dwarf}', f'-O{level}', *old, *FIXED]
    result['Gcc64Dwarf2'] = ['gcc', '-gdwarf-2', '-gstrict-dwarf', '-O0', *EVEN_BITS, *FIXED]
    result['Gcc64Dwarf3'] = ['gcc', '-gdwarf-3', '-gstrict-dwarf', '-O0', *EVEN_BITS, *FIXED]
    result['Gcc64Zlib'] = ['gcc', '-gdwarf-5', '-gz=zlib', '-O0', *FIXED]
    result['Gcc64Sections'] = ['gcc', '-gdwarf-5', '-O2', '-ffunction-sections', '-fdata-sections', '-Wl,--gc-sections', *FIXED]
    return result


def run(*command, **options):
    """Runs a command and returns its output; raises an error with the output if it fails."""
    process = subprocess.run([str(part) for part in command], stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True, **options)
    if process.returncode:
        raise RuntimeError(f'{" ".join(map(str, command))}\n{process.stdout}')
    return process.stdout


def prepare(name, command):
    """Compiles the program and generates the code of one variant. Returns the error, or None."""
    try:
        generate(name, command)
        return None
    except RuntimeError as error:
        # Incomplete code must not break the build of the other variants.
        shutil.rmtree(OUT / 'generated' / name, ignore_errors=True)
        return str(error)


def generate(name, command):
    elf = OUT / f'{name}.elf'
    generated = OUT / 'generated' / name
    run(*command, '-g', '-std=gnu11', '-o', elf, 'main.c', 'sensors.c', cwd=HERE / 'program')
    run('dotnet', CLI, '--elf', elf, '--target', 'csharp', '--out', generated, '--set', f'namespace=Generated.{name}')
    template = (HERE / 'LiveCheck/VariantChecks.cs.in').read_text()
    (generated / 'VariantChecks.cs').write_text(template.replace('VARIANT', name))


def check_known(name):
    """Returns whether DwarfLink still has a known problem, and prints it."""
    command, message = KNOWN[name]
    elf = OUT / 'known.elf'
    shutil.rmtree(OUT / 'known', ignore_errors=True)
    run(*command, '-g', '-std=gnu11', '-o', elf, 'main.c', 'sensors.c', cwd=HERE / 'program')
    process = subprocess.run(['dotnet', CLI, '--elf', elf, '--target', 'csharp', '--out', OUT / 'known'],
                             stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True)
    symbols = OUT / 'known/Firmware.Symbols.cs'
    still = message in process.stdout or (symbols.exists() and message in symbols.read_text())
    print(f'known problem: {name}' if still else f'FAIL {name}: works now; move it to variants()')
    return still


def normalize(line):
    """Makes the same symbol equal in both lists: bit fields by their first bit, types in one spelling."""
    path, address, size, bit, bits, type_ = line.split('\t')
    first_bit = int(address) * 8 + int(bit)
    # gdb writes "unsigned short" where gcc has "short unsigned int".
    type_ = re.sub(r'\b(short|long long|long)( unsigned)? int\b', lambda match: ('unsigned ' if match[2] else '') + match[1], type_)
    type_ = re.sub(r'\s+(?=[\[*(])|(?<=\*)\s+', '', type_)
    # "#2" is the second static local of one name in a function.
    return re.sub(r'#\d+', '', path), first_bit, None if int(bits) else int(size), int(bits), type_


def compare_with_gdb(name):
    """Returns the differences between the generated symbol table and gdb, and the number of symbols."""
    ours = collections.Counter(map(normalize, run('dotnet', CHECK, 'symbols', name).splitlines()))
    output = run('gdb', '-nx', '-batch', '-iex', 'set debuginfod enabled off', '-x', HERE / 'gdb_symbols.py', OUT / f'{name}.elf')
    theirs = collections.Counter(normalize(line) for line in output.splitlines() if line.count('\t') == 5)
    differences = [f'only DwarfLink: {item}' for item in ours - theirs] + [f'only gdb: {item}' for item in theirs - ours]
    if not theirs:
        differences.append(f'gdb found no variables:\n{output}')
    return differences, sum(ours.values())


def check(name):
    """Checks one variant. Returns the lines to print and whether it passed."""
    differences, count = compare_with_gdb(name)
    process = subprocess.run(['dotnet', CHECK, 'run', name, OUT / f'{name}.elf'], stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True, timeout=60)
    live = process.stdout.splitlines()
    passed = not differences and process.returncode == 0
    summary = f'{"ok  " if passed else "FAIL"} {name}: {count} symbols, {len(differences)} differences to gdb; live: {live[-1] if live else "no output"}'
    return [summary] + ([] if passed else [f'       {line}' for line in differences + live[:-1]]), passed


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument('names', nargs='*', help='the variants to run (default: all)')
    parser.add_argument('--list', action='store_true', help='print the variants')
    args = parser.parse_args()
    selected = {name: command for name, command in variants().items() if not args.names or name in args.names}
    if args.list or not selected:
        print('\n'.join(f'{name}: {" ".join(command)}' for name, command in variants().items()))
        return 0 if args.list else 2

    missing = {command[0] for command in selected.values() if not shutil.which(command[0])}
    skipped = [name for name, command in selected.items() if command[0] in missing]
    if skipped:
        print(f'skipped, because {" and ".join(sorted(missing))} is not installed: {", ".join(skipped)}')
        selected = {name: command for name, command in selected.items() if name not in skipped}
    if not selected:
        return 2

    shutil.rmtree(OUT, ignore_errors=True)
    OUT.mkdir()
    run('dotnet', 'build', ROOT / 'src/DwarfLink.Cli', '-c', 'Release')
    with concurrent.futures.ThreadPoolExecutor(os.cpu_count()) as pool:
        errors = dict(zip(selected, pool.map(prepare, selected.keys(), selected.values())))
        for name, error in errors.items():
            if error:
                print(f'FAIL {name}: {error}')
        generated = [name for name, error in errors.items() if not error]
        failed = len(selected) - len(generated)
        run('dotnet', 'build', HERE / 'LiveCheck', '-c', 'Release')
        for lines, passed in pool.map(check, generated):
            print('\n'.join(lines), flush=True)
            failed += not passed
    solved = 0 if args.names else sum(not check_known(name) for name in KNOWN)
    print(f'{len(selected) - failed} of {len(selected)} variants passed')
    return 1 if failed or solved else 0


if __name__ == '__main__':
    sys.exit(main())
