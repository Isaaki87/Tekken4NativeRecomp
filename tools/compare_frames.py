#!/usr/bin/env python3
# SPDX-License-Identifier: Apache-2.0
# Copyright (c) 2026 Tekken 4 Native Recomp contributors
"""Functional comparison of two sets of frame dumps (PPM), e.g. software GS against IronGS.

  compare_frames.py DIR_A DIR_B [--json out.json] [--diff-dir DIR]

Exact hashes are not expected across renderers. For each frame both sets have, it reports the sizes,
the mean absolute difference per channel (0-255), PSNR, the share of pixels differing by more than 24,
and whether either picture is black. A frame is FUNCTIONAL when the sizes match and the mean absolute
difference is under 8 with less than 10 % strongly differing pixels; the verdict is a guide for the
human review of the pictures, not a certification on its own. --diff-dir writes side-by-side PNGs
(game output: build/ only, never versioned)."""
import argparse, json, math, os, sys

import numpy as np
from PIL import Image


def load(p):
    return np.asarray(Image.open(p).convert('RGB'), dtype=np.int16)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('a')
    ap.add_argument('b')
    ap.add_argument('--json')
    ap.add_argument('--diff-dir')
    a = ap.parse_args()
    names = sorted(set(n for n in os.listdir(a.a) if n.endswith('.ppm')) & set(n for n in os.listdir(a.b) if n.endswith('.ppm')))
    rows = []
    for n in names:
        x, y = load(os.path.join(a.a, n)), load(os.path.join(a.b, n))
        r = {'frame': n, 'size_a': list(x.shape[1::-1]), 'size_b': list(y.shape[1::-1]),
             'black_a': bool(x.max() < 8), 'black_b': bool(y.max() < 8)}
        if x.shape == y.shape:
            d = np.abs(x - y)
            mse = float((d.astype(np.float64) ** 2).mean())
            r.update(mad=round(float(d.mean()), 3), psnr=round(10 * math.log10(255 ** 2 / mse), 2) if mse else None,
                     strong=round(float((d.max(axis=2) > 24).mean()), 4))
            r['functional'] = r['mad'] < 8 and r['strong'] < 0.10 and r['black_a'] == r['black_b']
        else:
            r['functional'] = False
        rows.append(r)
        if a.diff_dir:
            os.makedirs(a.diff_dir, exist_ok=True)
            h = max(x.shape[0], y.shape[0])
            canvas = np.zeros((h, x.shape[1] + y.shape[1], 3), dtype=np.uint8)
            canvas[:x.shape[0], :x.shape[1]] = x
            canvas[:y.shape[0], x.shape[1]:] = y
            Image.fromarray(canvas).save(os.path.join(a.diff_dir, n[:-4] + '.png'))
        print('%s %sx%s vs %sx%s mad %s psnr %s strong %s %s' % (n, *r['size_a'], *r['size_b'], r.get('mad'), r.get('psnr'),
                                                                 r.get('strong'), 'FUNCTIONAL' if r['functional'] else 'REVIEW'))
    ok = sum(r['functional'] for r in rows)
    print('%d frames compared, %d functional, %d to review' % (len(rows), ok, len(rows) - ok))
    if a.json:
        with open(a.json, 'w', encoding='utf-8', newline='\n') as f:
            json.dump({'a': a.a, 'b': a.b, 'frames': rows, 'functional': ok, 'compared': len(rows)}, f, indent=2)
    return 0


if __name__ == '__main__':
    sys.exit(main())
