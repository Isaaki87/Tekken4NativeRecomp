#!/usr/bin/env python3
# SPDX-License-Identifier: Apache-2.0
# Copyright (c) 2026 Tekken 4 Native Recomp contributors
"""Check the toolchain against toolchain.lock.json and record what was found.

Exit code 0: every required tool found ('require' versions match, 'min' satisfied).
It installs nothing: a missing tool is reported with the pinned version to install."""
import os, re, subprocess, sys
import t4lib as L
from fetch_deps import host_platform


def ver_tuple(v):
    return tuple(int(x) for x in re.findall(r'\d+', v)[:3])


def find_clang(hint):
    for c in (L.which('clang++'), hint):
        if c and os.path.isfile(c):
            return c
    return None


def probe(cmd):
    try:
        r = subprocess.run(cmd, capture_output=True, text=True)
        out = (r.stdout or r.stderr).strip()
        m = re.search(r'(\d+\.\d+(?:\.\d+)?)', out)
        return m.group(1) if m else None, out.splitlines()[0] if out else ''
    except OSError:
        return None, 'not found'


def main():
    L.start('bootstrap')
    plat = host_platform()
    spec = L.load_json('toolchain.lock.json').get(plat)
    if not spec:
        L.fail('platform %s has no toolchain entry' % plat)
    ok = True
    for name, s in spec.items():
        if 'probe' not in s and name not in ('python',):
            L.log('%-14s %s' % (name, s.get('certified', s.get('note', ''))))
            continue
        if name == 'python':
            v, line = '%d.%d.%d' % sys.version_info[:3], sys.version
        elif name == 'clang':
            exe = find_clang(s.get('hint'))
            v, line = probe([exe, '--version']) if exe else (None, 'not found')
        else:
            v, line = probe(s['probe'])
        good = v is not None and (('require' in s and v == s['require']) or
                                  ('min' in s and ver_tuple(v) >= ver_tuple(s['min'])))
        L.log('%-14s %-8s %s  [%s]' % (name, v, 'OK' if good else 'MISMATCH', line[:90]))
        ok &= good
    if not ok:
        L.fail('toolchain does not match toolchain.lock.json')
    L.log('bootstrap OK (%s)' % plat)


if __name__ == '__main__':
    sys.exit(main())
