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
        public const int BigColumns = 16; // index = row * 16 + col. Castle_Tileset_Big.png: 144 x 192 px, 9 x 12 cells of 16 px (from Art/Castle_Tileset_Bigger2.psd)

        [Tooltip("Index = row * 8 + column, row 0 = top row of Castle_Tileset.png")]
        public Tile[] tiles;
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
            int i = cell.row * BigColumns + cell.col;
            return Inset(big != null && i >= 0 && i < big.Length ? big[i] : null);
        }

        /// <summary>A tile for the big sprite, made on first use (for 2x2-cell tilemaps).</summary>
        public Tile BigTile((int row, int col) cell)
        {
            int i = cell.row * BigColumns + cell.col;
            if (_bigTiles.TryGetValue(i, out var t) && t != null) return t;
            var s = Big(cell);
            if (s == null) return null;
            t = CreateInstance<Tile>();
            t.sprite = s;
            t.colliderType = Tile.ColliderType.None;
            _bigTiles[i] = t;
            return t;
        }

        // ---- Stone (floors, walls and the void around rooms) ----
        // Rows 0-2, cols 0-2 of Castle_Tileset_Big.png are one 48x48 px picture of a block of stone, cut here into
        // 8x8 px pieces (1 cell each): 6 columns (0 = left edge, 5 = right edge) by 6 rows (0 = top edge, 5 = bottom
        // edge). The edges are what the knight stands on or hits; the ring just inside them is brick (1-4 on the
        // other axis); the middle (2-3, 2-3) is the void.
        // Below it, piece rows 6-9: the inner corners (room corners), one 16x16 tile each (the corner block plus the
        // brick wrapping round it): room top-left at big (3,0), bottom-left (3,1), bottom-right (3,2), top-right (4,0).
        // Stone 1-2 cells thick (platforms): the user's 8x8 set, a 3x3 block at x 0-23, y 80-103 (piece cols 0-2,
        // rows 10-12) and a single block at x 0, y 104. Its top middle also joins a 1-tall platform to a wall.
        // A cell is drawn from 4 quarters (4x4 px), so 1-cell-thin floors and walls get an edge on both sides.
        // Piece (c, r) = the 8x8 px square at column c, row r of the whole sheet (row 0 = top).
        private const int StoneSlot = 10, StoneAtlasSlots = 51; // 8 px piece + 1 px of repeated edge all round
        // NonSerialized: entering play mode reloads scripts, and Unity would save and restore these private fields,
        // bringing a null array back as an empty one (so the sheet was never loaded and Stone() read out of range).
        [System.NonSerialized] private Texture2D _stoneAtlas;
        [System.NonSerialized] private Color32[] _stoneSrc; // the whole sheet, row 0 = top
        [System.NonSerialized] private int _srcW, _srcH;
        [System.NonSerialized] private bool _stoneDirty;
        private readonly System.Collections.Generic.Dictionary<int, Tile> _stoneTiles = new System.Collections.Generic.Dictionary<int, Tile>();

        public bool HasStone => HasBig && big[0] != null && big[0].texture.isReadable;

        /// <summary>A stone tile whose left/right halves come from piece columns cL/cR and top/bottom halves from
        /// piece rows rT/rB. Made on first use; call <see cref="ApplyStone"/> once after placing them.
        /// clearBottom: the bottom pixel row is left see-through (end caps of 1-tall platforms: the cap pieces carry the
        /// first pixel of the side wall below them, for 1-wide walls).</summary>
        public Tile Stone((int cL, int cR, int rT, int rB) art, bool collide, bool clearBottom = false)
        {
            LoadStoneSource();
            if (_stoneAtlas == null)
            {
                _stoneTiles.Clear();
                _stoneAtlas = new Texture2D(StoneSlot * StoneAtlasSlots, StoneSlot * StoneAtlasSlots, TextureFormat.RGBA32, false)
                    { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "Stone atlas" };
                _stoneAtlas.SetPixels32(new Color32[_stoneAtlas.width * _stoneAtlas.height]);
            }
            int key = ((((art.cL * 32 + art.cR) * 32 + art.rT) * 32 + art.rB) * 2 + (collide ? 1 : 0)) * 2 + (clearBottom ? 1 : 0);
            if (_stoneTiles.TryGetValue(key, out var t) && t != null) return t;

            int slot = _stoneTiles.Count;
            if (slot >= StoneAtlasSlots * StoneAtlasSlots) return null;
            int sx = slot % StoneAtlasSlots * StoneSlot, sy = slot / StoneAtlasSlots * StoneSlot;
            var px = new Color32[StoneSlot * StoneSlot];
            for (int y = 0; y < StoneSlot; y++)
            for (int x = 0; x < StoneSlot; x++)
            {
                int ix = Mathf.Clamp(x - 1, 0, 7), iy = 7 - Mathf.Clamp(y - 1, 0, 7); // iy: 0 = top of the piece
                int c = ix < 4 ? art.cL : art.cR, r = iy < 4 ? art.rT : art.rB;
                px[y * StoneSlot + x] = clearBottom && iy == 7 ? default : _stoneSrc[(r * 8 + iy) * _srcW + c * 8 + ix];
            }
            _stoneAtlas.SetPixels32(sx, sy, StoneSlot, StoneSlot, px);
            _stoneDirty = true;

            t = CreateInstance<Tile>();
            t.sprite = Sprite.Create(_stoneAtlas, new Rect(sx + 1, sy + 1, 8, 8), new Vector2(0.5f, 0.5f), 8f, 0, SpriteMeshType.FullRect);
            t.colliderType = collide ? Tile.ColliderType.Grid : Tile.ColliderType.None;
            _stoneTiles[key] = t;
            return t;
        }

        private void LoadStoneSource()
        {
            if (_stoneSrc != null && _stoneSrc.Length > 0) return;
            var tex = big[0].texture;
            var all = tex.GetPixels32();
            _srcW = tex.width;
            _srcH = tex.height;
            _stoneSrc = new Color32[_srcW * _srcH];
            for (int y = 0; y < _srcH; y++)
            for (int x = 0; x < _srcW; x++)
                _stoneSrc[y * _srcW + x] = all[(_srcH - 1 - y) * _srcW + x];
        }

        /// <summary>Whether piece (c, r) of the sheet has anything drawn in it (special junctions fall back until drawn).</summary>
        public bool HasPiece(int c, int r)
        {
            LoadStoneSource();
            if (c < 0 || r < 0 || (c + 1) * 8 > _srcW || (r + 1) * 8 > _srcH) return false;
            for (int y = r * 8; y < r * 8 + 8; y++)
            for (int x = c * 8; x < c * 8 + 8; x++)
                if (_stoneSrc[y * _srcW + x].a > 0) return true;
            return false;
        }

        private Tile _backWallFill;

        /// <summary>Plain dark 2x2-cell tile for the parallax back wall (it used big (4,0), now a corner tile).</summary>
        public Tile BackWallFill()
        {
            if (_backWallFill != null) return _backWallFill;
            var tex = new Texture2D(16, 16, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, name = "Back wall fill" };
            var px = new Color32[256];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(34, 32, 52, 255);
            tex.SetPixels32(px);
            tex.Apply(false);
            _backWallFill = CreateInstance<Tile>();
            _backWallFill.sprite = Sprite.Create(tex, new Rect(0, 0, 16, 16), new Vector2(0.5f, 0.5f), 8f, 0, SpriteMeshType.FullRect);
            _backWallFill.colliderType = Tile.ColliderType.None;
            return _backWallFill;
        }

        public void ApplyStone()
        {
            if (_stoneAtlas != null && _stoneDirty) _stoneAtlas.Apply(false);
            _stoneDirty = false;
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
