#!/usr/bin/env python3
# SPDX-License-Identifier: Apache-2.0
# Copyright (c) 2026 Tekken 4 Native Recomp contributors
"""F7.7: build the private physical test kit for modest hardware (ROG Ally X) into build/kit_ally/ and
build/kit_ally.zip: t4native.exe (statically linked; it carries the translated game code, so the kit is
private and never published), kits/ally/* and the two input scripts. No disc data: medir.ps1 reads the
executable from the user's own disc image on the device. Results come back with tools/kit_report.py.

  make_ally_kit.py"""
import os, shutil, sys, zipfile
import t4lib as L

FILES = [('build/runtime/t4native.exe', 't4native.exe'), ('kits/ally/medir.ps1', 'medir.ps1'),
         ('kits/ally/medir.cmd', 'medir.cmd'), ('kits/ally/LEEME.txt', 'LEEME.txt'), ('kits/ally/telemetria.cs', 'telemetria.cs'),
         ('games/tekken4/inputs/mode_480p.txt', 'inputs/mode_480p.txt'),
         ('games/tekken4/inputs/arcade_kazuya_stage1.txt', 'inputs/arcade_kazuya_stage1.txt')]


def main():
    L.start('make_ally_kit')
    out = L.path('build', 'kit_ally')
    if os.path.isdir(out):
        shutil.rmtree(out)
    for src, dst in FILES:
        p = L.path(src)
        if not os.path.isfile(p):
            L.fail('missing %s' % src)
        os.makedirs(os.path.dirname(os.path.join(out, dst)) or out, exist_ok=True)
        shutil.copyfile(p, os.path.join(out, dst))
    exe_sha = L.sha256_file(os.path.join(out, 't4native.exe'))
    with open(os.path.join(out, 'kit.txt'), 'w', encoding='utf-8', newline='\n') as f:
        f.write('t4native.exe sha256 %s\n' % exe_sha)
    z = L.path('build', 'kit_ally.zip')
    with zipfile.ZipFile(z, 'w', zipfile.ZIP_DEFLATED) as zf:
        for root, _, names in os.walk(out):
            for n in sorted(names):
                p = os.path.join(root, n)
                zf.write(p, os.path.join('kit_ally', os.path.relpath(p, out)))
    L.log('kit: %s (%d bytes), t4native.exe sha256 %s' % (z, os.path.getsize(z), exe_sha))


if __name__ == '__main__':
    sys.exit(main())
