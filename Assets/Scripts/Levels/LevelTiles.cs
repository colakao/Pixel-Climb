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

        private readonly System.Collections.Generic.Dictionary<int, Tile> _bigTiles = new System.Collections.Generic.Dictionary<int, Tile>();

        public bool HasBig => big != null && big.Length > 0;

        public Sprite Big((int row, int col) cell)
        {
            int i = cell.row * Columns + cell.col;
            return big != null && i >= 0 && i < big.Length ? big[i] : null;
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
            return tiles != null && i >= 0 && i < tiles.Length ? tiles[i] : null;
        }
    }
}
