"""Builds firmware with clang and gcc, runs it on an emulated Cortex-M and calls its functions through the mailbox.
Needs clang, arm-none-eabi-gcc, pyelftools and unicorn. Usage: python test_rpc.py [seed ...]"""
import os, random, struct, subprocess, sys, tempfile, traceback
from concurrent.futures import ProcessPoolExecutor
from unicorn.arm_const import *
from emulator import Target
from rpc import Client, Data, RpcError, decode, encode, size_of
from model import attr

HERE = os.path.dirname(os.path.abspath(__file__))
FIRMWARE = os.path.normpath(os.path.join(HERE, '..', '..', '..', 'testfirmware', 'Functions'))
SERVER = os.path.normpath(os.path.join(HERE, '..', '..', '..', 'runtimes', 'c'))
CPUS = {
    'm4-hard': (['-mcpu=cortex-m4', '-mfpu=fpv4-sp-d16', '-mfloat-abi=hard'], UC_CPU_ARM_CORTEX_M4),
    'm7-hard': (['-mcpu=cortex-m7', '-mfpu=fpv5-d16', '-mfloat-abi=hard'], UC_CPU_ARM_CORTEX_M7),
    'm3-soft': (['-mcpu=cortex-m3', '-mfloat-abi=soft'], UC_CPU_ARM_CORTEX_M3),
    'm0-soft': (['-mcpu=cortex-m0', '-mfloat-abi=soft'], UC_CPU_ARM_CORTEX_M0),
}
VARIANTS = [(c, o, cpu) for cpu in CPUS for c in ('clang', 'gcc') for o in ('-O0', '-O2')]


def build(folder, compiler, level, cpu, source, extra=(), gc=False):
    """Links with gcc, because its runtime library has the arithmetic that the CPU lacks."""
    cpp = source.endswith('.cpp')
    flags = CPUS[cpu][0] + ['-mthumb', level, '-g', '-ffreestanding', '-Wall', '-Wextra', '-Werror', '-ffunction-sections', '-fdata-sections', '-I', SERVER, *extra]
    objects = []
    for s in (source, os.path.join(SERVER, 'dwarflink_rpc.c')):
        o = os.path.join(folder, os.path.basename(s) + '.o')
        language = ['-fno-exceptions', '-fno-rtti'] + ['-fstandalone-debug'] * (compiler == 'clang') if s.endswith('.cpp') else ['-std=c11']
        driver = ['clang', '--target=arm-none-eabi'] if compiler == 'clang' else ['arm-none-eabi-gcc']
        subprocess.run([*driver, *flags, *language, '-c', s, '-o', o], check=True)
        objects.append(o)
    elf = os.path.join(folder, 'firmware.elf')
    subprocess.run(['arm-none-eabi-gcc', *CPUS[cpu][0], '-mthumb', '-nostartfiles', '-Wl,-T,' + os.path.join(FIRMWARE, 'link.ld'),
                    '-Wl,--no-warn-rwx-segments', *(['-Wl,--gc-sections'] if gc else []), *objects, '-lc', '-lgcc', '-lnosys', '-o', elf], check=True, stderr=subprocess.PIPE)
    return elf


def demo(client, target):
    c = client
    assert c.add(2, -5) == -3
    for _ in range(300):   # the request number wraps around
        c.count()
    assert struct.unpack('<i', target.read(c.variables['calls']['address'], 4))[0] == 300
    assert c.nested() == 0   # the poll does nothing during a call
    assert 'removed' not in c.functions   # by the linker, because it is not marked with DWARFLINK_RPC_KEEP
    assert c.negate(-7) == 7 and c.negate(7) == -7
    assert c.is_running(1) == 1 and c.is_running(0) == 0 and c.fail() == -1
    assert c.mix(200, -(1 << 40), 3.0, 1e6, 65535, 1 << 41) == 200 + (1 << 40) + 3 + 1000000 + 65535
    r = c.scale({'kp': 1.0, 'ki': 2.0, 'kd': -3.0}, 0.5)
    assert r == {'kp': 0.5, 'ki': 1.0, 'kd': -1.5}
    r = c.make_record(42, 2.5, Data(b'motor\0'))
    assert r['id'] == 42 and r['value'] == 2.5 and bytes(r['name']) == b'motor\0\0\0'
    assert c.sum(Data([1, 2, 65535]), 3) == 65538
    values = Data([5, -1, 3])
    c.sort(values, 3)
    assert values.value == [-1, 3, 5]
    block = {'bytes': [100] + [0] * 10 + [50]}
    assert c.spread(0.5, {'x': 1.0, 'y': 2.0}, 0.25, 10, 20, block, 200) == 383.75
    assert c.mirror({'x': 1.0, 'y': 2.0}) == {'x': 2.0, 'y': 1.0}
    assert c.swap({'word': 0x11223344})['word'] == 0x44223311
    assert c.twice(4) == 8 and c.first_of_two(1) == 10 and c.second_of_two(2) == 17
    c.set_pid(Data({'kp': 9.0, 'ki': 8.0, 'kd': 7.0}))
    pid = c.variables['pid']
    assert decode(pid['type'], target.read(pid['address'], 12)) == {'kp': 9.0, 'ki': 8.0, 'kd': 7.0}
    assert c.kp_of(pid['address']) == pid['address']
    assert c.apply(c.functions['add']['address'] | 1, 20, 22) == 42
    try:
        c.print(0, 0)
        assert False
    except RpcError as e:
        assert 'variable_arguments' in str(e)
    try:
        c.sum(Data([1] * 300), 300)
        assert False
    except RpcError as e:
        assert 'the buffer has 512' in str(e)
    # A function that does not return is reported, and further calls are refused.
    hang = dict(c.functions['hang'], obstacle=None)
    for text in ('has not returned', 'previous call'):
        try:
            c.call(hang, [], timeout=0.1)
            assert False
        except RpcError as e:
            assert text in str(e), e


def demo_cpp(client, target):
    c = client
    word = lambda a: struct.unpack('<I', target.read(a, 4))[0]
    by_linkage = {f['linkage']: f for f in client.subprograms}
    square = c.variables['square']['address']
    get_id = next(f for n, f in by_linkage.items() if 'get_id' in n)
    assert c.call(get_id, [square]) == 7
    at = next(f for n, f in by_linkage.items() if '2atE' in n)
    assert c.call(at, [c.variables['buffer']['address'], 3]) == -4
    maximum = next(f for n, f in by_linkage.items() if 'maximum' in n)
    assert c.call(maximum, [1.5, -2.0]) == 1.5
    # Virtual functions: the slot comes from DW_AT_vtable_elem_location, the function from the vtable of the object.
    for pointer, name, arguments, expected in (('shape', 'area', [2], 18), ('named', 'label', [5], 3014)):
        f = next(f for n, f in by_linkage.items() if 'Square' in n and name in n and not n.startswith('_ZTh'))
        base = 'Shape' if name == 'area' else 'Named'
        slot = client.slots[(base, name)]
        this = word(c.variables[pointer]['address'])
        assert c.call(f, [this, *arguments], address=word(word(this) + 4 * slot)) == expected
    assert word(c.variables['named']['address']) != square   # the vtable entry is a thunk that corrects 'this'


def vtable_slots(client):
    slots = {}
    for cu in client.builder.dwarf.iter_CUs():
        for d in cu.iter_DIEs():
            if d.tag == 'DW_TAG_subprogram' and 'DW_AT_vtable_elem_location' in d.attributes:
                e = attr(d, 'DW_AT_vtable_elem_location')
                slots[(client.builder.name_of(d.get_parent()), client.builder.name_of(d))] = e[1]   # DW_OP_constu
    return slots


# ---- Random signatures -------------------------------------------------------------------------------------------------

SCALARS = ['int8_t', 'uint8_t', 'int16_t', 'uint16_t', 'int32_t', 'uint32_t', 'int64_t', 'uint64_t', 'float', 'float', 'double', 'double',
           '_Bool', 'Small', 'Signed', 'void *']


def random_source(rng, count):
    out = ['#include <stdint.h>', '#include "dwarflink_rpc.h"', 'typedef enum { A, B = 200 } Small; typedef enum { C = -3, D } Signed;',
           'DWARFLINK_RPC_SERVER(rpc);']
    structs = []
    for i in range(24):
        members = []
        single = rng.choice([None, None, 'float', 'double', 'uint8_t'])
        for k in range(rng.randint(1, 5)):
            t = single or rng.choice(SCALARS + structs[:6])
            t = t if t != 'void *' else 'uint32_t'
            members.append('%s m%d%s;' % (t, k, rng.choice(['', '', '[2]', '[3]'])))
        # A packed struct shows in its offsets only if a member is not aligned; the first byte ensures that.
        packed = rng.random() < 0.15
        out.append('typedef %s { %s } %sS%d;' % ('struct' if packed else rng.choice(['struct'] * 5 + ['union']),
                   ' '.join(['uint8_t first;'] * packed + members), '__attribute__((packed)) ' * packed, i))
        structs.append('S%d' % i)
    for i in range(count):
        types = [rng.choice(SCALARS + structs) for _ in range(rng.randint(0, 9))]
        r = rng.choice(SCALARS + structs + ['void'])
        out += ['%s seen_%d_%d;' % (t, i, k) for k, t in enumerate(types)]
        if r != 'void':
            out.append('%s result_%d;' % (r, i))
        out.append('%s f%d(%s) { %s %s }' % (r, i, ', '.join('%s p%d' % (t, k) for k, t in enumerate(types)) or 'void',
                   ' '.join('seen_%d_%d = p%d;' % (i, k, k) for k in range(len(types))), 'return result_%d;' % i if r != 'void' else ''))
    with open(os.path.join(FIRMWARE, 'functions.c')) as f:
        main = f.read()
    return '\n'.join(out) + '\nint main(void) { for (;;) dwarflink_rpc_poll(&rpc); }\n' + main[main.index('__attribute__((naked))'):]


def random_value(rng, t):
    """A value of the type; for a union only the largest member."""
    k = t['kind']
    if k == 'array':
        n = 1
        for d in t['dims']:
            n *= d
        return [random_value(rng, t['element']) for _ in range(n)]
    if k == 'struct':
        return {m['name']: random_value(rng, m['type']) for m in t['members']}
    if k == 'union':
        m = max(t['members'], key=lambda m: size_of(m['type']))
        return {m['name']: random_value(rng, m['type'])}
    if k == 'enum':
        return rng.choice(t['items'])[1]
    if k == 'base' and t['encoding'] == 'float':
        return float(rng.randint(-1000, 1000)) / 8
    if k == 'base' and t['encoding'] == 'bool':
        return rng.randint(0, 1)
    return decode(t, bytes(rng.randrange(256) for _ in range(t['size'])))


def same(t, expected, actual):
    if t['kind'] == 'struct' or t['kind'] == 'union':
        return all(same(m['type'], expected[m['name']], actual[m['name']]) for m in t['members'] if m['name'] in expected)
    if t['kind'] == 'array':
        return all(same(t['element'], a, b) for a, b in zip(expected, actual))
    return expected == actual


def fuzz(client, target, rng, count):
    for i in range(count):
        f = client.functions['f%d' % i]
        values = [random_value(rng, p['type']) for p in f['parameters']]
        r = f['result']
        if r['kind'] != 'void':
            expected = random_value(rng, r)
            target.write(client.variables['result_%d' % i]['address'], encode(r, expected))
        actual = client.call(f, values)
        for k, (p, v) in enumerate(zip(f['parameters'], values)):
            t = p['type']
            seen = decode(t, target.read(client.variables['seen_%d_%d' % (i, k)]['address'], size_of(t)))
            assert same(t, v, seen), ('argument', i, k, v, seen)
        assert r['kind'] == 'void' or same(r, expected, actual), ('result', i, expected, actual)


def run(job):
    kind, compiler, level, cpu, seed = job
    label = '%-8s %-5s %s %s' % (kind, compiler, level, cpu)
    try:
        with tempfile.TemporaryDirectory() as folder:
            count = 150
            if kind == 'random':
                source = os.path.join(folder, 'random.c')
                with open(source, 'w') as f:
                    f.write(random_source(random.Random(seed), count))
            else:
                source = os.path.join(HERE, 'demo.cpp') if kind == 'c++' else os.path.join(FIRMWARE, 'functions.c')
            path = build(folder, compiler, level, cpu, source, ['-DDWARFLINK_RPC_BUFFER_SIZE=4096', '-Wno-unaligned-access'] if kind == 'random' else [], gc=kind == 'c')
            target = Target(path, CPUS[cpu][1])
            target.run(5000)
            client = Client(path, target)
            if kind == 'random':
                fuzz(client, target, random.Random(seed), count)
            elif kind == 'c++':
                client.slots = vtable_slots(client)
                demo_cpp(client, target)
            else:
                demo(client, target)
        return label, None
    except subprocess.CalledProcessError as e:
        return label, (e.stderr or b'').decode()[-600:] or str(e)
    except Exception:
        return label, traceback.format_exc()[-900:]


if __name__ == '__main__':
    seeds = [int(a) for a in sys.argv[1:]] or [1]
    jobs = [('c', *v, 0) for v in VARIANTS]
    jobs += [('c++', *v, 0) for v in VARIANTS if v[2] == 'm4-hard']
    jobs += [('random', *v, seed) for seed in seeds for v in VARIANTS]
    failed = 0
    with ProcessPoolExecutor() as pool:
        for label, error in pool.map(run, jobs):
            print(label, 'ok' if error is None else 'FAILED\n' + error)
            failed += error is not None
    print('%d of %d failed' % (failed, len(jobs)))
    sys.exit(failed != 0)
