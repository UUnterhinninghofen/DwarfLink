"""Prototype of the PC side of the RPC: functions from DWARF, argument placement (AAPCS32), calls. See docs/rpc.md."""
import os, struct, sys, time
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
from model import Builder, ELFFile, attr, owner, uleb

NOCALL = 3   # DW_CC_nocall: the compiler changed the calling convention
REGISTER_BYTES = 16   # r0-r3
IDLE, RUNNING, DONE, REJECTED = range(4)


class RpcError(Exception):
    pass


def align(value, alignment):
    return (value + alignment - 1) // alignment * alignment


# ---- Model: functions ------------------------------------------------------------------------------------------------

def functions(builder, elf):
    """The functions of the image by unit. 'problem' says why a function cannot be called."""
    table = elf.get_section_by_name('.symtab')
    symbols = {(s.name, s['st_value'] & ~1) for s in table.iter_symbols() if s['st_info']['type'] == 'STT_FUNC'}
    global_symbols = {s.name: s['st_value'] & ~1 for s in table.iter_symbols()
                      if s['st_info']['type'] == 'STT_FUNC' and s['st_info']['bind'] != 'STB_LOCAL'}
    result = []
    for cu in builder.dwarf.iter_CUs():
        dies = [d for d in all_dies(cu.get_top_DIE()) if 'DW_AT_declaration' not in d.attributes]
        described = {builder.name_of(d) for d in dies if 'DW_AT_low_pc' in d.attributes}
        for die in dies:
            name, address = builder.name_of(die), attr(die, 'DW_AT_low_pc')
            linkage = owner(die, 'DW_AT_linkage_name')
            linkage = attr(linkage, 'DW_AT_linkage_name').decode() if linkage else name
            if address is None:
                # Inlined everywhere; or gcc -O2 merged it with an equal function (-fipa-icf), then it has a symbol only.
                if name in described or linkage not in global_symbols:
                    continue
                address = global_symbols[linkage]
            if (linkage, address) not in symbols:
                continue   # removed by the linker, or a changed copy such as 'f.constprop.0'
            flag = lambda n: bool(owner(die, n) and attr(owner(die, n), n))
            problem = None
            if attr(die, 'DW_AT_calling_convention') == NOCALL:
                problem = 'calling convention changed by the compiler'
            elif flag('DW_AT_noreturn'):
                problem = 'does not return'
            elif any(c.tag == 'DW_TAG_unspecified_parameters' for c in die.iter_children()):
                problem = 'variable arguments'
            parameters = [{'name': builder.name_of(c), 'type': builder.resolve_type_of(c, None)[0]}
                          for c in die.iter_children() if c.tag == 'DW_TAG_formal_parameter']
            result.append({'name': name, 'linkage': linkage, 'address': address, 'external': flag('DW_AT_external'), 'problem': problem,
                           'parameters': parameters, 'result': builder.resolve_type_of(die, None)[0], 'die': die})
    return result


def all_dies(die):
    for child in die.iter_children():
        if child.tag == 'DW_TAG_subprogram':
            yield child
        elif child.tag in ('DW_TAG_namespace', 'DW_TAG_class_type', 'DW_TAG_structure_type'):
            yield from all_dies(child)


# ---- Calling convention ----------------------------------------------------------------------------------------------

def size_of(t):
    if t['kind'] == 'array':
        n = 1
        for d in t['dims']:
            n *= d
        return n * size_of(t['element'])
    return t['size']


def alignment_of(t):
    """The natural alignment; 1 for a packed struct, which shows in its offsets and size."""
    if t['kind'] == 'array':
        return alignment_of(t['element'])
    if t['kind'] in ('struct', 'union'):
        a = max([alignment_of(m['type']) for m in t['members']], default=1)
        packed = size_of(t) % a or any('bits' not in m and m['offset'] % alignment_of(m['type']) for m in t['members'])
        return 1 if packed else a
    return t['size']


def homogeneous(t):
    """(element size, count) if the type consists of 1 to 4 equal floating-point values, otherwise None."""
    def walk(t):
        if t['kind'] == 'base':
            return (t['size'], 1) if t['encoding'] == 'float' else None
        if t['kind'] == 'array':
            e = walk(t['element'])
            return e and (e[0], size_of(t) // e[0])
        if t['kind'] in ('struct', 'union'):
            parts = [walk(m['type']) for m in t['members']]
            if not parts or None in parts or len({p[0] for p in parts}) != 1 or any('bits' in m for m in t['members']):
                return None
            counts = [p[1] for p in parts]
            return parts[0][0], max(counts) if t['kind'] == 'union' else sum(counts)
        return None
    h = walk(t)
    return h if h and 1 <= h[1] <= 4 and h[0] * h[1] == size_of(t) else None


def place(function, vfp):
    """Where the arguments and the result are in the frame: r0-r3, with vfp s0-s15, then the stack arguments.
    A place is a list of (frame offset, length). 'indirect' says that the caller passes memory for the result in r0."""
    stack_start = REGISTER_BYTES + (64 if vfp else 0)
    core, stack = 0, 0            # next core register, bytes of stack arguments (NCRN, NSAA)
    free = [True] * 16 if vfp else []
    r = function['result']
    result, indirect = [], False
    if r['kind'] != 'void':
        size, h = size_of(r), homogeneous(r) if vfp else None
        if h:
            result = [(REGISTER_BYTES, size)]
        elif r['kind'] in ('struct', 'union') and size > 4:
            indirect, core = True, 1
        elif size <= 8:
            result = [(0, size)]
        else:
            raise RpcError('no rule for the result type')
    places = []
    for p in function['parameters']:
        t = p['type']
        size, h = size_of(t), homogeneous(t) if vfp else None
        a = 8 if alignment_of(t) >= 8 else 4
        if h:
            step = h[0] // 4
            count = step * h[1]
            start = next((s for s in range(0, 17 - count, step) if all(free[s:s + count])), None)
            if start is not None:
                free[start:start + count] = [False] * count
                places.append([(REGISTER_BYTES + 4 * start, size)])
                continue
            free = [False] * 16   # no back-filling once an argument is on the stack
        else:
            words = align(size, 4) // 4
            if a == 8:
                core = align(core, 2)
            if core + words <= 4:
                places.append([(4 * core, size)])
                core += words
                continue
            if core < 4 and stack == 0:   # split between registers and stack
                first = 4 * (4 - core)
                places.append([(4 * core, first), (stack_start, size - first)])
                core, stack = 4, align(size - first, 4)
                continue
            core = 4
        stack = align(stack, a)
        places.append([(stack_start + stack, size)])
        stack += align(size, 4)
    return {'places': places, 'result': result, 'indirect': indirect, 'stack': align(stack, 8), 'stack_start': stack_start}


# ---- Marshalling -----------------------------------------------------------------------------------------------------

def encode(t, value):
    k = t['kind']
    if k == 'base' and t['encoding'] == 'float':
        return struct.pack('<f' if t['size'] == 4 else '<d', value)
    if k in ('base', 'enum', 'pointer'):
        signed = t.get('signed', False) or t.get('encoding') in ('signed', 'signed_char')
        return int(value).to_bytes(t['size'], 'little', signed=signed)
    if k == 'array':
        n = size_of(t) // size_of(t['element'])
        if len(value) != n:
            raise RpcError('array needs %d values' % n)
        return b''.join(encode(t['element'], v) for v in value)
    if k in ('struct', 'union'):   # value: dict by member name; bit fields are not needed here
        data = bytearray(t['size'])
        for m in t['members']:
            if m['name'] in value:
                b = encode(m['type'], value[m['name']])
                data[m['offset']:m['offset'] + len(b)] = b
        return bytes(data)
    raise RpcError('cannot pass ' + k)


def decode(t, data):
    k = t['kind']
    if k == 'base' and t['encoding'] == 'float':
        return struct.unpack('<f' if t['size'] == 4 else '<d', data)[0]
    if k in ('base', 'enum', 'pointer'):
        signed = t.get('signed', False) or t.get('encoding') in ('signed', 'signed_char')
        return int.from_bytes(data, 'little', signed=signed)
    if k == 'array':
        n = size_of(t['element'])
        return [decode(t['element'], data[i:i + n]) for i in range(0, len(data), n)]
    return {m['name']: decode(m['type'], data[m['offset']:m['offset'] + size_of(m['type'])]) for m in t['members']}


def extend(t, data):
    """Values smaller than a register are extended to 32 bits by the caller."""
    if t['kind'] in ('base', 'enum') and len(data) < 4 and t.get('encoding') != 'float':
        signed = t.get('signed', False) or t.get('encoding') in ('signed', 'signed_char')
        return int.from_bytes(data, 'little', signed=signed).to_bytes(4, 'little', signed=signed)
    return data


class Data:
    """Data for a pointer argument: copied to the target before the call and back into 'value' after it.
    value: bytes, a value of the pointer's target type, or a list of such values."""
    def __init__(self, value):
        self.value = value


# ---- Client ----------------------------------------------------------------------------------------------------------

class Client:
    """Calls functions through the mailbox 'server' (a variable of the firmware) with nothing but memory accesses."""
    def __init__(self, path, memory, server='rpc'):
        elf = ELFFile(open(path, 'rb'))
        self.memory = memory
        self.builder = Builder(elf)
        self.builder.run()
        self.functions = {}
        for f in functions(self.builder, elf):
            self.functions.setdefault(f['name'], f)
        self.variables = {v['name']: v for u in self.builder.units for v in u['variables']}
        v = self.variables[server]
        self.address = v['address']
        self.at = {m['name']: m['offset'] for m in v['type']['members']}
        self.header = decode(v['type'], memory.read(self.address, v['type']['size']))
        if self.header['magic'] != 0x50524C44 or self.header['version'] != 1:
            raise RpcError('no RPC server at this address, is this the ELF file of the running firmware?')
        self.vfp = self.header['abi'] == 2

    def __getattr__(self, name):
        f = self.functions[name]
        return lambda *arguments: self.call(f, arguments)

    def call(self, function, arguments, address=None, timeout=1.0):
        if function['problem']:
            raise RpcError('%s: %s' % (function['name'], function['problem']))
        if len(arguments) != len(function['parameters']):
            raise RpcError('%s takes %d arguments' % (function['name'], len(function['parameters'])))
        layout = place(function, self.vfp)
        base = self.address + self.at['registers']
        frame = bytearray(layout['stack_start'] + layout['stack'])

        def reserve(size):
            frame.extend(bytes(align(len(frame), 8) - len(frame)))
            offset = len(frame)
            frame.extend(bytes(size))
            return offset

        result_offset = None
        if layout['indirect']:
            result_offset = reserve(size_of(function['result']))
            frame[0:4] = (base + result_offset).to_bytes(4, 'little')
        copies = []
        for p, places, value in zip(function['parameters'], layout['places'], arguments):
            t = p['type']
            if isinstance(value, Data):
                target = t['target']
                raw = isinstance(value.value, (bytes, bytearray))
                many = isinstance(value.value, list)
                b = bytes(value.value) if raw else b''.join(encode(target, v) for v in (value.value if many else [value.value]))
                offset = reserve(len(b))
                frame[offset:offset + len(b)] = b
                if not t['const']:
                    copies.append((value, target, raw, many, offset, len(b)))
                value = base + offset
            b = extend(t, encode(t, value))
            places = [(places[0][0], len(b))] if len(places) == 1 else places
            for offset, length in places:
                frame[offset:offset + length] = b[:length]
                b = b[length:]
        if len(frame) - layout['stack_start'] > self.header['buffer_size']:
            raise RpcError('the arguments need %d bytes, the buffer has %d' % (len(frame) - layout['stack_start'], self.header['buffer_size']))

        request, response = self.memory.read(self.address + self.at['request'], 2)
        if request != response:
            raise RpcError('the previous call has not finished')
        request = (response + 1) & 0xFF
        target = function['address'] | 1 if address is None else address
        self.memory.write(self.address + self.at['status'], bytes([IDLE]))
        self.memory.write(self.address + self.at['function'], struct.pack('<III', target, layout['stack'], 0) + frame)
        self.memory.write(self.address + self.at['request'], bytes([request]))
        end = time.monotonic() + timeout
        while True:
            seen, response, status = self.memory.read(self.address + self.at['request'], 3)
            if seen != request:
                raise RpcError('the target was reset during the call')
            if response == request:
                break
            if time.monotonic() > end:
                raise RpcError('timeout: ' + ('the function has not returned' if status == RUNNING else 'the server is not polled'))
        if status != DONE:
            raise RpcError('the server rejected the call')
        out = self.memory.read(base, len(frame))
        for value, t, raw, many, offset, length in copies:
            b = out[offset:offset + length]
            n = length if raw or not many else length // len(value.value)
            value.value = b if raw else [decode(t, b[i:i + n]) for i in range(0, length, n)] if many else decode(t, b)
        r = function['result']
        if r['kind'] == 'void':
            return None
        offset = result_offset if layout['indirect'] else layout['result'][0][0]
        return decode(r, out[offset:offset + size_of(r)])
