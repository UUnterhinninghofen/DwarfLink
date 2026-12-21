"""Prototype of the DwarfLink model builder (needs pyelftools >= 0.31). Reference for the C# port, not part of the product."""
import sys, json
from elftools.elf.elffile import ELFFile

ENC = {1: 'address', 2: 'bool', 4: 'float', 5: 'signed', 6: 'signed_char', 7: 'unsigned', 8: 'unsigned_char', 0x10: 'utf'}


def attr(die, name):
    a = die.attributes.get(name)
    return None if a is None else a.value


def uleb(data, pos):
    result = shift = 0
    while True:
        b = data[pos]; pos += 1
        result |= (b & 0x7F) << shift; shift += 7
        if b < 0x80:
            return result, pos


class Builder:
    def __init__(self, elf):
        self.le = elf.little_endian
        self.dwarf = elf.get_dwarf_info()
        self.types = {}      # signature -> type dict
        self.by_die = {}     # (die offset) -> type dict
        self.units = []

    def name_of(self, die):
        n = attr(die, 'DW_AT_name')
        return n.decode() if n else None

    def resolve(self, die, hint):
        """Returns (type, is_const) for a type DIE, following typedefs and qualifiers."""
        const = False
        typedef_name = None
        while die is not None:
            tag = die.tag
            if tag == 'DW_TAG_typedef':
                typedef_name = typedef_name or self.name_of(die)
            elif tag == 'DW_TAG_const_type':
                const = True
            elif tag not in ('DW_TAG_volatile_type', 'DW_TAG_restrict_type', 'DW_TAG_atomic_type'):
                break
            die = die.get_DIE_from_attribute('DW_AT_type') if 'DW_AT_type' in die.attributes else None
        if die is None:
            return {'kind': 'void'}, const
        return self.build(die, typedef_name or hint), const

    def build(self, die, name_hint):
        key = (die.cu.cu_offset, die.offset)
        if key in self.by_die:
            return self.by_die[key]
        tag = die.tag
        size = attr(die, 'DW_AT_byte_size')
        if tag == 'DW_TAG_base_type':
            t = {'kind': 'base', 'name': self.name_of(die), 'encoding': ENC.get(attr(die, 'DW_AT_encoding'), '?'), 'size': size}
        elif tag == 'DW_TAG_enumeration_type':
            signed = False
            if 'DW_AT_type' in die.attributes:
                ut, _ = self.resolve(die.get_DIE_from_attribute('DW_AT_type'), None)
                signed = ut.get('encoding') in ('signed', 'signed_char')
            items = []
            for c in die.iter_children():
                if c.tag == 'DW_TAG_enumerator':
                    a = c.attributes['DW_AT_const_value']
                    v = a.value
                    if a.form.startswith('DW_FORM_data') and signed:
                        bits = int(a.form[len('DW_FORM_data'):]) * 8
                        if v >= 1 << (bits - 1):
                            v -= 1 << bits
                    if v < 0:
                        signed = True
                    items.append((self.name_of(c), v))
            t = {'kind': 'enum', 'name': self.name_of(die) or name_hint, 'size': size, 'signed': signed, 'items': items}
        elif tag in ('DW_TAG_structure_type', 'DW_TAG_union_type', 'DW_TAG_class_type'):
            t = {'kind': 'union' if tag == 'DW_TAG_union_type' else 'struct', 'name': self.name_of(die) or name_hint, 'size': size,
                 'members': [], 'declaration': bool(attr(die, 'DW_AT_declaration'))}
            self.by_die[key] = t   # before members: self-referencing structs
            for c in die.iter_children():
                if c.tag != 'DW_TAG_member':
                    continue
                mname = self.name_of(c)
                mt, mconst = self.resolve(c.get_DIE_from_attribute('DW_AT_type'), (t['name'] or 'anon') + '_' + (mname or 'anon'))
                m = {'name': mname, 'type': mt, 'const': mconst, 'offset': 0}
                loc = c.attributes.get('DW_AT_data_member_location')
                if loc is not None:
                    if isinstance(loc.value, (list, bytes)):
                        if loc.value[0] == 0x23:   # DW_OP_plus_uconst
                            m['offset'], _ = uleb(loc.value, 1)
                    else:
                        m['offset'] = loc.value
                bit_size = attr(c, 'DW_AT_bit_size')
                if bit_size is not None:
                    dbo = attr(c, 'DW_AT_data_bit_offset')
                    if dbo is not None:
                        start = dbo // 8
                        shift = dbo % 8
                        storage = (shift + bit_size + 7) // 8
                        lsb = shift if self.le else storage * 8 - shift - bit_size
                        m['offset'] = m['offset'] + start
                    else:
                        storage = attr(c, 'DW_AT_byte_size') or mt.get('size')
                        lsb = storage * 8 - attr(c, 'DW_AT_bit_offset') - bit_size
                    m['bits'] = {'storage': storage, 'lsb': lsb, 'size': bit_size}
                t['members'].append(m)
            return t
        elif tag == 'DW_TAG_array_type':
            et, econst = self.resolve(die.get_DIE_from_attribute('DW_AT_type'), name_hint)
            dims = []
            for c in die.iter_children():
                if c.tag == 'DW_TAG_subrange_type':
                    if 'DW_AT_count' in c.attributes:
                        dims.append(attr(c, 'DW_AT_count'))
                    elif 'DW_AT_upper_bound' in c.attributes:
                        dims.append(attr(c, 'DW_AT_upper_bound') - (attr(c, 'DW_AT_lower_bound') or 0) + 1)
                    else:
                        dims.append(0)
            t = {'kind': 'array', 'element': et, 'const': econst, 'dims': dims}
        elif tag == 'DW_TAG_pointer_type':
            target = None
            if 'DW_AT_type' in die.attributes:
                target, _ = self.resolve(die.get_DIE_from_attribute('DW_AT_type'), None)
            t = {'kind': 'pointer', 'target': target, 'size': size or die.cu['address_size']}
        elif tag == 'DW_TAG_subroutine_type':
            t = {'kind': 'function'}
        else:
            t = {'kind': 'opaque', 'tag': tag, 'size': size}
        self.by_die[key] = t
        return t

    def location(self, die):
        a = die.attributes.get('DW_AT_location')
        if a is None or not isinstance(a.value, (list, bytes)):
            return None
        b = a.value
        n = die.cu['address_size']
        if len(b) == 1 + n and b[0] == 0x03:  # DW_OP_addr
            return int.from_bytes(bytes(b[1:]), 'little' if self.le else 'big')
        if b[0] in (0xa1, 0xfb):  # DW_OP_addrx, DW_OP_GNU_addr_index
            idx, end = uleb(b, 1)
            if end == len(b):
                return self.dwarf.get_addr(die.cu, idx)
        return None

    def run(self):
        for cu in self.dwarf.iter_CUs():
            top = cu.get_top_DIE()
            variables = []
            for d in top.iter_children():
                if d.tag != 'DW_TAG_variable':
                    continue
                addr = self.location(d)
                if addr is None:
                    continue
                decl = d
                if 'DW_AT_specification' in d.attributes:
                    decl = d.get_DIE_from_attribute('DW_AT_specification')
                name = self.name_of(decl)
                vt, vconst = self.resolve(decl.get_DIE_from_attribute('DW_AT_type'), name + '_t')
                variables.append({'name': name, 'address': addr, 'type': vt, 'const': vconst,
                                  'external': bool(attr(decl, 'DW_AT_external'))})
            self.units.append({'path': top.get_full_path(), 'comp_dir': (attr(top, 'DW_AT_comp_dir') or b'').decode(),
                               'variables': variables})


def short(t, depth=0):
    k = t['kind']
    if k == 'base':
        return '%s(%s,%d)' % (t['name'], t['encoding'], t['size'])
    if k == 'enum':
        return 'enum %s:%d%s %s' % (t['name'], t['size'], 's' if t['signed'] else 'u', t['items'])
    if k in ('struct', 'union'):
        if depth > 1:
            return '%s %s' % (k, t['name'])
        ms = []
        for m in t['members']:
            s = '%s@%d:%s' % (m['name'], m['offset'], short(m['type'], depth + 1))
            if 'bits' in m:
                s += ' bits%s' % (m['bits'],)
            if m['const']:
                s += ' const'
            ms.append(s)
        return '%s %s[%d]{%s}' % (k, t['name'], t['size'], '; '.join(ms))
    if k == 'array':
        return '%s%s' % (short(t['element'], depth), t['dims'])
    if k == 'pointer':
        return '*(%s)' % (short(t['target'], 9) if t['target'] else 'void')
    return k


if __name__ == '__main__':
    with open(sys.argv[1], 'rb') as f:
        b = Builder(ELFFile(f))
        b.run()
        for u in b.units:
            print(u['path'])
            for v in u['variables']:
                print('  %-16s 0x%08x %s%s' % (v['name'], v['address'], short(v['type']), ' const' if v['const'] else ''))
