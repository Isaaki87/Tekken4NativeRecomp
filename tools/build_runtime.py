#!/usr/bin/env python3
# SPDX-License-Identifier: Apache-2.0
# Copyright (c) 2026 Tekken 4 Native Recomp contributors
"""Build the native executables: the pinned ps2-web-recomp runtime + the translated game.

Input: generated/tekken4 (tools/gen_recomp.py; checked against games/tekken4/generated.lock.json).
Output (ignored by Git: they contain the game's translated code and are never versioned or published),
from one CMake tree (native/CMakeLists.txt), so the game is compiled once for both:
  build/runtime/ps2run(.exe)    headless diagnostic executable, runtime software GS (F3/F4 references)
  build/runtime/t4native(.exe)  native host (F5): SDL3 window and input, IronGS (Vulkan) or software GS
No WebGPU (the wgpu library is never fetched). --target ps2run builds only the diagnostic executable."""
import argparse, os, sys
import t4lib as L


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--build-dir', default=L.path('build', 'runtime'))
    ap.add_argument('--config', default='Release')
    ap.add_argument('--target', action='append', help='ps2run and/or t4native (default: both)')
    a = ap.parse_args()
    L.start('build_runtime')
    tc = L.load_json('toolchain.lock.json')
    dep = next(x for x in L.load_json('deps.lock.json')['git'] if x['name'] == 'ps2-web-recomp')
    src = L.path(dep['dest'])
    if L.git_rev(src) != dep['commit']:
        L.fail('ps2-web-recomp is not at the pinned commit (run tools/fetch_deps.py)')
    from fetch_deps import apply_patches
    apply_patches(dep)  # the pin plus exactly the project's pinned patches (deps.lock.json), nothing else
    if os.path.isdir(os.path.join(src, 'third_party', 'wgpu-native')):
        L.fail('third_party/wgpu-native present: WebGPU is not a dependency of this project')
    gen = L.path('generated', 'tekken4')
    lock = L.load_json('games/tekken4/generated.lock.json')
    h, n = L.tree_hash(gen) if os.path.isdir(gen) else (None, 0)
    if h != lock['tree_sha256']:
        L.fail('generated/tekken4 missing or not the locked translation (run tools/gen_recomp.py)')
    L.log('generated tree %s (%d files) matches the lock' % (h, n))
    # F7.1: VU1 AOT programs (tools/vu_aot.py), linked when present and locked; registered only with T4_VU1_AOT=1
    vu1 = L.path('generated', 'vu1')
    vlock = L.load_json('games/tekken4/vu1_aot.lock.json')
    vh = L.tree_hash(vu1)[0] if os.path.isdir(vu1) else None
    if vh is None:
        vu1 = None
        L.log('generated/vu1 absent: VU1 interpreter only (run tools/vu_aot.py to link the AOT programs)')
    elif vh != vlock['tree_sha256']:
        L.fail('generated/vu1 is not the locked VU1 translation (run tools/vu_aot.py)')
    else:
        L.log('generated/vu1 %s matches the lock: AOT programs linked (off unless T4_VU1_AOT=1)' % vh)
    from fetch_deps import host_platform
    cxx = L.which('clang++') or tc.get(host_platform(), {}).get('clang', {}).get('hint')
    if not cxx or not os.path.isfile(cxx):
        L.fail('clang++ not found')
    from fetch_deps import host_platform as _hp
    gl = next((x for x in L.load_json('deps.lock.json')['archives'] if x['name'] == 'glslang' and x['platform'] == _hp()), None)
    if not gl or not os.path.isdir(L.path('deps', 'SDL3')) or not os.path.isfile(L.path('irongs', 'CMakeLists.txt')):
        L.fail('missing glslang, deps/SDL3 or the irongs submodule (run tools/fetch_deps.py, git submodule update --init)')
    cache = os.path.join(a.build_dir, 'CMakeCache.txt')
    if os.path.isfile(cache) and 'CMAKE_HOME_DIRECTORY:INTERNAL=%s' % L.path('native').replace(os.sep, '/') not in open(cache, encoding='utf-8', errors='replace').read():
        L.fail('%s was configured from another source tree (F3/F4 layout); remove it deliberately' % a.build_dir)
    cc = os.path.join(os.path.dirname(cxx), 'clang' + ('.exe' if os.name == 'nt' else ''))
    cmd = ['cmake', '-S', L.path('native'), '-B', a.build_dir, '-G', 'Ninja', '-DCMAKE_BUILD_TYPE=' + a.config,
           '-DCMAKE_CXX_COMPILER=' + cxx.replace(os.sep, '/'), '-DCMAKE_C_COMPILER=' + cc.replace(os.sep, '/'),
           '-DPS2_GENERATED=' + gen.replace(os.sep, '/'),
           '-DT4_VU1_GENERATED=' + (vu1.replace(os.sep, '/') if vu1 else ''),
           '-DIRONGS_VULKAN_HEADERS_DIR=' + L.path('deps', 'Vulkan-Headers', 'include').replace(os.sep, '/'),
           '-DCOREGS_GLSLANG=' + L.path(gl['dest'], gl['tool']).replace(os.sep, '/')]
    if gl.get('tool_sha256'):
        cmd.append('-DCOREGS_GLSLANG_SHA256=' + gl['tool_sha256'])
    rc = os.path.join(os.path.dirname(cxx), 'llvm-rc.exe')
    if os.name == 'nt' and os.path.isfile(rc):
        cmd.append('-DCMAKE_RC_COMPILER=' + rc.replace(os.sep, '/'))
    L.run(cmd)
    targets = a.target or ['ps2run', 't4native']
    _, out = L.run(['cmake', '--build', a.build_dir, '--parallel'] + sum((['--target', t] for t in targets), []), capture=True)
    warnings = sum(1 for l in out.splitlines() if 'warning:' in l)
    exe = os.path.join(a.build_dir, 'ps2run' + ('.exe' if os.name == 'nt' else ''))
    if not os.path.isfile(exe):
        L.fail('ps2run was not linked')
    objs = sum(1 for dp, dn, fn in os.walk(a.build_dir) for f in fn
               if f.endswith(('.obj', '.o')) and 'ps2game.dir' in dp)
    L.log('ps2run linked: %s (%d bytes), %d translated objects, %d compiler warnings'
          % (exe, os.path.getsize(exe), objs, warnings))
    if 't4native' in targets:
        nat = os.path.join(a.build_dir, 't4native' + ('.exe' if os.name == 'nt' else ''))
        if not os.path.isfile(nat):
            L.fail('t4native was not linked')
        L.log('t4native linked: %s (%d bytes)' % (nat, os.path.getsize(nat)))
    L.log('build_runtime OK')


if __name__ == '__main__':
    sys.exit(main())
