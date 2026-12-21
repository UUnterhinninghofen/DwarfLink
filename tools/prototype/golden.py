"""Writes the expected model of a test ELF as JSON (reference for the C# tests)."""
import sys, json, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from model import Builder, ELFFile

def plain(t, seen):
    k = t['kind']
    if k in ('struct', 'union'):
        if id(t) in seen:
            return {'kind': k, 'name': t['name'], 'ref': True}
        seen = seen | {id(t)}
        return {'kind': k, 'name': t['name'], 'size': t['size'], 'members': [
            dict({'name': m['name'], 'offset': m['offset'], 'const': m['const'], 'type': plain(m['type'], seen)},
                 **({'bits': m['bits']} if 'bits' in m else {})) for m in t['members']]}
    if k == 'array':
        return {'kind': k, 'dims': t['dims'], 'element': plain(t['element'], seen)}
    if k == 'pointer':
        return {'kind': k, 'size': t['size'], 'target': plain(t['target'], seen) if t['target'] else None}
    return {x: y for x, y in t.items()}

f = sys.argv[1]
b = Builder(ELFFile(open(f, 'rb'))); b.run()
# Unit paths relative to the compilation directory, so the output does not depend on
# where the ELF file is stored (build.sh compiles in testfirmware/).
out = [{'path': os.path.relpath(u['path'], u['comp_dir'] or os.path.dirname(os.path.abspath(f))).replace('\\', '/'),
        'variables': [{'name': v['name'], 'address': v['address'], 'const': v['const'], 'external': v['external'],
                       'type': plain(v['type'], frozenset())} for v in u['variables']]} for u in b.units]
json.dump(out, open(sys.argv[2], 'w'), indent=1)
