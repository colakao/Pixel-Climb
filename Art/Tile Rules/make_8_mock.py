"""Step 5: the stone at the game's real 8 px cells, with the 16 px tiles plus 8 px pieces, same case logic as
make_16_only.py.

  python -I "Art/Tile Rules/make_8_mock.py"

Each map (room piece or stage, 8 px cells) is cut into pieces of 1-2 cells each way, cuts kept local (see build()):
16 px wherever a stretch allows, one 8 px strip in the middle of a stretch of odd length. So every piece is 16x16, 16x8, 8x16 or 8x8, and a face of odd length gets one 1-cell piece in its middle (the
user's extenders: 16x8 brick|stone between two 16x16, etc.). Each piece is classified like a 16 px tile
(make_16_only.classify on this uneven grid); its case is that plus its size.

1-cell platforms: their 16x16 tile is drawn from the platform's cell down over the air below (stones on the cell,
scallops hanging under it), as drawn in the sheet; the same for the wall tile where a platform arrives.

Writes, in this folder:
  Test_8px_Rooms.png   every room piece, pending pieces in their case colour with the case number
  Test_8px_Stages.png  4 whole stages
The missing cases are listed in the terminal, most frequent first. Reference only: the game doesn't read any of this.
"""
import colorsys
import json
import os
import sys

from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.dont_write_bytecode = True
import make_16_only as m16  # noqa: E402

ROOT, TS, T, BACK = m16.ROOT, m16.TS, m16.T, m16.BACK
VOID = (24, 96)


def crop(x, y, w, h):
    return TS.crop((x, y, x + w, y + h))


# Pieces for sizes other than 16x16: (case name, w px, h px) -> image
SIZED = {("borde derecho", 16, 8): crop(48, 32, 16, 8), ("borde izquierdo", 16, 8): crop(48, 40, 16, 8),
         ("borde de abajo", 8, 16): crop(48, 48, 8, 16), ("borde de arriba", 8, 16): crop(56, 48, 8, 16)}
OVERHANG = ("plataforma", "muro donde llega una plataforma")  # drawn 16 tall from their cell down


def piece(name, w, h):
    if name is None:
        return None
    if name == "relleno (vacío)":
        return crop(VOID[0], VOID[1], w, h)  # flat dark: any cut of it works
    if (w, h) == (16, 16):
        return m16.DONE[name]
    if (w, h) == (16, 8) and name.startswith(OVERHANG):
        return m16.DONE[name]  # 16x16, hangs over the cell below
    return SIZED.get((name, w, h))


def strips(cuts, n):
    """Cell spans between cuts: 2-cell strips, one 1-cell strip in the middle of an odd gap."""
    out = []
    for a, b in zip(cuts, cuts[1:]):
        L = b - a
        sizes = [2] * (L // 2)
        if L % 2:
            sizes.insert(len(sizes) // 2, 1)
        x = a
        for s in sizes:
            out.append((x, s))
            x += s
    return out


def build(cell, W, H):
    """cell(x, y) y down -> pieces [(x0, w, y0, h)] in cells, every one all stone or all air, 1-2 cells each way.
    1. Each row is cut where it changes from stone to air; 2-cell strips between cuts (one 1-cell strip in the middle
       of an odd gap).
    2. Each strip (same x and width) running down consecutive rows is cut where its own cells change, and split the
       same way. So cuts stay local: a step somewhere else in the room doesn't slice this wall or floor."""
    B = [{x for x in range(1, W) if cell(x - 1, y) != cell(x, y)} for y in range(H)]
    row_strips = []
    for y in range(H):
        cuts = {0, W} | B[y]
        row_strips.append(set(strips(sorted(cuts), W)))
    out = []
    for y in range(H):
        for (x0, w) in sorted(row_strips[y]):
            if y > 0 and (x0, w) in row_strips[y - 1]:
                continue  # not the top of this strip's run
            y1 = y
            while y1 < H and (x0, w) in row_strips[y1]:
                y1 += 1
            cuts = {y, y1} | {yy for yy in range(y + 1, y1) if cell(x0, yy - 1) != cell(x0, yy)}
            for y0, h in strips(sorted(cuts), y1):
                out.append((x0, w, y0, h))
    return out


def room_cells(rows, pad=6):
    """A room piece alone: stone all round, its openings carried on outward through that stone (to the next room)."""
    H, W = len(rows), max(len(r) for r in rows)
    air = lambda x, y: x < len(rows[y]) and rows[y][x] not in "#V"
    def cell(x, y):
        x, y = x - pad, y - pad
        if 0 <= x < W and 0 <= y < H:
            return not air(x, y)
        if 0 <= x < W and y < 0:
            return not air(x, 0)       # above an opening in the top row
        if 0 <= x < W and y >= H:
            return not air(x, H - 1)   # below an opening in the bottom row
        if 0 <= y < H and x < 0:
            return not air(0, y)
        if 0 <= y < H and x >= W:
            return not air(W - 1, y)
        return True
    return cell, W + 2 * pad, H + 2 * pad


def stage_cells(st, pad=6):
    rows, rects = st["rows"], st["layerRects"]
    H, W = len(rows), max(len(r) for r in rows)
    top = max(rects[i + 1] + rects[i + 3] for i in range(0, len(rects), 4))
    def cell(x, yd):
        x, yd = x - pad, yd - pad
        if yd < 0:
            return False  # sky
        if x < 0 or x >= W or yd >= H:
            return True
        if x < len(rows[yd]) and rows[yd][x] in "#V":
            return True
        y = H - 1 - yd
        if y >= top:
            return False
        return not any(rects[i] <= x < rects[i] + rects[i + 2] and rects[i + 1] <= y < rects[i + 1] + rects[i + 3]
                       for i in range(0, len(rects), 4))
    return cell, W + 2 * pad, H + pad * 2


def main():
    rooms = json.load(open(os.path.join(ROOT, "Assets", "Resources", "Cells", "Castle_Cells.json")))["cells"]
    sys.path.insert(0, os.path.join(ROOT, "LevelServer"))
    import stage
    layers = json.load(open(os.path.join(ROOT, "Assets", "Resources", "Layers", "Castle.json"), encoding="utf-8"))
    maps = [(r["name"], *room_cells(r["rows"])) for r in rooms]
    n_rooms = len(maps)
    maps += [(f"stage seed {s}", *stage_cells(stage.generate(layers, s))) for s in (1, 2, 3, 4)]

    # Classify every piece of every map.
    built, count, first = [], {}, {}
    for mi, (name, cell, W, H) in enumerate(maps):
        items = []
        for x0, w, y0, h in build(cell, W, H):
            if not cell(x0, y0):
                continue
            # Neighbours of the piece: the cells just past each of its sides (offset -1, 0, 1 on each axis).
            X = {-1: x0 - 1, 0: x0, 1: x0 + w}
            Y = {-1: y0 - 1, 0: y0, 1: y0 + h}
            solid = lambda a, b, X=X, Y=Y: cell(X[a], Y[b])
            done, key = m16.classify(solid, 0, 0)
            cid = (m16.case_id(done, key), w * 8, h * 8)
            img = piece(done, w * 8, h * 8)
            items.append((x0, y0, w, h, cid, done, img))
            if img is None or (w, h) != (2, 2):
                count[cid] = count.get(cid, 0) + 1
                first.setdefault(cid, (mi, x0, y0, w, h, done, key))
        built.append((name, W, H, items))

    pending = sorted([c for c in count if all(it[6] is None for b in built for it in b[3] if it[4] == c)],
                     key=lambda c: -count[c])
    number = {c: i + 1 for i, c in enumerate(pending)}
    color = {}
    for i, c in enumerate(pending):
        r, g, b = colorsys.hsv_to_rgb((i * 0.13) % 1.0, 0.55, 0.95)
        color[c] = (int(r * 255), int(g * 255), int(b * 255), 255)

    def render(W, H, items, labels=True):
        img = Image.new("RGBA", (W * 8, H * 8), BACK)
        d = ImageDraw.Draw(img)
        late = []
        for x0, y0, w, h, cid, done, art in items:
            X, Y = x0 * 8, y0 * 8
            if art is None:
                d.rectangle([X, Y, X + w * 8 - 1, Y + h * 8 - 1], fill=color[cid], outline=(90, 40, 80, 255))
                if labels and w * h > 1:
                    d.text((X + w * 4, Y + h * 4), str(number[cid]), fill=(40, 30, 50, 255), font=m16.font(8 if w * h < 4 else 10), anchor="mm")
                continue
            if art.height > h * 8:
                late.append((art, X, Y))
                continue
            img.alpha_composite(art, (X, Y))
        for art, X, Y in late:  # overhangs last, over the cell below
            img.alpha_composite(art, (X, Y))
        return img

    def sheet_of(imgs, titles, per, scale, name):
        gap = 12
        cw, ch = max(i.width for i in imgs), max(i.height for i in imgs) + 14
        nrows = (len(imgs) + per - 1) // per
        sh = Image.new("RGBA", (gap + per * (cw + gap), gap + nrows * (ch + gap)), (250, 250, 252, 255))
        ds = ImageDraw.Draw(sh)
        for k, (i, t_) in enumerate(zip(imgs, titles)):
            x, y = gap + (k % per) * (cw + gap), gap + (k // per) * (ch + gap)
            ds.text((x, y), t_, fill=(30, 30, 40, 255), font=m16.font(11))
            sh.alpha_composite(i, (x, y + 14))
        m16.save(sh.resize((sh.width * scale, sh.height * scale), Image.NEAREST), name)

    sheet_of([render(W, H, it) for _, W, H, it in built[:n_rooms]], [b[0] for b in built[:n_rooms]], 7, 2, "Test_8px_Rooms.png")
    sheet_of([render(W, H, it) for _, W, H, it in built[n_rooms:]], [b[0] for b in built[n_rooms:]], 4, 1, "Test_8px_Stages.png")

    print(f"{len(count) - len(pending)} of {len(count)} sized cases have a piece; missing, most frequent first:")
    for c in pending:
        mi, x0, y0, w, h, done, key = first[c]
        print(f"  {number[c]:2d}. {count[c]:3d}x  {(done or m16.describe(key))} ({c[1]}x{c[2]})  e.g. {built[mi][0]}")


if __name__ == "__main__":
    main()
