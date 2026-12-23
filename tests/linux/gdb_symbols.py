"""Runs in gdb: prints all variables with a fixed address and their members as gdb reads them from the debug information.

One line per symbol, in the format of "LiveCheck symbols": path, address, size, lowest bit, number of bits, type.
"""
import os
import gdb

lines = []


def emit(path, address, size, type_, bit=0, bits=0):
    lines.append('\t'.join(map(str, (path, address, size, bit, bits, type_))))


def members(path, type_, address):
    """The members of structs and unions, those of unnamed members as members of the outer type."""
    type_ = type_.strip_typedefs()
    if type_.code not in (gdb.TYPE_CODE_STRUCT, gdb.TYPE_CODE_UNION):
        return
    for field in type_.fields():
        if not field.name:
            members(path, field.type, address + field.bitpos // 8)
        elif field.bitsize:
            emit(f'{path}.{field.name}', address + field.bitpos // 8, 0, field.type, field.bitpos % 8, field.bitsize)
        else:
            emit(f'{path}.{field.name}', address + field.bitpos // 8, field.type.sizeof, field.type)
            members(f'{path}.{field.name}', field.type, address + field.bitpos // 8)


seen = set()


def variables(prefix, block):
    for symbol in block:
        # LOC_STATIC: a fixed address. This leaves out thread-local variables, registers and the stack.
        if not symbol.is_variable or symbol.addr_class != gdb.SYMBOL_LOC_STATIC:
            continue
        address = int(symbol.value().address)
        if (prefix, symbol.name, address) in seen:
            continue
        seen.add((prefix, symbol.name, address))
        path = f'{prefix}.{symbol.name}'
        emit(path, address, symbol.type.sizeof, symbol.type)
        members(path, symbol.type, address)


for source in ('main.c', 'sensors.c'):
    symtab = gdb.decode_line(f'{source}:1')[1][0].symtab
    unit = os.path.splitext(source)[0]
    variables(unit, symtab.global_block())
    variables(unit, symtab.static_block())
    # gdb has no list of nested blocks, so look at the block of every line.
    for line in symtab.linetable():
        block = gdb.block_for_pc(line.pc)
        inner = []
        while block and not block.is_static and not block.is_global:
            inner.append(block)
            if block.function:
                for item in inner:
                    if block.function.symtab.filename == symtab.filename:
                        variables(f'{unit}.{block.function.name}', item)
                inner = []
            block = block.superblock

print('\n'.join(lines))
