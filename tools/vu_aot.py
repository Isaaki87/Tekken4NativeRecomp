#!/usr/bin/env python3
# SPDX-License-Identifier: Apache-2.0
# Copyright (c) 2026 Tekken 4 Native Recomp contributors
"""VU1 ahead-of-time translation from the ISO (F7.1), without running the game.

The VU1 code memory Tekken 4 runs is one 16 KiB image: the 18 VU1 MPG packets of .vudata placed at
their VU addresses, zero elsewhere (F4.4, image sha256 pinned in the lock). This tool rebuilds that
image from the extracted ELF, writes one recorded-program file per pinned entry point
(<program key>_<entry>.bin, the format of PS2_VU_RECORD) to build/vu1/programs, and runs the pinned
vurecomp on them into generated/vu1 (twice: the tree must be identical and match the lock).
vurecomp checks every key against the code it reaches from the entry, so a wrong image or entry is
rejected, and adds the targets of BAL/JALR/IADDIU-from-VI0 jumps as entries of their own.

Nothing here is versioned except the lock (addresses, keys, hashes): the image and the C++ are the
game's code and stay in build/ and generated/ (ignored by Git).

  vu_aot.py            regenerate and verify against games/tekken4/vu1_aot.lock.json
  vu_aot.py --update   write the lock (only when the entries or the generator change on purpose)"""
import argparse, hashlib, json, os, shutil, sys
import t4lib as L
import vu_overlays as V

LOCK = 'games/tekken4/vu1_aot.lock.json'


def image_from_elf():
    elf = L.path(L.load_json('games/tekken4/iso.lock.json')['boot_elf']['extract_to'])
    if not os.path.isfile(elf):
        L.fail('extracted ELF missing (run tools/disc.py)')
    b, secs = V.sections(elf)
    pk = V.mpg_packets(b, secs)
    img = bytearray(16384)
    used = 0
    # VU1 packets come first in .vudata and end where the VU0 group starts again at address 0
    for i, p in enumerate(pk):
        if i and p['vu_addr'] == 0:
            break
        img[p['vu_addr']:p['vu_addr'] + p['size']] = p['_data']
        used += 1
    return bytes(img), used


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--update', action='store_true', help='rewrite the lock from this run')
    ap.add_argument('--out', default=L.path('generated', 'vu1'))
    a = ap.parse_args()
    L.start('vu_aot')
    lock = L.load_json(LOCK)
    img, used = image_from_elf()
    h = hashlib.sha256(img).hexdigest()
    L.log('VU1 image from %d .vudata packets: sha256 %s' % (used, h))
    if h != lock['image_sha256']:
        L.fail('VU1 image differs from the lock (%s)' % lock['image_sha256'])
    progs = L.path('build', 'vu1', 'programs')
    if os.path.isdir(progs):
        shutil.rmtree(progs)
    os.makedirs(progs)
    for e in lock['entries']:
        with open(os.path.join(progs, '%s_%s.bin' % (e['key'], e['entry'])), 'wb') as f:
            f.write(img)
    tool = L.path('build', 'recomp', 'vurecomp' + ('.exe' if os.name == 'nt' else ''))
    if not os.path.isfile(tool):
        L.fail('vurecomp not built: run tools/build_recomp.py')
    trees, report = [], ''
    for i in (1, 2):
        out = a.out if i == 1 else a.out + '-check'
        if os.path.isdir(out):
            shutil.rmtree(out)
        os.makedirs(out)
        _, report = L.run([tool, progs, out], capture=True)
        if 'skipped' in report:
            L.fail('vurecomp rejected an entry: %s' % report.strip())
        trees.append(L.tree_hash(out))
    shutil.rmtree(a.out + '-check')
    shutil.rmtree(progs)
    L.log('vurecomp: %s; tree %s (%d files)' % (report.strip(), trees[0][0], trees[0][1]))
    if trees[0] != trees[1]:
        L.fail('vurecomp is not deterministic')
    size = sum(os.path.getsize(os.path.join(a.out, n)) for n in os.listdir(a.out))
    if a.update:
        lock.update({'tree_sha256': trees[0][0], 'files': trees[0][1], 'bytes': size, 'vurecomp_report': report.strip()})
        with open(L.path(LOCK), 'w', encoding='utf-8', newline='\n') as f:
            json.dump(lock, f, indent=2)
            f.write('\n')
        L.log('lock written: %s' % LOCK)
    elif trees[0][0] != lock.get('tree_sha256'):
        L.fail('generated/vu1 differs from the lock (%s)' % lock.get('tree_sha256'))
    L.log('generated/vu1: %d files, %d bytes; vu_aot OK' % (trees[0][1], size))


if __name__ == '__main__':
    sys.exit(main())
