"""Level layouts on a 16x16 px grid (1 cell = 16 px), flat colours, for drawing the levels by hand.

  python -I "Art/Level Grids/make_level_grids.py"

Writes Cells/ (the 20x20 room pieces of the cell levels), Layers/ (the 20x40 stage layers) and Level_01.png.
Colours: stone = purple, air = light grey, wooden ledge = brown strip on top, spikes = grey teeth,
vines = green stripe on the stone, things (enemies, items, start, chest, exit...) = a coloured dot:
red enemy, yellow item, green start, orange chest, cyan exit or checkpoint, white anything else.
"""
import json
import os
import re

from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.join(HERE, "..", "..")
T = 16
STONE, STONE_LINE = (78, 70, 120, 255), (58, 52, 92, 255)
AIR, AIR_LINE = (214, 216, 226, 255), (190, 193, 206, 255)
LEDGE, SPIKE, VINE = (150, 95, 55, 255), (120, 124, 136, 255), (60, 160, 60, 255)
DOTS = {**{c: (210, 50, 50, 255) for c in "MNbH"}, **{c: (230, 200, 40, 255) for c in "+ux"},
        "S": (40, 170, 70, 255), "C": (220, 130, 40, 255), "B": (40, 190, 210, 255), "F": (40, 190, 210, 255)}


def draw(rows, path):
    H, W = len(rows), max(map(len, rows))
    img = Image.new("RGBA", (W * T, H * T))
    d = ImageDraw.Draw(img)
    for y, row in enumerate(rows):
        for x in range(W):
            ch = row[x] if x < len(row) else "."
            ox, oy = x * T, y * T
            stone = ch in "#V"
            d.rectangle([ox, oy, ox + T - 1, oy + T - 1], fill=STONE_LINE if stone else AIR_LINE)
            d.rectangle([ox + 1, oy + 1, ox + T - 2, oy + T - 2], fill=STONE if stone else AIR)
            if ch == "V":
                d.rectangle([ox + 6, oy, ox + 9, oy + T - 1], fill=VINE)
            elif ch == "-":
                d.rectangle([ox, oy, ox + T - 1, oy + 4], fill=LEDGE)
            elif ch in "^v":
                for k in (1, 6, 11):
                    tri = [(ox + k, oy + T - 1), (ox + k + 2, oy + 9), (ox + k + 4, oy + T - 1)] if ch == "^" else \
                          [(ox + k, oy), (ox + k + 2, oy + 6), (ox + k + 4, oy)]
                    d.polygon(tri, fill=SPIKE)
            elif ch not in ".#":
                d.ellipse([ox + 4, oy + 4, ox + 11, oy + 11], fill=DOTS.get(ch, (255, 255, 255, 255)))
    img.save(path)


def safe(name):
    return re.sub(r"[^A-Za-z0-9_-]+", "_", name).strip("_")


os.makedirs(os.path.join(HERE, "Cells"), exist_ok=True)
os.makedirs(os.path.join(HERE, "Layers"), exist_ok=True)
cells = json.load(open(os.path.join(ROOT, "Assets", "Resources", "Cells", "Castle_Cells.json"), encoding="utf-8"))["cells"]
for p in cells:
    draw(p["rows"], os.path.join(HERE, "Cells", safe(p["name"]) + ".png"))
layers = json.load(open(os.path.join(ROOT, "Assets", "Resources", "Layers", "Castle.json"), encoding="utf-8"))["layers"]
for p in layers:
    draw(p["rows"], os.path.join(HERE, "Layers", safe(p["name"]) + ".png"))
lv = json.load(open(os.path.join(ROOT, "Assets", "Resources", "Levels", "Level_01.json"), encoding="utf-8"))
draw(lv["rows"], os.path.join(HERE, "Level_01.png"))
print(f"{len(cells)} cells, {len(layers)} layers, Level_01")
