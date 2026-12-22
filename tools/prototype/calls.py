"""Where the arguments and results of functions are: the calling convention of Arm (AAPCS32). Reference for the C# port."""

REGISTER_BYTES = 16   # r0-r3


class Unsupported(Exception):
    """There is no rule for a type."""


def align(value, alignment):
    return (value + alignment - 1) // alignment * alignment


def check(t):
    """Only complete types that C passes in a defined way: no complex or half-precision numbers, no empty structs."""
    k = t['kind']
    if k == 'array':
        if 0 in t['dims']:
            raise Unsupported(k)
        check(t['element'])
    elif k in ('struct', 'union'):
        if t['declaration'] or not t['size'] or not t['members']:
            raise Unsupported(k)
        for m in t['members']:
            check(m['type'])
    elif k == 'base':
        if t['encoding'] in ('?', 'address') or t['size'] not in ((4, 8) if t['encoding'] == 'float' else (1, 2, 4, 8)):
            raise Unsupported(t['name'])
    elif k not in ('enum', 'pointer') or t['size'] not in (1, 2, 4, 8):
        raise Unsupported(k)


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
    A place is a list of (frame offset, length), the result has at most one. 'indirect' says that the caller passes memory for the result in r0."""
    stack_start = REGISTER_BYTES + (64 if vfp else 0)
    core, stack = 0, 0            # next core register, bytes of stack arguments (NCRN, NSAA)
    free = [True] * 16 if vfp else []
    r = function['result']
    result, indirect = None, False
    for t in [r] * (r['kind'] != 'void') + [p['type'] for p in function['parameters']]:
        check(t)
    if r['kind'] != 'void':
        size, h = size_of(r), homogeneous(r) if vfp else None
        if h:
            result = (REGISTER_BYTES, size)
        elif r['kind'] in ('struct', 'union') and size > 4:
            indirect, core = True, 1
        elif size <= 8:
            result = (0, size)
        else:
            raise Unsupported('result')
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
