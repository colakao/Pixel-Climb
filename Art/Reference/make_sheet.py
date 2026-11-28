"""Builds Art/Reference/Reference_Sheet_auto.png: every downloaded asset pack (Art/Reference/_downloads/<pack>/) on one
sheet, all at the same pixel scale (1 art pixel = 1 pixel, then zoomed 2x), with our own art first for comparison.
Drop a pack into _downloads (the .zip as downloaded, or an unzipped folder) and run:  python -I Art/Reference/make_sheet.py
Zips are unzipped into a folder with the same name. No text on the sheet, only the art.
Skips previews/samples, folders of loose single tiles, and plain copies when a *_packed version exists."""
import os
import re
import zipfile
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.join(HERE, "..", "..")
DL = os.path.join(HERE, "_downloads")
MAX_W, GAP, ZOOM = 640, 6, 1  # native size: zoom in Aseprite, not in the file
BG = (0, 0, 0, 0)  # transparent, like the hand-edited sheet

OURS = ["Assets/Textures/Player/Knight_Idle_0.png", "Assets/Textures/Player/Knight_Sword.png",
        "Assets/Textures/Player/Knight_Shield.png", "Assets/Textures/Enemies/Slime_0.png",
        "Assets/Textures/Enemies/HP_Pill_Full.png", "Assets/Textures/Tilesets/Castle_Tileset.png",
        "Assets/Textures/Tilesets/Castle_Tileset_Big.png"]


def images_in(folder):
    found = []
    for d, _, files in os.walk(folder):
        pngs = [f for f in files if f.lower().endswith(".png")]
        if len(pngs) > 8 and all(max(Image.open(os.path.join(d, f)).size) <= 32 for f in pngs):
            continue  # a folder of loose single tiles; the sheet version is elsewhere
        for f in sorted(pngs):
            if re.search(r"preview|sample|cover|thumb|screenshot|intro", f, re.I):
                continue
            if not f.endswith("_packed.png") and os.path.exists(os.path.join(d, f[:-4] + "_packed.png")):
                continue
            found.append(os.path.join(d, f))
    return found


def section(title, paths):
    """One labelled block: images packed in rows up to MAX_W wide."""
    ims = []
    for p in paths:
        try:
            ims.append((os.path.basename(p), Image.open(p).convert("RGBA")))
        except Exception:
            pass
    rows, row, x, h = [], [], 0, 0  # (no labels: art only)
    for name, im in ims:
        if row and x + im.width > MAX_W:
            rows.append((row, h))
            row, x, h = [], 0, 0
        row.append((name, im, x))
        x += im.width + GAP
        h = max(h, im.height)
    if row:
        rows.append((row, h))
    width = max([MAX_W] + [im.width for _, im in ims])
    height = GAP + sum(h + GAP for _, h in rows)
    block = Image.new("RGBA", (width, height), BG)
    y = GAP
    for row, h in rows:
        for name, im, x in row:
            block.alpha_composite(im, (x, y))
        y += h + GAP
    return block


def unzip_new():
    """Unzips every .zip in _downloads into a folder of the same name (once), keeping paths inside that folder."""
    for f in os.listdir(DL):
        if not f.lower().endswith(".zip"):
            continue
        target = os.path.join(DL, os.path.splitext(f)[0])
        if os.path.isdir(target):
            continue
        with zipfile.ZipFile(os.path.join(DL, f)) as z:
            for m in z.infolist():
                dest = os.path.realpath(os.path.join(target, m.filename))
                if not dest.startswith(os.path.realpath(target) + os.sep):
                    continue  # skip entries that would land outside the folder
                if m.is_dir():
                    os.makedirs(dest, exist_ok=True)
                else:
                    os.makedirs(os.path.dirname(dest), exist_ok=True)
                    with z.open(m) as src, open(dest, "wb") as out:
                        out.write(src.read())
        print("unzipped", f)


os.makedirs(DL, exist_ok=True)
unzip_new()
blocks = [section("Pixel Climb (ours) - hero ~14 px tall, cells 8 px", [os.path.join(ROOT, p) for p in OURS])]
if os.path.isdir(DL):
    for pack in sorted(d for d in os.listdir(DL) if os.path.isdir(os.path.join(DL, d))):
        paths = images_in(os.path.join(DL, pack))
        if paths:
            blocks.append(section(pack, paths))
W = max(b.width for b in blocks)
H = sum(b.height + 12 for b in blocks)
sheet = Image.new("RGBA", (W, H), (24, 22, 32, 255))
y = 0
for b in blocks:
    sheet.alpha_composite(b, (0, y))
    y += b.height + 12
sheet = sheet.resize((W * ZOOM, H * ZOOM), Image.NEAREST)
out = os.path.join(HERE, "Reference_Sheet_auto.png")  # never Reference_Sheet.png: that one has hand edits
sheet.save(out)
print(f"{len(blocks)} sections -> {out} ({sheet.width}x{sheet.height})")
