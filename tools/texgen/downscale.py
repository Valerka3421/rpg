#!/usr/bin/env python3
"""Prepare AI-generated art into game-ready textures.

Usage:
  python downscale.py <src> <dst> --size 64 [--bg auto|none|R,G,B] [--pad 0.08] [--mode sprite|tile]

- sprite: removes background (flood fill from edges), trims, fits into square
- tile:   keeps full image (no clipping), resizes to exactly NxN
"""
import argparse
import math
import os
import sys

from PIL import Image


def parse_bg(value):
    if value in ("none", "auto"):
        return value
    parts = [int(p) for p in value.split(",")]
    return tuple(parts[:3])


def color_dist(a, b):
    return math.sqrt(sum((int(x) - int(y)) ** 2 for x, y in zip(a[:3], b[:3])))


def flood_transparent(im, tol=38):
    """Make edge-connected background transparent using a flood fill."""
    im = im.convert("RGBA")
    w, h = im.size
    px = im.load()

    # Sample the four corners to guess background colour.
    corners = [px[0, 0], px[w - 1, 0], px[0, h - 1], px[w - 1, h - 1]]
    bg = tuple(sum(c[i] for c in corners) // 4 for i in range(3))

    seen = bytearray(w * h)
    stack = []
    for x in range(w):
        stack.append((x, 0)); stack.append((x, h - 1))
    for y in range(h):
        stack.append((0, y)); stack.append((w - 1, y))

    while stack:
        x, y = stack.pop()
        if x < 0 or y < 0 or x >= w or y >= h:
            continue
        idx = y * w + x
        if seen[idx]:
            continue
        seen[idx] = 1
        r, g, b, a = px[x, y]
        if a == 0:
            continue
        if color_dist((r, g, b), bg) > tol:
            continue
        px[x, y] = (r, g, b, 0)
        stack.append((x + 1, y)); stack.append((x - 1, y))
        stack.append((x, y + 1)); stack.append((x, y - 1))
    return im


def trim(im):
    bbox = im.getbbox()
    if bbox:
        return im.crop(bbox)
    return im


def fit_square(im, size, pad):
    w, h = im.size
    inner = int(size * (1 - 2 * pad))
    scale = inner / max(w, h)
    nw, nh = max(1, round(w * scale)), max(1, round(h * scale))
    im = im.resize((nw, nh), Image.LANCZOS)
    canvas = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    canvas.paste(im, ((size - nw) // 2, (size - nh) // 2), im)
    return canvas


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("src")
    ap.add_argument("dst")
    ap.add_argument("--size", type=int, default=64)
    ap.add_argument("--bg", default="auto")
    ap.add_argument("--pad", type=float, default=0.08)
    ap.add_argument("--mode", default="sprite", choices=["sprite", "tile"])
    args = ap.parse_args()

    im = Image.open(args.src)
    if args.mode == "tile":
        im = im.convert("RGB").resize((args.size, args.size), Image.LANCZOS)
    else:
        im = im.convert("RGBA")
        bg = parse_bg(args.bg)
        has_alpha = im.getextrema()[3][0] < 250
        if bg == "auto" and not has_alpha:
            im = flood_transparent(im)
        elif isinstance(bg, tuple):
            # Replace a solid background colour.
            px = im.load()
            for y in range(im.height):
                for x in range(im.width):
                    if color_dist(px[x, y], bg) <= 40:
                        px[x, y] = (0, 0, 0, 0)
        im = fit_square(trim(im), args.size, args.pad)

    os.makedirs(os.path.dirname(os.path.abspath(args.dst)), exist_ok=True)
    im.save(args.dst)
    print(f"saved {args.dst} ({im.size[0]}x{im.size[1]})")


if __name__ == "__main__":
    main()
