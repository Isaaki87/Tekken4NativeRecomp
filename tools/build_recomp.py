#!/usr/bin/env python3
# SPDX-License-Identifier: Apache-2.0
# Copyright (c) 2026 Tekken 4 Native Recomp contributors
"""Build the static recompiler tools (eerecomp, vurecomp) of the pinned ps2-web-recomp.

Source: deps/ps2-web-recomp (deps.lock.json, verified by fetch_deps.py). Build tree: build/recomp.
The tools read only the extracted boot executable; they never touch the disc image."""
import argparse, os, sys
import t4lib as L
from fetch_deps import host_platform


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--build-dir', default=L.path('build', 'recomp'))
    a = ap.parse_args()
    L.start('build_recomp')
    plat = host_platform()
    tc = L.load_json('toolchain.lock.json').get(plat, {})
    dep = next(x for x in L.load_json('deps.lock.json')['git'] if x['name'] == 'ps2-web-recomp')
    src = L.path(dep['dest'])
    rev = L.git_rev(src)
    if rev != dep['commit']:
        L.fail('ps2-web-recomp is at %s, lock wants %s (run tools/fetch_deps.py)' % (rev, dep['commit']))
    cxx = L.which('clang++') or tc.get('clang', {}).get('hint')
    if not cxx or not os.path.isfile(cxx):
        L.fail('clang++ not found')
    cmd = ['cmake', '-S', src, '-B', a.build_dir, '-G', 'Ninja', '-DCMAKE_BUILD_TYPE=Release',
           '-DCMAKE_CXX_COMPILER=' + cxx.replace(os.sep, '/')]
    rc = os.path.join(os.path.dirname(cxx), 'llvm-rc.exe')
    if os.name == 'nt' and os.path.isfile(rc):
        cmd.append('-DCMAKE_RC_COMPILER=' + rc.replace(os.sep, '/'))
    L.run(cmd)
    L.run(['cmake', '--build', a.build_dir, '--parallel', '--target', 'eerecomp', '--target', 'vurecomp'])
    exe = '.exe' if os.name == 'nt' else ''
    for t in ('eerecomp', 'vurecomp'):
        p = os.path.join(a.build_dir, t + exe)
        if not os.path.isfile(p):
            L.fail('missing %s' % p)
        L.log('%s sha256 %s' % (t, L.sha256_file(p)))
    L.log('build_recomp OK (ps2-web-recomp %s)' % rev)


if __name__ == '__main__':
    sys.exit(main())
