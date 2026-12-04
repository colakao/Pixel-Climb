using System.Collections.Generic;
using System;
using System.Linq;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Levels
{
    [Serializable]
    public class LevelData
    {
        public string[] rows;
        public float jumpForce; // 0 = keep the player's own value
        public float gravity;   // 0 = keep the player's own value
        public float wallBounce; // share of sideways speed kept off walls; 0 = keep the player's own value (0.6)
        public int[] layerRects; // stages only: x, y, w, h per layer (inside = castle, outside = sky)
        public float viewTiles;  // tiles visible across the screen (zoom); 0 = app default
        public int lives;        // lives per run; 0 = 3
        public float enemySpeed; // tiles per second; 0 = 2
        public float stompBounce;  // share of the jump you bounce off a slime; 0 = 0.3
        public float landingGrace; // seconds after landing when a tap attacks instead of aiming; 0 = 0.2
        public float minPower;     // jump power at the shortest slingshot pull, share of jumpForce; 0 = 0.4
        public float parTime;      // seconds for full pay; 0 = from the level's height (LevelTest.secondsPerRow)
        public int airJumps = -1;  // extra jumps in the air, refilled on the ground; -1 = keep the default (1)
        public float aimSlowMo;    // time scale while aiming; 0 = 0.15
        public float aimLook;
        public int[] roomEntries;  // x, y cell per room (layerRects order): respawn spot; empty = middle of its bottom ledge      // cells the camera leans toward the jump you're aiming; 0 = 5
        public float spitWindup;   // seconds a slime puffs up before spitting; 0 = 1.2
        public float hopRange;     // cells from the jump's start where a wall still hops you off; 0 = 10
    }

    /// <summary>A level JSON: rows of characters, written top row first. Here row 0 is the bottom.</summary>
    public class LevelGrid
    {
        public readonly LevelData Data;
        public readonly int Width, Height;

        public LevelGrid(string json) : this(JsonUtility.FromJson<LevelData>(json)) { }

        public LevelGrid(LevelData data)
        {
            Data = data;
            if (Data?.rows == null || Data.rows.Length == 0)
                throw new FormatException("Level JSON has no \"rows\".");
            Height = Data.rows.Length;
            Width = Data.rows.Max(r => r.Length);
        }

        public char At(int x, int y)
        {
            if (x < 0 || y < 0 || x >= Width || y >= Height) return '.';
            string row = Data.rows[Height - 1 - y];
            return x < row.Length ? row[x] : '.';
        }

        public bool Solid(int x, int y) => At(x, y) == '#' || At(x, y) == 'V'; // V = stone covered in vines
        public bool Ledge(int x, int y) => At(x, y) == '-';
    }

    /// <summary>The tilemaps a level is painted on.</summary>
    public class LevelMaps
    {
        public Tilemap Background, Solid, Platforms, Hazards, Decor;
        /// <summary>Inside of the stone: the screen-pinned pattern (ChowderFill). Solid keeps an invisible collider there.</summary>
        public Tilemap Fill;
        public Transform Props;

        public static LevelMaps Create(Transform parent)
        {
            var grid = new GameObject("Grid").AddComponent<Grid>();
            grid.transform.SetParent(parent, false);
            int floor = LayerMask.NameToLayer("Floor"); // the layer the player's ground check looks for

            Tilemap Layer(string name, int order, int layer = 0)
            {
                var go = new GameObject(name) { layer = layer < 0 ? 0 : layer };
                go.transform.SetParent(grid.transform, false);
                var tm = go.AddComponent<Tilemap>();
                go.AddComponent<TilemapRenderer>().sortingOrder = order;
                return tm;
            }

            var maps = new LevelMaps
            {
                Background = Layer("Background", -10),
                Solid = Layer("Solid", 0, floor),
                Platforms = Layer("Platforms (one-way)", 0, floor),
                Hazards = Layer("Hazards", 1),
                Decor = Layer("Decor", 2),
                Fill = Layer("Fill (pattern)", -1), // under the stone art: shows through its see-through parts
                Props = new GameObject("Props").transform,
            };
            maps.Props.SetParent(grid.transform, false);
            if (ChowderFill.Material != null) maps.Fill.GetComponent<TilemapRenderer>().sharedMaterial = ChowderFill.Material;

            // Stone: tile colliders merged into one smooth shape, so there are no seams between tiles to snag on.
            var solidBody = maps.Solid.gameObject.AddComponent<Rigidbody2D>();
            solidBody.bodyType = RigidbodyType2D.Static;
            maps.Solid.gameObject.AddComponent<TilemapCollider2D>().compositeOperation = Collider2D.CompositeOperation.Merge;
            maps.Solid.gameObject.AddComponent<CompositeCollider2D>().geometryType = CompositeCollider2D.GeometryType.Polygons;
            // Ledges get one collider per run (see LevelLayout.AddLedge), not a tilemap collider: Unity decides
            // one-way per collider pair, so with one shared collider, standing on any ledge made all ledges solid.
            maps.Hazards.gameObject.AddComponent<TilemapCollider2D>().isTrigger = true;
            maps.Hazards.gameObject.AddComponent<LevelHazard>();
            return maps;
        }

        public void Clear()
        {
            foreach (var tm in new[] { Background, Solid, Platforms, Hazards, Decor, Fill }) tm.ClearAllTiles();
            for (int i = Props.childCount - 1; i >= 0; i--)
            {
                var child = Props.GetChild(i).gameObject;
                if (Application.isPlaying) UnityEngine.Object.Destroy(child);
                else UnityEngine.Object.DestroyImmediate(child);
            }
        }
    }

    /// <summary>
    /// Turns a level grid into tiles. Legend: . empty | # stone | - one-way ledge | ^ spikes | v ceiling spikes
    /// | S start and exit (the door) | Q loot (the goal: bring it back to the door) | T torch | M enemy (walks side to side)
    /// | F checkpoint flag | N big enemy (2 hp) | G gate (bars over an arena room's exit, open when its enemies are dead)
    /// | c crumbling ledge | P moving platform | J spring | W fan (updraft) | K breakable brick (2x2, bottom-left)
    /// | O saw on a rail (the row) | D drop spike | A arrow trap (fires down) | b bat | H shooter (spiky)
    /// | + heart | u shield | V stone covered in vines (the knight clings to it in the air)
    /// | o saw spinning in place.
    /// Keep in sync with the preview in Art/Tileset Guide/make_tileset.py.
    /// </summary>
    public static class LevelLayout
    {
        /// <summary>Paints the level and returns the start position (bottom centre of the S tile).</summary>
        private static float SpitWindup;

        // Background art is darker and bluer than the walls you collide with, so it never reads as solid.
        private static readonly Color BackWallTint = new Color(0.38f, 0.40f, 0.55f);

        /// <summary>Editor only: draw the runtime stone art outside play mode too (the Level Painter's preview).</summary>
        public static bool StoneInEditor;

        public static Vector3 Build(LevelGrid g, LevelTiles t, LevelMaps m)
        {
            SpitWindup = g.Data.spitWindup;
            var start = new Vector3(1.5f, 1f, 0f);
            var enemies = new List<Enemy>();

            for (int y = 0; y < g.Height; y++)
            for (int x = 0; x < g.Width; x++)
            {
                if (!g.Ledge(x, y) || g.Ledge(x - 1, y)) continue;
                int len = 1;
                while (g.Ledge(x + len, y)) len++;
                AddLedge(x, y, len, m.Props, t);
            }

            // Crumbling ledges and moving platforms: one object per run, like ledges.
            foreach (char kind in new[] { 'c', 'P' })
                for (int y = 0; y < g.Height; y++)
                for (int x = 0; x < g.Width; x++)
                {
                    if (g.At(x, y) != kind || g.At(x - 1, y) == kind) continue;
                    int len = 1;
                    while (g.At(x + len, y) == kind) len++;
                    if (kind == 'c') CrumblePlatform.Create(x, y, len, t.crumble, m.Props);
                    else MovingPlatform.Create(x, y, len, t.movingPlatform != null && t.movingPlatform.Length > 0 ? t.movingPlatform[0] : null, m.Props);
                }

            var rooms = g.Data.layerRects;
            bool bigRooms = rooms != null && rooms.Length >= 4 && t.HasBig;
            // Stone art from the big tileset (floors, walls, and the void outside the rooms); made at runtime, so the
            // editor-built Level 01 keeps the 8 px tiles. The Level Painter's preview (never saved) turns it on in the Editor.
            bool stone = t.HasStone && (Application.isPlaying || StoneInEditor);
            var mass = StoneMass(g, out int massTop);
            if (bigRooms) AddParallaxBackWall(g, t, m.Props);
            else
            {
                m.Background.color = BackWallTint;
                for (int y = -4; y < g.Height + 4; y++)
                for (int x = -6; x < g.Width + 6; x++)
                    m.Background.SetTile(new Vector3Int(x, y, 0), t.Get(BackgroundAt(x, y, g)));
            }

            for (int y = 0; y < g.Height; y++)
            for (int x = 0; x < g.Width; x++)
            {
                var cell = new Vector3Int(x, y, 0);
                switch (g.At(x, y))
                {
                    case '#':
                        if (stone) PaintStone(m, t, x, y, mass, true);
                        else m.Solid.SetTile(cell, t.Get(AutoTile(x, y, g.Solid)));
                        break;
                    case 'V':
                        if (stone) PaintStone(m, t, x, y, mass, true);
                        else m.Solid.SetTile(cell, t.Get(AutoTile(x, y, g.Solid)));
                        if (g.At(x, y - 1) == 'V') break; // one vine object per vertical run, made at its bottom cell
                        int top = y;
                        while (g.At(x, top + 1) == 'V') top++;
                        Vine.Create(x, y, top, !g.Solid(x - 1, y), !g.Solid(x + 1, y), t.Vine, m.Props);
                        break;
                    case '-':
                        if (t.HasBig) break; // big planks are drawn by AddLedge
                        bool l = g.Ledge(x - 1, y), r = g.Ledge(x + 1, y);
                        m.Platforms.SetTile(cell, t.Get(!l ? (0, 4) : !r ? (0, 6) : (0, 5)));
                        break;
                    case '^':
                        m.Hazards.SetTile(cell, t.Get((6, 0)));
                        break;
                    case 'v':
                        m.Hazards.SetTile(cell, t.Get((6, 1)));
                        break;
                    case 'T':
                        m.Decor.SetTile(cell, t.Get((4, 6)));
                        break;
                    case 'S':
                        start = new Vector3(x + 0.5f, y, 0f);
                        Door.Create(x, y, m.Props); // the way in, and the way out with the loot
                        break;
                    case 'M':
                    case 'N':
                    case 'b':
                    case 'H':
                        char ek = g.At(x, y);
                        float speed = g.Data.enemySpeed > 0 ? g.Data.enemySpeed : 2f;
                        enemies.Add(AddEnemy(x, y, t, ek == 'N' ? speed * 0.7f : speed,
                            g.Data.stompBounce > 0 ? g.Data.stompBounce : 0.3f, ek, m.Props));
                        break;
                    case 'J':
                        Spring.Create(x, y, t.spring, m.Props);
                        break;
                    case 'W':
                        Fan.Create(x, y, t.fan, m.Props);
                        break;
                    case 'K':
                        if (g.At(x - 1, y) != 'K' && g.At(x, y - 1) != 'K') Breakable.Create(x, y, t.brick, m.Props);
                        break;
                    case 'O':
                        int rmin = x, rmax = x; // the rail: the free row between two walls
                        while (rmin - 1 > 0 && g.At(rmin - 1, y) != '#') rmin--;
                        while (rmax + 1 < g.Width && g.At(rmax + 1, y) != '#') rmax++;
                        Saw.Create(x, y, rmin, rmax, t.saw, t.railDot, m.Props);
                        break;
                    case 'o':
                        Saw.CreateFixed(x, y, t.saw, m.Props);
                        break;
                    case 'D':
                        DropSpike.Create(x, y, t.Get((6, 1))?.sprite, m.Props);
                        break;
                    case 'A':
                        ArrowTrap.Create(x, y, t.arrowTrap, m.Props);
                        break;
                    case '+':
                        Pickup.Create(x, y, Pickup.Kind.Heart, t, m.Props);
                        break;
                    case 'u':
                        Pickup.Create(x, y, Pickup.Kind.Shield, t, m.Props);
                        break;
                    case 'G':
                        if (g.At(x - 1, y) == 'G') break;
                        int run = 1;
                        while (g.At(x + run, y) == 'G') run++;
                        var gate = Gate.Create(x, y, run, m.Props);
                        var room = RoomAt(x, y, g);
                        foreach (var e in enemies) // enemies are built bottom-up, so the room's are all in already
                        {
                            var p = e.transform.localPosition;
                            if (room.Contains(new Vector2(p.x, p.y + 0.1f))) gate.enemies.Add(e);
                        }
                        gate.room = room;
                        gate.Arm(); // hidden until the fight starts
                        break;
                    case 'F':
                        AddCheckpoint(x, y, t, m.Props);
                        break;
                    case 'Q':
                        Loot.Create(x, y, m.Props);
                        break;
                }
            }

            if (stone)
            {
                // The void around the rooms: same stone, no collider, out past where the camera can reach.
                const int margin = 12;
                for (int y = -margin; y < massTop; y++)
                for (int x = -margin; x < g.Width + margin; x++)
                    if (!g.Solid(x, y) && mass(x, y))
                        PaintStone(m, t, x, y, mass, false);
                t.ApplyStone();
            }
            return start;
        }

        /// <summary>
        /// One stone cell: tile art at the edges; with ChowderFill on, the screen-pinned pattern goes under every stone
        /// cell except thin platforms (the border art has see-through insides), and cells deep inside get no art over it
        /// (if they collide, an invisible tile on Solid keeps the collider).
        /// </summary>
        private static void PaintStone(LevelMaps m, LevelTiles t, int x, int y, Func<int, int, bool> mass, bool collide)
        {
            var cell = new Vector3Int(x, y, 0);
            // Thin stone (the 8x8 platform set) keeps its see-through edges: no fill under it.
            bool thinSet = t.HasPiece(0, 10) && Thin(x, y, mass);
            if (ChowderFill.Active && !thinSet)
            {
                m.Fill.SetTile(cell, ChowderFill.FillTile);
                if (ChowderFill.IsInside(x, y, mass))
                {
                    if (collide) m.Solid.SetTile(cell, ChowderFill.HiddenSolid);
                    return;
                }
            }
            // End of a 1-tall platform (air above, below, and on one side): its cap without the wall's first pixel.
            bool cap = !mass(x, y + 1) && !mass(x, y - 1) && (!mass(x - 1, y) != !mass(x + 1, y));
            m.Solid.SetTile(cell, t.Stone(StoneArt(x, y, mass, t.HasPiece), collide, cap && t.HasPiece(0, 10)));
        }

        /// <summary>Stone 1-2 cells thick (platforms, thin walls): drawn with the user's 8x8 set (see <see cref="StoneArt"/>).</summary>
        public static bool Thin(int x, int y, Func<int, int, bool> solid)
        {
            int Run(int dx, int dy)
            {
                int k = 0;
                while (k < 2 && solid(x + dx * (k + 1), y + dy * (k + 1))) k++;
                return k;
            }
            return Run(0, 1) + Run(0, -1) <= 1 || Run(-1, 0) + Run(1, 0) <= 1;
        }

        /// <summary>Where the stone is, for drawing: solid cells, plus (in stages and cell levels) everything outside the
        /// rooms below the top of the highest room, so room walls run into one mass instead of ending in a black gap.</summary>
        public static Func<int, int, bool> StoneMass(LevelGrid g, out int top)
        {
            var r = g.Data.layerRects;
            top = g.Height;
            if (r == null || r.Length < 4) return g.Solid;
            top = 0;
            for (int i = 0; i + 3 < r.Length; i += 4) top = Math.Max(top, r[i + 1] + r[i + 3]);
            int roomsTop = top;
            bool Calc(int x, int y)
            {
                if (g.Solid(x, y)) return true;
                if (y >= roomsTop) return false; // above the castle: open, so the roof gets its top edge and the exit stays clear
                for (int i = 0; i + 3 < r.Length; i += 4)
                    if (x >= r[i] && x < r[i] + r[i + 2] && y >= r[i + 1] && y < r[i + 1] + r[i + 3]) return false;
                return true;
            }
            // Precomputed over the drawn area (plus the 3-cell look-around), since every cell asks about its neighbours.
            const int pad = 16;
            int x0 = -pad, y0 = -pad, w = g.Width + 2 * pad, h = roomsTop + 2 * pad;
            var map = new bool[w, h];
            for (int yy = 0; yy < h; yy++)
            for (int xx = 0; xx < w; xx++)
                map[xx, yy] = Calc(xx + x0, yy + y0);
            return (x, y) =>
            {
                int mx = x - x0, my = y - y0;
                return mx >= 0 && my >= 0 && mx < w && my < h ? map[mx, my] : Calc(x, y);
            };
        }

        /// <summary>
        /// Which stone pieces draw cell (x, y) (see <see cref="LevelTiles.Stone"/>): the left/right halves take the
        /// left/right edge column where that side is open, the top/bottom halves the top/bottom edge row. Cells touching
        /// open air only at a corner get the matching corner piece. Inside, the cells next to an edge take the brick
        /// piece beside that edge in the picture; further in it's the void, repeating every 2 cells.
        /// </summary>
        public static (int cL, int cR, int rT, int rB) StoneArt(int x, int y, Func<int, int, bool> solid, Func<int, int, bool> hasPiece = null)
        {
            int Run(int dx, int dy) // solid cells beyond this one, up to 3
            {
                int k = 0;
                while (k < 3 && solid(x + dx * (k + 1), y + dy * (k + 1))) k++;
                return k;
            }
            int l = Run(-1, 0), r = Run(1, 0), u = Run(0, 1), d = Run(0, -1);
            bool w = l == 0, e = r == 0, n = u == 0, s = d == 0;
            int c = w ? 0 : e ? 5 : l == 1 ? 1 : r == 1 ? 4 : 2 + (x & 1);
            int row = n ? 0 : s ? 5 : u == 1 ? 1 : d == 1 ? 4 : 2 + (y & 1 ^ 1);
            int cL = w ? 0 : e ? 5 : c, cR = e ? 5 : w ? 0 : c;
            int rT = n ? 0 : s ? 5 : row, rB = s ? 5 : n ? 0 : row;
            // Stone 1-2 cells thick (platforms): the user's 8x8 set, used like a 3x3 block (piece cols 0-2, rows 10-12):
            // top row where there's air above (a 1-tall platform is just that row), bottom row where there's air below,
            // left/right column at the sides; single block (0, 13) with air all round.
            if (Thin(x, y, solid) && hasPiece != null && hasPiece(0, 10))
            {
                if (n && s && w && e) return (0, 0, 13, 13);
                int pc = w ? 0 : e ? 2 : 1, pr = n ? 10 : s ? 12 : 11;
                return (pc, pc, pr, pr);
            }
            if (!(n || s || w || e))
            {
                // Open at 2+ corners: where thin stone meets this one (the user's 8x8 junction pieces).
                bool nw = !solid(x - 1, y + 1), ne = !solid(x + 1, y + 1), sw = !solid(x - 1, y - 1), se = !solid(x + 1, y - 1);
                int open = (nw ? 1 : 0) + (ne ? 1 : 0) + (sw ? 1 : 0) + (se ? 1 : 0);
                if (open >= 2)
                {
                    (int, int, int, int) fallback; // drawn until the piece is
                    int pc = -1, pr = -1;
                    // A 1-tall platform or 1-wide wall joining this one: the 8x8 set's top middle (user's choice),
                    // bottom middle under a hanging wall.
                    if (open == 2 && nw && sw) { pc = 1; pr = 10; fallback = (0, 0, row, row); }       // platform from the left
                    else if (open == 2 && ne && se) { pc = 1; pr = 10; fallback = (5, 5, row, row); }  // platform from the right
                    else if (open == 2 && nw && ne) { pc = 1; pr = 10; fallback = (c, c, 0, 0); }      // thin wall standing on it
                    else if (open == 2 && sw && se) { pc = 1; pr = 12; fallback = (c, c, 5, 5); }      // thin wall hanging from it
                    else if (open == 2 && nw && se) fallback = CornerPiece(-1, 1, 0, 0);               // rooms touching at a corner
                    else if (open == 2) fallback = CornerPiece(1, 1, 0, 0);
                    else fallback = (c, c, row, row);                                                  // 3-4 corners: crossing
                    return pc >= 0 && hasPiece != null && hasPiece(pc, pr) ? (pc, pc, pr, pr) : fallback;
                }
                // An inner corner (room corner), or one of the 3 cells behind it: the user's corner tile (2x2 cells).
                if (InnerCorner(x, y, solid, out int dx, out int dy)) return CornerPiece(dx, dy, 0, 0);
                if (!Open8(x, y, solid))
                    foreach (var (cdx, cdy) in Diagonals)
                    foreach (var (ox, oy) in new[] { (-cdx, 0), (0, -cdy), (-cdx, -cdy) })
                        if (InnerCorner(x - ox, y - oy, solid, out dx, out dy) && dx == cdx && dy == cdy)
                            return CornerPiece(dx, dy, ox, oy);
                // Deep inside (past the brick band on both axes): the clean 16x16 void at x 24-39, y 96-111 of the sheet
                // (piece cols 3-4, rows 12-13). The block's own middle has bricks in it, which tiled into a pattern.
                if (c >= 2 && c <= 3 && row >= 2 && row <= 3)
                {
                    int vc = 3 + (x & 1), vr = 12 + (y & 1 ^ 1);
                    return (vc, vc, vr, vr);
                }
            }
            return (cL, cR, rT, rB);
        }

        private static readonly (int, int)[] Diagonals = { (-1, 1), (1, 1), (-1, -1), (1, -1) };

        /// <summary>Solid on all 4 sides but open at a corner (dx, dy): where a room's floor or ceiling meets its wall.</summary>
        private static bool InnerCorner(int x, int y, Func<int, int, bool> solid, out int dx, out int dy)
        {
            dx = dy = 0;
            if (!solid(x, y) || !solid(x - 1, y) || !solid(x + 1, y) || !solid(x, y - 1) || !solid(x, y + 1)) return false;
            int open = 0;
            foreach (var (ddx, ddy) in Diagonals)
                if (!solid(x + ddx, y + ddy)) { dx = ddx; dy = ddy; open++; }
            return open == 1; // exactly one: 2+ is a junction (special pieces)
        }

        private static bool Open8(int x, int y, Func<int, int, bool> solid)
        {
            for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
                if ((dx != 0 || dy != 0) && !solid(x + dx, y + dy)) return true;
            return false;
        }

        /// <summary>The piece of the corner tile for open corner (dx, dy) that sits at offset (ox, oy) from the corner
        /// cell (0, 0 = the corner block). Tiles (image px, top-left): room top-left (0, 48), bottom-left (16, 48),
        /// bottom-right (32, 48), top-right (0, 64); the block sits in the quarter facing the open corner.</summary>
        private static (int, int, int, int) CornerPiece(int dx, int dy, int ox, int oy)
        {
            int tx = dx > 0 ? (dy < 0 ? 0 : 2) : (dy > 0 ? 4 : 0); // tile origin in pieces
            int ty = dx < 0 && dy < 0 ? 8 : 6;
            int c = tx + (dx > 0 ? 1 : 0) + ox, r = ty + (dy < 0 ? 1 : 0) - oy;
            return (c, c, r, r);
        }

        public static (int, int) AutoTile(int x, int y, Func<int, int, bool> solid)
        {
            bool n = !solid(x, y + 1), s = !solid(x, y - 1), w = !solid(x - 1, y), e = !solid(x + 1, y);
            if (n && s) return w && e ? (0, 3) : w ? (3, 0) : e ? (3, 2) : (3, 1);
            if (w && e) return n ? (8, 0) : s ? (8, 2) : (8, 1); // 1-tile-wide wall
            if (n) return w ? (0, 0) : e ? (0, 2) : (0, 1);
            if (s) return w ? (2, 0) : e ? (2, 2) : (2, 1);
            if (w) return (1, 0);
            if (e) return (1, 2);
            if (!solid(x - 1, y + 1)) return (1, 4);
            if (!solid(x + 1, y + 1)) return (1, 5);
            if (!solid(x - 1, y - 1)) return (2, 4);
            if (!solid(x + 1, y - 1)) return (2, 5);
            // Now and then a lighter stone, like the big block in Mockup_01.
            int v = ((x * 7 + y * 13) % 11 + 11) % 11;
            return v == 0 ? (1, 6) : v == 5 ? (1, 7) : (1, 1);
        }

        /// <summary>Nothing (black) outside the tower and above the roof. Inside: back wall, with a row of arches on each
        /// story (floors every 8 rows from row 4): 2 tiles of arch, 1 tile of pillar.</summary>
        public static (int, int) BackgroundAt(int x, int y, LevelGrid g)
        {
            var rects = g.Data.layerRects;
            if (rects == null || rects.Length < 4) return BackgroundAt(x, y, g.Width, g.Height);
            for (int i = 0; i + 3 < rects.Length; i += 4)
            {
                int lx = x - rects[i], ly = y - rects[i + 1];
                if (lx <= 0 || ly < 0 || lx >= rects[i + 2] - 1 || ly >= rects[i + 3]) continue;
                // Inside a layer: back wall with arches (2 tiles of arch, 1 of pillar) on rows 1-4.
                int k = ((lx - 2) % 3 + 3) % 3, m = ly % 7; // arches on rows 1-4, 8-11, ...
                if (k == 2 || m == 0 || m > 4 || ly >= rects[i + 3] - 1) return (4, 0);
                if (m == 4) return k == 0 ? (4, 2) : (4, 3);
                return m == 1 ? (5, 0) : (4, 1);
            }
            return (-1, -1); // outside the rooms: nothing, the camera's dark background shows
        }

        public static (int, int) BackgroundAt(int x, int y, int w, int h)
        {
            if (x <= 0 || x >= w - 1 || y >= h - 2 || y < 0)
                return (-1, -1); // outside the tower: no sky, the camera's black background shows
            int local = ((y - 4) % 8 + 8) % 8, k = ((x - 2) % 3 + 3) % 3;
            if (y < 5 || y > h - 4 || k == 2 || local == 0 || local > 4) return (4, 0);
            if (local == 4) return k == 0 ? (4, 2) : (4, 3);
            return local == 1 ? (5, 0) : (4, 1);
        }

        public const float LedgeThickness = 5f / 16f; // the plank in the tileset; check_level.py uses the same

        /// <summary>One-way collider for a run of ledge tiles starting at cell (x, y).</summary>
        /// <summary>
        /// The back wall with arches, in big art (16 px tiles on a 2x2-cell grid, so the castle looks huge next to the
        /// knight), as one parallax layer behind the whole stage. A sprite mask per room shows it only inside rooms.
        /// </summary>
        private static void AddParallaxBackWall(LevelGrid g, LevelTiles t, Transform parent)
        {
            var go = new GameObject("Back wall (parallax)");
            go.transform.SetParent(parent, false);
            go.AddComponent<Parallax>();
            go.AddComponent<Grid>().cellSize = new Vector3(2f, 2f, 1f);
            var tmGo = new GameObject("Tiles");
            tmGo.transform.SetParent(go.transform, false);
            var tm = tmGo.AddComponent<Tilemap>();
            tm.color = BackWallTint;
            var tr = tmGo.AddComponent<TilemapRenderer>();
            tr.sortingOrder = -10;
            tr.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
            // Big enough to cover the view wherever the camera goes (the layer moves by up to the stage size).
            int margin = 30;
            for (int cy = -margin / 2; cy <= (g.Height + margin) / 2; cy++)
            for (int cx = -margin / 2; cx <= (g.Width + margin) / 2; cx++)
            {
                int k = ((cx % 3) + 3) % 3, mm = ((cy % 6) + 6) % 6; // pillar, arch, arch; arches 4 tall every 6
                // Big tileset cells (row, col): wall (0,8), arch left (8,6), arch right (8,7), arch top (3,7); plain fill made in code.
                bool plain = k == 2 || mm == 0 || mm == 5;
                var tile = mm == 4 ? (k == 0 ? (8, 6) : (8, 7)) : mm == 1 ? (3, 7) : (0, 8);
                tm.SetTile(new Vector3Int(cx, cy, 0), plain ? t.BackWallFill() : t.BigTile(tile));
            }

            var rooms = g.Data.layerRects;
            for (int i = 0; i + 3 < rooms.Length; i += 4)
            {
                var mask = new GameObject("Room mask").AddComponent<SpriteMask>();
                mask.transform.SetParent(parent, false);
                mask.sprite = WhiteSquare();
                // the room's inside, plus a cell into the walls so the exit/entry gaps aren't dark
                mask.transform.localPosition = new Vector3(rooms[i] + rooms[i + 2] / 2f, rooms[i + 1] + rooms[i + 3] / 2f, 0f);
                mask.transform.localScale = new Vector3(rooms[i + 2] - 2f, rooms[i + 3], 1f);
            }
        }

        private static Sprite _white;

        private static Sprite WhiteSquare()
        {
            if (_white != null) return _white;
            var tex = new Texture2D(4, 4) { filterMode = FilterMode.Point };
            var px = new Color[16];
            for (int i = 0; i < 16; i++) px[i] = Color.white;
            tex.SetPixels(px);
            tex.Apply();
            _white = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
            return _white;
        }

        private static void AddLedge(int x, int y, int len, Transform parent, LevelTiles t = null)
        {
            if (t != null && t.HasBig)
            {
                // Wooden planks from the big tileset: 2 cells per piece, plank on top of the cell row.
                int n = (len + 1) / 2;
                for (int i = 0; i < n; i++)
                {
                    int px = Mathf.Min(x + 2 * i, x + len - 2);
                    var tile = n == 1 ? (0, 5) : i == 0 ? (0, 4) : i == n - 1 ? (0, 6) : (0, 5);
                    var plank = new GameObject("Plank").AddComponent<SpriteRenderer>();
                    plank.transform.SetParent(parent, false);
                    plank.transform.localPosition = new Vector3(px + 1f, y, 0f); // 2x2 sprite: top edge at y + 1
                    plank.sprite = t.Big(tile);
                    plank.sortingOrder = 0;
                }
            }
            var go = new GameObject($"Ledge {x},{y}") { layer = Mathf.Max(0, LayerMask.NameToLayer("Floor")) };
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(x + len / 2f, y + 1f - LedgeThickness / 2f, 0f);
            var box = go.AddComponent<BoxCollider2D>();
            box.size = new Vector2(len, LedgeThickness);
            box.usedByEffector = true;
            var effector = go.AddComponent<PlatformEffector2D>();
            effector.useColliderMask = false;
            effector.useOneWay = true;
            effector.surfaceArc = 140f; // only the top: brushing a corner from the side lets you pass
        }

        /// <summary>The room (layer rect) holding a cell, in tiles; the whole level if there are no rooms.</summary>
        public static Rect RoomAt(float x, float y, LevelGrid g)
        {
            var r = g.Data.layerRects;
            if (r != null)
                for (int i = 0; i + 3 < r.Length; i += 4)
                    if (x >= r[i] && x < r[i] + r[i + 2] && y >= r[i + 1] && y < r[i + 1] + r[i + 3])
                        return new Rect(r[i], r[i + 1], r[i + 2], r[i + 3]);
            return new Rect(0, 0, g.Width, g.Height);
        }

        private static Enemy AddEnemy(int x, int y, LevelTiles t, float speed, float stompBounce, char kind, Transform parent)
        {
            bool big = kind == 'N';
            var go = new GameObject($"Enemy {x},{y}");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(x + 0.5f, y, 0f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = t.enemyFrames != null && t.enemyFrames.Length > 0 ? t.enemyFrames[0] : null;
            sr.sortingOrder = 8;
            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            var box = go.AddComponent<BoxCollider2D>();
            box.isTrigger = true;
            box.size = new Vector2(1.6f, 1.1f);
            box.offset = new Vector2(0f, 0.6f);
            var enemy = go.AddComponent<Enemy>();
            enemy.speed = speed;
            enemy.stompBounce = stompBounce;
            enemy.frames = t.enemyFrames;
            enemy.hitFrames = t.enemyHitFrames;
            enemy.pillFull = t.hpPillFull;
            enemy.pillEmpty = t.hpPillEmpty;
            enemy.spits = kind == 'M' || kind == 'N'; // slimes spit
            if (SpitWindup > 0f) enemy.spitWindup = SpitWindup;
            if (big)
            {
                enemy.hp = 2;
                go.transform.localScale = new Vector3(1.4f, 1.4f, 1f);
                sr.color = new Color(0.72f, 0.55f, 1f); // purple: tougher
            }
            if (kind == 'b' || kind == 'H')
            {
                // Kenney placeholder art, 24 px (3 cells), feet at the bottom
                enemy.frames = kind == 'b' ? t.bat : t.shooter;
                enemy.hitFrames = null;
                sr.sprite = enemy.frames != null && enemy.frames.Length > 0 ? enemy.frames[0] : null;
                box.size = new Vector2(1.8f, 1.6f);
                box.offset = new Vector2(0f, 1.2f);
                enemy.flying = kind == 'b';
                enemy.shooter = enemy.spiky = kind == 'H';
                if (kind == 'b') { enemy.speed = speed * 1.2f; go.transform.localPosition += Vector3.down * 0.6f; }
            }
            return enemy;
        }

        private static void AddCheckpoint(int x, int y, LevelTiles t, Transform parent)
        {
            var go = new GameObject($"Checkpoint {x},{y}") { layer = 2 }; // Ignore Raycast: the jump arc skips it
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(x + 0.5f, y, 0f);
            var pole = new GameObject("Pole").AddComponent<SpriteRenderer>();
            pole.transform.SetParent(go.transform, false);
            pole.transform.localPosition = new Vector3(0f, 0.5f, 0f);
            pole.sprite = t.Get((6, 6))?.sprite;
            pole.sortingOrder = 4;
            var flag = new GameObject("Flag").AddComponent<SpriteRenderer>();
            flag.transform.SetParent(go.transform, false);
            flag.transform.localPosition = new Vector3(0f, 1.5f, 0f);
            flag.sortingOrder = 4;
            var box = go.AddComponent<BoxCollider2D>();
            box.isTrigger = true;
            box.size = new Vector2(1f, 2f);
            box.offset = new Vector2(0f, 1f);
            var cp = go.AddComponent<Checkpoint>();
            cp.flag = flag;
            cp.off = t.Get((5, 6))?.sprite;
            cp.on = t.Get((5, 7))?.sprite;
            cp.Activate(false);
        }


    }
}
