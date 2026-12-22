"""Prototype of the PC side of the RPC: argument placement (AAPCS32), calls. See docs/rpc.md."""
import os, struct, sys, time
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
from model import Builder, ELFFile
from calls import align, size_of

IDLE, RUNNING, DONE, REJECTED = range(4)


class RpcError(Exception):
    pass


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
        self.subprograms = [f for u in self.builder.units for f in u['subprograms']]
        self.functions = {}
        for f in self.subprograms:
            self.functions.setdefault(f['name'], f)
        self.variables = {v['name']: v for u in self.builder.units for v in u['variables']}
        v = self.variables[server]
        self.address = v['address']
        self.at = {m['name']: m['offset'] for m in v['type']['members']}
        self.header = decode(v['type'], memory.read(self.address, v['type']['size']))
        if self.header['magic'] != 0x50524C44 or self.header['version'] != 1:
            raise RpcError('no RPC server at this address, is this the ELF file of the running firmware?')
        if self.header['abi'] != (2 if self.builder.hard_float else 1):
            raise RpcError('the server has another calling convention')

    def __getattr__(self, name):
        f = self.functions[name]
        return lambda *arguments: self.call(f, arguments)

    def call(self, function, arguments, address=None, timeout=1.0):
        if function['obstacle']:
            raise RpcError('%s: %s' % (function['name'], function['obstacle']))
        if len(arguments) != len(function['parameters']):
            raise RpcError('%s takes %d arguments' % (function['name'], len(function['parameters'])))
        layout = function['layout']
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
        offset = result_offset if layout['indirect'] else layout['result'][0]
        return decode(r, out[offset:offset + size_of(r)])
