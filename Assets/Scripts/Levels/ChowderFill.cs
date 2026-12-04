using UnityEngine;
using UnityEngine.Tilemaps;

namespace Levels
{
    /// <summary>
    /// Stone look: tile art only at the edges (the cells touching open air), and everything inside filled with a
    /// pattern pinned to the screen (Resources/Fill/ChowderFill.shader), like the backgrounds in Chowder.
    /// The patterns are drawn here with a bit of math, 64x64 px and seamless, in the stone's purples and blues.
    /// LevelLayout asks <see cref="IsInside"/> per stone cell; LevelTest's "Fill" button cycles the patterns.
    /// </summary>
    public static class ChowderFill
    {
        /// <summary>Off = the old look (brick and void tiles all the way through).</summary>
        public static bool On = true;

        /// <summary>Cells of tile art along every edge before the fill starts.</summary>
        public static int BorderCells = 1;

        public static readonly string[] Names = { "truchet", "plasma", "weave", "stars", "argyle" };

        /// <summary>The pattern a fresh start uses: stars (the user's favourite).</summary>
        public const int DefaultPattern = 3;

        public static int Pattern { get; private set; } = DefaultPattern;

        private static Material _material;
        private static Tile _fillTile, _hiddenSolid;
        private static readonly Texture2D[] Textures = new Texture2D[5];

        /// <summary>The fill material, or null if the shader is missing (then the old look is used).</summary>
        public static Material Material
        {
            get
            {
                if (_material != null) return _material;
                var shader = Resources.Load<Shader>("Fill/ChowderFill");
                if (shader == null || !shader.isSupported) return null;
                _material = new Material(shader) { name = "Chowder fill" };
                _material.SetTexture("_Pattern", Texture(Pattern));
                return _material;
            }
        }

        public static bool Active => On && Material != null;

        public static void SetPattern(int i)
        {
            Pattern = (i % Names.Length + Names.Length) % Names.Length;
            if (_material != null) _material.SetTexture("_Pattern", Texture(Pattern));
        }

        /// <summary>True if stone cell (x, y) has no open air within BorderCells (so it gets the fill).</summary>
        public static bool IsInside(int x, int y, System.Func<int, int, bool> solid)
        {
            for (int dy = -BorderCells; dy <= BorderCells; dy++)
            for (int dx = -BorderCells; dx <= BorderCells; dx++)
                if (!solid(x + dx, y + dy)) return false;
            return true;
        }

        /// <summary>White cell drawn with the fill material (no collider).</summary>
        public static Tile FillTile => _fillTile != null ? _fillTile : _fillTile = MakeTile(Color.white, Tile.ColliderType.None);

        /// <summary>Invisible cell that still collides: the Solid tilemap's stand-in under the fill.</summary>
        public static Tile HiddenSolid => _hiddenSolid != null ? _hiddenSolid : _hiddenSolid = MakeTile(Color.clear, Tile.ColliderType.Grid);

        private static Tile MakeTile(Color color, Tile.ColliderType collider)
        {
            var tex = new Texture2D(8, 8, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, name = "Fill cell" };
            var px = new Color32[64];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, 255);
            tex.SetPixels32(px);
            tex.Apply(false);
            var t = ScriptableObject.CreateInstance<Tile>();
            t.sprite = Sprite.Create(tex, new Rect(0, 0, 8, 8), new Vector2(0.5f, 0.5f), 8f, 0, SpriteMeshType.FullRect);
            t.color = color;
            t.colliderType = collider;
            return t;
        }

        // ---- Patterns ----

        private const int Size = 64;
        // The stone sheet's own colours: void, dark purple, purple, light purple, dark blue, blue.
        private static readonly Color32 Void = new Color32(34, 32, 52, 255);
        private static readonly Color32 PurpleDark = new Color32(48, 42, 101, 255);
        private static readonly Color32 Purple = new Color32(55, 48, 116, 255);
        private static readonly Color32 PurpleLight = new Color32(67, 60, 124, 255);
        private static readonly Color32 BlueDark = new Color32(0, 52, 101, 255);
        private static readonly Color32 Blue = new Color32(15, 71, 125, 255);

        private static Texture2D Texture(int i)
        {
            if (Textures[i] != null) return Textures[i];
            var px = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
                px[y * Size + x] = i switch
                {
                    0 => Truchet(x, y),
                    1 => Plasma(x, y),
                    2 => Weave(x, y),
                    3 => Stars(x, y),
                    _ => Argyle(x, y),
                };
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
                { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat, name = "Fill " + Names[i] };
            tex.SetPixels32(px);
            tex.Apply(false);
            return Textures[i] = tex;
        }

        /// <summary>Whole-number hash: the same cell always gets the same "random" value (0-1).</summary>
        private static float Hash(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xffff) / 65535f;
            }
        }

        /// <summary>Truchet tiles: each 8 px cell has two quarter-circle arcs in one of two turns, so they join into
        /// endless winding paths.</summary>
        private static Color32 Truchet(int x, int y)
        {
            const int cell = 8;
            int cx = x / cell, cy = y / cell;
            float u = x % cell + 0.5f, v = y % cell + 0.5f;
            if (Hash(cx, cy) < 0.5f) u = cell - u; // the other turn
            float d1 = Mathf.Sqrt(u * u + v * v), d2 = Mathf.Sqrt((cell - u) * (cell - u) + (cell - v) * (cell - v));
            float r = cell / 2f;
            bool line = Mathf.Abs(d1 - r) < 0.9f || Mathf.Abs(d2 - r) < 0.9f;
            return line ? PurpleLight : PurpleDark;
        }

        /// <summary>Plasma: a few sine waves added up (whole cycles across the tile, so it repeats), cut into bands.</summary>
        private static Color32 Plasma(int x, int y)
        {
            float a = x * Mathf.PI * 2f / Size, b = y * Mathf.PI * 2f / Size;
            float v = Mathf.Sin(a * 2f) + Mathf.Sin(b * 3f) + Mathf.Sin((a + b) * 2f) + Mathf.Sin((a - b) * 1f + Mathf.Sin(b * 2f));
            // Bands, with a 2-pixel checker between them so the steps look dithered.
            float t = (v + 4f) / 8f * 5f;
            int band = Mathf.Clamp((int)t, 0, 4);
            if (t - band > 0.8f && (x + y) % 2 == 0) band = Mathf.Min(band + 1, 4);
            return band switch { 0 => Void, 1 => PurpleDark, 2 => BlueDark, 3 => Purple, _ => Blue };
        }

        /// <summary>Basket weave: 8 px squares of three strands, flat and upright by turns, a dark gap between strands.</summary>
        private static Color32 Weave(int x, int y)
        {
            const int cell = 8;
            bool flat = ((x / cell) + (y / cell)) % 2 == 0;
            int across = flat ? y % cell : x % cell; // position across the strands
            int along = flat ? x % cell : y % cell;
            if (across % 3 == 2 || cell - 1 == across) return Void;
            bool lit = along == 0 || along == 1;
            return flat ? (lit ? PurpleLight : Purple) : (lit ? Blue : BlueDark);
        }

        /// <summary>A starry night: scattered stars (some 1 px, some little crosses) over a dark sky.</summary>
        private static Color32 Stars(int x, int y)
        {
            const int cell = 8; // one chance of a star per 8x8 block, somewhere inside it
            for (int oy = -1; oy <= 1; oy++)
            for (int ox = -1; ox <= 1; ox++)
            {
                int bx = (x / cell + ox + Size / cell) % (Size / cell), by = (y / cell + oy + Size / cell) % (Size / cell);
                float h = Hash(bx + 17, by + 31);
                if (h > 0.55f) continue; // empty block
                int sx = bx * cell + (int)(Hash(bx, by + 7) * (cell - 2)) + 1;
                int sy = by * cell + (int)(Hash(bx + 3, by) * (cell - 2)) + 1;
                int dx = Wrap(x - sx), dy = Wrap(y - sy);
                if (dx == 0 && dy == 0) return h < 0.15f ? new Color32(200, 196, 240, 255) : PurpleLight;
                if (h < 0.15f && Mathf.Abs(dx) + Mathf.Abs(dy) == 1) return Purple; // a big one: a little cross
            }
            return Hash(x + 101, y + 59) < 0.03f ? PurpleDark : Void;
        }

        private static int Wrap(int d) => d > Size / 2 ? d - Size : d < -Size / 2 ? d + Size : d;

        /// <summary>Argyle: diamonds in two colours, crossed by thin dashed diagonals.</summary>
        private static Color32 Argyle(int x, int y)
        {
            const int s = 16;
            int u = x % s - s / 2, v = y % s - s / 2;
            bool diamond = Mathf.Abs(u + 0.5f) + Mathf.Abs(v + 0.5f) < s / 2f;
            bool other = ((x / s) + (y / s)) % 2 == 0;
            // Dashed diagonals through the corners of the diamonds.
            if (((x + y) % s == 0 || ((x - y) % s + s) % s == 0) && (x / 2) % 2 == 0) return PurpleLight;
            if (!diamond) return Void;
            return other ? PurpleDark : BlueDark;
        }
    }
}
