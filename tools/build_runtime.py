#!/usr/bin/env python3
# SPDX-License-Identifier: Apache-2.0
# Copyright (c) 2026 Tekken 4 Native Recomp contributors
"""Build the native diagnostic executable: the pinned ps2-web-recomp runtime + the translated game.

Input: generated/tekken4 (tools/gen_recomp.py; checked against games/tekken4/generated.lock.json).
Output: build/runtime/ps2run(.exe) (ignored by Git: it contains the game's translated code and is
never versioned or published). Headless: no WebGPU (the wgpu library is never fetched), no SDL.
The GS of this executable is the runtime's software rasteriser, used only for diagnosis; the
target renderer is IronGS (Vulkan)."""
import argparse, os, sys
import t4lib as L


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--build-dir', default=L.path('build', 'runtime'))
    ap.add_argument('--config', default='Release')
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
    from fetch_deps import host_platform
    cxx = L.which('clang++') or tc.get(host_platform(), {}).get('clang', {}).get('hint')
    if not cxx or not os.path.isfile(cxx):
        L.fail('clang++ not found')
    cmd = ['cmake', '-S', src, '-B', a.build_dir, '-G', 'Ninja', '-DCMAKE_BUILD_TYPE=' + a.config,
           '-DCMAKE_CXX_COMPILER=' + cxx.replace(os.sep, '/'), '-DPS2_GENERATED=' + gen.replace(os.sep, '/')]
    rc = os.path.join(os.path.dirname(cxx), 'llvm-rc.exe')
    if os.name == 'nt' and os.path.isfile(rc):
        cmd.append('-DCMAKE_RC_COMPILER=' + rc.replace(os.sep, '/'))
    L.run(cmd)
    _, out = L.run(['cmake', '--build', a.build_dir, '--parallel', '--target', 'ps2run'], capture=True)
    warnings = sum(1 for l in out.splitlines() if 'warning:' in l)
    exe = os.path.join(a.build_dir, 'ps2run' + ('.exe' if os.name == 'nt' else ''))
    if not os.path.isfile(exe):
        L.fail('ps2run was not linked')
    objs = sum(1 for dp, dn, fn in os.walk(a.build_dir) for f in fn
               if f.endswith(('.obj', '.o')) and 'ps2game.dir' in dp)
    L.log('ps2run linked: %s (%d bytes), %d translated objects, %d compiler warnings'
          % (exe, os.path.getsize(exe), objs, warnings))
    L.log('build_runtime OK')


if __name__ == '__main__':
    sys.exit(main())
