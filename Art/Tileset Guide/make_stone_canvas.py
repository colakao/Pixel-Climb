"""Blank canvas for hand-drawing the stone tiles: shapes (block, platform, column, rooms...) made of 16x16 cells,
1 cell = 1 tile, native size. Together the shapes contain every combination of neighbours (the 47 "blob" tiles,
plus the deep void in the middle of big blocks); the script checks that none is missing.
Draw over the flat cells, then copy the tiles you need into the general tileset.

  python -I "Art/Tileset Guide/make_stone_canvas.py" "Art/Tileset Guide" Assets/Textures/Tilesets/Castle_Tileset_Big.png
(the tileset is optional: its existing stone tiles are pasted into their cells)
"""
import os
import sys

from PIL import Image

OUT = sys.argv[1]
T = 16
FILL, LINE = (78, 70, 120, 255), (58, 52, 92, 255)

SHAPES = [  # top first; '#' = stone
    ["#"],
    ["###"],
    ["#", "#", "#"],
    ["###", "###", "###"],
    ["#####"] * 5,
    ["#######", "#######", "##...##", "##...##", "##...##", "#######", "#######"],
    ["#####", "#.#.#", "#####", "#.#.#", "#####"],
    ["##.##", "#...#", ".....", "#...#", "##.##"],
    ["#....", "##...", "###..", "####.", "#####"],
    ["..#..", "..#..", "#####", "..#..", "..#.."],
    [".###.", "##.##", "#...#", "##.##", ".###."],
]


def key(solid, x, y):
    n, s, w, e = solid(x, y - 1), solid(x, y + 1), solid(x - 1, y), solid(x + 1, y)  # y down
    k = (n, s, w, e, n and w and solid(x - 1, y - 1), n and e and solid(x + 1, y - 1),
         s and w and solid(x - 1, y + 1), s and e and solid(x + 1, y + 1))
    deep = all(solid(x + a, y + b) for a in range(-2, 3) for b in range(-2, 3))
    return k + (deep,)


def keys_of(rows):
    H, W = len(rows), max(map(len, rows))
    solid = lambda x, y: 0 <= y < H and 0 <= x < len(rows[y]) and rows[y][x] == "#"
    return {key(solid, x, y) for y in range(H) for x in range(W) if solid(x, y)}


# Every possible combination: 4 sides, corners only where both sides next to them are stone; deep only when all 8 are.
ALL = set()
for m in range(256):
    n, s, w, e, nw, ne, sw, se = [bool(m >> i & 1) for i in range(8)]
    k = (n, s, w, e, nw and n and w, ne and n and e, sw and s and w, se and s and e)
    ALL.add(k + (False,))
    if all(k):
        ALL.add(k + (True,))
assert len(ALL) == 48, len(ALL)

have = set().union(*(keys_of(s) for s in SHAPES))
missing = sorted(ALL - have)
for k in missing:  # a 3x3 piece around each missing one
    n, s, w, e, nw, ne, sw, se, _ = k
    g = [[nw, n, ne], [w, True, e], [sw, s, se]]
    SHAPES.append(["".join("#" if c else "." for c in r) for r in g])
assert ALL <= set().union(*(keys_of(s) for s in SHAPES))

# Pack the shapes in rows, 1 cell apart, up to 24 cells wide.
x = y = rowh = 0
placed, MAXW = [], 24
for rows in SHAPES:
    w, h = max(map(len, rows)), len(rows)
    if x + w > MAXW and x > 0:
        x, y, rowh = 0, y + rowh + 1, 0
    placed.append((rows, x, y))
    x += w + 1
    rowh = max(rowh, h)
W = max(px + max(map(len, r)) for r, px, _ in placed)
H = y + rowh

# Tiles that already exist in the tileset (16x16, pasted as they are): the 48x48 block cut 3x3 (outer corners,
# edges with their brick band, void in the middle) and the 4 room-corner tiles. Key = (n, s, w, e, nw, ne, sw, se),
# True = stone there, y down. Everything else stays a flat cell to draw.
EXISTING = {
    (0, 1, 0, 1, 0, 0, 0, 1): (0, 0),     # corner top-left
    (0, 1, 1, 1, 0, 0, 1, 1): (16, 0),    # edge top
    (0, 1, 1, 0, 0, 0, 1, 0): (32, 0),    # corner top-right
    (1, 1, 0, 1, 0, 1, 0, 1): (0, 16),    # edge left
    (1, 1, 1, 1, 1, 1, 1, 1): (16, 16),   # inside: void
    (1, 1, 1, 0, 1, 0, 1, 0): (32, 16),   # edge right
    (1, 0, 0, 1, 0, 1, 0, 0): (0, 32),    # corner bottom-left
    (1, 0, 1, 1, 1, 1, 0, 0): (16, 32),   # edge bottom
    (1, 0, 1, 0, 1, 0, 0, 0): (32, 32),   # corner bottom-right
    (1, 1, 1, 1, 1, 1, 1, 0): (0, 48),    # inside, se open (room top-left corner)
    (1, 1, 1, 1, 1, 0, 1, 1): (16, 48),   # inside, ne open (room bottom-left corner)
    (1, 1, 1, 1, 0, 1, 1, 1): (32, 48),   # inside, nw open (room bottom-right corner)
    (1, 1, 1, 1, 1, 1, 0, 1): (0, 64),    # inside, sw open (room top-right corner)
}
src = Image.open(sys.argv[2]).convert("RGBA") if len(sys.argv) > 2 else None

img = Image.new("RGBA", (W * T, H * T), (0, 0, 0, 0))
pasted = 0
for rows, px, py in placed:
    solid = lambda x, y, rows=rows: 0 <= y < len(rows) and 0 <= x < len(rows[y]) and rows[y][x] == "#"
    for yy, r in enumerate(rows):
        for xx, ch in enumerate(r):
            if ch != "#":
                continue
            ox, oy = (px + xx) * T, (py + yy) * T
            k = tuple(int(v) for v in key(solid, xx, yy)[:8])
            if src is not None and k in EXISTING:
                sx, sy = EXISTING[k]
                img.paste(src.crop((sx, sy, sx + T, sy + T)), (ox, oy))
                pasted += 1
                continue
            img.paste(LINE, (ox, oy, ox + T, oy + T))
            img.paste(FILL, (ox + 1, oy + 1, ox + T - 1, oy + T - 1))
print(f"pasted {pasted} existing tiles")
img.save(os.path.join(OUT, "Stone_Canvas.png"))
print("written", img.size, f"{len(SHAPES)} shapes, {len(missing)} added as 3x3 pieces")
