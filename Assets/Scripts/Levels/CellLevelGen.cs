using System;
using System.Collections.Generic;
using System.Linq;

namespace Levels
{
    [Serializable]
    public class CellSet
    {
        public int cols = 2, chunksMin = 3, chunksMax = 4;
        public int chunkCols = 2;          // chunks side by side the path can wander across
        public float branchChance = 0.5f, sideChance = 0.4f; // sideChance: next chunk beside instead of above
        public int lives;
        public float jumpForce, gravity, wallBounce, viewTiles, enemySpeed, stompBounce, landingGrace, minPower, diveSpeed, swordRange;
        public int airJumps = -1;
        public float aimSlowMo, spitWindup, aimLook;
        // Room kinds in path order, repeating, e.g. "slime,puzzle,slime,vine". Empty = any piece anywhere.
        public string roomPattern;
        // Chance a slime room turns one of its slimes into a big slime.
        public float bigSlimeChance;
        public CellPiece[] cells;
    }

    [Serializable]
    public class CellPiece
    {
        public string name;
        public string open;   // sides open: U D L R
        public bool mirror;   // also usable flipped left-right
        public string kind;   // "slime" (default), "puzzle" (hazards and vines, no side rooms) or "vine" (vertical shaft)
        public string[] rows; // 20x20, top first
    }

    /// <summary>
    /// Cell-grid levels (user's sketch): the level is a path of chunks, each chunk 2x2 cells. From one chunk the path goes
    /// up or sideways (never down) into the next. Inside a chunk the way from the entry cell to the exit cell is never a
    /// straight climb: the exit cell is never the entry cell nor the one right above it. Extra links (branchChance per
    /// chunk) make T and cross pieces; cells left out become dead-end side rooms. Chunks off the path are solid stone.
    /// Each cell gets a piece whose open sides match its links (or a mirrored piece).
    /// Room kinds (roomPattern): slime rooms as above; puzzle rooms take puzzle pieces and have no side rooms or branches;
    /// vine rooms are one straight shaft up a single column (the path goes up into them and up out of them), the other
    /// column solid. Some slime rooms get a big slime (bigSlimeChance).
    /// </summary>
    public static class CellLevelGen
    {
        public const int Size = 20, Margin = 4;

        private const string Slime = "slime", Puzzle = "puzzle", VineKind = "vine";

        private struct Chunk
        {
            public string kind;
            public int row, col;      // in chunks
            public char entry, exit;  // entry side (D, L, R; S for the start), exit side (U, L, R)
            public int inR, inC, outR, outC; // entry / exit cell inside the chunk (0 or 1)
        }

        public static LevelData Generate(CellSet set, int seed, out string info)
        {
            var rng = new Random(seed);
            int chunkCols = Math.Max(1, set.chunkCols);
            int count = set.chunksMin + rng.Next(Math.Max(1, set.chunksMax - set.chunksMin + 1));

            // 0. Room kinds along the path. A vine room needs the path to come up into it and leave up.
            var pattern = (set.roomPattern ?? "").Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            string RoomKind(int k) => pattern.Length == 0 ? "" : k == 0 && pattern[0] == VineKind ? Slime : pattern[k % pattern.Length];

            // 1. Path of chunks: up, or sideways into a chunk not used yet. The last one exits up through the roof.
            var path = new List<Chunk>();
            var usedChunk = new HashSet<(int, int)>();
            int row = 0, col = rng.Next(chunkCols);
            for (int k = 0; k < count; k++)
            {
                path.Add(new Chunk { row = row, col = col, kind = RoomKind(k) });
                usedChunk.Add((row, col));
                if (k == count - 1) break;
                var sides = new List<int>();
                if (col > 0 && !usedChunk.Contains((row, col - 1))) sides.Add(-1);
                if (col < chunkCols - 1 && !usedChunk.Contains((row, col + 1))) sides.Add(1);
                bool climb = RoomKind(k) == VineKind || RoomKind(k + 1) == VineKind;
                if (!climb && sides.Count > 0 && rng.NextDouble() < set.sideChance) col += sides[rng.Next(sides.Count)];
                else row++;
            }
            int chunkRows = row + 1;

            // 2. Entry / exit cells of each chunk.
            int straight = 0; // chunks where the exit had to be above the entry (they get a U-turn)
            char ExitOf(int k) => k == path.Count - 1 || path[k + 1].row > path[k].row ? 'U' : path[k + 1].col > path[k].col ? 'R' : 'L';
            // Column to enter a chunk in, so its side exit is a cell away (entering under the exit cell forces a climb).
            int FarCol(char exit, int fallback) => exit == 'R' ? 0 : exit == 'L' ? 1 : fallback;
            for (int k = 0; k < path.Count; k++)
            {
                var ch = path[k];
                ch.exit = ExitOf(k);
                if (k == 0) { ch.entry = 'S'; ch.inR = 0; ch.inC = FarCol(ch.exit, rng.Next(2)); }
                else
                {
                    var prev = path[k - 1];
                    if (prev.exit == 'U') { ch.entry = 'D'; ch.inR = 0; ch.inC = prev.outC; }
                    else if (prev.exit == 'R') { ch.entry = 'L'; ch.inR = prev.outR; ch.inC = 0; }
                    else { ch.entry = 'R'; ch.inR = prev.outR; ch.inC = 1; }
                }
                if (ch.kind == VineKind)
                {
                    // Straight up one column: entered from below (forced in step 1), exit right above.
                    ch.outR = 1; ch.outC = ch.inC;
                    path[k] = ch;
                    continue;
                }
                // Exit cell: never the entry cell; never right above it (no straight climb) unless nothing else is left.
                var options = new List<(int r, int c)>();
                var fallbacks = new List<(int r, int c)>();
                for (int i = 0; i < 2; i++)
                {
                    var cell = ch.exit == 'U' ? (r: 1, c: i) : ch.exit == 'R' ? (r: i, c: 1) : (r: i, c: 0);
                    bool same = cell.r == ch.inR && cell.c == ch.inC;
                    bool above = cell.r == ch.inR + 1 && cell.c == ch.inC;
                    if (!same && !above) options.Add(cell);
                    else if (!same) fallbacks.Add(cell);
                }
                // Going up into a chunk that leaves sideways: come in on the far side from its exit.
                if (ch.exit == 'U' && k + 1 < path.Count && options.Count > 1)
                {
                    int want = FarCol(ExitOf(k + 1), -1);
                    if (want >= 0) options.RemoveAll(o => o.c != want);
                }
                if (options.Count == 0) { options = fallbacks; straight++; }
                var pick = options[rng.Next(options.Count)];
                ch.outR = pick.r; ch.outC = pick.c;
                path[k] = ch;
            }

            // 3. Links between cells (global cell grid).
            int rowsN = chunkRows * 2, colsN = chunkCols * 2;
            var up = new bool[rowsN, colsN];     // (r,c) open to (r+1,c)
            var right = new bool[rowsN, colsN];  // (r,c) open to (r,c+1)
            var inPath = new bool[rowsN, colsN];
            void Link(int r1, int c1, int r2, int c2)
            {
                if (r1 == r2) right[r1, Math.Min(c1, c2)] = true;
                else up[Math.Min(r1, r2), c1] = true;
            }
            var kindAt = new string[rowsN, colsN];
            foreach (var ch in path)
            {
                int r0 = ch.row * 2, c0 = ch.col * 2;
                for (int i = 0; i < 2; i++)
                for (int j = 0; j < 2; j++)
                    kindAt[r0 + i, c0 + j] = ch.kind;
                if (ch.kind == VineKind)
                {
                    // One shaft: the entry column only; the other column stays stone.
                    inPath[r0, c0 + ch.inC] = inPath[r0 + 1, c0 + ch.inC] = true;
                    up[r0, c0 + ch.inC] = true;
                    if (r0 + 1 < rowsN - 1) up[r0 + 1, c0 + ch.inC] = true;
                    continue;
                }
                bool puzzle = ch.kind == Puzzle;
                for (int i = 0; i < 2; i++)
                for (int j = 0; j < 2; j++)
                    inPath[r0 + i, c0 + j] = true;
                // Entry cell to exit cell (through a corner cell when they are diagonal). When the exit cell had to be
                // right above the entry, go around through the other column (a U-turn), never straight up.
                bool detour = ch.outR == ch.inR + 1 && ch.outC == ch.inC;
                if (detour)
                {
                    int oc = 1 - ch.inC;
                    Link(r0 + ch.inR, c0 + ch.inC, r0 + ch.inR, c0 + oc);
                    Link(r0 + ch.inR, c0 + oc, r0 + ch.outR, c0 + oc);
                    Link(r0 + ch.outR, c0 + oc, r0 + ch.outR, c0 + ch.outC);
                }
                else if (ch.inR != ch.outR && ch.inC != ch.outC)
                {
                    bool viaRow = rng.Next(2) == 0; // corner (inR, outC) or (outR, inC)
                    int mr = viaRow ? ch.inR : ch.outR, mc = viaRow ? ch.outC : ch.inC;
                    Link(r0 + ch.inR, c0 + ch.inC, r0 + mr, c0 + mc);
                    Link(r0 + mr, c0 + mc, r0 + ch.outR, c0 + ch.outC);
                }
                else Link(r0 + ch.inR, c0 + ch.inC, r0 + ch.outR, c0 + ch.outC);
                // Out of the chunk.
                int er = r0 + ch.outR, ec = c0 + ch.outC;
                if (ch.exit == 'U' && er < rowsN - 1) up[er, ec] = true;
                if (ch.exit == 'R') right[er, ec] = true;
                if (ch.exit == 'L') right[er, ec - 1] = true;
                // A branch now and then (T / cross pieces). Not in puzzle rooms: they're one route.
                if (!puzzle && rng.NextDouble() < set.branchChance)
                {
                    var opts = new List<Action>();
                    for (int i = 0; i < 2; i++)
                    {
                        int rr = r0 + i, cc = c0;
                        if (!right[rr, cc]) opts.Add(() => right[rr, cc] = true);
                        int ccc = c0 + i;
                        if (!up[r0, ccc] && !(detour && i == ch.inC)) opts.Add(() => up[r0, ccc] = true);
                    }
                    if (opts.Count > 0) opts[rng.Next(opts.Count)]();
                }
            }
            // Cells nobody links to become side rooms off a neighbour in the same chunk.
            bool Linked(int r, int c) => (r < rowsN - 1 && up[r, c]) || (r > 0 && up[r - 1, c]) ||
                                         (c < colsN - 1 && right[r, c]) || (c > 0 && right[r, c - 1]);
            for (int r = 0; r < rowsN; r++)
            for (int c = 0; c < colsN; c++)
            {
                if (!inPath[r, c] || Linked(r, c)) continue;
                if (kindAt[r, c] == Puzzle) { inPath[r, c] = false; continue; } // puzzle rooms: no side rooms, stone
                if (c % 2 == 1) right[r, c - 1] = true; else right[r, c] = true;
            }

            // 4. Assemble: pieces in path chunks, solid stone elsewhere.
            var last = path[path.Count - 1];
            int exitR = last.row * 2 + last.outR, exitC = last.col * 2 + last.outC;
            int width = colsN * Size + Margin * 2, height = rowsN * Size + 3;
            var grid = new char[height, width];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                grid[y, x] = y < rowsN * Size && x >= Margin && x < Margin + colsN * Size ? '#' : '.';
            var used = new List<string>();
            for (int r = 0; r < rowsN; r++)
            for (int c = 0; c < colsN; c++)
            {
                if (!inPath[r, c]) continue;
                string need = "";
                if ((r < rowsN - 1 && up[r, c]) || (r == exitR && c == exitC)) need += "U";
                if (r > 0 && up[r - 1, c]) need += "D";
                if (c > 0 && right[r, c - 1]) need += "L";
                if (c < colsN - 1 && right[r, c]) need += "R";
                var piece = Pick(set, need, kindAt[r, c], rng, out bool flip);
                used.Add(piece == null ? $"?{need}" : piece.name + (flip ? " (flipped)" : ""));
                int ox = Margin + c * Size, oy = r * Size;
                for (int i = 0; i < Size; i++)
                {
                    string line = piece != null ? piece.rows[i] : new string('#', Size);
                    if (flip) line = new string(line.Reverse().ToArray());
                    int y = oy + (Size - 1 - i);
                    for (int x = 0; x < Size; x++) grid[y, ox + x] = line[x];
                }
            }

            // Roof with the bird above the exit.
            int roofY = rowsN * Size, exitX0 = Margin + exitC * Size;
            for (int x = Margin; x < Margin + colsN * Size; x++)
                grid[roofY, x] = x - exitX0 >= 7 && x - exitX0 <= 12 ? '-' : '#';
            grid[roofY + 1, exitX0 + 15] = 'B';

            // A big slime in some slime rooms: one of the room's slimes grows.
            int bigs = 0;
            foreach (var ch in path)
            {
                if (pattern.Length > 0 && ch.kind != Slime) continue;
                if (rng.NextDouble() >= set.bigSlimeChance) continue;
                var slimes = new List<(int x, int y)>();
                int x0 = Margin + ch.col * 2 * Size, y0 = ch.row * 2 * Size;
                for (int y = y0; y < y0 + 2 * Size; y++)
                for (int x = x0; x < x0 + 2 * Size; x++)
                    if (grid[y, x] == 'M') slimes.Add((x, y));
                if (slimes.Count == 0) continue;
                var s = slimes[rng.Next(slimes.Count)];
                grid[s.y, s.x] = 'N';
                bigs++;
            }

            // Rooms (one per chunk, in path order) and where you respawn in each: just inside its entry.
            var rects = new List<int>();
            var entries = new List<int>();
            foreach (var ch in path)
            {
                rects.AddRange(new[] { Margin + ch.col * 2 * Size, ch.row * 2 * Size, 2 * Size, 2 * Size });
                int cx = Margin + (ch.col * 2 + ch.inC) * Size, cy = (ch.row * 2 + ch.inR) * Size;
                int prefer = ch.entry == 'L' ? cx + 1 : ch.entry == 'R' ? cx + Size - 2 : cx + 9;
                entries.Add(Stand(grid, cx, cy + 1, prefer));
                entries.Add(cy + 1);
            }
            grid[entries[1], entries[0]] = 'S';

            var rows = new string[height];
            for (int y = 0; y < height; y++)
            {
                var chars = new char[width];
                for (int x = 0; x < width; x++) chars[x] = grid[y, x];
                rows[height - 1 - y] = new string(chars);
            }

            string kinds = pattern.Length == 0 ? "" : $" [{string.Join(" ", path.Select(p => p.kind))}]" + (bigs > 0 ? $" {bigs} big" : "");
            info = (straight > 0 ? $"[U-turn {straight}] " : "") + $"{path.Count} chunks ({string.Concat(path.Select(p => p.exit))}){kinds}: " + string.Join(", ", used);
            return new LevelData
            {
                rows = rows,
                layerRects = rects.ToArray(),
                roomEntries = entries.ToArray(),
                jumpForce = set.jumpForce, gravity = set.gravity, wallBounce = set.wallBounce, viewTiles = set.viewTiles,
                lives = set.lives, enemySpeed = set.enemySpeed, stompBounce = set.stompBounce, landingGrace = set.landingGrace,
                minPower = set.minPower, diveSpeed = set.diveSpeed, swordRange = set.swordRange,
                airJumps = set.airJumps, aimSlowMo = set.aimSlowMo, spitWindup = set.spitWindup, aimLook = set.aimLook,
            };
        }

        /// <summary>A free spot to stand on row y of the cell starting at x0 (air here and above, floor below), nearest `prefer`.</summary>
        private static int Stand(char[,] grid, int x0, int y, int prefer)
        {
            int best = x0 + 9, bestD = int.MaxValue;
            for (int x = x0 + 1; x < x0 + Size - 1; x++)
            {
                bool free = true;
                for (int dx = -1; dx <= 1 && free; dx++)
                    free = grid[y, x + dx] == '.' && grid[y + 1, x + dx] == '.' && grid[y + 2, x + dx] == '.';
                char below = grid[y - 1, x];
                if (!free || (below != '#' && below != '-')) continue;
                int d = Math.Abs(x - prefer);
                if (d < bestD) { bestD = d; best = x; }
            }
            return best;
        }

        private static string Norm(string s) => new string(s.OrderBy(ch => ch).ToArray());

        private static string Flip(string s) => new string(s.Select(ch => ch == 'L' ? 'R' : ch == 'R' ? 'L' : ch).ToArray());

        private static string KindOf(CellPiece p) => string.IsNullOrEmpty(p.kind) ? Slime : p.kind;

        /// <summary>
        /// A piece with exactly these open sides, straight or mirrored: of the room's kind if there is one, else a slime
        /// piece, else any.
        /// </summary>
        private static CellPiece Pick(CellSet set, string need, string kind, Random rng, out bool flip)
        {
            if (string.IsNullOrEmpty(kind)) return Pick(set.cells, need, rng, out flip); // no pattern: any piece
            foreach (var want in new[] { kind, Slime })
            {
                var piece = Pick(set.cells.Where(p => KindOf(p) == want).ToArray(), need, rng, out flip);
                if (piece != null) return piece;
            }
            return Pick(set.cells, need, rng, out flip);
        }

        private static CellPiece Pick(CellPiece[] cells, string need, Random rng, out bool flip)
        {
            string n = Norm(need);
            var straight = cells.Where(p => Norm(p.open) == n).ToList();
            var flipped = cells.Where(p => p.mirror && Norm(Flip(p.open)) == n).ToList();
            int total = straight.Count + flipped.Count;
            flip = false;
            if (total == 0) return null;
            int i = rng.Next(total);
            if (i < straight.Count) return straight[i];
            flip = true;
            return flipped[i - straight.Count];
        }
    }
}
