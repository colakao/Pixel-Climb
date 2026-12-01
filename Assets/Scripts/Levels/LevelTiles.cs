using UnityEngine;
using UnityEngine.Tilemaps;

namespace Levels
{
    /// <summary>
    /// The castle tiles in tileset order, so levels can be built at runtime.
    /// Filled by Pixel Climb > Build Level 01 (Assets/Resources/LevelTiles.asset).
    /// </summary>
    public class LevelTiles : ScriptableObject
    {
        public const int Columns = 8;

        [Tooltip("Index = row * 8 + column, row 0 = top row of Castle_Tileset.png")]
        public Tile[] tiles;
        public Sprite bird;
        public Sprite[] enemyFrames;
        public Sprite[] enemyHitFrames; // white silhouettes for the hit flash
        public Sprite hpPillFull, hpPillEmpty; // enemy health pills (Assets/Textures/Enemies/HP_Pill_Full/Empty.png)
        [Tooltip("The 16 px tileset drawn at 2x2 cells (same index as tiles): big castle art for backgrounds, outer walls, planks, chests")]
        public Sprite[] big;

        [Header("Placeholder sprites for new mechanics (Assets/Textures/Placeholder)")]
        public Sprite[] crumble, spring, fan, saw, brick, arrowTrap, movingPlatform, bat, shooter, potion;
        public Sprite railDot, swordIcon;
        [Tooltip("Vine strip cut from Castle_Tileset_Big.png (32 px tall, repeats up a wall)")]
        public Sprite vine;

        private readonly System.Collections.Generic.Dictionary<int, Tile> _bigTiles = new System.Collections.Generic.Dictionary<int, Tile>();

        public bool HasBig => big != null && big.Length > 0;

        /// <summary>The vine art, full-rect so it can repeat (tiled draw mode).</summary>
        public Sprite Vine => Inset(vine);

        // In play, tiles are drawn from a hair inside their rect (same size on screen). At non-integer zoom the GPU
        // sometimes sampled the neighbouring tile in the sheet at a tile's edge, which showed as thin seams.
        private const float InsetTexels = 0.02f;
        private readonly System.Collections.Generic.Dictionary<Sprite, Sprite> _inset = new System.Collections.Generic.Dictionary<Sprite, Sprite>();
        private readonly System.Collections.Generic.Dictionary<int, Tile> _insetTiles = new System.Collections.Generic.Dictionary<int, Tile>();

        private Sprite Inset(Sprite s)
        {
            if (s == null || !Application.isPlaying) return s;
            if (_inset.TryGetValue(s, out var r) && r != null) return r;
            var rect = s.rect;
            var inner = new Rect(rect.x + InsetTexels, rect.y + InsetTexels, rect.width - 2f * InsetTexels, rect.height - 2f * InsetTexels);
            var pivot = new Vector2(s.pivot.x / rect.width, s.pivot.y / rect.height);
            float ppu = s.pixelsPerUnit * inner.width / rect.width; // keeps the world size
            // No physics outline: it needs a readable texture, and tiles use Grid colliders anyway.
            r = Sprite.Create(s.texture, inner, pivot, ppu, 0, SpriteMeshType.FullRect, Vector4.zero, false);
            r.name = s.name;
            _inset[s] = r;
            return r;
        }

        public Sprite Big((int row, int col) cell)
        {
            int i = cell.row * Columns + cell.col;
            return Inset(big != null && i >= 0 && i < big.Length ? big[i] : null);
        }

        /// <summary>A tile for the big sprite, made on first use (for 2x2-cell tilemaps).</summary>
        public Tile BigTile((int row, int col) cell)
        {
            int i = cell.row * Columns + cell.col;
            if (_bigTiles.TryGetValue(i, out var t) && t != null) return t;
            var s = Big(cell);
            if (s == null) return null;
            t = CreateInstance<Tile>();
            t.sprite = s;
            t.colliderType = Tile.ColliderType.None;
            _bigTiles[i] = t;
            return t;
        }

        public Tile Get((int row, int col) cell)
        {
            int i = cell.row * Columns + cell.col;
            var src = tiles != null && i >= 0 && i < tiles.Length ? tiles[i] : null;
            if (src == null || !Application.isPlaying) return src;
            if (_insetTiles.TryGetValue(i, out var t) && t != null) return t;
            t = Instantiate(src);
            t.sprite = Inset(src.sprite);
            _insetTiles[i] = t;
            return t;
        }
    }
}
