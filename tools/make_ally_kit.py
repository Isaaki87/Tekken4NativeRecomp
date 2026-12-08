#!/usr/bin/env python3
# SPDX-License-Identifier: Apache-2.0
# Copyright (c) 2026 Tekken 4 Native Recomp contributors
"""F7.7: build the private physical test kit for modest hardware (ROG Ally X) into build/kit_ally/ and
build/kit_ally.zip: t4native.exe (statically linked; it carries the translated game code, so the kit is
private and never published), kits/ally/* and the two input scripts. No disc data: medir.ps1 reads the
executable from the user's own disc image on the device. Results come back with tools/kit_report.py.

F7.9: --base EXE adds a reference build as t4native_base.exe; medir.ps1 then alternates it with
t4native.exe in the same session (480p_max/480p_ritmo against 480p_max_base/480p_ritmo_base), so a
before/after on the device does not depend on the battery's state on different days.

F9.1: --name kit_pulso builds build/kit_pulso/ and build/kit_pulso.zip instead (the earlier kit is left as it is);
the same medir.ps1 runs the frame-drop diagnosis with -Pulso.

F9.2: --engine EXE takes the kit's t4native.exe from another build (default build/runtime, the release candidate);
kit_tridente uses build/f92_tridente/bin/t4native.exe and medir.ps1 -Tridente.

  make_ally_kit.py [--base build/f79/t4native_base.exe] [--name kit_ally] [--engine build/f92_tridente/bin/t4native.exe]"""
import argparse, os, shutil, sys, zipfile
import t4lib as L

FILES = [('build/runtime/t4native.exe', 't4native.exe'), ('kits/ally/medir.ps1', 'medir.ps1'),
         ('kits/ally/medir.cmd', 'medir.cmd'), ('kits/ally/LEEME.txt', 'LEEME.txt'), ('kits/ally/telemetria.cs', 'telemetria.cs'),
         ('games/tekken4/inputs/mode_480p.txt', 'inputs/mode_480p.txt'),
         ('games/tekken4/inputs/arcade_kazuya_stage1.txt', 'inputs/arcade_kazuya_stage1.txt')]


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument('--base', default=None, help='reference t4native.exe for the in-session before/after (F7.9)')
    ap.add_argument('--name', default='kit_ally', help='kit folder and zip name under build/ (F9.1)')
    ap.add_argument('--engine', default=None, help="the kit's t4native.exe (F9.2; default build/runtime/t4native.exe)")
    a = ap.parse_args()
    if not a.name.replace('_', '').isalnum():
        ap.error('--name: letters, digits and _ only')
    L.start('make_ally_kit')
    out = L.path('build', a.name)
    if os.path.isdir(out):
        shutil.rmtree(out)
    files = list(FILES)
    if a.engine:
        files[0] = (os.path.relpath(os.path.abspath(a.engine), L.path('.')), 't4native.exe')
    if a.base:
        files.append((os.path.relpath(os.path.abspath(a.base), L.path('.')), 't4native_base.exe'))
    for src, dst in files:
        p = L.path(src)
        if not os.path.isfile(p):
            L.fail('missing %s' % src)
        os.makedirs(os.path.dirname(os.path.join(out, dst)) or out, exist_ok=True)
        shutil.copyfile(p, os.path.join(out, dst))
    exe_sha = L.sha256_file(os.path.join(out, 't4native.exe'))
    lines = ['t4native.exe sha256 %s' % exe_sha]
    if a.base:
        lines.append('t4native_base.exe sha256 %s' % L.sha256_file(os.path.join(out, 't4native_base.exe')))
    with open(os.path.join(out, 'kit.txt'), 'w', encoding='utf-8', newline='\n') as f:
        f.write('\n'.join(lines) + '\n')
    z = L.path('build', a.name + '.zip')
    with zipfile.ZipFile(z, 'w', zipfile.ZIP_DEFLATED) as zf:
        for root, _, names in os.walk(out):
            for n in sorted(names):
                p = os.path.join(root, n)
                zf.write(p, os.path.join(a.name, os.path.relpath(p, out)))
    L.log('kit: %s (%d bytes), %s, zip sha256 %s' % (z, os.path.getsize(z), '; '.join(lines), L.sha256_file(z)))


if __name__ == '__main__':
    sys.exit(main())
