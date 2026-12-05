#!/usr/bin/env python3
# SPDX-License-Identifier: Apache-2.0
# Copyright (c) 2026 Tekken 4 Native Recomp contributors
"""Configure, build and test IronGS (irongs/) with the pinned toolchain and dependencies.

Uses deps/Vulkan-Headers (Khronos) and the pinned glslang (hash checked by IronGS' own pin).
Build tree: build/irongs (ignored by Git). --no-test skips CTest; --scalar adds IRONGS_NO_SIMD."""
import argparse, os, sys
import t4lib as L
from fetch_deps import host_platform


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--build-dir', default=L.path('build', 'irongs'))
    ap.add_argument('--config', default='Release')
    ap.add_argument('--scalar', action='store_true', help='compile with IRONGS_NO_SIMD (portable scalar paths)')
    ap.add_argument('--no-test', action='store_true')
    ap.add_argument('--target', action='append', help='build only these targets')
    ap.add_argument('--ctest-args', default='')
    a = ap.parse_args()
    L.start('build_irongs')
    plat = host_platform()
    lock = L.load_json('deps.lock.json')
    tc = L.load_json('toolchain.lock.json').get(plat, {})
    gl = next((x for x in lock['archives'] if x['name'] == 'glslang' and x['platform'] == plat), None)
    if not gl:
        L.fail('no glslang archive pinned for %s' % plat)
    glslang = L.path(gl['dest'], gl['tool'])
    headers = L.path('deps', 'Vulkan-Headers', 'include')
    for p in (glslang, os.path.join(headers, 'vulkan', 'vulkan.h'), L.path('irongs', 'CMakeLists.txt')):
        if not os.path.exists(p):
            L.fail('missing %s (run tools/fetch_deps.py and init the irongs submodule)' % p)
    cxx = L.which('clang++') or tc.get('clang', {}).get('hint')
    if not cxx or not os.path.isfile(cxx):
        L.fail('clang++ not found')
    cmd = ['cmake', '-S', L.path('irongs'), '-B', a.build_dir, '-G', 'Ninja',
           '-DCMAKE_BUILD_TYPE=' + a.config, '-DCMAKE_CXX_COMPILER=' + cxx.replace(os.sep, '/'),
           '-DIRONGS_VULKAN_HEADERS_DIR=' + headers.replace(os.sep, '/'),
           '-DCOREGS_GLSLANG=' + glslang.replace(os.sep, '/')]
    rc = os.path.join(os.path.dirname(cxx), 'llvm-rc.exe')
    if os.name == 'nt' and os.path.isfile(rc):
        cmd.append('-DCMAKE_RC_COMPILER=' + rc.replace(os.sep, '/'))
    if gl.get('tool_sha256'):
        cmd.append('-DCOREGS_GLSLANG_SHA256=' + gl['tool_sha256'])
    else:
        L.log('WARNING: no tool_sha256 for %s glslang; IronGS pin disabled' % plat)
        cmd.append('-DCOREGS_GLSLANG_PIN=OFF')
    if a.scalar:
        cmd.append('-DCMAKE_CXX_FLAGS=-DIRONGS_NO_SIMD=1')
    L.run(cmd)
    L.run(['cmake', '--build', a.build_dir, '--parallel'] + sum((['--target', t] for t in a.target or []), []))
    if not a.no_test:
        rc, _ = L.run(['ctest', '--test-dir', a.build_dir, '--output-on-failure'] + a.ctest_args.split(), check=False)
        if rc != 0:
            L.fail('CTest failed (exit %d)' % rc, rc)
    L.log('build_irongs OK (%s, %s%s)' % (plat, a.config, ', scalar' if a.scalar else ''))


if __name__ == '__main__':
    sys.exit(main())
