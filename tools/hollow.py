#!/usr/bin/env python3
# SPDX-License-Identifier: Apache-2.0
# Copyright (c) 2026 Tekken 4 Native Recomp contributors
"""Takes the translated game code out of a finished t4native.exe and records where every piece goes back (F6B, IronBuilder).

Input: the executable, the linker's map and the COFF objects of the translated code. Output: the executable with those
places set to zero, and for each object the list of its pieces [section, offset, length, RVA] and the addresses of the
symbols its relocations name. A piece counts only if its bytes are the ones in the executable (relocations apart), so a wrong
guess cannot pass; IronBuilder puts the pieces back and accepts only the executable's SHA-256. Used by make_builder.py."""
import bisect, re, struct

BASE = 0x140000000


class Obj:
    def __init__(self, b):
        n, = struct.unpack_from('<H', b, 2)
        sp, ns = struct.unpack_from('<II', b, 8)
        if struct.unpack_from('<HH', b, 0) == (0, 0xFFFF):
            raise ValueError('big COFF object')
        st = sp + 18 * ns

        def text(o):
            return b[st + o:b.index(b'\0', st + o)].decode('latin-1')
        self.sec, self.sym, i = [], {}, 0
        while i < ns:
            q = sp + 18 * i
            name = text(struct.unpack_from('<I', b, q + 4)[0]) if b[q:q + 4] == b'\0' * 4 else b[q:q + 8].rstrip(b'\0').decode('latin-1')
            val, sec, _, cls, aux = struct.unpack_from('<IhHBB', b, q + 8)
            self.sym[i] = (name, val, sec - 1, cls)
            i += 1 + aux
        for i in range(n):
            q = 20 + 40 * i
            name = b[q:q + 8].rstrip(b'\0').decode('latin-1')
            if name[:1] == '/':
                name = text(int(name[1:]))
            size, raw, rel, _, nr, _, flags = struct.unpack_from('<IIIIHHI', b, q + 16)
            if flags & 0x01000000:  # more than 65535 relocations: the first record holds the count
                nr = struct.unpack_from('<I', b, rel)[0] - 1
                rel += 10
            data = None if flags & 0x80 else b[raw:raw + size]
            self.sec.append((name, data, [struct.unpack_from('<IIH', b, rel + 10 * k) for k in range(nr)], flags))


class Exe:
    def __init__(self, b):
        self.b = b
        pe, = struct.unpack_from('<I', b, 0x3C)
        n, = struct.unpack_from('<H', b, pe + 6)
        opt, = struct.unpack_from('<H', b, pe + 20)
        self.sec = []
        for i in range(n):
            q = pe + 24 + opt + 40 * i
            vs, va, rs, rp = struct.unpack_from('<IIII', b, q + 8)
            self.sec.append((b[q:q + 8].rstrip(b'\0').decode(), va, min(vs, rs) if vs else rs, rp))
        p = next(s for s in self.sec if s[0] == '.pdata')
        self.pdata = {}
        for k in range(p[2] // 12):
            r = struct.unpack_from('<III', b, p[3] + 12 * k)
            self.pdata.setdefault(r[0], (p[1] + 12 * k,) + r)

    def off(self, rva, size=1):
        for _, va, n, rp in self.sec:
            if va <= rva and rva + size <= va + n:
                return rp + rva - va
        return None


def read_map(path, exe):
    """Symbol name -> set of RVAs, and the (RVA, object) pairs in address order."""
    names, order = {}, []
    for line in open(path, encoding='latin-1'):
        m = re.match(r' [0-9a-f]{4}:[0-9a-f]{8}\s+(\S.*?)\s+([0-9a-f]{16})\s+(\S.*)$', line)
        if m:
            rva = int(m[2], 16) - BASE
            names.setdefault(m[1], set()).add(rva)
            order.append((rva, m[1], m[3].strip()))
    return names, order


def solve(o, exe, names):
    """(sections: index -> RVA, symbols: index -> RVA, pieces) of one object in the executable."""
    S, X, tried, todo, pieces = {}, {}, set(), [], []

    def match(k, rva):
        """Section k at this address: None if its bytes differ there, else the addresses its relocations need."""
        data, rel = o.sec[k][1], o.sec[k][2]
        q = exe.off(rva, len(data))
        if q is None:
            return None
        mine, there, need = bytearray(data), bytearray(exe.b[q:q + len(data)]), {}
        for va, si, ty in rel:
            if ty == 1:
                t = struct.unpack_from('<Q', there, va)[0] - struct.unpack_from('<Q', mine, va)[0] - BASE
                size = 8
            elif 4 <= ty <= 9 or ty == 3:
                t = struct.unpack_from('<i', there, va)[0] - struct.unpack_from('<i', mine, va)[0]
                t += rva + va + ty if ty != 3 else 0
                size = 4
            else:
                raise ValueError('relocation type %d' % ty)
            if need.setdefault(si, t) != t or X.get(si, t) != t:
                return None
            mine[va:va + size] = there[va:va + size] = bytes(size)
        return need if mine == there else None

    def put(k, rva):
        if k in S or (k, rva) in tried or o.sec[k][1] is None or not o.sec[k][1] or o.sec[k][0] == '.pdata':
            return
        tried.add((k, rva))
        need = match(k, rva)
        if need is None:
            return
        S[k] = rva
        X.update(need)
        for si in need:
            todo.append(si)

    for i, (name, val, sec, cls) in o.sym.items():
        if sec >= 0 and name in names and (cls == 2 or len(names[name]) == 1):
            for rva in names[name]:
                put(sec, rva - val)
    while todo:
        name, val, sec, _ = o.sym[todo.pop()]
        si = next((i for i in X if o.sym[i][0] == name and o.sym[i][1:3] == (val, sec)), None)
        if sec >= 0 and si is not None:
            put(sec, X[si] - val)
        if not todo:
            for k, (nm, data, rel, _) in enumerate(o.sec):  # unwind records: found by the function's address
                if nm != '.pdata' or not data:
                    continue
                at = {va: (si, struct.unpack_from('<I', data, va)[0]) for va, si, _ in rel}
                for r in range(0, len(data), 12):
                    f = o.sym[at[r][0]]
                    if f[2] not in S or (k, r) in tried:
                        continue
                    begin = S[f[2]] + f[1] + at[r][1]
                    e = exe.pdata.get(begin)
                    if not e:
                        continue
                    tried.add((k, r))
                    u = o.sym[at[r + 8][0]]
                    X.setdefault(at[r][0], begin - at[r][1])
                    X.setdefault(at[r + 4][0], e[2] - at[r + 4][1])
                    X.setdefault(at[r + 8][0], e[3] - at[r + 8][1])
                    put(u[2], X[at[r + 8][0]] - u[1])
                    if u[2] in S:
                        pieces.append((k, r, 12, e[0]))
    pieces += [(k, 0, len(o.sec[k][1]), r) for k, r in S.items()]
    return S, X, pieces


def fill(img, exe, o, pieces, X):
    """What IronBuilder does (builder/Link.cs), here to check the result."""
    for k, start, size, rva in pieces:
        d = bytearray(o.sec[k][1][start:start + size])
        for va, si, ty in o.sec[k][2]:
            if start <= va < start + size:
                v = va - start
                if ty == 1:
                    struct.pack_into('<Q', d, v, struct.unpack_from('<Q', d, v)[0] + X[si] + BASE)
                else:
                    struct.pack_into('<i', d, v, struct.unpack_from('<i', d, v)[0] + X[si] - (rva + v + ty if ty != 3 else 0))
        q = exe.off(rva, size)
        img[q:q + size] = d


def hollow(exe_bytes, map_path, objects):
    """objects: ordered {name: bytes}. Returns (executable with holes, {name: (pieces, symbols)}, report)."""
    exe = Exe(exe_bytes)
    names, order = read_map(map_path, exe)
    img, out, taken, parsed, holes = bytearray(exe_bytes), {}, {}, {}, []
    for n, b in objects.items():
        o = parsed[n] = Obj(b)
        _, X, pieces = solve(o, exe, names)
        mine = []
        for p in sorted(pieces, key=lambda p: p[3]):
            if taken.get(p[3], (0,))[0] >= p[2]:
                continue  # folded by the linker: another object already gives these bytes
            taken[p[3]] = (p[2], n)
            mine.append(p)
            holes.append((p[3], p[2]))
        used = {si for k, a, l, _ in mine for va, si, _ in o.sec[k][2] if a <= va < a + l}
        out[n] = (mine, {si: X[si] for si in sorted(used)})
    for rva, size in holes:
        q = exe.off(rva, size)
        img[q:q + size] = bytes(size)
    back = bytearray(img)
    for n, (pieces, X) in out.items():
        fill(back, exe, parsed[n], pieces, X)
    holes.sort()
    starts, ends = [h[0] for h in holes], []
    for h in holes:
        ends.append(max(ends[-1] if ends else 0, h[0] + h[1]))

    def inside(rva):
        i = bisect.bisect_right(starts, rva) - 1
        return i >= 0 and rva < ends[i]
    left = [(rva, nm, ob) for rva, nm, ob in order if re.search(r'(^|:)(unit_[0-9A-F]{4}|table|vu1_\d+|vu1_table)\.cpp\.obj$', ob)
            and exe.off(rva) is not None and not inside(rva)]
    return bytes(img), out, {'identical': bytes(back) == exe_bytes, 'pieces': len(holes), 'bytes': sum(h[1] for h in holes), 'left': left}
