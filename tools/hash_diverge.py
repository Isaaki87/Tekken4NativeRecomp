#!/usr/bin/env python3
# SPDX-License-Identifier: Apache-2.0
# Copyright (c) 2026 Tekken 4 Native Recomp contributors
"""F5.1: compare the per-frame exact hashes of several t4native runs (T4_HASHES files).

  hash_diverge.py RUN1.txt RUN2.txt [RUN3.txt ...]

Prints, per column (picture, GS memory), the number of frames compared, the frames where the runs
disagree, the first one, and the divergent frames grouped in ranges. Exit 0 when every column agrees."""
import sys


def load(path):
    rows = {}
    with open(path, encoding='utf-8') as f:
        head = f.readline().split()
        for line in f:
            p = line.split()
            if len(p) >= 4:
                rows[int(p[0])] = p[1:]
    return head, rows


def ranges(frames):
    out, start, prev = [], None, None
    for n in frames:
        if start is None:
            start = prev = n
        elif n == prev + 1:
            prev = n
        else:
            out.append((start, prev))
            start = prev = n
    if start is not None:
        out.append((start, prev))
    return ', '.join('%d' % a if a == b else '%d-%d' % (a, b) for a, b in out)


def main():
    runs = [load(p) for p in sys.argv[1:]]
    head = runs[0][0]
    common = sorted(set.intersection(*(set(r[1]) for r in runs)))
    bad_any = False
    for col in range(3, len(head)):
        diff = [n for n in common if len({r[1][n][col - 1] for r in runs}) > 1]
        size = [n for n in common if len({tuple(r[1][n][:2]) for r in runs}) > 1]
        bad_any |= bool(diff)
        print('%s: %d frames, %d divergent, first %s' % (head[col], len(common), len(diff), diff[0] if diff else '-'))
        if diff:
            print('  divergent frames: %s' % ranges(diff))
        if size:
            print('  size differs on: %s' % ranges(size))
    return 1 if bad_any else 0


if __name__ == '__main__':
    sys.exit(main())
