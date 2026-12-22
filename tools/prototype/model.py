"""Prototype of the DwarfLink model builder (needs pyelftools >= 0.31). Reference for the C# port, not part of the product."""
import sys, posixpath
from elftools.elf.elffile import ELFFile
from calls import Unsupported, place

ENC = {1: 'address', 2: 'bool', 4: 'float', 5: 'signed', 6: 'signed_char', 7: 'unsigned', 8: 'unsigned_char', 0x10: 'utf'}

QUALIFIERS = {'DW_TAG_const_type': 'const', 'DW_TAG_volatile_type': 'volatile', 'DW_TAG_restrict_type': 'restrict', 'DW_TAG_atomic_type': '_Atomic'}
KEYWORDS = {'DW_TAG_structure_type': 'struct', 'DW_TAG_class_type': 'class', 'DW_TAG_union_type': 'union', 'DW_TAG_enumeration_type': 'enum'}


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


def owner(die, name):
    """The DIE that carries the attribute: the DIE itself or the declaration or abstract instance it completes."""
    for _ in range(8):
        if name in die.attributes:
            return die
        for link in ('DW_AT_specification', 'DW_AT_abstract_origin'):
            if link in die.attributes:
                die = die.get_DIE_from_attribute(link)
                break
        else:
            return None
    return None


def relative(directory, path):
    """path relative to directory; absolute if only the root is common (headers of the compiler)."""
    if not directory or not path.startswith('/') or path.split('/')[1] != directory.split('/')[1]:
        return path
    return posixpath.relpath(path, directory)


def function_symbols(table):
    return [s for s in table.iter_symbols() if s['st_info']['type'] == 'STT_FUNC' and s['st_shndx'] != 'SHN_UNDEF'] if table else []


def subprogram_dies(die):
    """The functions of a unit; in C++ also those in namespaces and classes."""
    for child in die.iter_children():
        if child.tag == 'DW_TAG_subprogram':
            yield child
        elif child.tag in ('DW_TAG_namespace', 'DW_TAG_class_type', 'DW_TAG_structure_type'):
            yield from subprogram_dies(child)


class Builder:
    def __init__(self, elf):
        self.le = elf.little_endian
        self.dwarf = elf.get_dwarf_info()
        self.arm = elf['e_machine'] == 'EM_ARM' and self.le
        self.hard_float = bool(elf['e_flags'] & 0x400)   # EF_ARM_ABI_FLOAT_HARD
        self.files = {}      # (kind of unit, CU offset) -> list of source paths
        self.by_die = {}     # (kind of unit, DIE offset) -> type dict
        self.units = []
        self.pending = []    # functions without a layout yet
        self.removed = []    # variables without memory in the image
        self.code_mask = ~1 if elf['e_machine'] == 'EM_ARM' else ~0   # bit 0 of a symbol says Thumb code
        table = elf.get_section_by_name('.symtab')
        self.functions = {(s.name, s['st_value'] & self.code_mask) for s in function_symbols(table)} if table else None
        self.global_functions = {s.name: s['st_value'] & self.code_mask for s in function_symbols(table)
                                 if s['st_info']['bind'] != 'STB_LOCAL'} if table else {}
        self.symbols = {(part, s['st_value']) for s in table.iter_symbols() if s['st_shndx'] != 'SHN_UNDEF'
                        for part in {s.name, *s.name.split('.')}} if table else None
        self.allocated = [(s['sh_addr'], s['sh_addr'] + s['sh_size']) for s in elf.iter_sections() if s['sh_flags'] & 2]

    def is_removed(self, die, name, address, external):
        """Whether the linker removed the variable (--gc-sections), which leaves a meaningless address, usually 0."""
        in_section = any(start <= address < end for start, end in self.allocated)
        if self.symbols is None:   # stripped
            return not in_section
        linkage = owner(die, 'DW_AT_linkage_name')
        names = [name] + ([attr(linkage, 'DW_AT_linkage_name').decode()] if linkage else [])
        if any((n, address) in self.symbols for n in names):
            return False
        # The linker option --discard-all drops the symbols of variables that are not external.
        return external or address == 0 or not in_section

    def name_of(self, die):
        d = owner(die, 'DW_AT_name')
        return attr(d, 'DW_AT_name').decode() if d else None

    def file_table(self, cu):
        """The source files of a CU by the index that DW_AT_decl_file uses."""
        key = (type(cu).__name__, cu.cu_offset)
        if key in self.files:
            return self.files[key]
        comp_dir = (attr(cu.get_top_DIE(), 'DW_AT_comp_dir') or b'').decode()
        program = self.dwarf.line_program_for_CU(cu) if type(cu).__name__ == 'CompileUnit' else None
        files = []
        if program is not None:
            h = program.header
            v5 = h['version'] >= 5   # counts from 0, directory 0 is the compilation directory
            if not v5:
                files.append(None)
            for f in h['file_entry']:
                i = f['dir_index'] if v5 else f['dir_index'] - 1
                d = h['include_directory'][i].decode() if i >= 0 else ''
                files.append(relative(comp_dir, posixpath.normpath(posixpath.join(comp_dir, d, f['name'].decode()))))
        self.files[key] = files
        return files

    def declared_at(self, die):
        """'file:line' of the declaration."""
        d = owner(die, 'DW_AT_decl_file')
        if d is None:
            return None
        files = self.file_table(d.cu)
        index = attr(d, 'DW_AT_decl_file')
        if index >= len(files) or files[index] is None:
            return None
        return '%s:%d' % (files[index], attr(owner(die, 'DW_AT_decl_line'), 'DW_AT_decl_line'))

    def spell_type_of(self, die, declarator=''):
        """The type as written in C, with typedef names, for example 'const uint8_t[4]' or 'void (*)(int)'."""
        d = owner(die, 'DW_AT_type')
        return self.spell(d.get_DIE_from_attribute('DW_AT_type') if d else None, declarator)

    def spell(self, die, declarator):
        words = []   # qualifiers, outermost first
        while die is not None and die.tag in QUALIFIERS:
            if QUALIFIERS[die.tag] not in words:
                words.append(QUALIFIERS[die.tag])
            die = owner(die, 'DW_AT_type')
            die = die.get_DIE_from_attribute('DW_AT_type') if die else None
        qualifiers = ''.join(w + ' ' for w in words)
        tag = die.tag if die is not None else None
        if tag == 'DW_TAG_pointer_type':
            declarator = '*' + qualifiers + declarator
            target = owner(die, 'DW_AT_type')
            target = target.get_DIE_from_attribute('DW_AT_type') if target else None
            inner = target
            while inner is not None and inner.tag in QUALIFIERS:
                inner = owner(inner, 'DW_AT_type')
                inner = inner.get_DIE_from_attribute('DW_AT_type') if inner else None
            if inner is not None and inner.tag in ('DW_TAG_array_type', 'DW_TAG_subroutine_type'):
                declarator = '(' + declarator.rstrip() + ')'
            return self.spell(target, declarator.rstrip())
        if tag == 'DW_TAG_array_type':
            dims = ''.join('[%s]' % (n or '') for n in self.dimensions(die))
            text = self.spell_type_of(die, declarator + dims)
            return text if qualifiers and text.startswith(qualifiers) else qualifiers + text
        if tag == 'DW_TAG_subroutine_type':
            parameters = [self.spell_type_of(c) if c.tag == 'DW_TAG_formal_parameter' else '...' for c in die.iter_children()
                          if c.tag in ('DW_TAG_formal_parameter', 'DW_TAG_unspecified_parameters')]
            if not parameters and attr(die, 'DW_AT_prototyped'):
                parameters = ['void']
            return self.spell_type_of(die, declarator + '(' + ', '.join(parameters) + ')')
        name = 'void' if die is None else self.name_of(die)
        keyword = KEYWORDS.get(tag)
        text = ' '.join(x for x in (keyword, name) if x) or '?'
        return qualifiers + text + (' ' + declarator if declarator[:1] in ('*', '(') else declarator)

    def dimensions(self, die):
        dims = []
        for c in die.iter_children():
            if c.tag == 'DW_TAG_subrange_type':
                if 'DW_AT_count' in c.attributes:
                    dims.append(attr(c, 'DW_AT_count'))
                elif 'DW_AT_upper_bound' in c.attributes:
                    dims.append(attr(c, 'DW_AT_upper_bound') - (attr(c, 'DW_AT_lower_bound') or 0) + 1)
                else:
                    dims.append(0)
        return dims

    def resolve_type_of(self, die, hint):
        d = owner(die, 'DW_AT_type')
        return self.resolve(d.get_DIE_from_attribute('DW_AT_type') if d else None, hint)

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
        t = self.build(die, typedef_name or hint)
        return t, const or t.get('const_elements', False)

    def build(self, die, name_hint):
        key = (type(die.cu).__name__, die.offset)   # type units have a section of their own before DWARF 5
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
                    if signed and size and v >= 1 << (size * 8 - 1):   # stored without its sign
                        v -= 1 << (size * 8)
                    if v < 0:
                        signed = True
                    items.append((self.name_of(c), v))
            t = {'kind': 'enum', 'name': self.name_of(die) or name_hint, 'size': size, 'signed': signed, 'items': items,
                 'declared': self.declared_at(die)}
        elif tag in ('DW_TAG_structure_type', 'DW_TAG_union_type', 'DW_TAG_class_type'):
            t = {'kind': 'union' if tag == 'DW_TAG_union_type' else 'struct', 'name': self.name_of(die) or name_hint, 'size': size,
                 'members': [], 'declaration': bool(attr(die, 'DW_AT_declaration')), 'declared': self.declared_at(die)}
            self.by_die[key] = t   # before members: self-referencing structs
            for c in die.iter_children():
                if c.tag != 'DW_TAG_member':
                    continue
                mname = self.name_of(c)
                mt, mconst = self.resolve_type_of(c, (t['name'] or 'anon') + '_' + (mname or 'anon'))
                m = {'name': mname, 'type': mt, 'const': mconst, 'spelling': self.spell_type_of(c), 'offset': 0, 'declared': self.declared_at(c)}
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
            dims = self.dimensions(die)
            if et['kind'] == 'array':   # clang nests the arrays of a typedef, gcc joins them
                dims, et = dims + et['dims'], et['element']
            t = {'kind': 'array', 'element': et, 'const_elements': econst, 'dims': dims}
        elif tag == 'DW_TAG_pointer_type':
            target, tconst = self.resolve_type_of(die, name_hint)
            if key in self.by_die:   # the target led back to this pointer
                return self.by_die[key]
            t = {'kind': 'pointer', 'target': target, 'const': tconst, 'size': size or die.cu['address_size']}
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

    def variable(self, d, seen):
        """Returns the variable of a DW_TAG_variable DIE, or None if it has no fixed address, no name or is known."""
        addr = self.location(d)
        name = self.name_of(d)
        if addr is None or name is None or (name, addr) in seen:   # clang describes string literals without a name
            return None
        seen.add((name, addr))
        external = owner(d, 'DW_AT_external')
        external = bool(external and attr(external, 'DW_AT_external'))
        if self.is_removed(d, name, addr, external):
            self.removed.append(name)
            return None
        vt, vconst = self.resolve_type_of(d, name + '_t')
        return {'name': name, 'address': addr, 'type': vt, 'const': vconst, 'spelling': self.spell_type_of(d),
                'external': external, 'declared': self.declared_at(d)}

    def static_locals(self, scope, seen):
        for d in scope.iter_children():
            if d.tag == 'DW_TAG_variable':
                v = self.variable(d, seen)
                if v:
                    yield v
            elif d.tag == 'DW_TAG_lexical_block':
                yield from self.static_locals(d, seen)

    def subprograms(self, top):
        """The functions of a unit that are in the image. 'obstacle' says why the PC cannot call one."""
        dies = [d for d in subprogram_dies(top) if 'DW_AT_declaration' not in d.attributes and self.name_of(d)]
        described = {self.linkage_name(d) for d in dies if 'DW_AT_low_pc' in d.attributes}
        result, pending = [], self.pending
        for d in dies:
            symbol, address = self.linkage_name(d), attr(d, 'DW_AT_low_pc')
            if address is None:
                # Inlined everywhere; or gcc -O2 merged it with an equal function (-fipa-icf), then it has a symbol only.
                if symbol in described or symbol not in self.global_functions:
                    continue
                address = self.global_functions[symbol]
            elif self.functions is None:   # stripped
                if address == 0 or not any(start <= address < end for start, end in self.allocated):
                    continue
            elif (symbol, address) not in self.functions:
                continue   # removed by the linker, or a changed copy such as 'f.constprop.0'
            children = [c for c in d.iter_children() if c.tag in ('DW_TAG_formal_parameter', 'DW_TAG_unspecified_parameters')]
            obstacle = None
            if attr(d, 'DW_AT_calling_convention') == 3:   # DW_CC_nocall
                obstacle = 'convention'
            elif self.flag(d, 'DW_AT_noreturn'):
                obstacle = 'no_return'
            elif any(c.tag == 'DW_TAG_unspecified_parameters' for c in children):
                obstacle = 'variable_arguments'
            f = {'name': self.name_of(d), 'linkage': symbol, 'address': address, 'external': self.flag(d, 'DW_AT_external'),
                           'obstacle': obstacle, 'declared': self.declared_at(d),
                           'parameters': [{'name': self.name_of(c), 'type': self.resolve_type_of(c, None)[0], 'spelling': self.spell_type_of(c)}
                                          for c in children if c.tag == 'DW_TAG_formal_parameter'],
                           'result': self.resolve_type_of(d, None)[0], 'spelling': self.spell_type_of(d), 'layout': None}
            if obstacle is None:
                pending.append(f)
            result.append(f)
        return result

    def linkage_name(self, die):
        d = owner(die, 'DW_AT_linkage_name')
        return attr(d, 'DW_AT_linkage_name').decode() if d else self.name_of(die)

    def flag(self, die, name):
        d = owner(die, name)
        return bool(d and attr(d, name))

    def run(self):
        for cu in self.dwarf.iter_CUs():
            top = cu.get_top_DIE()
            if top.tag != 'DW_TAG_compile_unit':
                continue
            variables = []
            functions = {}   # name -> static locals
            seen = set()
            for d in top.iter_children():
                if d.tag == 'DW_TAG_variable':
                    v = self.variable(d, seen)
                    if v:
                        variables.append(v)
                elif d.tag == 'DW_TAG_subprogram':
                    found = list(self.static_locals(d, seen))
                    if self.name_of(d) is None:   # clang, for a function that is inlined everywhere
                        variables.extend(found)
                    elif found:
                        functions.setdefault(self.name_of(d), []).extend(found)
            comp_dir = (attr(top, 'DW_AT_comp_dir') or b'').decode()
            path = posixpath.normpath(posixpath.join(comp_dir, (attr(top, 'DW_AT_name') or b'').decode()))
            self.units.append({'path': relative(comp_dir, path), 'variables': variables, 'functions': functions, 'subprograms': self.subprograms(top)})
        self.complete_declarations()
        for f in self.pending:   # after the completion, because a type can be declared only in one unit
            try:
                if not self.arm:
                    raise Unsupported('architecture')
                f['layout'] = place(f, self.hard_float)
            except Unsupported:
                f['obstacle'] = 'signature'

    def complete_declarations(self):
        """Replaces types that are only declared by their definition, if all definitions of the name are the same."""
        definitions = {}
        composites = [t for t in self.by_die.values() if t['kind'] in ('struct', 'union') and t['name']]
        for t in composites:
            if not t['declaration']:
                definitions.setdefault((t['kind'], t['name']), []).append(t)
        found = []
        for t in composites:
            candidates = definitions.get((t['kind'], t['name']), []) if t['declaration'] else []
            if candidates and len({signature(c, True) for c in candidates}) == 1:
                found.append((t, candidates[0]))
        for t, definition in found:
            t.update(definition)

    def named_types(self):
        """The distinct structs, unions and enums reachable from the variables, in the order of first use."""
        result, visited = {}, set()

        def visit(t):
            if id(t) in visited:
                return
            visited.add(id(t))
            if t['kind'] in ('struct', 'union', 'enum'):
                result.setdefault(signature(t), t)
            for x in references(t):
                visit(x)

        for u in self.units:
            for v in u['variables'] + [v for f in u['functions'].values() for v in f]:
                visit(v['type'])
        for u in self.units:
            for f in u['subprograms']:
                for t in [f['result']] + [p['type'] for p in f['parameters']]:
                    visit(t)
        return list(result.values())


def references(t):
    """The types a type refers to."""
    if t['kind'] in ('struct', 'union'):
        return [m['type'] for m in t['members']]
    return [t[k] for k in ('element', 'target') if k in t]


def signature(t, pointers_by_name=False, path=()):
    """Structural signature; a reference back to an enclosing struct is its distance."""
    k = t['kind']
    if k == 'enum':
        return (k, t['name'], t['size'], t['signed'], tuple(t['items']))
    if k == 'pointer' and pointers_by_name and t['target'].get('members') is not None and t['target']['name']:
        return (k, t['size'], t['const'], t['target']['kind'], t['target']['name'])
    own = tuple(tuple(v) if isinstance(v, list) else v for x, v in sorted(t.items())
                if x not in ('members', 'element', 'target', 'declared', 'const_elements'))
    if k in ('struct', 'union'):
        # By name, size and members, because a completed declaration is a copy of the definition.
        own += tuple((m['name'], m['offset'], m['const'], tuple(sorted(m.get('bits', {}).items()))) for m in t['members'])
        if own in path:
            return ('ref', len(path) - path.index(own))
        path += (own,)
    return own + tuple(signature(x, pointers_by_name, path) for x in references(t))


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
        return '*(%s)' % (short(t['target'], 9))
    return k


if __name__ == '__main__':
    with open(sys.argv[1], 'rb') as f:
        b = Builder(ELFFile(f))
        b.run()
        for u in b.units:
            print(u['path'])
            for v in u['variables']:
                print('  %-16s 0x%08x %s%s' % (v['name'], v['address'], short(v['type']), ' const' if v['const'] else ''))
            for name, variables in u['functions'].items():
                for v in variables:
                    print('  %-16s 0x%08x %s%s' % (name + '.' + v['name'], v['address'], short(v['type']), ' const' if v['const'] else ''))
