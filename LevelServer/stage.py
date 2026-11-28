"""Builds a stage from a layer set: picks 4-6 layers at random and stacks them so each exit (X) sits right under
the next layer's entry (E). The tower comes out crooked on purpose.
Same algorithm and random numbers as Assets/Scripts/Levels/StageGenerator.cs, so a seed gives the same stage.

Usage: python -I stage.py <layers.json> <seed> <out level.json>
"""
import json
import sys

MARGIN = 4  # each layer's size = its rows


class Lcg:
    def __init__(self, seed):
        self.state = seed & 0x7FFFFFFF

    def next(self, n):
        self.state = (self.state * 1103515245 + 12345) & 0x7FFFFFFF
        return (self.state >> 8) % n


def generate(layer_set, seed):
    pool = layer_set["layers"]
    rng = Lcg(seed)
    lo = max(1, layer_set.get("minLayers", 4))
    hi = max(lo, layer_set.get("maxLayers", 6))
    count = lo + rng.next(hi - lo + 1)

    def shuffle(a):  # Fisher-Yates
        for i in range(len(a) - 1, 0, -1):
            j = rng.next(i + 1)
            a[i], a[j] = a[j], a[i]
        return a

    normal = shuffle([p for p in pool if not p.get("arena")])
    arenas = shuffle([p for p in pool if p.get("arena")])
    normal = normal or arenas
    every = layer_set.get("arenaEvery", 3)
    picked, ni, ai = [], 0, 0
    for k in range(count):
        if every > 0 and arenas and k % every == every - 1:
            picked.append(arenas[ai % len(arenas)])
            ai += 1
        else:
            picked.append(normal[ni % len(normal)])
            ni += 1

    def first(row, ch):
        return row.index(ch)

    heights = [len(p["rows"]) for p in picked]
    bases = [0]
    for k in range(1, count):
        bases.append(bases[-1] + heights[k - 1])
    offsets = [0]
    for k in range(1, count):
        exit_x = first(picked[k - 1]["rows"][0], "X")
        entry_x = first(picked[k]["rows"][-1], "E")
        offsets.append(offsets[-1] + exit_x - entry_x)
    widths = [len(p["rows"][0]) for p in picked]
    shift = MARGIN - min(offsets)
    offsets = [o + shift for o in offsets]
    width = max(o + w for o, w in zip(offsets, widths)) + MARGIN
    roof_y = bases[-1] + heights[-1]
    height = roof_y + 3  # + roof row + 2 rows for the bird
    cells = [["."] * width for _ in range(height)]  # cells[y][x], y = 0 at the bottom

    for k, layer in enumerate(picked):
        for i, row in enumerate(layer["rows"]):
            y = bases[k] + (heights[k] - 1 - i)
            for x, ch in enumerate(row):
                cells[y][offsets[k] + x] = {"E": "-", "X": "G" if layer.get("arena") else "."}.get(ch, ch)

    entry0 = first(picked[0]["rows"][-1], "E")
    cells[1][offsets[0] + entry0 + 1] = "S"

    # Checkpoint flags just above the entry of every Nth layer.
    every = layer_set.get("checkpointEvery", 2)
    for k in range(1, count):
        if every <= 0 or k % every:
            continue
        fx, fy = offsets[k] + first(picked[k]["rows"][-1], "E") + 1, bases[k] + 1
        if cells[fy][fx] == ".":
            cells[fy][fx] = "F"

    # Roof over the last layer, with a ledge over its exit, and the bird on top.
    last = picked[-1]["rows"][0]
    exit_x = first(last, "X")
    for x in range(widths[-1]):
        cells[roof_y][offsets[-1] + x] = "-" if last[x] == "X" else "#"
    bird_x = exit_x + 4 if exit_x + 7 <= widths[-1] - 1 else exit_x - 4
    cells[roof_y + 1][offsets[-1] + bird_x] = "B"

    rects = []
    for k in range(count):
        rects += [offsets[k], bases[k], widths[k], heights[k]]
    return {
        "rows": ["".join(cells[y]) for y in range(height - 1, -1, -1)],
        "layerRects": rects,
        "layerNames": [p["name"] for p in picked],
        "seed": seed,
        "jumpForce": layer_set.get("jumpForce", 0),
        "gravity": layer_set.get("gravity", 0),
        "wallBounce": layer_set.get("wallBounce", 0),
        "viewTiles": layer_set.get("viewTiles", 0),
        "lives": layer_set.get("lives", 0),
        "enemySpeed": layer_set.get("enemySpeed", 0),
        "stompBounce": layer_set.get("stompBounce", 0),
        "landingGrace": layer_set.get("landingGrace", 0),
        "minPower": layer_set.get("minPower", 0),
        "diveSpeed": layer_set.get("diveSpeed", 0),
        "swordRange": layer_set.get("swordRange", 0),
    }


if __name__ == "__main__":
    data = generate(json.load(open(sys.argv[1], encoding="utf-8")), int(sys.argv[2]))
    json.dump(data, open(sys.argv[3], "w"), indent=1)
    print(f"seed {data['seed']}: {len(data['layerNames'])} layers: " + ", ".join(data["layerNames"]))
