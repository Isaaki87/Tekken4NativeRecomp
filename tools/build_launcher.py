#!/usr/bin/env python3
# SPDX-License-Identifier: Apache-2.0
# Copyright (c) 2026 Tekken 4 Native Recomp contributors
"""Build the launcher (launcher/*.cs) with the C# compiler of the .NET Framework 4 that ships with Windows:
no SDK, no package, nothing downloaded. Output: build/launcher/Tekken4Launcher.exe (icon launcher/t4.ico).

  python tools/build_launcher.py [--out build/launcher] [--self-test <iso>]"""
import argparse, glob, os, subprocess, sys
import t4lib as L

SOURCES = ['Core.cs', 'Lang.cs', 'UI.cs', 'SelfTest.cs']
REFS = ['System.dll', 'System.Core.dll', 'System.Runtime.Serialization.dll', 'System.Xaml.dll']
WPF = ['WindowsBase.dll', 'PresentationCore.dll', 'PresentationFramework.dll']


def main():
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument('--out', default=L.path('build', 'launcher'))
    ap.add_argument('--self-test', metavar='ISO', help='run the launcher self-test afterwards (with this disc image; "-" for none)')
    a = ap.parse_args()
    L.start('build_launcher')
    if os.name != 'nt':
        L.fail('the launcher is a Windows program')
    fw = os.path.join(os.environ.get('WINDIR', r'C:\Windows'), 'Microsoft.NET', 'Framework64', 'v4.0.30319')
    csc = os.path.join(fw, 'csc.exe')
    if not os.path.isfile(csc):
        L.fail('.NET Framework 4 C# compiler not found: %s' % csc)
    src = L.path('launcher')
    os.makedirs(a.out, exist_ok=True)
    exe = os.path.join(a.out, 'Tekken4Launcher.exe')
    cmd = [csc, '/nologo', '/target:winexe', '/platform:anycpu', '/optimize+', '/utf8output', '/codepage:65001', '/warnaserror+',
           '/out:' + exe, '/win32manifest:' + os.path.join(src, 'app.manifest'), '/win32icon:' + os.path.join(src, 't4.ico'),
           '/resource:%s,t4.ico' % os.path.join(src, 't4.ico')]
    cmd += ['/r:' + os.path.join(fw, r) for r in REFS] + ['/r:' + os.path.join(fw, 'WPF', r) for r in WPF]
    cmd += [os.path.join(src, s) for s in SOURCES]
    L.run(cmd)
    L.log('launcher built: %s (%d bytes) sha256 %s' % (exe, os.path.getsize(exe), L.sha256_file(exe)))
    if a.self_test:
        data = os.path.join(a.out, 'selftest data [ñ] (x)')
        result = os.path.join(a.out, 'selftest.txt')
        env = dict(os.environ, T4_LAUNCHER_DATA=data)
        args = [exe, '--self-test', result] + ([a.self_test] if a.self_test != '-' else [])
        rc = subprocess.run(args, env=env).returncode
        for line in open(result, encoding='utf-8'):
            L.log('self-test: ' + line.rstrip())
        if rc != 0:
            L.fail('launcher self-test failed')
    return 0


if __name__ == '__main__':
    sys.exit(main())
