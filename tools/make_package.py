#!/usr/bin/env python3
# SPDX-License-Identifier: Apache-2.0
# Copyright (c) 2026 Tekken 4 Native Recomp contributors
"""Build the PRIVATE validation package of a release candidate: the launcher, the engine (build/runtime/t4native.exe),
licences and instructions, as a folder and a zip in build/package/.

The engine contains code translated from the game's executable: the package is for the owner's own machines
and must not be distributed (README "Rebuild" for the public route). No disc image, ELF, memory card, state,
capture or other game data goes in: the tool refuses such files and checks the list again in the zip.

  python tools/make_package.py [--version 0.1.0-rc2] [--engine EXE] [--launcher EXE] [--texts DIR]

v0.1.0: --engine/--launcher take the builds from another folder (build/runtime keeps the RC2), --texts the
LEEME.txt/README.txt folder (default kits/rc)."""
import argparse, hashlib, json, os, shutil, sys, zipfile
import t4lib as L

FORBIDDEN_EXT = {'.iso', '.bin', '.elf', '.irx', '.ps2', '.state', '.ppm', '.png', '.raw', '.cue', '.img', '.mc2'}
FORBIDDEN_NAMES = {'SCES_508.78', 'SYSTEM.CNF'}


def sha(p):
    return L.sha256_file(p)


def main():
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument('--version', default='0.1.0-rc2')
    ap.add_argument('--engine', default=L.path('build', 'runtime', 't4native.exe'))
    ap.add_argument('--launcher', default=L.path('build', 'launcher', 'Tekken4Launcher.exe'))
    ap.add_argument('--texts', default=L.path('kits', 'rc'))
    a = ap.parse_args()
    L.start('make_package')
    name = 'Tekken4NativeRecomp-v%s-win64-PRIVADO' % a.version
    out_root = L.path('build', 'package')
    dst = os.path.join(out_root, name)
    if os.path.isdir(dst):
        shutil.rmtree(dst)
    os.makedirs(os.path.join(dst, 'engine'))
    os.makedirs(os.path.join(dst, 'licencias'))
    files = {
        'Tekken4Launcher.exe': os.path.abspath(a.launcher),
        'engine/t4native.exe': os.path.abspath(a.engine),
        'licencias/LICENSE-Tekken4NativeRecomp-Apache-2.0.txt': L.path('LICENSE'),
        'licencias/NOTICE.txt': L.path('NOTICE'),
        'licencias/IronGS-LICENSE.txt': L.path('irongs', 'LICENSE'),
        'licencias/IronGS-NOTICE.txt': L.path('irongs', 'NOTICE'),
        'licencias/ps2-web-recomp-LICENSE-MIT.txt': L.path('deps', 'ps2-web-recomp', 'LICENSE'),
        'licencias/ps2-web-recomp-ipu-NOTICE-BSD-2-Clause.txt': L.path('deps', 'ps2-web-recomp', 'runtime', 'src', 'ipu', 'NOTICE'),
        'licencias/SDL3-LICENSE-Zlib.txt': L.path('deps', 'SDL3', 'LICENSE.txt'),
        'LEEME.txt': os.path.join(a.texts, 'LEEME.txt'),
        'README.txt': os.path.join(a.texts, 'README.txt'),
    }
    for rel, src in files.items():
        if not os.path.isfile(src):
            L.fail('missing: %s' % src)
        shutil.copyfile(src, os.path.join(dst, rel.replace('/', os.sep)))
    manifest = {'name': name, 'version': a.version, 'private': True,
                'note': 'Private validation package: the engine contains translated game code. Do not distribute.',
                'source_revision': L.git_rev(L.path('.')), 'files': {}}
    for root, _, fs in os.walk(dst):
        for f in fs:
            p = os.path.join(root, f)
            rel = os.path.relpath(p, dst).replace(os.sep, '/')
            if os.path.splitext(f)[1].lower() in FORBIDDEN_EXT or f in FORBIDDEN_NAMES:
                L.fail('forbidden file in package: %s' % rel)
            manifest['files'][rel] = {'size': os.path.getsize(p), 'sha256': sha(p)}
    with open(os.path.join(dst, 'manifest.json'), 'w', encoding='utf-8', newline='\n') as f:
        json.dump(manifest, f, indent=2, ensure_ascii=False)
    zpath = os.path.join(out_root, name + '.zip')
    if os.path.exists(zpath):
        os.remove(zpath)
    with zipfile.ZipFile(zpath, 'w', zipfile.ZIP_DEFLATED, compresslevel=9) as z:
        for root, _, fs in os.walk(dst):
            for f in sorted(fs):
                p = os.path.join(root, f)
                z.write(p, name + '/' + os.path.relpath(p, dst).replace(os.sep, '/'))
    with zipfile.ZipFile(zpath) as z:
        for n in z.namelist():
            base = n.rsplit('/', 1)[-1]
            if os.path.splitext(base)[1].lower() in FORBIDDEN_EXT or base in FORBIDDEN_NAMES:
                L.fail('forbidden file in zip: %s' % n)
    for rel, m in manifest['files'].items():
        L.log('  %-60s %10d %s' % (rel, m['size'], m['sha256']))
    L.log('package: %s (%d bytes) sha256 %s' % (zpath, os.path.getsize(zpath), sha(zpath)))
    return 0


if __name__ == '__main__':
    sys.exit(main())
