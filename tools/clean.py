#!/usr/bin/env python3
# SPDX-License-Identifier: Apache-2.0
# Copyright (c) 2026 Tekken 4 Native Recomp contributors
"""Remove regenerable outputs of the tools, and nothing else.

Default: build/ and generated/. --cache adds cache/ (the extracted ELF, re-extracted by disc.py),
--deps adds deps/ (re-fetched by fetch_deps.py), --logs adds logs/. The disc image, docs, reports,
games/, tools/ and irongs/ are never touched: only the fixed names below, inside the repository."""
import argparse, os, shutil, stat, sys
import t4lib as L

DEFAULT = ['build', 'generated']


def rm_tree(p):
    def onerror(func, path, _):
        os.chmod(path, stat.S_IWRITE)
        func(path)
    shutil.rmtree(p, onerror=onerror)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--cache', action='store_true')
    ap.add_argument('--deps', action='store_true')
    ap.add_argument('--logs', action='store_true')
    ap.add_argument('--dry-run', action='store_true')
    a = ap.parse_args()
    names = DEFAULT + (['cache'] if a.cache else []) + (['deps'] if a.deps else []) + (['logs'] if a.logs else [])
    L.start('clean')
    freed = 0
    for n in names:
        p = L.path(n)
        if os.path.dirname(os.path.abspath(p)) != os.path.abspath(L.ROOT) or not os.path.isdir(p):
            continue
        size = L.dir_size(p)
        L.log('%s %s (%d bytes)' % ('would remove' if a.dry_run else 'remove', p, size))
        if not a.dry_run:
            if n == 'logs':
                L._log.close()
                L._log = None
            rm_tree(p)
            freed += size
    print('clean: %d bytes freed' % freed)
    if L._log:
        L.log('clean OK, %d bytes freed' % freed)


if __name__ == '__main__':
    sys.exit(main())
