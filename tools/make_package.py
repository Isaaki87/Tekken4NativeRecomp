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
LEEME.txt/README.txt folder (default kits/v010).
--crt DIR copies the Microsoft Visual C++ runtime DLLs the engine imports (msvcp140, msvcp140_atomic_wait,
vcruntime140, vcruntime140_1) from the Visual Studio redist folder next to the engine (app-local deployment, as
the Visual Studio licence's Distributable Code allows), so the package runs without the VC++ Redistributable. Private
packages only: a public one leaves them out and the launcher asks for Microsoft's installer."""
import argparse, hashlib, json, os, shutil, sys, zipfile
import t4lib as L

FORBIDDEN_EXT = {'.iso', '.bin', '.elf', '.irx', '.ps2', '.state', '.ppm', '.png', '.raw', '.cue', '.img', '.mc2'}
FORBIDDEN_NAMES = {'SCES_508.78', 'SYSTEM.CNF'}
CRT_DLLS = ('msvcp140.dll', 'msvcp140_atomic_wait.dll', 'vcruntime140.dll', 'vcruntime140_1.dll')
CRT_NOTE = ('engine/msvcp140.dll, msvcp140_atomic_wait.dll, vcruntime140.dll and vcruntime140_1.dll are the\n'
            'Microsoft Visual C++ runtime (Visual Studio 2022, %s), redistributed unmodified as Distributable Code\n'
            'under the Microsoft Visual Studio licence terms. Copyright (c) Microsoft Corporation.\n')


def sha(p):
    return L.sha256_file(p)


def main():
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument('--version', default='0.1.0')
    ap.add_argument('--engine', default=L.path('build', 'runtime', 't4native.exe'))
    ap.add_argument('--launcher', default=L.path('build', 'launcher', 'Tekken4Launcher.exe'))
    ap.add_argument('--texts', default=L.path('kits', 'v010'))
    ap.add_argument('--crt', help='Microsoft.VC143.CRT folder to deploy app-local next to the engine')
    ap.add_argument('--dxc', help='dxcompiler.dll to deploy next to the engine (IronGS Core, Direct3D 12), with its licence')
    ap.add_argument('--updater', default=L.path('build', 'ironupdater'), help='folder of build_updater.py')
    ap.add_argument('--builder', help='with --public: folder of tools/make_builder.py, whose builder/ makes engine/t4native.exe from the user\'s disc')
    ap.add_argument('--rehearsal', action='store_true', help='the public package of the tests: same contents, name with --suffix, no official key needed. Never published')
    ap.add_argument('--portable', action='store_true', help='add portable.txt: the data stay in the package folder ("user")')
    ap.add_argument('--suffix', default='PRIVATE')
    ap.add_argument('--public', action='store_true',
                    help='release package: no suffix, PROVENANCE.md from --texts, without the VC++ runtime, .sha256 written next '
                         'to the zip. The engine has code translated from the game, so it stays out: --builder is required')
    ap.add_argument('--no-updates', action='store_true', help='with --public: accept an updater without the official key. The launcher then never looks for updates')
    ap.add_argument('--tag', help='source tag the engine and launcher were built from (recorded in the manifest)')
    a = ap.parse_args()
    L.start('make_package')
    a.public = a.public or a.rehearsal
    if a.public and a.crt:
        L.fail('--public without --crt: the player installs the VC++ runtime with Microsoft\'s installer (the launcher asks for it)')
    if a.public and not (a.builder and os.path.isfile(os.path.join(a.builder, 'builder-build.json'))):
        L.fail('--public needs --builder: engine/t4native.exe carries code translated from the game and is never distributed')
    if a.public:
        with open(os.path.join(a.builder, 'builder-build.json'), encoding='ascii') as f:
            made = json.load(f)
        if made['ironbuilder'] != sha(os.path.join(a.builder, 'builder', 'IronBuilder.exe')) or made['lab'] and not a.rehearsal:
            L.fail('IronBuilder.exe is a build of the tests or has changed: run make_builder.py')
        with open(os.path.join(a.builder, 'audit.json'), encoding='ascii') as f:
            if not json.load(f)['clean']:
                L.fail('the audit of the builder folder found contents of the game')
        a.builder = os.path.join(a.builder, 'builder')
    with open(os.path.join(a.updater, 'updater-build.json'), encoding='ascii') as f:
        updater = json.load(f)
    updater_exe = os.path.abspath(os.path.join(a.updater, 'IronUpdater.exe'))
    if updater['lab'] and not a.rehearsal or updater['sha256'] != sha(updater_exe):
        L.fail('IronUpdater.exe is a build of the tests or has changed: run build_updater.py')
    if a.public and not a.rehearsal and not updater['keys'] and not a.no_updates:
        L.fail('IronUpdater.exe has no official key (ironupdater/product.json): the package could never update itself (--no-updates to accept it)')
    name = 'Tekken4NativeRecomp-v%s-win64' % a.version + ('' if a.public and not a.rehearsal else '-' + a.suffix)
    out_root = L.path('build', 'package')
    dst = os.path.join(out_root, name)
    if os.path.isdir(dst):
        shutil.rmtree(dst)
    os.makedirs(os.path.join(dst, 'engine'))
    os.makedirs(os.path.join(dst, 'licencias'))
    files = {
        'Tekken4Launcher.exe': os.path.abspath(a.launcher),
        'IronUpdater.exe': updater_exe,
        'recomplauncher.json': L.path('recomplauncher.json'),
        'engine/t4native.exe': os.path.abspath(a.engine),
        'licencias/LICENSE-Tekken4NativeRecomp-Apache-2.0.txt': L.path('LICENSE'),
        'licencias/NOTICE.txt': L.path('NOTICE'),
        'licencias/IronGS-LICENSE.txt': L.path('irongs', 'LICENSE'),
        'licencias/IronGS-NOTICE.txt': L.path('irongs', 'NOTICE'),
        'licencias/ps2-web-recomp-LICENSE-MIT.txt': L.path('deps', 'ps2-web-recomp', 'LICENSE'),
        'licencias/ps2-web-recomp-ipu-NOTICE-BSD-2-Clause.txt': L.path('deps', 'ps2-web-recomp', 'runtime', 'src', 'ipu', 'NOTICE'),
        'licencias/Engine-THIRD-PARTY.txt': L.path('licenses', 'Engine-THIRD-PARTY.txt'),
        'licencias/SDL3-LICENSE-Zlib.txt': L.path('deps', 'SDL3', 'LICENSE.txt'),
        'licencias/Vulkan-Headers-LICENSE.md': L.path('deps', 'Vulkan-Headers', 'LICENSE.md'),
        'LEEME.txt': os.path.join(a.texts, 'LEEME.txt'),
        'README.txt': os.path.join(a.texts, 'README.txt'),
    }
    if a.public:
        files['PROVENANCE.md'] = os.path.join(a.texts, 'PROVENANCE.md')
    files['licencias/IronUpdater-LICENSE-MIT.txt'] = L.path('ironupdater', 'LICENSE.txt')
    if a.crt:
        for dll in CRT_DLLS:
            files['engine/' + dll] = os.path.join(a.crt, dll)
    if a.dxc:
        files['engine/dxcompiler.dll'] = os.path.abspath(a.dxc)
        files['licencias/DirectXShaderCompiler-LICENSE.txt'] = L.path('licenses', 'DirectXShaderCompiler.txt')
    if a.public:
        del files['engine/t4native.exe']
        for root, _, fs in os.walk(a.builder):
            for f in fs:
                p = os.path.join(root, f)
                files['builder/' + os.path.relpath(p, a.builder).replace(os.sep, '/')] = p
    for rel, src in files.items():
        os.makedirs(os.path.dirname(os.path.join(dst, rel)), exist_ok=True)
        if not os.path.isfile(src):
            L.fail('missing: %s' % src)
        shutil.copyfile(src, os.path.join(dst, rel.replace('/', os.sep)))
    # The launcher only starts the engine folder it was built for (engine-catalog.json next to it, written by
    # build_launcher.py --engine --crt): the package must hold exactly those files.
    cat_path = os.path.join(os.path.dirname(os.path.abspath(a.launcher)), 'engine-catalog.json')
    if not os.path.isfile(cat_path):
        L.fail('no engine-catalog.json next to the launcher: build it with build_launcher.py --engine --crt')
    with open(cat_path, encoding='ascii') as f:
        catalog = json.load(f)
    engine_dir = os.path.join(dst, 'engine')
    present = {n: sha(os.path.join(engine_dir, n)) for n in os.listdir(engine_dir) if n == 't4native.exe' or n.lower().endswith('.dll')}
    if a.public:
        present['t4native.exe'] = made['engine']  # what IronBuilder makes and accepts
    if present != catalog:
        L.fail('the launcher engine catalog does not match the packaged engine folder: catalog %s, package %s'
               % (sorted((k, v[:12]) for k, v in catalog.items()), sorted((k, v[:12]) for k, v in present.items())))
    L.log('engine catalog of the launcher matches the packaged engine folder (%d files)' % len(catalog))
    manifest = {'name': name, 'version': a.version, 'private': not a.public,
                'note': ('Release package. engine/t4native.exe is not here: builder/ makes it on the user\'s computer from the '
                         'user\'s own disc. No game code or data is included.') if a.public else
                        'Private validation package: the engine contains translated game code. Do not distribute.',
                'source_revision': L.git_rev(L.path('.')), 'files': {}}
    if a.tag:
        manifest['source_tag'] = a.tag
    if a.rehearsal:
        manifest['note'] = 'Rehearsal of the public package. Not a release.'
    if a.crt:
        ver = os.path.basename(os.path.dirname(os.path.dirname(os.path.abspath(a.crt))))
        with open(os.path.join(dst, 'licencias', 'Microsoft-VC-Runtime-NOTICE.txt'), 'w', encoding='utf-8', newline='\n') as f:
            f.write(CRT_NOTE % ver)
        manifest['vc_runtime'] = ver
    for root, _, fs in os.walk(dst):
        for f in fs:
            p = os.path.join(root, f)
            rel = os.path.relpath(p, dst).replace(os.sep, '/')
            if os.path.splitext(f)[1].lower() in FORBIDDEN_EXT or f in FORBIDDEN_NAMES:
                L.fail('forbidden file in package: %s' % rel)
            manifest['files'][rel] = {'size': os.path.getsize(p), 'sha256': sha(p)}
    with open(os.path.join(dst, 'manifest.json'), 'w', encoding='utf-8', newline='\n') as f:
        json.dump(manifest, f, indent=2, ensure_ascii=False)
    if a.portable:  # not in the manifest: the player may delete it
        with open(os.path.join(dst, 'portable.txt'), 'w', encoding='utf-8', newline='\r\n') as f:
            f.write('Los datos (ajustes, tarjeta, copias y registros) se guardan en la carpeta "user", junto al launcher.\n'
                    'Data (settings, memory card, copies and logs) stay in the "user" folder, next to the launcher.\n')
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
    zsha = sha(zpath)
    if a.public:
        with open(zpath + '.sha256', 'w', encoding='ascii', newline='\n') as f:
            f.write('%s  %s\n' % (zsha, name + '.zip'))
    L.log('package: %s (%d bytes) sha256 %s' % (zpath, os.path.getsize(zpath), zsha))
    return 0


if __name__ == '__main__':
    sys.exit(main())
