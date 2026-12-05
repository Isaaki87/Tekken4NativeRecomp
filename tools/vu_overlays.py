#!/usr/bin/env python3
# SPDX-License-Identifier: Apache-2.0
# Copyright (c) 2026 Tekken 4 Native Recomp contributors
"""VU microprograms of the Tekken 4 ELF: enumerate, match against recorded runs, translate.

  vu_overlays.py list                      the VIF MPG packets of .vudata (the microcode the game
                                           uploads: EE address, VU address, size, SHA-256) and the
                                           .DVP.overlay sections that name them
  vu_overlays.py match DIR...              which packets a recorded run (run_diag --vu-record) had
                                           in VU1 code memory, at their VU address
  vu_overlays.py translate DIR --out OUT   vurecomp DIR -> OUT twice; compare the trees

Findings (F3.3): the .DVP.overlay sections are outside the loaded segments and are not byte-equal
to the uploaded code; the authority is the MPG packet stream in .vudata. Output: JSON in build/vu/
(ignored) and the log. Only addresses, sizes and hashes are written; the microcode never leaves
cache/ and build/."""
import argparse, hashlib, json, os, re, shutil, struct, sys
import t4lib as L


def sections(elf):
    b = open(elf, 'rb').read()
    if b[:4] != b'\x7fELF' or b[4] != 1:
        L.fail('not an ELF32 file')
    shoff, = struct.unpack_from('<I', b, 0x20)
    shentsize, shnum, shstrndx = struct.unpack_from('<HHH', b, 0x2E)
    hdr = [struct.unpack_from('<IIIIIIIIII', b, shoff + i * shentsize) for i in range(shnum)]
    strtab = hdr[shstrndx]

    def name(off):
        s = strtab[4] + off
        return b[s:b.index(b'\0', s)].decode('ascii', 'replace')
    return b, [{'name': name(h[0]), 'addr': h[3], 'offset': h[4], 'size': h[5]} for h in hdr]


def overlay_sections(b, secs):
    out = []
    for s in secs:
        m = re.match(r'\.DVP\.overlay\.\.(0x[0-9a-fA-F]+|unknvma)\.(\d+)\.', s['name'])
        if not m:
            continue
        data = b[s['offset']:s['offset'] + s['size']]
        out.append({'name': s['name'], 'group': m.group(2),
                    'vu_addr': int(m.group(1), 16) if m.group(1) != 'unknvma' else None,
                    'size': s['size'], 'sha256': hashlib.sha256(data).hexdigest()})
    return out


def mpg_packets(b, secs):
    """Walk .vudata as VIF codes: every MPG (cmd 0x4A) is followed by NUM 64-bit instructions
    for VU address IMMEDIATE*8. Other codes are skipped word by word."""
    vd = next(s for s in secs if s['name'] == '.vudata')
    data = b[vd['offset']:vd['offset'] + vd['size']]
    out, i = [], 0
    while i + 4 <= len(data):
        w, = struct.unpack_from('<I', data, i)
        if (w >> 24) & 0x7F == 0x4A:
            n = ((w >> 16) & 0xFF) or 256
            code = data[i + 4:i + 4 + n * 8]
            out.append({'ee_addr': vd['addr'] + i + 4, 'vu_addr': (w & 0xFFFF) * 8, 'size': len(code),
                        'sha256': hashlib.sha256(code).hexdigest(), '_data': code})
            i += 4 + n * 8
        else:
            i += 4
    return out


def report(name, obj):
    d = L.path('build', 'vu')
    os.makedirs(d, exist_ok=True)
    p = os.path.join(d, name)
    with open(p, 'w', encoding='utf-8', newline='\n') as f:
        json.dump(obj, f, indent=2)
    L.log('report %s' % p)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('cmd', choices=['list', 'match', 'translate'])
    ap.add_argument('dirs', nargs='*')
    ap.add_argument('--out', default=None)
    a = ap.parse_args()
    L.start('vu_overlays-' + a.cmd)
    elf = L.path(L.load_json('games/tekken4/iso.lock.json')['boot_elf']['extract_to'])
    b, secs = sections(elf)
    pk = mpg_packets(b, secs)
    ovs = overlay_sections(b, secs)
    if a.cmd == 'list':
        for p in pk:
            L.log('MPG ee 0x%08X -> vu 0x%04X, %5d bytes, sha256 %s' % (p['ee_addr'], p['vu_addr'], p['size'], p['sha256'][:16]))
        L.log('%d MPG packets, %d bytes of microcode (EE 0x%X-0x%X)' % (len(pk), sum(p['size'] for p in pk),
              pk[0]['ee_addr'], pk[-1]['ee_addr'] + pk[-1]['size']))
        groups = {}
        for o in ovs:
            groups.setdefault(o['group'], []).append(o)
        L.log('%d .DVP.overlay sections (%d bytes) in groups %s; byte-equal to a packet: %d' % (
            len(ovs), sum(o['size'] for o in ovs), {g: len(v) for g, v in groups.items()},
            sum(1 for o in ovs if any(o['sha256'] == p['sha256'] for p in pk))))
        report('packets.json', {'packets': [{k: v for k, v in p.items() if k != '_data'} for p in pk], 'overlay_sections': ovs})
    elif a.cmd == 'match':
        res = {}
        for d in a.dirs:
            for n in sorted(os.listdir(d)):
                img = open(os.path.join(d, n), 'rb').read()
                hits = ['0x%X@0x%04X' % (p['ee_addr'], p['vu_addr']) for p in pk
                        if img[p['vu_addr']:p['vu_addr'] + p['size']] == p['_data']]
                res[n] = {'image_sha256': hashlib.sha256(img).hexdigest(), 'packets_at_vu_addr': hits}
                L.log('%s: %d of %d packets present at their VU address' % (n, len(hits), len(pk)))
        seen = sorted({h for r in res.values() for h in r['packets_at_vu_addr']})
        L.log('packets seen in recorded VU1 programs: %d of %d' % (len(seen), len(pk)))
        report('match.json', {'programs': res, 'seen': seen, 'total': len(pk)})
    else:
        if len(a.dirs) != 1 or not a.out:
            L.fail('translate needs one recorded directory and --out')
        tool = L.path('build', 'recomp', 'vurecomp' + ('.exe' if os.name == 'nt' else ''))
        if not os.path.isfile(tool):
            L.fail('vurecomp not built: run tools/build_recomp.py')
        hashes = []
        for i in (1, 2):
            out = a.out if i == 1 else a.out + '-check'
            if os.path.isdir(out):
                shutil.rmtree(out)
            os.makedirs(out)
            L.run([tool, a.dirs[0], out], capture=True)
            hashes.append(L.tree_hash(out))
            L.log('translation %d: %d files, tree %s' % (i, hashes[-1][1], hashes[-1][0]))
        shutil.rmtree(a.out + '-check')
        same = hashes[0] == hashes[1]
        L.log('vurecomp deterministic: %s' % ('IDENTICAL' if same else 'DIFFERENT'))
        report('translate.json', {'recorded': a.dirs[0], 'tree_sha256': hashes[0][0], 'files': hashes[0][1], 'deterministic': same})
        if not same:
            L.fail('vurecomp is not deterministic')
    L.log('vu_overlays %s OK' % a.cmd)


if __name__ == '__main__':
    sys.exit(main())
