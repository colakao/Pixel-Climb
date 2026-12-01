"""Cell pieces for the cell-grid levels (user's sketch, 2026-11-27).

A level is a grid of cells, 2 wide. Every 2x2 block is one "chunk" with an entry from the block below and at least one
exit up. Each cell is a path piece: straight, L, T or cross, picked by which sides are open:
  U = gap in the ceiling (x 7-12)       D = one-way hatch in the floor (x 7-12; drag down to drop through)
  L / R = doorway in the side wall, floor level (y 1-5)
Pieces marked mirror=True also serve their left-right mirror (L <-> R).
Kinds (5th field, default "slime"): slime rooms; "puzzle" rooms (spikes, vines, one route); "vine" shafts (vertical rooms).
The level goes slime, puzzle, slime, vine, ... (roomPattern). V = stone covered in vines: the knight clings to it.

  python -I LevelServer/cells.py          check every piece (every open side reaches every other) and write the JSON
  python -I LevelServer/cells.py --show   print the pieces
"""
import json
import math
import os
import sys
from collections import deque

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import check_level as C  # noqa: E402

N = 20                      # cell size in cells (8 px each)
GAP = range(7, 13)          # x of the U gap / D hatch
DOOR = range(1, 6)          # y of the L / R doorways
OUT = os.path.join(HERE, "..", "Assets", "Resources", "Cells", "Castle_Cells.json")
PHYS = {"jumpForce": 30, "gravity": 40}
TERRAIN = "#-V^vo."          # what the simulator sees; enemies and items count as air


def cell(open_, items):
    g = [["." for _ in range(N)] for _ in range(N)]  # g[y][x], y = 0 at the bottom
    for i in range(N):
        g[0][i] = g[N - 1][i] = g[i][0] = g[i][N - 1] = "#"
    if "U" in open_:
        for x in GAP:
            g[N - 1][x] = "."
    if "D" in open_:
        for x in GAP:
            g[0][x] = "-"
    if "L" in open_:
        for y in DOOR:
            g[y][0] = "."
    if "R" in open_:
        for y in DOOR:
            g[y][N - 1] = "."
    for it in items:
        k = it[0]
        if k == "st":              # stone slab: x, y(top), w[, h]
            _, x, y, w, *h = it
            for yy in range(y - (h[0] if h else 1) + 1, y + 1):
                for xx in range(x, x + w):
                    g[yy][xx] = "#"
        elif k == "le":            # wooden ledge: x, y, w
            _, x, y, w = it
            for xx in range(x, x + w):
                g[y][xx] = "-"
        else:                      # single: "M" slime, "C" chest, "+" heart, "u" shield, "x" long sword
            _, x, y = it
            g[y][x] = k
    return ["".join(g[y]) for y in range(N - 1, -1, -1)]


def art(open_, rows):
    """A piece drawn as 20 rows (top first): hallways and shaped rooms carved out of stone.
    Checks the border openings match `open_` (U gap x7-12, D hatch x7-12, L/R doorway y1-5)."""
    assert len(rows) == N and all(len(r) == N for r in rows), [len(r) for r in rows]
    g = lambda x, y: rows[N - 1 - y][x]
    for x in range(N):
        want_top = "." if ("U" in open_ and x in GAP) else "#"
        want_bot = "-" if ("D" in open_ and x in GAP) else "#"
        assert g(x, N - 1) == want_top and g(x, 0) == want_bot, (open_, "top/bottom", x)
    for y in range(1, N - 1):
        for side, x in (("L", 0), ("R", N - 1)):
            want = "." if (side in open_ and y in DOOR) else "#"
            assert g(x, y) == want, (open_, side, y)
    return sink_spikes(rows)


def sink_spikes(rows):
    """Floor spikes always sit one cell lower than the floor beside them (user, 2026-12-01: "spikes only in lowered
    platforms, so that they're not sitting on the same level"): a ^ standing on stone at least 2 thick (or on the
    bottom border, which has the next cell's stone under it) moves down into it, leaving a 1-deep pit."""
    g = [list(r) for r in reversed(rows)]  # g[y][x], y = 0 at the bottom
    for y in range(1, N):
        for x in range(N):
            if g[y][x] == "^" and g[y - 1][x] == "#" and (y - 1 == 0 or g[y - 2][x] == "#"):
                g[y][x], g[y - 1][x] = ".", "^"
    return ["".join(r) for r in reversed(g)]


# Hallway pieces (2026-11-28): tunnels, shafts, shelves and pockets instead of boxes with slabs.
# Heights between floors stay <= 9 (a full jump rises ~11 cells); tunnels are at least 4 tall.
PIECES = [
    # straight
    ("DU snake", "DU", True, [
        "#######......#######",
        "##................##",
        "##................##",
        "##................##",
        "##................##",
        "##................##",
        "##...........M....##",
        "##.....#############",
        "##................##",
        "##................##",
        "##................##",
        "##........M.......##",
        "##############....##",
        "##############....##",
        "##................##",
        "##................##",
        "##................##",
        "##................##",
        "##................##",
        "#######------#######"]),
    ("DU chimney", "DU", True, [
        "#######......#######",
        "#####..........#####",
        "#####..........#####",
        "#####..........#####",
        "#####..........#####",
        "#####..M.......#####",
        "##########.....#####",
        "###...........######",
        "###...........######",
        "###...........######",
        "###...........######",
        "###...........######",
        "###...........######",
        "########......######",
        "####..........######",
        "####..........######",
        "####..........######",
        "####..........######",
        "####..........######",
        "#######------#######"]),
    ("LR bridge", "LR", False, [
        "####################",
        "####################",
        "####################",
        "####################",
        "#######......#######",
        "#####..........#####",
        "####............####",
        "###..............###",
        "##................##",
        "##................##",
        "##.......M........##",
        "##......#####.....##",
        "##.....#######....##",
        "#......#######.....#",
        "......#########.....",
        "......#########.....",
        "......#########.....",
        "......#########.....",
        "......#########.....",
        "####################"]),
    ("LR two lanes", "LR", False, [
        "####################",
        "####################",
        "####################",
        "####################",
        "####################",
        "##................##",
        "##................##",
        "##................##",
        "##................##",
        "##................##",
        "##.......+........##",
        "##....########....##",
        "##....########....##",
        "##....########....##",
        "....................",
        "....................",
        "....................",
        "....................",
        ".........M..........",
        "####################"]),
    # L
    ("RU zigzag", "RU", True, [
        "#######......#######",
        "###.............####",
        "###.............####",
        "###.............####",
        "###.............####",
        "###.M...........####",
        "#########......#####",
        "###............#####",
        "###............#####",
        "###............#####",
        "###............#####",
        "###............#####",
        "###.........M..#####",
        "###.....############",
        "###.................",
        "###.................",
        "###.................",
        "###.................",
        "###.................",
        "####################"]),
    ("DR vault", "DR", True, [
        "####################",
        "####################",
        "####################",
        "######........######",
        "####............####",
        "###..............###",
        "###......##......###",
        "##.......##.......##",
        "##................##",
        "##.............M..##",
        "##...........#######",
        "##................##",
        "##................##",
        "##................##",
        "##..................",
        "##..................",
        "##..................",
        "##..................",
        "##..................",
        "#######------#######"]),
    # T
    ("DRU fork", "DRU", True, [
        "#######......#######",
        "###.............####",
        "###.............####",
        "###.............####",
        "###.............####",
        "###.............####",
        "#########......#####",
        "###............#####",
        "###............#####",
        "###............#####",
        "###............#####",
        "###............#####",
        "###.......M....#####",
        "###.....############",
        "###.................",
        "###.................",
        "###.................",
        "###.................",
        "###.................",
        "#######------#######"]),
    ("LRU chimney", "LRU", True, [
        "#######......#######",
        "###..............###",
        "###..............###",
        "###..............###",
        "###..............###",
        "###..............###",
        "###..............###",
        "###..........#######",
        "###..............###",
        "###..............###",
        "###..............###",
        "###..............###",
        "###.............M###",
        "######......########",
        "....................",
        "....................",
        "....................",
        "....................",
        "....................",
        "####################"]),
    ("DLR hall", "DLR", False, [
        "####################",
        "####################",
        "####################",
        "####################",
        "####################",
        "####################",
        "#######......#######",
        "#####..........#####",
        "####............####",
        "###..............###",
        "###......M.......###",
        "###.....####.....###",
        "####............####",
        "#####..........#####",
        "....................",
        "....................",
        "....................",
        "....................",
        "....................",
        "#######------#######"]),
    # cross
    ("DLRU hub", "DLRU", True, [
        "#######......#######",
        "###..............###",
        "###..............###",
        "###..............###",
        "###..............###",
        "###..............###",
        "###..............###",
        "#######..........###",
        "###..............###",
        "###..............###",
        "###..............###",
        "###..............###",
        "###............M.###",
        "########......######",
        "....................",
        "....................",
        "....................",
        "....................",
        "....................",
        "#######------#######"]),
    # dead ends (side rooms with a reward)
    ("D nook", "D", True, [
        "####################",
        "####################",
        "##.......###########",
        "##.......###########",
        "##.......###########",
        "##.+.....###########",
        "#####........#######",
        "#####..........#####",
        "#####..........#####",
        "#####..........#####",
        "#####..........#####",
        "#####..........#####",
        "#####.......M..#####",
        "#####.....##########",
        "###...........######",
        "###...........######",
        "###...........######",
        "###...........######",
        "###...........######",
        "#######------#######"]),
    ("U pit", "U", True, [
        "#######......#######",
        "####............####",
        "####............####",
        "####............####",
        "####............####",
        "####...........u####",
        "####.......#########",
        "###.............####",
        "###.............####",
        "###.............####",
        "###.............####",
        "###.............####",
        "#######.........####",
        "#####..........#####",
        "#####..........#####",
        "#####..........#####",
        "#####..........#####",
        "#####..........#####",
        "#####C.........#####",
        "####################"]),
    ("R nook", "R", True, [
        "####################",
        "####################",
        "####################",
        "####################",
        "###.............####",
        "###.............####",
        "###.............####",
        "###.............####",
        "###.............####",
        "###........M..x.####",
        "###....#############",
        "###....#############",
        "###....#############",
        "###....#############",
        "###.................",
        "###.................",
        "###.................",
        "###.................",
        "###.................",
        "####################"]),
    # vine rooms (2026-11-30): a straight shaft, 2 cells tall, vines to cling to, bats crossing the way
    # puzzle rooms (2026-11-30, user's sketch): spike pits and pillars crossed with vines; one route, no side rooms
    ("DU vine zigzag", "DU", True, [
        "#######......#######",
        "###..............###",
        "###..............###",
        "###..............###",
        "###..............###",
        "###..............###",
        "###..............###",
        "###..............###",
        "##########.......###",
        "##########.......###",
        "###..............V##",
        "###..............V##",
        "###.......b......V##",
        "###..............V##",
        "###..............V##",
        "###..............V##",
        "###..............V##",
        "###..............V##",
        "###..............###",
        "#######------#######"], "vine"),
    ("DU vine chimney", "DU", True, [
        "#######......#######",
        "#####..........#####",
        "#####..........#####",
        "####V..........#####",
        "####V..........#####",
        "####V..........#####",
        "####V..........#####",
        "####V....b.....#####",
        "#####..........V####",
        "#####..........V####",
        "#####..........V####",
        "#####..........V####",
        "#####..........V####",
        "#####...b......V####",
        "#####..........V####",
        "#####..........#####",
        "#####..........#####",
        "#####..........#####",
        "#####..........#####",
        "#######------#######"], "vine"),
    ("RU spike pit", "RU", True, [
        "#######......#######",
        "###vvvv......vvvv###",
        "###..............###",
        "###..............###",
        "###..............###",
        "##V..............###",
        "##V..............###",
        "##V..............###",
        "##V..............###",
        "##V..............###",
        "##V..............###",
        "##V..............###",
        "###.......M......###",
        "###.....#####....###",
        "###.................",
        "###.................",
        "###.................",
        "###..o...o...o......",
        "###^^^^^^^^^^^^.....",
        "####################"], "puzzle"),
    ("DR vine pillar", "DR", True, [
        "####################",
        "####################",
        "####################",
        "####################",
        "###................#",
        "###................#",
        "###................#",
        "###................#",
        "###..........V##...#",
        "###..........V##...#",
        "###..........V##...#",
        "###..........V##...#",
        "###..........V##...#",
        "###..........###...#",
        "###..........###....",
        "###..........###....",
        "###..........###....",
        "###..........###....",
        "###^^^.......###....",
        "#######------#######"], "puzzle"),
    ("LR vine pillar", "LR", True, [
        "####################",
        "###..............###",
        "###..............###",
        "###..............###",
        "###..............###",
        "###..............###",
        "###.....V##V.....###",
        "###.....V##V.....###",
        "###.....V##V.....###",
        "###.....V##V.....###",
        "###.....V##V.....###",
        "###.....V##V.....###",
        "###.....V##V.....###",
        "###.....V##V.....###",
        "........####........",
        "........####........",
        "........####........",
        "........####........",
        "....^^^^####^^^^....",
        "####################"], "puzzle"),
    ("DU spike shelf", "DU", True, [
        "#######......#######",
        "###..............###",
        "###..............###",
        "###..............###",
        "###..............###",
        "###..............###",
        "###########......###",
        "###########......###",
        "###vvvvvvvv......V##",
        "###..............V##",
        "###..............V##",
        "###..............V##",
        "###..............V##",
        "###..............V##",
        "###..............V##",
        "###..............###",
        "###..............###",
        "###..............###",
        "###..............###",
        "#######------#######"], "puzzle"),
]


# ---------- checking: every open side must reach every other ----------

def test_level(rows, open_):
    """The cell with 4 cells of room around it and stubs past each opening (the neighbours' floors)."""
    P = 4
    W = N + 2 * P
    g = [["." for _ in range(W)] for _ in range(W)]
    for i, row in enumerate(rows):
        y = N - 1 - i
        for x, ch in enumerate(row):
            g[y + P][x + P] = ch if ch in TERRAIN else "."
    if "L" in open_:
        for x in range(0, P):
            g[P][x] = "#"
    if "R" in open_:
        for x in range(P + N, W):
            g[P][x] = "#"
    if "D" in open_:
        for x in range(P + 5, P + 15):
            g[0][x] = "#"
    if "U" in open_:
        for x in range(P, P + N):
            g[P + N][x] = "-" if (x - P) in GAP else "#"
    return {"rows": ["".join(g[y]) for y in range(W - 1, -1, -1)], **PHYS}, P


def explore(lv, starts):
    angles = [math.radians(a) for a in range(0, 181, C.ANGLE_STEP)]
    seen, queue = set(starts), deque(starts)
    while queue:
        x, b = queue.popleft()
        for p in C.POWERS:
            for a in angles:
                r = lv.jump(x, b, a, p)
                if r[0] == "land":
                    t = (r[1], r[2])
                    if t not in seen:
                        seen.add(t)
                        queue.append(t)
    return seen


def check_piece(rows, open_):
    data, P = test_level(rows, open_)
    lv = C.Level(data)
    mid = P + 9.5

    def entry(side):
        if side == "L":
            return [(P - 1.5, P + 1)]
        if side == "R":
            return [(P + N + 1.5, P + 1)]
        if side == "D":
            return [(mid, 1)]                        # under the hatch, jumping up into the cell
        r = lv.jump(mid, P + N - 1.0, math.radians(270), 0.01)  # falling in through the ceiling gap
        return [(r[1], r[2])] if r[0] == "land" else []

    def reached(side, states):
        if side == "L":
            return any(x < P - 0.5 for x, b in states)
        if side == "R":
            return any(x > P + N + 0.5 for x, b in states)
        if side == "D":                               # standing on the hatch (then drag down to drop)
            return any(abs(b - (P + 1)) < 0.01 and P + 7 <= x <= P + 13 for x, b in states)
        return any(b >= P + N + 0.9 for x, b in states)

    problems = []
    for a in open_:
        starts = entry(a)
        if not starts:
            problems.append(f"can't enter from {a}")
            continue
        seen = explore(lv, starts)
        for b in open_:
            if b != a and not reached(b, seen):
                problems.append(f"{a}->{b}")
    gaps = C.gap_problems(["".join(ch if ch in TERRAIN else "." for ch in r) for r in rows])
    if gaps:
        problems.append(f"gap {gaps}")
    return problems


def check_one(p):
    C.X_RES = 2
    C.POWERS = (1.0,)        # the jump is always full power (POINPY controls)
    C.WALL_HOP = (9.0, 15.0)  # and hitting a wall gives a small hop off it
    return check_piece(p["rows"], p["open"])


if __name__ == "__main__":
    pieces = [{"name": n, "open": o, "mirror": m, "kind": k[0] if k else "slime", "rows": art(o, rows)}
              for n, o, m, rows, *k in PIECES]
    if "--show" in sys.argv:
        for p in pieces:
            print(p["name"], p["open"])
            print("\n".join(p["rows"]))
        sys.exit()
    from concurrent.futures import ProcessPoolExecutor
    C.X_RES = 2  # coarser landing spots: much faster, still fine for checking reachability
    ok = True
    with ProcessPoolExecutor() as pool:
        results = list(pool.map(check_one, pieces))
    for p, probs in zip(pieces, results):
        print(f"{'OK  ' if not probs else 'FAIL'} {p['name']:16} {p['open']:5} {p['kind']:7} {', '.join(probs)}")
        ok = ok and not probs
    if not ok:
        sys.exit(1)
    data = {
        "legend": "Cell pieces 20x20 (8 px cells). U = ceiling gap x7-12, D = one-way hatch x7-12 (drag down to drop), "
                  "L/R = doorway y1-5. mirror = also used flipped left-right. M slime, C chest, + heart, u shield, "
                  "x long sword, N big slime, b bat, ^ v spikes, o saw (spins in place), V stone covered in vines (cling to it). "
                  "kind: slime / puzzle / vine; roomPattern = room kinds in path order, repeating.",
        "cols": 2, "chunkCols": 2, "chunksMin": 4, "chunksMax": 5, "branchChance": 0.5, "sideChance": 0.4,
        "lives": 3, "jumpForce": 30, "gravity": 40, "enemySpeed": 3, "stompBounce": 0.3, "landingGrace": 0.06,
        "minPower": 0.4, "diveSpeed": 32, "swordRange": 6, "viewTiles": 15, "airJumps": 1, "aimSlowMo": 0.3, "spitWindup": 1.2, "aimLook": 5,
        "roomPattern": "slime,puzzle,slime,vine", "bigSlimeChance": 0.5,
        "cells": pieces,
    }
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    json.dump(data, open(OUT, "w", encoding="utf-8"), indent=2)
    print("written", OUT)
