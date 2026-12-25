#!/usr/bin/env python3
# SPDX-License-Identifier: Apache-2.0
# Copyright (c) 2026 Tekken 4 Native Recomp contributors
"""Build IronUpdater.exe (ironupdater/, .NET Framework 4.8) and the maintainer's IronSign.exe, as tools/build_launcher.py builds
the launcher (Roslyn, deterministic).

  python tools/build_updater.py [--out build/ironupdater] [--sign] [--product FILE --lab]

--sign   also builds IronSign.exe (never goes into a package)
--lab    the updater of the tests: accepts a local server and faults (IRONUPDATER_TEST), with its own --product and test key.
         make_package.py and make_update.py refuse it.
Writes updater-build.json next to the exe: hash, keys and whether it is of the tests."""
import argparse, json, os, sys
import t4lib as L
from build_launcher import find_roslyn, REFS, WPF


def csc(target, exe, sources, resources=(), defines=(), manifest=None, icon=None, wpf=True):
    r = find_roslyn()
    if not r:
        L.fail('Roslyn csc (Visual Studio 2022) or the .NET Framework 4.8 reference assemblies not found')
    os.makedirs(os.path.dirname(exe), exist_ok=True)
    cmd = [r[0], '/noconfig', '/nostdlib+', '/deterministic+', '/langversion:5', '/pathmap:%s=ironupdater' % L.path('ironupdater'), '/nologo', '/target:' + target,
           '/platform:x64', '/optimize+', '/debug-', '/highentropyva+', '/utf8output', '/codepage:65001', '/warnaserror+', '/nowarn:1701,1702', '/out:' + exe]
    cmd += ['/r:' + os.path.join(r[1], x) for x in ['mscorlib.dll', 'System.IO.Compression.dll', 'System.IO.Compression.FileSystem.dll'] + REFS + (WPF if wpf else [])]
    cmd += ['/resource:%s,%s' % x for x in resources] + ['/define:' + d for d in defines]
    if manifest:
        cmd.append('/win32manifest:' + manifest)
    if icon:
        cmd.append('/win32icon:' + icon)
    L.run(cmd + sources)


def main():
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument('--out', default=L.path('build', 'ironupdater'))
    ap.add_argument('--product', default=L.path('ironupdater', 'product.json'))
    ap.add_argument('--lab', action='store_true')
    ap.add_argument('--sign', action='store_true')
    a = ap.parse_args()
    L.start('build_updater')
    here = L.path('ironupdater')
    src = lambda *n: [os.path.join(here, x) for x in n]
    product = json.load(open(a.product, encoding='utf-8'))
    exe = os.path.join(a.out, 'IronUpdater.exe')
    csc('winexe', exe, src('Core.cs', 'Texts.cs', 'App.cs'), [(os.path.abspath(a.product), 'product.json'), (L.path('launcher', 't4.ico'), 'icon.ico')],
        ['IRONUPDATER_TEST'] if a.lab else [], os.path.join(here, 'app.manifest'), L.path('launcher', 't4.ico'))
    info = {'sha256': L.sha256_file(exe), 'keys': product['keys'], 'lab': a.lab}
    with open(os.path.join(a.out, 'updater-build.json'), 'w', encoding='ascii', newline='\n') as f:
        json.dump(info, f, indent=1)
    L.log('IronUpdater %s, %d keys%s' % (info['sha256'], len(info['keys']), ', OF THE TESTS' if a.lab else ''))
    if a.sign:
        csc('exe', os.path.join(a.out, 'IronSign.exe'), src('Core.cs', 'IronSign.cs'), wpf=False)
    return 0


if __name__ == '__main__':
    sys.exit(main())
