"""Remove residual non-uniform background from generated sprites (in place)."""
import sys
from collections import deque
from pathlib import Path

from PIL import Image


def dist(a, b):
    return sum((int(x) - int(y)) ** 2 for x, y in zip(a[:3], b[:3])) ** 0.5


def clean(path: Path, tol: int = 60):
    im = Image.open(path).convert("RGBA")
    w, h = im.size
    px = im.load()
    border = [px[x, 0] for x in range(w)] + [px[x, h - 1] for x in range(w)] \
        + [px[0, y] for y in range(h)] + [px[w - 1, y] for y in range(h)]
    from collections import Counter
    bg = Counter(border).most_common(1)[0][0][:3]
    seen = set()
    q = deque()
    for x in range(w):
        q.append((x, 0)); q.append((x, h - 1))
    for y in range(h):
        q.append((0, y)); q.append((w - 1, y))
    while q:
        x, y = q.popleft()
        if not (0 <= x < w and 0 <= y < h) or (x, y) in seen:
            continue
        seen.add((x, y))
        r, g, b, a = px[x, y]
        if a == 0:
            continue
        if dist((r, g, b), bg) > tol:
            continue
        px[x, y] = (r, g, b, 0)
        q.extend(((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)))
    im.save(path)
    return im


if __name__ == "__main__":
    for p in sys.argv[1:]:
        clean(Path(p))
        print("cleaned", p)
