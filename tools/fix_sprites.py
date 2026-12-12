"""Привести спрайты существ к одному виду.

1. Убрать отвязанный от фигуры «мусор» генератора (крупные осколки фона и
   всё, что прилипло к краю холста), у ninja — травяные разводы вокруг.
2. Выровнять: центр фигуры по x=32, нижняя точка по y=62 (одна линия земли).
   Обрезанные сверху (упирались в y=0) равномерно уменьшаются, чтобы сверху
   был воздух; старосте дорисовывается навершие посоха.
3. player_<class> — те же детализированные спрайты, что и NPC/монстры
   (раньше классы игрока были плоскими фигурками из make_player_sprites.py).

Usage: fix_sprites.py <Sprites dir> [<desktop assets/sprites dir>]
"""
import sys, os, shutil
from collections import deque
from PIL import Image

SRC = sys.argv[1]
DESKTOP = sys.argv[2] if len(sys.argv) > 2 else None
S = 64
BOTTOM = 62          # общая нижняя линия фигуры
TOP_MARGIN = 6       # воздух сверху для раньше обрезанных

# игрок: плоский спрайт -> детализированный того же класса
PLAYER_MAP = {
    c: c for c in (
        'alchemist', 'apprentice', 'artisan', 'assassin', 'barbarian', 'berserker',
        'blacksmith', 'bounty_hunter', 'cleric', 'dark', 'druid', 'earth_mage',
        'elements', 'fighter', 'fire_mage', 'herbalist', 'hunter', 'killer', 'knight',
        'light', 'lightning_mage', 'magic_engineer', 'merc_captain', 'mercenary',
        'nature', 'necromancer', 'ninja', 'paladin', 'pickpocket', 'potionmaker',
        'ranger', 'rogue', 'squire', 'swordmaster', 'thief', 'tracker', 'water_mage',
        'air_mage', 'warrior', 'mage', 'default',
    )
}
PLAYER_MAP['archer'] = 'hunter'      # archer.png — гоблин-лучник (монстр)


def comps(im):
    """Связные области непрозрачных пикселей: [(count, x0, y0, x1, y1, [(x,y)..)])]."""
    px = im.load()
    seen = [[False] * im.width for _ in range(im.height)]
    res = []
    for y in range(im.height):
        for x in range(im.width):
            if px[x, y][3] > 24 and not seen[y][x]:
                q = deque([(x, y)]); seen[y][x] = True
                pts = []; x0 = x1 = x; y0 = y1 = y
                while q:
                    cx, cy = q.popleft(); pts.append((cx, cy))
                    x0 = min(x0, cx); x1 = max(x1, cx); y0 = min(y0, cy); y1 = max(y1, cy)
                    for dx in (-1, 0, 1):
                        for dy in (-1, 0, 1):
                            nx, ny = cx + dx, cy + dy
                            if 0 <= nx < im.width and 0 <= ny < im.height and \
                                    px[nx, ny][3] > 24 and not seen[ny][nx]:
                                seen[ny][nx] = True; q.append((nx, ny))
                res.append((len(pts), x0, y0, x1, y1, pts))
    res.sort(reverse=True)
    return res


def bbox(im):
    # Порог 110: у ИИ-спрайтов по краю полупрозрачная «дымка», она не фигура
    return im.getchannel('A').point(lambda a: 255 if a > 110 else 0).getbbox()


def clean(name, im):
    log = []
    px = im.load()
    if name == 'ninja':
        # травяные разводы (зелёный/жёлтый), слипшиеся с чёрной фигурой
        n = 0
        for y in range(im.height):
            for x in range(im.width):
                r, g, b, a = px[x, y]
                if g > r and g > b + 40 and r + g > 200:
                    px[x, y] = (0, 0, 0, 0); n += 1
        log.append(f'smear-{n}')
    if name == 'dark':
        # бледно-серая «дымка» вокруг тёмного мага слилась с мантией
        for y in range(im.height):
            for x in range(im.width):
                if px[x, y][:3] == (155, 173, 183):
                    px[x, y] = (0, 0, 0, 0)
        log.append('veil')
    cs = comps(im)
    for c, x0, y0, x1, y1, pts in cs[1:]:
        edge = x0 == 0 or y0 == 0 or x1 == im.width - 1 or y1 == im.height - 1
        if c >= 12 or edge:
            for (x, y) in pts: px[x, y] = (0, 0, 0, 0)
            log.append(f'junk-{c}')
    return log


def normalize(im, was_top_cut):
    x0, y0, x1, y1 = bbox(im)
    h = y1 - y0 + 1
    top = TOP_MARGIN if was_top_cut else max(0, BOTTOM - h)
    scale = min(1.0, (BOTTOM - top + 1) / h)
    if scale > 0.97:
        scale = 1.0        # срез на 1–2 px не стоит размытия ресайзом
    if scale < 1.0:
        nw, nh = max(1, round(im.width * scale)), max(1, round(im.height * scale))
        im = im.resize((nw, nh), Image.LANCZOS)
        x0, y0, x1, y1 = bbox(im)
    out = Image.new('RGBA', (S, S), (0, 0, 0, 0))
    dx = 32 - (x0 + x1 + 1) // 2
    dy = BOTTOM - y1
    out.paste(im, (dx, dy))           # сдвиг: пиксели не пересчитываются
    return out, scale


def elder_staff_top(im):
    """Навершие посоха староста: посох — толстая дубина, её верх был срезан
    краем холста. Замыкаем его куполом из 3 рядов в цвет дерева."""
    px = im.load()
    x0, y0, x1, y1 = bbox(im)
    row = [x for x in range(im.width) if px[x, y0][3] > 110]
    sx, w = row[0], row[-1] - row[0] + 1          # левая колонка = посох
    if not (4 <= w <= 13) or y0 < 3:
        return False
    wood, light = (82, 75, 36), (112, 104, 60)
    for dy, inset in ((1, 1), (2, 2), (3, 3)):
        if w - 2 * inset <= 0:
            break
        for x in range(sx + inset, sx + w - inset):
            px[x, y0 - dy] = (*(light if x > sx + w // 2 else wood), 255)
    return True


def main():
    done = {}
    for f in sorted(os.listdir(SRC)):
        if not f.endswith('.png') or f.startswith('player_') or f == 'quest_board.png':
            continue
        im = Image.open(os.path.join(SRC, f)).convert('RGBA')
        if im.size != (S, S):
            print('skip (size)', f, im.size); continue
        was_top_cut = bbox(im)[1] == 0
        log = clean(f[:-4], im)
        im, scale = normalize(im, was_top_cut)
        if f == 'elder.png':
            log.append('staff' if elder_staff_top(im) else 'staff-FAILED')
        if scale < 1.0: log.append(f'scale{scale:.2f}')
        im.save(os.path.join(SRC, f))
        done[f[:-4]] = im
        if log: print(f'{f[:-4]:16s} {" ".join(log)}')

    for cls, src in PLAYER_MAP.items():
        if src not in done:
            print('NO SOURCE', cls, src); continue
        dst = os.path.join(SRC, f'player_{cls}.png')
        done[src].save(dst)
        if DESKTOP:
            d = os.path.join(DESKTOP, 'player', f'{cls}.png')
            if os.path.exists(d): shutil.copyfile(dst, d)
    if DESKTOP:
        n = 0
        for root, _, files in os.walk(DESKTOP):
            for fn in files:
                if fn[:-4] in done and fn.endswith('.png'):
                    shutil.copyfile(os.path.join(SRC, fn), os.path.join(root, fn)); n += 1
        print('desktop sprites updated:', n)
    print('players written:', len(PLAYER_MAP))


main()
