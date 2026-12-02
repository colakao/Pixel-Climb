"""Step 1 of the 16 px look: stone made only of 16x16 tiles, filled in like an album.

  python -I "Art/Tile Rules/make_16_only.py"

Rooms (Assets/Resources/Cells/Castle_Cells.json) and stages are 8 px cells; here every 2x2 cells become one 16 px
tile, stone if 2+ of its 4 cells are (so 1-cell platforms and walls stay, as 1 tile). Every different situation a tile can be in
(the stone and air around it) is a case.

Writes, in this folder:
  Album.png       1 px = 1 art px. One entry per case: a 5x5-tile cut of a real room where the case shows up, the
                  case's tile in the middle. Done cases show their art from Art/Castle_Tileset_Bigger2.psd; the rest are
                  a flat colour. Draw over a flat-coloured middle tile, save, run again: that drawing becomes the case's
                  tile everywhere (the cuts around the other cases update too). Only the middle tiles are read; the
                  rest is redrawn each run (the old file is kept as Album_backup.png).
  Album_View.png  the album at 3x with the case names, the middle tile framed.
  Test_16px_Rooms.png   every room piece built from the done tiles; a pending tile shows its case colour and number.
  Test_16px_Stages.png  whole stages (LevelServer/stage.py, seeds 1-4), the stone outside the rooms included.
Album.json keeps each case's place in the album, so drawn tiles stay with their case.

Tiles from Art/Castle_Tileset_Bigger2.psd (px): the 48x48 block at 0,0 as a 3x3 of 16x16 (corners and edges; its
middle is not used), clean void 24,96, room corners 0,48 top-left / 16,48 bottom-left / 32,48 bottom-right / 0,64
top-right, and the platform, pillar and wall tiles in ADD_POS.
Later, one case at a time: the 1-cell extenders (48,32 / 48,40 16x8, 48,48 / 56,48 8x16), then the 8 px stairs.
"""
import colorsys
import json
import os
import shutil
import sys

from PIL import Image, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.join(HERE, "..", "..")
TS = Image.open(os.path.join(ROOT, "Art", "Castle_Tileset_Bigger2.psd")).convert("RGBA")
ALBUM, ALBUM_JSON = os.path.join(HERE, "Album.png"), os.path.join(HERE, "Album.json")
BACK = (70, 66, 104, 255)  # room air
PAD = 3                    # tiles of stone around each room
CTX = 2                    # tiles of context on each side of an album slot (5x5)
COLS, GAP = 4, 16          # album entries per row, px between entries
T = 16


def tile(x, y):
    return TS.crop((x, y, x + T, y + T))


DONE = {"esquina exterior arriba-izq": tile(0, 0), "borde de arriba": tile(16, 0), "esquina exterior arriba-der": tile(32, 0),
        "borde izquierdo": tile(0, 16), "borde derecho": tile(32, 16),
        "esquina exterior abajo-izq": tile(0, 32), "borde de abajo": tile(16, 32), "esquina exterior abajo-der": tile(32, 32),
        "relleno (vacío)": tile(24, 96),
        "esquina de sala arriba-izq": tile(0, 48), "esquina de sala abajo-izq": tile(16, 48),
        "esquina de sala abajo-der": tile(32, 48), "esquina de sala arriba-der": tile(0, 64)}
# The tiles drawn for the album (platforms, pillars and the walls they meet), now in the sheet too; px.
ADD_POS = {"plataforma: punta izquierda": (32, 144), "plataforma: tramo del medio": (48, 144),
           "plataforma: punta derecha": (64, 144),
           "plataforma: punta pegada a un muro a su izquierda": (16, 160),
           "plataforma: punta pegada a un muro a su derecha": (48, 160),
           "muro donde llega una plataforma por la derecha": (0, 160),
           "muro donde llega una plataforma por la izquierda": (64, 160),
           "muro donde llega una plataforma por la derecha, al ras de su cara de abajo": (0, 176),
           "muro donde llega una plataforma por la izquierda, al ras de su cara de abajo": (64, 176),
           "pilar: punta de arriba": (40, 96), "pilar: tramo del medio": (40, 112), "pilar: punta de abajo": (40, 128),
           "pilar: base apoyada en un muro": (40, 128), "pilar: colgando de un muro": (40, 96),
           "plataforma de 1 tile, muro a su izquierda": (16, 144),
           "plataforma de 1 tile, muro a su derecha": (16, 144, "mirror"),
           "muro donde se apoya un pilar, al ras de su cara derecha": (0, 144),
           "muro donde se apoya un pilar, al ras de su cara izquierda": (0, 144, "mirror")}
for _name, (_x, _y, *_flip) in ADD_POS.items():  # "mirror": the same tile flipped left-right
    _t = tile(_x, _y)
    DONE[_name] = _t.transpose(Image.Transpose.FLIP_LEFT_RIGHT) if _flip else _t
ROOM = {(1, 1): "esquina de sala arriba-izq", (1, -1): "esquina de sala abajo-izq",
        (-1, -1): "esquina de sala abajo-der", (-1, 1): "esquina de sala arriba-der"}  # key = where the air is, y down


# ---------------------------------------------------------------- cases
def classify(solid, x, y):
    """(done tile name or None, case key). The key is the 4 sides plus each diagonal that can matter (both sides next
    to it are stone); a diagonal that can't change the look is None."""
    n, s, w, e = solid(x, y - 1), solid(x, y + 1), solid(x - 1, y), solid(x + 1, y)
    diag = {(dx, dy): solid(x + dx, y + dy) for dx in (-1, 1) for dy in (-1, 1)}
    key = (n, s, w, e) + tuple(diag[(dx, dy)] if solid(x + dx, y) and solid(x, y + dy) else None
                               for dx, dy in ((-1, -1), (1, -1), (-1, 1), (1, 1)))
    opens = [d for d, v in diag.items() if not v]
    flat = lambda x, y: solid(x, y) and not solid(x, y - 1) and not solid(x, y + 1)   # 1-tile platform
    thin = lambda x, y: solid(x, y) and not solid(x - 1, y) and not solid(x + 1, y)   # 1-tile wall
    added = None
    if not n and not s:  # what each end of a 1-tile platform touches: a = air, p = more platform, w = a wall
        L = "a" if not w else "p" if flat(x - 1, y) else "w"
        R = "a" if not e else "p" if flat(x + 1, y) else "w"
        key += (L, R)
        added = {("a", "p"): "plataforma: punta izquierda", ("p", "p"): "plataforma: tramo del medio",
                 ("p", "a"): "plataforma: punta derecha", ("w", "p"): "plataforma: punta pegada a un muro a su izquierda",
                 ("p", "w"): "plataforma: punta pegada a un muro a su derecha",
                 ("w", "a"): "plataforma de 1 tile, muro a su izquierda",
                 ("a", "w"): "plataforma de 1 tile, muro a su derecha"}.get((L, R))
    elif not w and not e:
        U = "a" if not n else "v" if thin(x, y - 1) else "w"
        D = "a" if not s else "v" if thin(x, y + 1) else "w"
        key += (U, D)
        added = {("a", "v"): "pilar: punta de arriba", ("v", "v"): "pilar: tramo del medio",
                 ("v", "a"): "pilar: punta de abajo", ("v", "w"): "pilar: base apoyada en un muro",
                 ("w", "v"): "pilar: colgando de un muro"}.get((U, D))
    elif n and s and w and not e and thin(x, y - 1) and not diag[(-1, -1)]:
        added = "muro donde se apoya un pilar, al ras de su cara derecha"
    elif n and s and e and not w and thin(x, y - 1) and not diag[(1, -1)]:
        added = "muro donde se apoya un pilar, al ras de su cara izquierda"
    elif n and w and e and not s and diag[(-1, -1)] and not diag[(1, -1)]:
        added = "muro donde llega una plataforma por la derecha, al ras de su cara de abajo"
    elif n and w and e and not s and diag[(1, -1)] and not diag[(-1, -1)]:
        added = "muro donde llega una plataforma por la izquierda, al ras de su cara de abajo"
    elif n and s and w and e and set(opens) == {(1, -1), (1, 1)}:
        added = "muro donde llega una plataforma por la derecha"
    elif n and s and w and e and set(opens) == {(-1, -1), (-1, 1)}:
        added = "muro donde llega una plataforma por la izquierda"
    if added:
        return (added if added in DONE else None), key
    if n and s and w and e:
        if not opens:
            return "relleno (vacío)", key
        return (ROOM[opens[0]] if len(opens) == 1 else None), key
    sides = (not n, not s, not w, not e)
    if sum(sides) == 1:
        name, need = {(1, 0, 0, 0): ("borde de arriba", [(-1, 1), (1, 1)]), (0, 1, 0, 0): ("borde de abajo", [(-1, -1), (1, -1)]),
                      (0, 0, 1, 0): ("borde izquierdo", [(1, -1), (1, 1)]), (0, 0, 0, 1): ("borde derecho", [(-1, -1), (-1, 1)])}[sides]
        return (name if all(diag[d] for d in need) else None), key
    if sum(sides) == 2:
        corner = {(1, 0, 1, 0): ("esquina exterior arriba-izq", (1, 1)), (1, 0, 0, 1): ("esquina exterior arriba-der", (-1, 1)),
                  (0, 1, 1, 0): ("esquina exterior abajo-izq", (1, -1)), (0, 1, 0, 1): ("esquina exterior abajo-der", (-1, -1))}.get(sides)
        if corner and diag[corner[1]]:
            return corner[0], key
    return None, key


def describe(key):
    n, s, w, e = key[:4]
    openn = [d for d, v in zip("arriba abajo izq der".split(), (n, s, w, e)) if not v]
    if not openn:
        pass
    if not n and not s and not w and not e:
        return "tile suelto (aire en los 4 lados)"
    side = {"a": "aire", "p": "plataforma", "w": "muro", "v": "pilar"}
    if not n and not s:
        return f"plataforma de 1 tile: a la izq {side[key[8]]}, a la der {side[key[9]]}"
    if not w and not e:
        return f"muro de 1 tile: arriba {side[key[8]]}, abajo {side[key[9]]}"
    dg = dict(zip(((-1, -1), (1, -1), (-1, 1), (1, 1)), key[4:8]))
    air = {d for d, v in dg.items() if v is False}
    if not openn:
        named = {frozenset({(1, -1), (1, 1)}): "muro donde llega una plataforma por la derecha",
                 frozenset({(-1, -1), (-1, 1)}): "muro donde llega una plataforma por la izquierda",
                 frozenset({(-1, -1), (1, -1)}): "suelo con un muro de 1 tile parado encima",
                 frozenset({(-1, 1), (1, 1)}): "techo con un muro de 1 tile colgando"}
        return named.get(frozenset(air), "rodeado de piedra, aire en 2+ diagonales (cruce)")
    if len(openn) == 1 and len(air) == 1:
        (dx, dy), = air
        if openn[0] in ("arriba", "abajo"):
            return f"plataforma que llega por la {'izquierda' if dx < 0 else 'derecha'}, al ras de la cara de {openn[0]}"
        return f"muro de 1 tile que llega por {'arriba' if dy < 0 else 'abajo'}, al ras de la cara {openn[0]}"
    if len(openn) == 1:
        return f"borde (aire {openn[0]}) con aire en las diagonales de atrás"
    return f"esquina (aire {' y '.join(openn)}) con aire en la diagonal de adentro (codo de 1 tile)"


def downsample_cells(cell, W, H, pad_top=True):
    """cell(x, y), y down -> tile grid (stone if 2+ of the 4 cells are), with PAD tiles of stone around it (no stone
    above when pad_top is False: the sky over a stage)."""
    tw, th = (W + 1) // 2, (H + 1) // 2
    g = [[sum(cell(min(2 * x + i, W - 1), min(2 * y + j, H - 1)) for i in (0, 1) for j in (0, 1)) >= 2
          for x in range(tw)] for y in range(th)]
    full = tw + 2 * PAD
    top = [[pad_top] * full for _ in range(PAD)]
    return top + [[True] * PAD + r + [True] * PAD for r in g] + [[True] * full for _ in range(PAD)]


def downsample(rows):
    """A room piece: its own cells, stone all round."""
    H, W = len(rows), max(len(r) for r in rows)
    return downsample_cells(lambda x, y: x >= len(rows[y]) or rows[y][x] in "#V", W, H)


def stage_grid(st):
    """A stage: its cells plus the stone outside the rooms (as the game draws it), open sky above the top room."""
    rows, rects = st["rows"], st["layerRects"]
    H, W = len(rows), max(len(r) for r in rows)
    top = max(rects[i + 1] + rects[i + 3] for i in range(0, len(rects), 4))

    def cell(x, yd):
        y = H - 1 - yd  # game y (up)
        if x < len(rows[yd]) and rows[yd][x] in "#V":
            return True
        if y >= top:
            return False
        return not any(rects[i] <= x < rects[i] + rects[i + 2] and rects[i + 1] <= y < rects[i + 1] + rects[i + 3]
                       for i in range(0, len(rects), 4))
    return downsample_cells(cell, W, H, pad_top=False)


def solid_of(g):
    H, W = len(g), len(g[0])
    return lambda x, y: x < 0 or y < 0 or x >= W or y >= H or g[y][x]


def case_id(done, key):
    return "done:" + done if done else "case:" + "".join(v if isinstance(v, str) else "x" if v is None else "1" if v else "0" for v in key)


def save(img, name):
    """Save; if the file is open elsewhere (Windows won't let it be replaced), save next to it as <name>_new.png."""
    path = os.path.join(HERE, name)
    try:
        img.save(path)
    except OSError:
        alt = path[:-4] + "_new.png"
        img.save(alt)
        print(f"{name} is open in another program: saved as {os.path.basename(alt)}")


def font(size):
    try:
        return ImageFont.truetype("arial.ttf", size)
    except OSError:
        return ImageFont.load_default()


# ---------------------------------------------------------------- album
def main():
    rooms = json.load(open(os.path.join(ROOT, "Assets", "Resources", "Cells", "Castle_Cells.json")))["cells"]
    sys.path.insert(0, os.path.join(ROOT, "LevelServer"))
    sys.dont_write_bytecode = True
    import stage
    layers = json.load(open(os.path.join(ROOT, "Assets", "Resources", "Layers", "Castle.json"), encoding="utf-8"))
    stages = [stage.generate(layers, seed) for seed in (1, 2, 3, 4)]
    names = [r["name"] for r in rooms] + [f"stage seed {st['seed']}" for st in stages]
    grids = [downsample(r["rows"]) for r in rooms] + [stage_grid(st) for st in stages]

    count, first, info = {}, {}, {}
    for ri, g in enumerate(grids):
        solid = solid_of(g)
        for y in range(len(g)):
            for x in range(len(g[0])):
                if g[y][x]:
                    done, key = classify(solid, x, y)
                    cid = case_id(done, key)
                    count[cid] = count.get(cid, 0) + 1
                    first.setdefault(cid, (ri, x, y))
                    info[cid] = (done, key)

    # Album order: done tiles first (in sheet order), then pending cases, most frequent first. Kept in Album.json.
    order = json.load(open(ALBUM_JSON))["order"] if os.path.exists(ALBUM_JSON) else []
    new = [c for c in sorted(count, key=lambda c: (not c.startswith("done:"),
                                                   list(DONE).index(c[5:]) if c.startswith("done:") else -count[c], c))
           if c not in order]
    order += new
    json.dump({"order": order}, open(ALBUM_JSON, "w"), indent=1)
    # A case no map has any more keeps its place (an empty gap), so every other case stays in its own slot.
    pending = [c for c in order if c.startswith("case:") and c in count]
    number = {c: i + 1 for i, c in enumerate(pending)}
    color = {}
    for i, c in enumerate(pending):
        r, g_, b = colorsys.hsv_to_rgb((i * 0.13) % 1.0, 0.55, 0.95)
        color[c] = (int(r * 255), int(g_ * 255), int(b * 255), 255)

    size = (2 * CTX + 1) * T
    stride = size + GAP
    rows_n = (len(order) + COLS - 1) // COLS
    AW, AH = GAP + COLS * stride, GAP + rows_n * stride

    def slot_pos(i):
        return GAP + (i % COLS) * stride + CTX * T, GAP + (i // COLS) * stride + CTX * T

    # Drawn tiles: a pending case's middle tile that is no longer its flat colour.
    drawn = {}
    if os.path.exists(ALBUM):
        old = Image.open(ALBUM).convert("RGBA")
        for i, c in enumerate(order):
            if c not in count:
                continue
            if c not in color:
                continue
            x, y = slot_pos(i)
            if x + T > old.width or y + T > old.height:
                continue
            t = old.crop((x, y, x + T, y + T))
            if any(p != color[c] for p in t.getdata()):
                drawn[c] = t
        if os.path.exists(ALBUM):
            shutil.copyfile(ALBUM, os.path.join(HERE, "Album_backup.png"))

    def art(cid):
        """The tile for a case: sheet art, the album drawing, or None (pending)."""
        done, _ = info.get(cid, (cid[5:] if cid.startswith("done:") else None, None))
        return DONE[done] if done else drawn.get(cid)

    def draw_tile(img, d, cid, px, py, labels):
        t = art(cid)
        if t is not None:
            d.rectangle([px, py, px + T - 1, py + T - 1], fill=BACK)  # see-through parts of a tile show room air
            img.alpha_composite(t, (px, py))
            return
        d.rectangle([px, py, px + T - 1, py + T - 1], fill=color[cid])
        if labels:
            d.text((px + T // 2, py + T // 2), str(number[cid]), fill=(40, 30, 50, 255), font=font(11), anchor="mm")

    album = Image.new("RGBA", (AW, AH), (250, 250, 252, 255))
    da = ImageDraw.Draw(album)
    for i, c in enumerate(order):
        if c not in count:
            continue
        sx, sy = slot_pos(i)
        ri, cx, cy = first[c]
        g = grids[ri]
        solid = solid_of(g)
        for dy in range(-CTX, CTX + 1):
            for dx in range(-CTX, CTX + 1):
                x, y, px, py = cx + dx, cy + dy, sx + dx * T, sy + dy * T
                if not solid(x, y):
                    da.rectangle([px, py, px + T - 1, py + T - 1], fill=BACK)
                elif (dx, dy) == (0, 0):
                    draw_tile(album, da, c, px, py, 0)
                else:
                    nd, nk = classify(solid, x, y)
                    draw_tile(album, da, case_id(nd, nk), px, py, 0)
    album.save(ALBUM)

    # View: the album at 3x, names under each entry, middle tile framed, numbers on pending tiles.
    z, text_h = 3, 46
    vw, vh = GAP * z + COLS * stride * z, GAP * z + rows_n * (stride * z + text_h)
    view = Image.new("RGBA", (vw, vh), (250, 250, 252, 255))
    dv = ImageDraw.Draw(view)
    f, fs = font(14), font(12)
    for i, c in enumerate(order):
        if c not in count:
            continue
        sx, sy = slot_pos(i)
        bx, by = sx - CTX * T, sy - CTX * T
        vx, vy = GAP * z + (i % COLS) * stride * z, GAP * z + (i // COLS) * (stride * z + text_h)
        view.alpha_composite(album.crop((bx, by, bx + size, by + size)).resize((size * z, size * z), Image.NEAREST), (vx, vy))
        mx, my = vx + CTX * T * z, vy + CTX * T * z
        if c in number and c not in drawn:
            dv.text((mx + T * z // 2, my + T * z // 2), str(number[c]), fill=(40, 30, 50, 255), font=font(22), anchor="mm")
        dv.rectangle([mx - 2, my - 2, mx + T * z + 1, my + T * z + 1], outline=(255, 255, 255, 255), width=2)
        dv.rectangle([mx - 4, my - 4, mx + T * z + 3, my + T * z + 3], outline=(20, 20, 30, 255), width=2)
        done, key = info[c]
        if done:
            title, state = done, "hecho (Bigger2)"
        else:
            title = f"Caso {number[c]}: {describe(key)}"
            state = "dibujado en el álbum" if c in drawn else "falta"
        words, lines = title.split(), [""]
        for w_ in words:  # wrap to the entry width
            if dv.textlength(lines[-1] + " " + w_, font=f) > size * z:
                lines.append(w_)
            else:
                lines[-1] = (lines[-1] + " " + w_).strip()
        ty = vy + size * z + 3
        for ln in lines[:2]:
            dv.text((vx, ty), ln, fill=(30, 30, 40, 255), font=f)
            ty += 16
        dv.text((vx, ty), f"{state} · {count[c]} tiles", fill=(110, 110, 125, 255), font=fs)
    save(view, "Album_View.png")

    def render(g):
        solid = solid_of(g)
        img = Image.new("RGBA", (len(g[0]) * T, len(g) * T), BACK)
        d = ImageDraw.Draw(img)
        for y in range(len(g)):
            for x in range(len(g[0])):
                if g[y][x]:
                    nd, nk = classify(solid, x, y)
                    draw_tile(img, d, case_id(nd, nk), x * T, y * T, 2)
        return img

    def sheet_of(imgs, titles, per, scale, name):
        gap = 12
        cw, ch = max(i.width for i in imgs), max(i.height for i in imgs) + 14
        nrows = (len(imgs) + per - 1) // per
        sh = Image.new("RGBA", (gap + per * (cw + gap), gap + nrows * (ch + gap)), (250, 250, 252, 255))
        ds = ImageDraw.Draw(sh)
        for k, (i, t_) in enumerate(zip(imgs, titles)):
            x, y = gap + (k % per) * (cw + gap), gap + (k // per) * (ch + gap)
            ds.text((x, y), t_, fill=(30, 30, 40, 255), font=font(11))
            sh.alpha_composite(i, (x, y + 14))
        save(sh.resize((sh.width * scale, sh.height * scale), Image.NEAREST), name)

    n_rooms = len(rooms)
    sheet_of([render(g) for g in grids[:n_rooms]], names[:n_rooms], 7, 2, "Test_16px_Rooms.png")
    sheet_of([render(g) for g in grids[n_rooms:]], names[n_rooms:], 4, 1, "Test_16px_Stages.png")

    left = [c for c in pending if c not in drawn]
    present = [c for c in order if c in count]
    print(f"{len(present) - len(left)} of {len(present)} cases have a tile; still to draw: "
          + ", ".join(f"{number[c]} ({count[c]})" for c in left))


if __name__ == "__main__":
    main()
