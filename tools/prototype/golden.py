"""Writes the expected model of a test ELF as JSON (reference for the C# tests)."""
import sys, json, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from model import Builder, ELFFile


def plain(t, path):
    k = t['kind']
    if k in ('struct', 'union'):
        # By kind and name, because a completed declaration is a copy of the definition.
        if (k, t['name']) in path:
            return {'kind': k, 'name': t['name'], 'ref': True}
        path = path | {(k, t['name'])}
        return {'kind': k, 'name': t['name'], 'size': t['size'], 'declaration': t['declaration'], 'declared': t['declared'], 'members': [
            dict({'name': m['name'], 'offset': m['offset'], 'const': m['const'], 'spelling': m['spelling'], 'declared': m['declared'], 'type': plain(m['type'], path)},
                 **({'bits': m['bits']} if 'bits' in m else {})) for m in t['members']]}
    if k == 'array':
        return {'kind': k, 'dims': t['dims'], 'element': plain(t['element'], path)}
    if k == 'pointer':
        return {'kind': k, 'size': t['size'], 'const': t['const'], 'target': plain(t['target'], path)}
    return dict(t)


def variables(items):
    return [{'name': v['name'], 'address': v['address'], 'const': v['const'], 'external': v['external'],
             'spelling': v['spelling'], 'declared': v['declared'], 'type': plain(v['type'], frozenset())} for v in items]


with open(sys.argv[1], 'rb') as elf:
    b = Builder(ELFFile(elf))
    b.run()
# Unit and declaration paths are relative to the compilation directory.
out = {'units': [{'path': u['path'], 'variables': variables(u['variables']),
                  'functions': [{'name': n, 'variables': variables(vs)} for n, vs in u['functions'].items()],
                  'subprograms': [dict(f, result=plain(f['result'], frozenset()), parameters=[dict(p, type=plain(p['type'], frozenset())) for p in f['parameters']])
                                  for f in u['subprograms']]} for u in b.units],
       'types': [{'kind': t['kind'], 'name': t['name'], 'size': t['size'], 'declared': t['declared']} for t in b.named_types()],
       'removed': b.removed}
with open(sys.argv[2], 'w', newline='\n') as f:
    json.dump(out, f, indent=1)
