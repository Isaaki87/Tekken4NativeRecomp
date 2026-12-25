#!/usr/bin/env python3
# SPDX-License-Identifier: Apache-2.0
# Copyright (c) 2026 Tekken 4 Native Recomp contributors
"""Build the launcher (launcher/*.cs) for the .NET Framework 4.8 that ships with Windows: nothing downloaded.
Output: build/launcher/Tekken4Launcher.exe (icon launcher/t4.ico).

Compiler: the Roslyn csc of Visual Studio 2022 (Build Tools included) against the .NET Framework 4.8
reference assemblies, with /deterministic (the same sources give the same bytes); when either is missing,
the csc of the .NET Framework 4 in Windows (C# 5, not deterministic: a new timestamp and MVID each build).
The sources stay C# 5 (/langversion:5), so both compilers accept them.

Engine catalog: with --engine (and --crt for the Visual C++ runtime DLLs deployed next to it), the SHA-256 of
t4native.exe and of those DLLs goes into the launcher (resource engine-catalog.json, also written next to the
exe for make_package.py). The launcher then refuses to start an engine folder that differs. Without --engine
the catalog is empty and the launcher does not check (source builds).

  python tools/build_launcher.py [--out build/launcher] [--compiler auto|roslyn|framework]
                                 [--engine build/runtime/t4native.exe --crt <Microsoft.VC143.CRT>]
                                 [--verify-reproducible] [--self-test <iso>]"""
import argparse, glob, json, os, shutil, subprocess, sys
import t4lib as L

SOURCES = ['AssemblyInfo.cs', 'Core.cs', 'Generator.cs', 'Services.cs', 'Update.cs', 'Gamepad.cs', 'Lang.cs', 'UI.cs', 'Program.cs', 'SelfTest.cs', 'UiTest.cs',
           '../ironupdater/Core.cs', '../ironupdater/Texts.cs']
REFS = ['System.dll', 'System.Core.dll', 'System.Xml.dll', 'System.Runtime.Serialization.dll', 'System.Xaml.dll',
        'System.IO.Compression.dll', 'System.IO.Compression.FileSystem.dll']
WPF = ['WindowsBase.dll', 'PresentationCore.dll', 'PresentationFramework.dll', 'UIAutomationProvider.dll', 'UIAutomationTypes.dll']
CRT_DLLS = ('msvcp140.dll', 'msvcp140_atomic_wait.dll', 'vcruntime140.dll', 'vcruntime140_1.dll')  # as make_package.py


def framework_dir():
    return os.path.join(os.environ.get('WINDIR', r'C:\Windows'), 'Microsoft.NET', 'Framework64', 'v4.0.30319')


def find_roslyn():
    """(csc.exe, reference assembly folder) or None."""
    refs = os.path.join(os.environ.get('ProgramFiles(x86)', r'C:\Program Files (x86)'),
                        'Reference Assemblies', 'Microsoft', 'Framework', '.NETFramework', 'v4.8')
    if not os.path.isfile(os.path.join(refs, 'mscorlib.dll')):
        return None
    found = []
    for base in (os.environ.get('ProgramFiles(x86)', r'C:\Program Files (x86)'), os.environ.get('ProgramFiles', r'C:\Program Files')):
        found += glob.glob(os.path.join(base, 'Microsoft Visual Studio', '2022', '*', 'MSBuild', 'Current', 'Bin', 'Roslyn', 'csc.exe'))
    return (sorted(found)[0], refs) if found else None


def write_catalog(path, engine, crt, dxc=None):
    """engine-catalog.json: file name -> SHA-256 of the engine folder of a package ({} without --engine)."""
    catalog = {}
    if engine:
        catalog['t4native.exe'] = L.sha256_file(engine)
        for dll in (CRT_DLLS if crt else ()):
            p = os.path.join(crt, dll)
            if not os.path.isfile(p):
                L.fail('runtime DLL not found: %s' % p)
            catalog[dll] = L.sha256_file(p)
        if dxc:
            catalog['dxcompiler.dll'] = L.sha256_file(dxc)
    with open(path, 'w', encoding='ascii', newline='\n') as f:
        f.write(json.dumps(catalog, indent=1, sort_keys=True) + '\n')
    return catalog


def compile_launcher(compiler, src, exe, catalog, product, lab=False):
    common = ['/nologo', '/target:winexe', '/platform:x64', '/optimize+', '/debug-', '/highentropyva+', '/utf8output',
              '/codepage:65001', '/warnaserror+', '/nowarn:1701,1702', '/out:' + exe, '/win32manifest:' + os.path.join(src, 'app.manifest'),
              '/win32icon:' + os.path.join(src, 't4.ico'), '/resource:%s,t4.ico' % os.path.join(src, 't4.ico'),
              '/resource:%s,engine-catalog.json' % catalog, '/resource:%s,product.json' % product] + (['/define:IRONUPDATER_TEST'] if lab else [])
    if compiler[0] == 'roslyn':
        csc, refs = compiler[1], compiler[2]
        cmd = [csc, '/noconfig', '/nostdlib+', '/deterministic+', '/langversion:5', '/pathmap:%s=launcher,%s=ironupdater' % (src, L.path('ironupdater'))] + common
        cmd += ['/r:' + os.path.join(refs, r) for r in ['mscorlib.dll'] + REFS + WPF]
    else:
        fw = compiler[1]
        cmd = [os.path.join(fw, 'csc.exe')] + common
        cmd += ['/r:' + os.path.join(fw, r) for r in REFS] + ['/r:' + os.path.join(fw, 'WPF', r) for r in WPF]
    cmd += [os.path.normpath(os.path.join(L.path('launcher') if s.startswith('..') else src, s)) for s in SOURCES]
    L.run(cmd)


def main():
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument('--out', default=L.path('build', 'launcher'))
    ap.add_argument('--compiler', choices=['auto', 'roslyn', 'framework'], default='auto')
    ap.add_argument('--engine', help='t4native.exe that the packaged launcher will accept (engine catalog)')
    ap.add_argument('--crt', help='Microsoft.VC143.CRT folder whose DLLs are deployed next to the engine')
    ap.add_argument('--dxc', help='dxcompiler.dll deployed next to the engine (Direct3D 12: IronGS compiles its shaders with it)')
    ap.add_argument('--product', default=L.path('ironupdater', 'product.json'), help='identity and keys for the updates')
    ap.add_argument('--lab', action='store_true', help='tests of the updates: a local server is accepted. Never for a package')
    ap.add_argument('--src', default=L.path('launcher'), help='sources of the launcher (tests: a copy with another version)')
    ap.add_argument('--verify-reproducible', action='store_true', help='build a second time and require identical bytes (Roslyn only)')
    ap.add_argument('--self-test', metavar='ISO', help='run the launcher self-test afterwards (with this disc image; "-" for none)')
    a = ap.parse_args()
    L.start('build_launcher')
    if os.name != 'nt':
        L.fail('the launcher is a Windows program')
    roslyn = find_roslyn() if a.compiler != 'framework' else None
    if roslyn:
        compiler = ('roslyn', roslyn[0], roslyn[1])
        L.log('compiler: Roslyn %s, references %s (deterministic)' % (roslyn[0], roslyn[1]))
    elif a.compiler == 'roslyn':
        L.fail('Roslyn csc (Visual Studio 2022) or the .NET Framework 4.8 reference assemblies not found')
    else:
        fw = framework_dir()
        if not os.path.isfile(os.path.join(fw, 'csc.exe')):
            L.fail('.NET Framework 4 C# compiler not found: %s' % os.path.join(fw, 'csc.exe'))
        compiler = ('framework', fw)
        L.log('compiler: .NET Framework csc %s (not deterministic)' % os.path.join(fw, 'csc.exe'))
    src = os.path.abspath(a.src)
    product = os.path.abspath(a.product)
    os.makedirs(a.out, exist_ok=True)
    exe = os.path.join(a.out, 'Tekken4Launcher.exe')
    if a.crt and not a.engine:
        L.fail('--crt needs --engine')
    catalog_path = os.path.join(a.out, 'engine-catalog.json')
    catalog = write_catalog(catalog_path, a.engine and os.path.abspath(a.engine), a.crt and os.path.abspath(a.crt), a.dxc)
    L.log('engine catalog: ' + (', '.join('%s %s' % (k, v[:16]) for k, v in sorted(catalog.items())) or 'empty (no check)'))
    compile_launcher(compiler, src, exe, catalog_path, product, a.lab)
    digest = L.sha256_file(exe)
    L.log('launcher built: %s (%d bytes) sha256 %s' % (exe, os.path.getsize(exe), digest))
    if a.verify_reproducible:
        if compiler[0] != 'roslyn':
            L.fail('--verify-reproducible needs the Roslyn compiler')
        again_dir = os.path.join(a.out, 'repro-check')
        os.makedirs(again_dir, exist_ok=True)
        again = os.path.join(again_dir, 'Tekken4Launcher.exe')
        compile_launcher(compiler, src, again, catalog_path, product, a.lab)
        second = L.sha256_file(again)
        shutil.rmtree(again_dir)
        if second != digest:
            L.fail('second build differs: %s' % second)
        L.log('reproducible: a second build gives the same sha256')
    if a.self_test:
        data = os.path.join(a.out, 'selftest data [ñ] (x)')
        result = os.path.join(a.out, 'selftest.txt')
        env = dict(os.environ, T4_LAUNCHER_DATA=data)
        env.pop('RECOMPLAUNCHER_DATA', None)  # it would take precedence over the test folder
        args = [exe, '--self-test', result] + ([a.self_test] if a.self_test != '-' else [])
        rc = subprocess.run(args, env=env).returncode
        for line in open(result, encoding='utf-8'):
            L.log('self-test: ' + line.rstrip())
        if rc != 0:
            L.fail('launcher self-test failed')
    return 0


if __name__ == '__main__':
    sys.exit(main())
