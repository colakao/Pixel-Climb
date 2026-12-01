"""Checks that a level can be finished with the game's jump, and how forgiving each jump is.

Simulates the player like PlayerController does: slingshot jump (a few pull strengths) in any direction, own gravity at 50 steps/s,
bounces off walls (wallBounce, default 0.6), stops dead on landing, one-way ledges only from above, spikes kill.
Usage: python -I check_level.py <level.json> [--quiet]
Exit code 1 if the bird (exit) can't be reached.
"""
import json
import math
import sys
from collections import deque

DT = 0.02
LEDGE = 5 / 16      # ledge plank thickness
SPIKE = 5 / 16      # spike height
SAW_R = 0.95        # fixed saw (o): deadly circle at the cell's centre, same radius as its collider in Saw.cs
PLAYER_W, PLAYER_H = 1.4, 1.8   # knight collider (units = cells, 8 px each)
COMFORT = 6          # degrees of aim that must work for a jump to count as comfortable
POWERS = (0.5, 0.67, 0.83, 1.0)  # slingshot pull strengths tried (share of jumpForce)
ANGLE_STEP = 2       # degrees between tried aims
X_RES = 4            # landing x is rounded to 1/X_RES cell (keeps the search small)
WALL_HOP = None      # (side, up) speeds: hitting a wall = a small jump off it (POINPY controls); None = bounce
CLING_Q = 0.25       # cling spots on a vine are rounded to this many cells of height (keeps the search small)


# How the simulator sees the newer pieces: crumbling ledges (they come back) and moving platforms (at their start)
# count as ledges; breakable bricks and arrow traps as stone. Springs, fans, saws, drop spikes, enemies and items
# are ignored (they only help, or they're dangers the player dodges).
SIM_AS = {"c": "-", "P": "-", "K": "#", "A": "#"}
# V = stone covered in vines: solid, and touching it in the air (moving into it, or falling along it) = cling. From a
# cling you jump again like from the ground, so a cling spot is a state like a landing.
WALL = "#V"


def load(source):
    data = source if isinstance(source, dict) else json.load(open(source, encoding="utf-8"))
    rows = data["rows"]
    h = len(rows)
    grid = {}
    for i, row in enumerate(rows):
        for x, ch in enumerate(row):
            grid[(x, h - 1 - i)] = SIM_AS.get(ch, ch)
    return data, grid, max(len(r) for r in rows), h


class Level:
    def __init__(self, path):
        self.data, self.g, self.w, self.h = load(path)
        self.force = self.data.get("jumpForce") or 30
        self.gravity = self.data.get("gravity") or 40
        self.bounce = self.data.get("wallBounce") or 0.6
        at = lambda x, y: self.g.get((x, y), ".")
        self.at = at
        self.start = next(((x + 0.5, y) for (x, y), c in self.g.items() if c == "S"), (1.5, 1))
        bird = [(x, y) for (x, y), c in self.g.items() if c == "B"]
        self.goal_y = self.data.get("goalY") or (min(y for _, y in bird) if bird else self.h)

    def solid(self, x, y):
        return self.at(x, y) in WALL

    def free(self, x, b):
        """No stone overlapping the body standing at x with its feet at b."""
        hw = PLAYER_W / 2
        return not any(c in WALL and x - hw < cx + 1 and x + hw > cx and b < cy + 1 - 1e-6 and b + PLAYER_H > cy + 1e-6
                       for cx, cy, c in self.boxes(x - hw, b, x + hw, b + PLAYER_H))

    def vine_beside(self, x, b, side):
        """A vine cell touching the body's left (side -1) or right (side 1) edge."""
        hw = PLAYER_W / 2
        edge = x + side * (hw + 0.05)
        cx = math.floor(edge)
        return any(self.at(cx, cy) == "V" for cy in range(math.floor(b), math.floor(b + PLAYER_H - 1e-6) + 1))

    def cling(self, x, b):
        """Cling state: height rounded to CLING_Q when that spot is free, so nearby cling spots merge."""
        q = round(b / CLING_Q) * CLING_Q
        return ("land", round(x, 3), round(q if self.free(x, q) else b, 3))

    def boxes(self, x0, y0, x1, y1):
        for cy in range(math.floor(y0) - 1, math.floor(y1) + 2):
            for cx in range(math.floor(x0) - 1, math.floor(x1) + 2):
                yield cx, cy, self.at(cx, cy)

    def jump(self, x, b, angle, power=1.0):
        """Returns ('land', x, bottom) | ('dead',) | ('none',)."""
        vx = math.cos(angle) * self.force * power
        vy = math.sin(angle) * self.force * power
        hw = PLAYER_W / 2
        for _ in range(400):
            vy -= self.gravity * DT
            # x
            nx = x + vx * DT
            vine = False
            for cx, cy, c in self.boxes(nx - hw, b, nx + hw, b + PLAYER_H):
                if c in WALL and nx - hw < cx + 1 and nx + hw > cx and b < cy + 1 - 1e-6 and b + PLAYER_H > cy + 1e-6:
                    nx = cx - hw - 1e-4 if vx > 0 else cx + 1 + hw + 1e-4
                    vine = vine or c == "V"
                    if vine:
                        continue
                    if WALL_HOP:
                        vx, vy = (-WALL_HOP[0] if vx > 0 else WALL_HOP[0]), max(vy, WALL_HOP[1])
                    else:
                        vx = -vx * self.bounce  # WallBounce
            x = nx
            if vine:
                return self.cling(x, b)
            # y
            nb = b + vy * DT
            landed = False
            for cx, cy, c in self.boxes(x - hw, nb, x + hw, nb + PLAYER_H):
                if not (x - hw < cx + 1 and x + hw > cx):
                    continue
                if c in WALL and nb < cy + 1 and nb + PLAYER_H > cy:
                    if vy < 0:
                        nb, landed = cy + 1, True
                    else:
                        nb = cy - PLAYER_H - 1e-4
                    vy = 0
                elif c == "-" and vy < 0 and b >= cy + 1 - 1e-6 and nb < cy + 1:
                    nb, landed, vy = cy + 1, True, 0
            b = nb
            # spikes
            for cx, cy, c in self.boxes(x - hw, b, x + hw, b + PLAYER_H):
                if x - hw < cx + 0.9 and x + hw > cx + 0.1:
                    if c == "^" and b < cy + SPIKE and b + PLAYER_H > cy:
                        return ("dead",)
                    if c == "v" and b + PLAYER_H > cy + 1 - SPIKE and b < cy + 1:
                        return ("dead",)
                if c == "o":
                    nx_ = min(max(cx + 0.5, x - hw), x + hw)        # nearest point of the body to the saw's centre
                    ny_ = min(max(cy + 0.5, b), b + PLAYER_H)
                    if (nx_ - cx - 0.5) ** 2 + (ny_ - cy - 0.5) ** 2 < SAW_R ** 2:
                        return ("dead",)
            if landed:
                return ("land", round(x * X_RES) / X_RES, round(b, 3))
            if vy <= 0 and (self.vine_beside(x, b, -1) or self.vine_beside(x, b, 1)):
                return self.cling(x, b)
            if b < -3:
                return ("dead",)
        return ("none",)


def surface(level, x, b):
    """Name of the platform the player stands on (for readable output)."""
    return f"row {int(round(b))}, x {x:.1f}"


def segment(lv, x, b):
    """Id of the platform run under (x, bottom): leftmost cell of the connected stone/ledge run."""
    row = int(round(b)) - 1
    cx = int(math.floor(x))
    standable = lambda c: lv.at(c, row) in "#V-" and lv.at(c, row + 1) not in WALL
    if not standable(cx):
        cx = int(math.floor(x - PLAYER_W / 2)) if standable(int(math.floor(x - PLAYER_W / 2))) else int(math.floor(x + PLAYER_W / 2))
    while standable(cx - 1):
        cx -= 1
    return (row, cx)


def check(path, quiet=False):
    """Explores every reachable standing spot, then picks the route whose hardest jump is the most forgiving."""
    import heapq
    lv = Level(path)
    angles = [math.radians(a) for a in range(0, 181, ANGLE_STEP)]
    start = (round(lv.start[0] * X_RES) / X_RES, lv.start[1])
    edges = {}  # state -> list of (window degrees, next state)
    queue = deque([start])
    seen = {start}
    while queue:
        s = queue.popleft()
        by_segment = {}  # (power, platform) -> landings
        for p in POWERS:
            for a in angles:
                r = lv.jump(s[0], s[1], a, p)
                if r[0] == "land":
                    t = (r[1], r[2])
                    by_segment.setdefault((p, segment(lv, *t)), []).append(t)
        best_window = {}
        for key, landings in by_segment.items():
            window = len(landings) * ANGLE_STEP  # degrees of aim that land on this platform at this pull
            for t in set(landings):
                if t != s:
                    best_window[t] = max(best_window.get(t, 0), window)
        out = []
        for t, window in best_window.items():
            out.append((window, t))
            if t not in seen:
                seen.add(t)
                queue.append(t)
        edges[s] = out

    # Widest path: maximise the smallest window along the route.
    best = {start: 999}
    prev = {start: None}
    heap = [(-999, start)]
    goal = None
    while heap:
        neg, s = heapq.heappop(heap)
        width = -neg
        if width < best.get(s, -1):
            continue
        if s[1] >= lv.goal_y:
            goal = s
            break
        for window, t in edges.get(s, []):
            w = min(width, window)
            if w > best.get(t, -1):
                best[t] = w
                prev[t] = s
                heapq.heappush(heap, (-w, t))

    if goal is None:
        top = max(seen, key=lambda t: t[1])
        print(f"NOT FINISHABLE with jumpForce {lv.force}, gravity {lv.gravity}. Highest reachable: row {top[1]:.0f}.")
        return False

    route = []
    t = goal
    while prev[t] is not None:
        route.append((prev[t], t))
        t = prev[t]
    route.reverse()
    lines, worst = [], 999
    for s, t in route:
        window = next(w for w, n in edges[s] if n == t)
        worst = min(worst, window)
        flag = "" if window >= COMFORT else "   <- tight"
        lines.append(f"  from {surface(lv, *s):18} to {surface(lv, *t):18} {window:3} deg of aim work{flag}")
    print(f"Finishable in {len(route)} jumps (jumpForce {lv.force}, gravity {lv.gravity}, wall bounce {lv.bounce}). "
          f"Most forgiving route's tightest jump: {worst} deg.")
    if not quiet:
        print("\n".join(lines))
    return True


MIN_GAP = 3  # vertical air between two things you can stand on / bump into, in cells (knight is 1.8 tall)


def gap_problems(rows):
    """Spots with less than MIN_GAP tiles of vertical air between stone/ledges below and above (user rule).
    Spikes and props count as air. Runs touching the top or bottom edge are ignored (passages)."""
    h = len(rows)
    blocking = lambda ch: ch in "#V-EcPKA"
    problems = []
    for x in range(max(len(r) for r in rows)):
        col = [rows[h - 1 - y][x] if x < len(rows[h - 1 - y]) else "." for y in range(h)]
        y = 0
        while y < h:
            if blocking(col[y]):
                y += 1
                continue
            start = y
            while y < h and not blocking(col[y]):
                y += 1
            if start > 0 and y < h and y - start < MIN_GAP:
                problems.append((x, start))
    return problems


def layer_test_level(layer_set, layer):
    """A single layer as a level: start on its entry, goal = landing on the next layer's entry above its exit."""
    rows = list(layer["rows"])
    w = len(rows[0])
    top, bottom = rows[0], rows[-1]
    exits = [i for i, c in enumerate(top) if c == "X"]
    entries = [i for i, c in enumerate(bottom) if c == "E"]
    if len(exits) < 2 or len(entries) < 2:
        raise ValueError("needs at least 2 X in the top row and 2 E in the bottom row")
    next_floor = "".join("-" if i in exits else "#" for i in range(w))
    body = [r.replace("X", ".").replace("E", "-") for r in rows]
    start_row = list(body[-2])
    start_row[entries[len(entries) // 2]] = "S"
    body[-2] = "".join(start_row)
    h = len(body) + 1
    return {"rows": [next_floor] + body, "goalY": h, "jumpForce": layer_set.get("jumpForce"),
            "gravity": layer_set.get("gravity"), "wallBounce": layer_set.get("wallBounce")}


def check_layers(path, quiet=False):
    """Checks every layer in a layer set. Returns True if all can be crossed."""
    layer_set = json.load(open(path, encoding="utf-8"))
    ok = True
    for layer in layer_set["layers"]:
        print(f"{layer['name']}: ", end="", flush=True)
        if len(layer["rows"]) < 6 or len({len(r) for r in layer["rows"]}) != 1:
            print("must be at least 6 rows of equal width")
            ok = False
            continue
        gaps = gap_problems(layer["rows"])
        if gaps:
            print(f"vertical gap smaller than {MIN_GAP} at (x, row from bottom): {gaps}")
            ok = False
            continue
        try:
            ok = check(layer_test_level(layer_set, layer), quiet) and ok
        except ValueError as e:
            print(e)
            ok = False
    return ok


if __name__ == "__main__":
    data = json.load(open(sys.argv[1], encoding="utf-8"))
    if "layers" in data:
        ok = check_layers(sys.argv[1], "--quiet" in sys.argv)
    else:
        gaps = gap_problems(data["rows"])
        if gaps:
            print(f"vertical gap smaller than {MIN_GAP} at (x, row from bottom): {gaps}")
        ok = check(sys.argv[1], "--quiet" in sys.argv) and not gaps
    sys.exit(0 if ok else 1)
