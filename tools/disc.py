#!/usr/bin/env python3
# SPDX-License-Identifier: Apache-2.0
# Copyright (c) 2026 Tekken 4 Native Recomp contributors
"""Verify the Tekken 4 PAL disc image and extract only its boot executable.

  disc.py verify --iso PATH        size, SHA-256, ISO9660 volume, SYSTEM.CNF and boot ELF hash
  disc.py extract-elf --iso PATH   writes only the boot ELF to cache/ (hash-checked)

The image is read in place, never copied. Nothing else is extracted (no DATA*.BIN, no IRX).
Expected values: games/tekken4/iso.lock.json."""
import argparse, hashlib, os, struct, sys
import t4lib as L

SEC = 2048
LOCK = 'games/tekken4/iso.lock.json'


def read(f, lba, n):
    f.seek(lba * SEC)
    return f.read(n)


def root_entries(f):
    pvd = read(f, 16, SEC)
    if pvd[0] != 1 or pvd[1:6] != b'CD001':
        L.fail('sector 16 is not an ISO9660 primary volume descriptor')
    root = pvd[156:156 + 34]
    lba, size = struct.unpack('<I', root[2:6])[0], struct.unpack('<I', root[10:14])[0]
    data, out, i = read(f, lba, size), {}, 0
    while i < len(data):
        n = data[i]
        if n == 0:
            i = (i // SEC + 1) * SEC
            continue
        rec = data[i:i + n]
        name = rec[33:33 + rec[32]].decode('ascii', 'replace').split(';')[0]
        out[name] = (struct.unpack('<I', rec[2:6])[0], struct.unpack('<I', rec[10:14])[0], rec[25])
        i += n
    return pvd[40:72].decode('ascii', 'replace').strip(), out


def read_file(f, ent):
    lba, size, _ = ent
    return read(f, lba, size)


def check_image(iso, lock, full_hash=True):
    exp = lock['image']
    size = os.path.getsize(iso)
    L.log('image %s (%d bytes)' % (iso, size))
    if size != exp['size']:
        L.fail('image size %d != %d' % (size, exp['size']))
    if full_hash:
        h = L.sha256_file(iso)
        L.log('image sha256 %s' % h)
        if h != exp['sha256']:
            L.fail('image SHA-256 does not match the lock')
    with open(iso, 'rb') as f:
        vol, ents = root_entries(f)
        L.log('volume id %r, %d root entries' % (vol, len(ents)))
        if 'SYSTEM.CNF' not in ents:
            L.fail('no SYSTEM.CNF in the root directory')
        cnf = dict(l.split('=', 1) for l in read_file(f, ents['SYSTEM.CNF']).decode('ascii', 'replace').splitlines() if '=' in l)
        cnf = {k.strip(): v.strip() for k, v in cnf.items()}
        for k, v in lock['system_cnf'].items():
            L.log('SYSTEM.CNF %s = %s' % (k, cnf.get(k)))
            if cnf.get(k) != v:
                L.fail('SYSTEM.CNF %s is %r, expected %r' % (k, cnf.get(k), v))
        be = lock['boot_elf']
        ent = ents.get(be['name'])
        if not ent or ent[0] != be['lba'] or ent[1] != be['size']:
            L.fail('boot ELF entry %r does not match the lock (lba/size)' % (ent,))
        elf = read_file(f, ent)
    h = hashlib.sha256(elf).hexdigest()
    L.log('boot ELF %s lba %d size %d sha256 %s' % (be['name'], ent[0], ent[1], h))
    if h != be['sha256'] or elf[:4] != b'\x7fELF':
        L.fail('boot ELF hash does not match the lock')
    return elf


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('cmd', choices=['verify', 'extract-elf'])
    ap.add_argument('--iso', required=True, help='path of the disc image (read in place)')
    ap.add_argument('--quick', action='store_true', help='skip the full-image SHA-256 (structure and ELF hash still checked)')
    a = ap.parse_args()
    L.start('disc-' + a.cmd)
    lock = L.load_json(LOCK)
    if not os.path.isfile(a.iso):
        L.fail('image not found: %s' % a.iso)
    elf = check_image(a.iso, lock, full_hash=not a.quick)
    if a.cmd == 'verify':
        L.log('verify OK%s' % (' (quick)' if a.quick else ''))
        return 0
    dst = L.path(lock['boot_elf']['extract_to'])
    if os.path.isfile(dst) and L.sha256_file(dst) == lock['boot_elf']['sha256']:
        L.log('already extracted: %s' % dst)
        return 0
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    tmp = dst + '.part'
    with open(tmp, 'wb') as o:
        o.write(elf)
    os.replace(tmp, dst)
    if L.sha256_file(dst) != lock['boot_elf']['sha256']:
        L.fail('written ELF does not match')
    L.log('extracted %s (%d bytes, only the boot executable)' % (dst, len(elf)))
    return 0


if __name__ == '__main__':
    sys.exit(main())
