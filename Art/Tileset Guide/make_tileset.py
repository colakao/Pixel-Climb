"""Generates the 16x16 castle tileset in the style of Mockup_01 (flat fills, 1 px light edges),
a labeled guide, and a preview of a level JSON.

Usage:
  python make_tileset.py <Castle_Tileset.png> <guide dir> [level json] [mockup png]   regenerate the tileset (overwrites it!)
  python make_tileset.py --preview <Castle_Tileset.png> <guide dir> <level json> [mockup png]
      preview only: renders the level with the tileset PNG as it is now (your drawing), writes nothing else
"""
import json
import math
import os
import sys
from PIL import Image, ImageDraw, ImageFont

PREVIEW_ONLY = sys.argv[1] == "--preview"
ARGS = sys.argv[2:] if PREVIEW_ONLY else sys.argv[1:]
OUT_TILESET, OUT_GUIDE_DIR = ARGS[0], ARGS[1]
LEVEL_JSON = ARGS[2] if len(ARGS) > 2 else None
MOCKUP = ARGS[3] if len(ARGS) > 3 else None
T = 16

# Palette taken from Mockup_01.
VOID = (34, 32, 52, 255)        # back wall / camera background
FAR = (63, 63, 116, 255)        # far wall seen through arches, block corner pixel
FAR_L = (96, 96, 153, 255)      # far windows
FILL = (55, 48, 116, 255)       # solid stone
EDGE = (71, 64, 139, 255)       # 1 px edge on exposed stone, stone marks
DEEP = (20, 20, 28, 255)        # dark doorways
SKY = (160, 208, 225, 255)
CLOUD = (203, 219, 252, 255)    # not in the mockup
STEEL = (155, 173, 183, 255)    # spikes
GREY_L = (132, 126, 135, 255)
GREY = (106, 105, 106, 255)
GREY_D = (88, 82, 89, 255)
WOOD_HI = (151, 94, 67, 255)
WOOD = (143, 86, 59, 255)
WOOD_D = (128, 75, 50, 255)
WOOD_SH = (102, 57, 49, 255)
RED = (217, 87, 99, 255)
RED_D = (128, 23, 41, 255)
# Not in the mockup yet: gold and fire, picked from the same DawnBringer-style range.
GOLD = (217, 160, 102, 255)
GOLD_L = (238, 195, 154, 255)
FIRE = (223, 113, 38, 255)
FIRE_L = (251, 242, 54, 255)
CLEAR = (0, 0, 0, 0)


def new(w=T, h=T, c=CLEAR):
    return Image.new("RGBA", (w, h), c)


def px(im, x, y, c):
    if 0 <= x < im.width and 0 <= y < im.height:
        im.putpixel((x, y), c)


def rect(im, x0, y0, x1, y1, c):
    for y in range(y0, y1 + 1):
        for x in range(x0, x1 + 1):
            px(im, x, y, c)


def in_arch(x, y, cx, cy, r):
    """Round-topped shape: circle of radius r above cy, straight sides below."""
    fx, fy = x + 0.5, y + 0.5
    if fy >= cy:
        return abs(fx - cx) <= r
    return math.hypot(fx - cx, fy - cy) <= r


def quarter(inside, outside, mirror=False):
    """Top-left (or top-right) quarter of a 2-tile-wide arch: centre at the tile's bottom inner corner."""
    im = new()
    for y in range(T):
        for x in range(T):
            cx = 0 if mirror else T
            px(im, x, y, inside if math.hypot(x + 0.5 - cx, y + 0.5 - T) <= T else outside)
    return im


def solid(n=False, e=False, s=False, w=False):
    """Stone; n/e/s/w = that side is exposed. Flat fill, 1 px light edge, bevelled outer corners."""
    im = new(c=FILL)
    if n:
        rect(im, 0, 0, T - 1, 0, EDGE)
    if s:
        rect(im, 0, T - 1, T - 1, T - 1, EDGE)
    if w:
        rect(im, 0, 0, 0, T - 1, EDGE)
    if e:
        rect(im, T - 1, 0, T - 1, T - 1, EDGE)
    for cx, cy, on in ((0, 0, n and w), (T - 1, 0, n and e), (0, T - 1, s and w), (T - 1, T - 1, s and e)):
        if on:
            dx = 1 if cx == 0 else -1
            dy = 1 if cy == 0 else -1
            px(im, cx, cy, FAR)
            for ox, oy in ((1, 1), (2, 1), (1, 2)):
                px(im, cx + dx * ox, cy + dy * oy, EDGE)
    return im


def inner(corner):
    """Fill whose diagonal neighbour is open: the neighbours' edges meet in this corner pixel."""
    im = solid()
    px(im, 0 if "l" in corner else T - 1, 0 if "t" in corner else T - 1, EDGE)
    return im


def stones(variant):
    """Fill with the occasional lighter stone, like the big block in the mockup."""
    im = solid()
    boxes = [(2, 3, 9, 6), (9, 10, 14, 13)] if variant == "a" else [(5, 8, 12, 11), (1, 1, 4, 2)]
    for x0, y0, x1, y1 in boxes:
        rect(im, x0, y0, x1, y1, EDGE)
        px(im, x1, y0, FILL)
        px(im, x0, y1, FILL)
    return im


def crumbling():
    im = solid(True, True, True, True)
    for x, y in ((4, 3), (5, 4), (5, 5), (6, 6), (11, 7), (10, 8), (10, 9), (9, 10), (6, 11), (7, 12)):
        px(im, x, y, VOID)
    for x, y in ((0, 6), (0, 7), (15, 10), (15, 11), (7, 15), (8, 15)):
        px(im, x, y, CLEAR)
    return im


def plank(im, x0, x1, round_l, round_r):
    """4 px wooden plank with a shadow row, as on the mockup's ledge."""
    rect(im, x0, 0, x1, 0, WOOD_HI)
    rect(im, x0, 1, x1, 3, WOOD)
    rect(im, x0, 4, x1, 4, WOOD_SH)
    for x, y in ((1, 1), (2, 1), (5, 2), (9, 1), (10, 3), (13, 2), (14, 2), (6, 3)):
        if x0 <= x <= x1:
            px(im, x, y, WOOD_D)
    if round_l:
        px(im, x0, 0, CLEAR)
        px(im, x0, 4, CLEAR)
    if round_r:
        px(im, x1, 0, CLEAR)
        px(im, x1, 4, CLEAR)


def ledge(part, braced=False):
    """One-way wooden ledge, 5 px tall at the top of the tile."""
    im = new()
    plank(im, 0, T - 1, part == "l" and not braced, part == "r")
    if braced:
        # diagonal brace down to the wall on the left
        for i in range(8):
            x, y = 7 - i, 5 + i
            px(im, x, y, WOOD)
            px(im, x + 1, y, WOOD_D)
            px(im, x - 1, y, WOOD_HI)
        px(im, 0, 13, WOOD_SH)
    return im


def column(part):
    im = new()
    rect(im, 4, 0, 11, T - 1, FILL)
    rect(im, 4, 0, 4, T - 1, EDGE)
    rect(im, 11, 0, 11, T - 1, EDGE)
    if part == "top":
        rect(im, 1, 0, 14, 3, FILL)
        rect(im, 1, 0, 14, 0, EDGE)
        rect(im, 1, 3, 14, 3, EDGE)
        rect(im, 1, 0, 1, 3, EDGE)
        rect(im, 14, 0, 14, 3, EDGE)
        px(im, 1, 0, FAR)
        px(im, 14, 0, FAR)
    if part == "bottom":
        rect(im, 1, 12, 14, 15, FILL)
        rect(im, 1, 12, 14, 12, EDGE)
        rect(im, 1, 15, 14, 15, EDGE)
        rect(im, 1, 12, 1, 15, EDGE)
        rect(im, 14, 12, 14, 15, EDGE)
    return im


def battlement(part):
    """Crenellation along the top of a wall."""
    im = new()
    rect(im, 0, 8, T - 1, T - 1, FILL)
    rect(im, 0, 8, T - 1, 8, EDGE)
    x0, x1 = {"l": (0, 7), "m": (4, 11), "r": (8, 15)}[part]
    rect(im, x0, 1, x1, 8, FILL)
    rect(im, x0, 1, x1, 1, EDGE)
    rect(im, x0, 1, x0, 8, EDGE)
    rect(im, x1, 1, x1, 8, EDGE)
    rect(im, x0 + 1, 8, x1 - 1, 8, FILL)
    px(im, x0, 1, FAR)
    px(im, x1, 1, FAR)
    return im


def bg_window():
    """Far wall with a small arched window, like the row in the mockup's arches."""
    im = new(c=FAR)
    for y in range(T):
        for x in range(T):
            if 2 <= y <= 13 and in_arch(x, y, 8, 7, 5):
                px(im, x, y, FAR_L)
    return im


def sky_window(part):
    """Arched opening to the sky in a stone wall."""
    im = solid()
    for y in range(T):
        for x in range(T):
            open_ = (y >= 3 and in_arch(x, y, 8, 7, 4)) if part == "top" else (x in range(4, 12) and y <= 10)
            if open_:
                px(im, x, y, SKY)
    # light edge on the stone side of the opening
    for y in range(T):
        for x in range(T):
            if im.getpixel((x, y)) == FILL and any(
                    0 <= x + dx < T and 0 <= y + dy < T and im.getpixel((x + dx, y + dy)) == SKY
                    for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1))):
                px(im, x, y, EDGE)
    if part == "bottom":
        rect(im, 2, 11, 13, 11, EDGE)
    return im


def sky_arch(mirror):
    """Top of a 2-tile-wide opening to the sky, stone around it."""
    im = quarter(SKY, FILL, mirror)
    for y in range(T):
        for x in range(T):
            if im.getpixel((x, y)) == FILL and any(
                    0 <= x + dx < T and 0 <= y + dy < T and im.getpixel((x + dx, y + dy)) == SKY
                    for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1))):
                px(im, x, y, EDGE)
    return im


def banner(part):
    im = new()
    if part == "top":
        rect(im, 2, 1, 13, 2, WOOD_D)
        px(im, 2, 1, GREY_L)
        px(im, 13, 1, GREY_L)
        rect(im, 4, 3, 11, 15, RED)
        rect(im, 4, 3, 4, 15, RED_D)
        rect(im, 11, 3, 11, 15, RED_D)
        rect(im, 7, 7, 8, 12, GOLD)
        rect(im, 6, 8, 9, 9, GOLD)
    else:
        rect(im, 4, 0, 11, 8, RED)
        rect(im, 4, 0, 4, 8, RED_D)
        rect(im, 11, 0, 11, 8, RED_D)
        for i in range(4):
            rect(im, 4, 9 + i, 7 - i, 9 + i, RED if i < 3 else RED_D)
            rect(im, 8 + i, 9 + i, 11, 9 + i, RED if i < 3 else RED_D)
    return im


def torch():
    im = new()
    rect(im, 6, 9, 9, 9, GREY_L)
    rect(im, 7, 10, 8, 14, WOOD_D)
    rect(im, 6, 4, 9, 8, FIRE)
    rect(im, 7, 2, 8, 7, FIRE)
    px(im, 8, 1, FIRE)
    rect(im, 7, 5, 8, 7, FIRE_L)
    return im


def chain():
    im = new()
    for y in range(0, T, 4):
        rect(im, 7, y, 8, y, GREY_L)
        px(im, 6, y + 1, GREY_L)
        px(im, 9, y + 1, GREY_D)
        px(im, 6, y + 2, GREY_L)
        px(im, 9, y + 2, GREY_D)
        rect(im, 7, y + 3, 8, y + 3, GREY_D)
    return im


def sky_cloud():
    """Sky with a small cloud puff, for outside the tower."""
    im = new(c=SKY)
    for y in range(T):
        for x in range(T):
            if (math.hypot(x + 0.5 - 6, y + 0.5 - 9) <= 3.2 or math.hypot(x + 0.5 - 10, y + 0.5 - 8) <= 3.8
                    or (3 <= x <= 13 and 9 <= y <= 11)):
                px(im, x, y, CLOUD)
    return im


def flag_top(lit):
    im = new()
    rect(im, 2, 1, 3, T - 1, GREY_L)
    rect(im, 3, 1, 3, T - 1, GREY_D)
    rect(im, 2, 0, 3, 0, GOLD)
    c, cd = (RED, RED_D) if lit else (GREY, GREY_D)
    rect(im, 4, 2, 13, 8, c)
    rect(im, 4, 8, 13, 8, cd)
    for x, y in ((13, 4), (12, 5), (13, 5), (13, 6)):
        px(im, x, y, CLEAR)
    if lit:
        rect(im, 7, 4, 8, 6, GOLD)
    return im


def flag_base():
    im = new()
    rect(im, 2, 0, 3, 11, GREY_L)
    rect(im, 3, 0, 3, 11, GREY_D)
    rect(im, 0, 12, 5, 15, FILL)
    rect(im, 0, 12, 5, 12, EDGE)
    rect(im, 0, 12, 0, 15, EDGE)
    rect(im, 5, 12, 5, 15, EDGE)
    return im


def spikes(direction):
    """Small steel spikes, 5 px tall, as on the mockup's spike floor."""
    im = new()
    for i in range(4):
        x0 = i * 4
        for dx, h in ((0, 2), (1, 5), (2, 3)):
            rect(im, x0 + dx, T - h, x0 + dx, T - 1, STEEL)
    rot = {"up": 0, "left": 270, "down": 180, "right": 90}[direction]
    return im.rotate(rot) if rot else im


def chest(opened):
    im = new()
    rect(im, 2, 8, 13, 15, WOOD)
    rect(im, 2, 15, 13, 15, WOOD_SH)
    rect(im, 2, 8, 2, 15, WOOD_D)
    rect(im, 13, 8, 13, 15, WOOD_D)
    if opened:
        rect(im, 3, 7, 12, 8, GOLD_L)
        rect(im, 4, 6, 10, 6, GOLD)
        rect(im, 2, 2, 13, 5, WOOD_SH)
        rect(im, 2, 2, 13, 2, WOOD_D)
    else:
        rect(im, 2, 4, 13, 8, WOOD_HI)
        rect(im, 2, 4, 13, 4, WOOD)
        px(im, 2, 4, CLEAR)
        px(im, 13, 4, CLEAR)
        rect(im, 2, 8, 13, 8, GOLD)
        rect(im, 7, 8, 8, 11, GOLD_L)
    return im


def crate():
    im = new()
    rect(im, 1, 1, 14, 14, WOOD)
    rect(im, 1, 1, 14, 1, WOOD_HI)
    rect(im, 1, 14, 14, 14, WOOD_SH)
    rect(im, 1, 1, 1, 14, WOOD_D)
    rect(im, 14, 1, 14, 14, WOOD_D)
    for i in range(3, 13):
        px(im, i, i, WOOD_SH)
        px(im, i + 1, i, WOOD_HI)
    return im


def ladder():
    im = new()
    rect(im, 3, 0, 4, T - 1, WOOD)
    rect(im, 11, 0, 12, T - 1, WOOD)
    rect(im, 3, 0, 3, T - 1, WOOD_HI)
    rect(im, 12, 0, 12, T - 1, WOOD_SH)
    for y in (2, 7, 12):
        rect(im, 5, y, 10, y, WOOD_HI)
        rect(im, 5, y + 1, 10, y + 1, WOOD_D)
    return im


def coin():
    im = new()
    for y in range(T):
        for x in range(T):
            d = math.hypot(x + 0.5 - 8, y + 0.5 - 8)
            if d <= 5:
                px(im, x, y, GOLD if d <= 4 else WOOD)
    rect(im, 6, 5, 7, 6, GOLD_L)
    rect(im, 8, 6, 8, 10, WOOD)
    return im


def key():
    im = new()
    for y in range(T):
        for x in range(T):
            d = math.hypot(x + 0.5 - 8, y + 0.5 - 4.5)
            if 1.2 < d <= 3:
                px(im, x, y, GOLD)
    rect(im, 7, 7, 8, 14, GOLD)
    rect(im, 9, 10, 10, 10, GOLD)
    rect(im, 9, 12, 11, 13, GOLD)
    rect(im, 7, 7, 7, 14, GOLD_L)
    px(im, 6, 3, GOLD_L)
    return im


def heart():
    im = new()
    rows = ["..XX..XX..", ".XRRX.XRRX", "XRLRRXRRRX", "XRRRRRRRRX", "XRRRRRRRRX",
            ".XRRRRRRX.", "..XRRRRX..", "...XRRX...", "....XX...."]
    for y, row in enumerate(rows):
        for x, ch in enumerate(row):
            c = {"X": RED_D, "R": RED, "L": GOLD_L}.get(ch)
            if c:
                px(im, x + 3, y + 3, c)
    return im


def bird():
    """48x32 placeholder for the bird that flies the knight between levels."""
    b = new(48, 32)
    d = ImageDraw.Draw(b)
    d.ellipse([12, 10, 36, 30], fill=STEEL)
    d.ellipse([16, 14, 30, 26], fill=GREY_L)
    d.polygon([(34, 12), (44, 4), (40, 14)], fill=STEEL)
    d.polygon([(43, 6), (47, 8), (43, 9)], fill=GOLD)
    d.point((41, 7), fill=VOID)
    d.polygon([(13, 18), (2, 10), (4, 16), (0, 18), (6, 22)], fill=GREY)
    d.line([(22, 30), (22, 31)], fill=GOLD)
    d.line([(27, 30), (27, 31)], fill=GOLD)
    return b


# name, tile. Positions are used by Assets/Editor/LevelSketchBuilder.cs: keep them stable.
GRID = [
    [("Top left", solid(n=True, w=True)), ("Top", solid(n=True)), ("Top right", solid(n=True, e=True)),
     ("Single block", solid(True, True, True, True)), ("Ledge left (1-way)", ledge("l")), ("Ledge mid", ledge("m")),
     ("Ledge right", ledge("r")), ("Crumbling block", crumbling())],
    [("Left", solid(w=True)), ("Fill", solid()), ("Right", solid(e=True)), ("Column top", column("top")),
     ("Inner corner TL", inner("tl")), ("Inner corner TR", inner("tr")), ("Fill stones A", stones("a")),
     ("Fill stones B", stones("b"))],
    [("Bottom left", solid(s=True, w=True)), ("Bottom", solid(s=True)), ("Bottom right", solid(s=True, e=True)),
     ("Column mid", column("mid")), ("Inner corner BL", inner("bl")), ("Inner corner BR", inner("br")),
     ("Sky arch left", sky_arch(False)), ("Sky arch right", sky_arch(True))],
    [("Platform left", solid(n=True, s=True, w=True)), ("Platform mid", solid(n=True, s=True)),
     ("Platform right", solid(n=True, s=True, e=True)), ("Column base", column("bottom")),
     ("Battlement left", battlement("l")), ("Battlement mid", battlement("m")), ("Battlement right", battlement("r")),
     ("Ladder", ladder())],
    [("BG wall", new(c=VOID)), ("BG arch inside", new(c=FAR)), ("BG arch top left", quarter(FAR, VOID)),
     ("BG arch top right", quarter(FAR, VOID, True)), ("Sky window top", sky_window("top")),
     ("Banner top", banner("top")), ("Torch", torch()), ("Chain", chain())],
    [("BG arch window", bg_window()), ("Sky", new(c=SKY)), ("Sky cloud", sky_cloud()),
     ("BG doorway (dark)", new(c=DEEP)), ("Sky window bottom", sky_window("bottom")),
     ("Banner bottom", banner("bottom")), ("Checkpoint off", flag_top(False)), ("Checkpoint on", flag_top(True))],
    [("Spikes up", spikes("up")), ("Spikes down", spikes("down")), ("Spikes left", spikes("left")),
     ("Spikes right", spikes("right")), ("(free)", new()), ("(free)", new()),
     ("Checkpoint base", flag_base()), ("BG doorway top left", quarter(DEEP, CLEAR))],
    [("Chest closed", chest(False)), ("Chest open", chest(True)), ("Crate", crate()), ("Coin", coin()),
     ("Heart", heart()), ("Key", key()), ("BG doorway top right", quarter(DEEP, CLEAR, True)),
     ("Ledge left, braced", ledge("l", braced=True))],
    [("Pillar top", solid(n=True, e=True, w=True)), ("Pillar mid", solid(e=True, w=True)),
     ("Pillar bottom", solid(s=True, e=True, w=True)), ("(free)", new()), ("(free)", new()), ("(free)", new()),
     ("(free)", new()), ("(free)", new())],
]
TILE = {(r, c): tile for r, row in enumerate(GRID) for c, (_, tile) in enumerate(row)}

COLS, ROWS = 8, len(GRID)
if PREVIEW_ONLY:
    drawn = Image.open(OUT_TILESET).convert("RGBA")
    T = drawn.width // COLS  # 8 px tiles in the game now (the generator still draws 16 px)
    TILE = {(r, c): drawn.crop((c * T, r * T, c * T + T, r * T + T))
            for r in range(drawn.height // T) for c in range(drawn.width // T)}
sheet = new(COLS * T, ROWS * T)
for (r, c), tile in TILE.items():
    sheet.alpha_composite(tile, (c * T, r * T))
if not PREVIEW_ONLY:
    os.makedirs(os.path.dirname(OUT_TILESET), exist_ok=True)
    sheet.save(OUT_TILESET)
    bird().save(os.path.join(os.path.dirname(OUT_TILESET), "Bird_Placeholder.png"))

# Labeled guide at 5x, on a checkerboard so transparency shows.
S = 5
CELL = T * S
LABEL = 26
font = ImageFont.load_default(size=10)
guide = new(COLS * (CELL + 24) + 8, ROWS * (CELL + LABEL + 8) + 8, (24, 24, 30, 255))
d = ImageDraw.Draw(guide)
for r, row in enumerate(GRID):
    for c, (name, tile) in enumerate(row):
        x = 8 + c * (CELL + 24)
        y = 8 + r * (CELL + LABEL + 8)
        for cy in range(0, CELL, 10):
            for cx in range(0, CELL, 10):
                shade = 60 if (cx // 10 + cy // 10) % 2 else 48
                d.rectangle([x + cx, y + cy, x + cx + 9, y + cy + 9], fill=(shade, shade, shade + 6, 255))
        guide.alpha_composite(tile.resize((CELL, CELL), Image.NEAREST), (x, y))
        words, lines, cur = name.split(), [], ""
        for w in words:
            if len(cur + " " + w) > 15 and cur:
                lines.append(cur)
                cur = w
            else:
                cur = (cur + " " + w).strip()
        lines.append(cur)
        d.text((x, y + CELL + 2), f"{r},{c}  " + lines[0], fill=(230, 230, 235, 255), font=font)
        if len(lines) > 1:
            d.text((x + 26, y + CELL + 14), " ".join(lines[1:]), fill=(230, 230, 235, 255), font=font)
os.makedirs(OUT_GUIDE_DIR, exist_ok=True)
if not PREVIEW_ONLY:
    guide.save(os.path.join(OUT_GUIDE_DIR, "Castle_Tileset_Guide.png"))


# ---- Level preview: same placement rules as LevelSketchBuilder.cs ----
def autotile(x, y, solid_at):
    n, s, w, e = (not solid_at(x, y + 1), not solid_at(x, y - 1), not solid_at(x - 1, y), not solid_at(x + 1, y))
    if n and s:
        return (0, 3) if w and e else (3, 0) if w else (3, 2) if e else (3, 1)
    if w and e:
        return (8, 0) if n else (8, 2) if s else (8, 1)
    if n:
        return (0, 0) if w else (0, 2) if e else (0, 1)
    if s:
        return (2, 0) if w else (2, 2) if e else (2, 1)
    if w:
        return (1, 0)
    if e:
        return (1, 2)
    if not solid_at(x - 1, y + 1):
        return (1, 4)
    if not solid_at(x + 1, y + 1):
        return (1, 5)
    if not solid_at(x - 1, y - 1):
        return (2, 4)
    if not solid_at(x + 1, y - 1):
        return (2, 5)
    v = (x * 7 + y * 13) % 11
    return (1, 6) if v == 0 else (1, 7) if v == 5 else (1, 1)


def bg_at_layers(x, y, rects):
    for i in range(0, len(rects) - 3, 4):
        lx, ly = x - rects[i], y - rects[i + 1]
        if lx <= 0 or ly < 0 or lx >= rects[i + 2] - 1 or ly >= rects[i + 3]:
            continue
        k, m = (lx - 2) % 3, ly % 7  # arches on rows 1-4, 8-11, ...
        if k == 2 or m == 0 or m > 4 or ly >= rects[i + 3] - 1:
            return (4, 0)
        if m == 4:
            return (4, 2) if k == 0 else (4, 3)
        return (5, 0) if m == 1 else (4, 1)
    return None  # outside the rooms: dark, like the game


def bg_at(x, y, w, h):
    """Sky outside the tower and above the roof. Inside: back wall with a row of arches on each story
    (floors every 8 rows from row 4), 2 tiles of arch + 1 tile of pillar."""
    if x <= 0 or x >= w - 1 or y >= h - 2 or y < 0:
        return (5, 2) if (x * 5 + y * 3) % 13 == 0 else (5, 1)
    local, k = (y - 4) % 8, (x - 2) % 3
    if y < 5 or y > h - 4 or k == 2 or local == 0 or local > 4:
        return (4, 0)
    if local == 4:
        return (4, 2) if k == 0 else (4, 3)
    return (5, 0) if local == 1 else (4, 1)


if LEVEL_JSON:
    level_data = json.load(open(LEVEL_JSON))
    rows = level_data["rows"]
    rects = level_data.get("layerRects")
    h, w = len(rows), max(len(r) for r in rows)

    def at(x, y):
        if x < 0 or y < 0 or x >= w or y >= h or x >= len(rows[h - 1 - y]):
            return "."
        return rows[h - 1 - y][x]

    solid_at = lambda x, y: at(x, y) == "#"
    ledge_at = lambda x, y: at(x, y) in "-"
    M = 3  # margin in tiles
    img = new((w + 2 * M) * T, (h + 2 * M) * T, VOID)

    def put(tile, x, y):  # x, y in level coords (y up)
        if tile is not None:
            img.alpha_composite(TILE[tile], ((x + M) * T, (h - 1 - y + M) * T))

    for y in range(-M, h + M):
        for x in range(-M, w + M):
            put(bg_at_layers(x, y, rects) if rects else bg_at(x, y, w, h), x, y)
    start = None
    for y in range(h):
        for x in range(w):
            ch = at(x, y)
            if ch == "#":
                put(autotile(x, y, solid_at), x, y)
            elif ch == "-":
                l, r = ledge_at(x - 1, y), ledge_at(x + 1, y)
                put((0, 4) if not l else (0, 6) if not r else (0, 5), x, y)
            elif ch == "^":
                put((6, 0), x, y)
            elif ch == "v":
                put((6, 1), x, y)
            elif ch == "T":
                put((4, 6), x, y)
            elif ch == "C":
                put((7, 0), x, y)
            elif ch == "F":
                put((6, 6), x, y)
                put((5, 6), x, y + 1)
            elif ch in "MN":
                slime = Image.open(os.path.join(os.path.dirname(OUT_TILESET), "..", "Enemies", "Slime_0.png")).convert("RGBA")
                if ch == "N":  # big purple slime, 2 hp
                    slime = slime.resize((slime.width * 7 // 5, slime.height * 7 // 5), Image.NEAREST)
                    px = slime.load()
                    for yy in range(slime.height):
                        for xx in range(slime.width):
                            r, g, b, a = px[xx, yy]
                            px[xx, yy] = (r * 72 // 100, g * 55 // 100, b, a)
                img.alpha_composite(slime, ((x + M) * T + (T - slime.width) // 2, (h - y + M) * T - slime.height + 1))
            elif ch == "G":  # gate: iron bars
                bars = new(T, T)
                for yy in range(T):
                    for xx in range(T):
                        bx = xx % 8
                        if bx in (2, 4):
                            bars.putpixel((xx, yy), (28, 26, 38, 255))
                        elif bx == 3:
                            bars.putpixel((xx, yy), (124, 122, 140, 255))
                        if 7 <= yy <= 9:
                            bars.putpixel((xx, yy), (58, 56, 72, 255) if yy == 8 else (28, 26, 38, 255))
                img.alpha_composite(bars, ((x + M) * T, (h - 1 - y + M) * T))
            elif ch == "S":
                start = (x, y)
            elif ch == "B":
                b = Image.open(os.path.join(os.path.dirname(OUT_TILESET), "Bird_Placeholder.png"))
                img.alpha_composite(b, ((x + M) * T, (h - y + M) * T - b.height))
    # The knight from Mockup_01 on the start tile, for scale.
    if MOCKUP and start:
        src = Image.open(MOCKUP).convert("RGBA").crop((99, 241, 111, 256))
        knight_colors = {GREY_L, GREY, GREY_D, (105, 106, 106, 255), (30, 30, 44, 255), RED_D, (116, 28, 36, 255)}
        knight = new(src.width, src.height)
        for yy in range(src.height):
            for xx in range(src.width):
                if src.getpixel((xx, yy)) in knight_colors:
                    knight.putpixel((xx, yy), src.getpixel((xx, yy)))
        sx, sy = start
        img.alpha_composite(knight, ((sx + M) * T + 2, (h - sy + M) * T - knight.height))
    name = os.path.splitext(os.path.basename(LEVEL_JSON))[0]
    img.resize((img.width * 3, img.height * 3), Image.NEAREST).save(
        os.path.join(OUT_GUIDE_DIR, name + "_Preview.png"))

print("ok", sheet.size, guide.size)
