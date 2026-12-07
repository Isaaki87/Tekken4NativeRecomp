#!/usr/bin/env python3
# SPDX-License-Identifier: Apache-2.0
# Copyright (c) 2026 Tekken 4 Native Recomp contributors
"""Draw the project icon (launcher/t4.ico) from geometric shapes only: no font, no image and nothing from the
game disc. Deterministic: the same Pillow version gives the same bytes. Sizes 16, 32, 48, 64, 128, 256.

  python tools/make_icon.py [--out launcher/t4.ico] [--png preview.png]"""
import argparse, hashlib, os, sys
from PIL import Image, ImageDraw, ImageFilter

S = 1024  # drawing size; every size is a high-quality reduction of it
SIZES = [16, 32, 48, 64, 128, 256]


def lerp(a, b, t):
    return tuple(int(round(x + (y - x) * t)) for x, y in zip(a, b))


def draw():
    img = Image.new('RGBA', (S, S), (0, 0, 0, 0))
    # Steel plate: rounded square with a vertical gradient, a light rim and a dark inner edge.
    plate = Image.new('RGBA', (S, S), (0, 0, 0, 0))
    grad = Image.new('RGBA', (S, S))
    gd = ImageDraw.Draw(grad)
    for y in range(S):
        gd.line([(0, y), (S, y)], fill=lerp((74, 82, 94), (16, 18, 22), y / (S - 1)) + (255,))
    mask = Image.new('L', (S, S), 0)
    ImageDraw.Draw(mask).rounded_rectangle([40, 40, S - 40, S - 40], radius=190, fill=255)
    plate.paste(grad, (0, 0), mask)
    pd = ImageDraw.Draw(plate)
    pd.rounded_rectangle([40, 40, S - 40, S - 40], radius=190, outline=(176, 184, 196, 255), width=22)
    pd.rounded_rectangle([70, 70, S - 70, S - 70], radius=165, outline=(8, 9, 12, 255), width=10)
    img.alpha_composite(plate)
    # The figure 4, angular, in crimson with a light upper edge (one polygon, drawn twice offset).
    four = [(560, 170), (760, 170), (760, 600), (860, 600), (860, 760), (760, 760), (760, 860), (580, 860),
            (580, 760), (170, 760), (170, 610)]
    hole = [(580, 400), (580, 600), (390, 600)]
    shadow = Image.new('RGBA', (S, S), (0, 0, 0, 0))
    sd = ImageDraw.Draw(shadow)
    sd.polygon([(x + 18, y + 22) for x, y in four], fill=(0, 0, 0, 170))
    shadow = shadow.filter(ImageFilter.GaussianBlur(14))
    img.alpha_composite(shadow)
    fig = Image.new('RGBA', (S, S), (0, 0, 0, 0))
    fd = ImageDraw.Draw(fig)
    fd.polygon(four, fill=(222, 44, 52, 255))
    fd.polygon([(x, y + 34) for x, y in four], fill=(150, 14, 26, 255))
    fd.polygon(four, fill=None, outline=None)
    cut = Image.new('L', (S, S), 0)
    ImageDraw.Draw(cut).polygon(four, fill=255)
    figure = Image.new('RGBA', (S, S), (0, 0, 0, 0))
    figure.paste(fig, (0, 0), cut)
    # Upper face lighter than the lower half: a vertical gradient over the figure.
    tint = Image.new('RGBA', (S, S))
    td = ImageDraw.Draw(tint)
    for y in range(S):
        td.line([(0, y), (S, y)], fill=lerp((255, 110, 100), (120, 0, 16), y / (S - 1)) + (90,))
    figure = Image.composite(Image.alpha_composite(figure, tint), figure, cut)
    hd = ImageDraw.Draw(figure)
    hd.polygon(hole, fill=(0, 0, 0, 0))
    img.alpha_composite(figure)
    # The plate shows through the triangle of the 4.
    hole_plate = Image.new('L', (S, S), 0)
    ImageDraw.Draw(hole_plate).polygon(hole, fill=255)
    img.paste(plate, (0, 0), hole_plate)
    ImageDraw.Draw(img).line(four + [four[0]], fill=(255, 196, 180, 255), width=10, joint='curve')
    ImageDraw.Draw(img).line(hole + [hole[0]], fill=(60, 6, 12, 255), width=10, joint='curve')
    return img


def main():
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument('--out', default=os.path.join(os.path.dirname(__file__), '..', 'launcher', 't4.ico'))
    ap.add_argument('--png', help='also write a 256 px preview')
    a = ap.parse_args()
    big = draw()
    frames = [big.resize((n, n), Image.LANCZOS) for n in SIZES]
    os.makedirs(os.path.dirname(os.path.abspath(a.out)), exist_ok=True)
    frames[-1].save(a.out, format='ICO', sizes=[(n, n) for n in SIZES], append_images=frames[:-1])
    if a.png:
        frames[-1].save(a.png)
    data = open(a.out, 'rb').read()
    print('%s %d bytes sha256 %s sizes %s' % (os.path.abspath(a.out), len(data), hashlib.sha256(data).hexdigest(), SIZES))


if __name__ == '__main__':
    sys.exit(main())
