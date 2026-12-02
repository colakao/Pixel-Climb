using System.Collections.Generic;
using UnityEngine;

namespace Levels
{
    /// <summary>
    /// Vines on a stone wall (V in a level): the knight clings to them in the air (Player.WallCling). One per vertical run
    /// of vine cells. No collider: the stone under it already collides, and the cling code asks <see cref="Overlaps"/>.
    /// </summary>
    public class Vine : MonoBehaviour
    {
        private static readonly List<Vine> All = new List<Vine>();

        /// <summary>Size of the vine-covered stone, in cells; the object sits at its centre.</summary>
        public Vector2 size = Vector2.one;

        public Rect Bounds => new Rect((Vector2)transform.position - size / 2f, size);

        private void OnEnable() => All.Add(this);

        private void OnDisable() => All.Remove(this);

        /// <summary>True if any vine-covered stone overlaps this world-space area.</summary>
        public static bool Overlaps(Rect area)
        {
            foreach (var v in All)
                if (v.Bounds.Overlaps(area)) return true;
            return false;
        }

        /// <summary>A run of vine cells from (x, y0) to (x, y1), drawn on the side(s) facing open air.</summary>
        public static void Create(int x, int y0, int y1, bool faceLeft, bool faceRight, Sprite sprite, Transform parent)
        {
            var go = new GameObject($"Vine {x},{y0}");
            go.transform.SetParent(parent, false);
            int h = y1 - y0 + 1;
            go.transform.localPosition = new Vector3(x + 0.5f, y0 + h / 2f, 0f);
            go.AddComponent<Vine>().size = new Vector2(1f, h);
            if (sprite == null) sprite = Placeholder();
            foreach (int side in new[] { -1, 1 })
            {
                if ((side < 0 && !faceLeft) || (side > 0 && !faceRight)) continue;
                // One sprite repeated up the whole run (tiled draw mode cuts the last repeat at the top).
                var sr = new GameObject("Vine art").AddComponent<SpriteRenderer>();
                sr.transform.SetParent(go.transform, false);
                // The leaves sit right of the sprite's centre (ArtOffset); centre them on the stone's face.
                sr.transform.localPosition = new Vector3(side * (0.5f - ArtOffset), 0f, 0f);
                sr.sprite = sprite;
                sr.drawMode = SpriteDrawMode.Tiled;
                sr.tileMode = SpriteTileMode.Continuous;
                sr.size = new Vector2(sprite.bounds.size.x, h);
                sr.flipX = side < 0;
                sr.sortingOrder = 1; // over the stone face, under the knight
            }
        }

        /// <summary>Cells from the vine sprite's centre to the middle of its leaves (vine art x 70-79 in a 65-81 rect).</summary>
        private const float ArtOffset = 1.5f / 8f;

        private static Sprite _placeholder;

        /// <summary>Green zig-zag strip, used if the vine art isn't sliced yet.</summary>
        private static Sprite Placeholder()
        {
            if (_placeholder != null) return _placeholder;
            var tex = new Texture2D(16, 32) { filterMode = FilterMode.Point };
            var clear = new Color(0, 0, 0, 0);
            var dark = new Color(0.16f, 0.45f, 0.2f);
            var light = new Color(0.45f, 0.75f, 0.3f);
            for (int y = 0; y < 32; y++)
            for (int x = 0; x < 16; x++)
            {
                int centre = 8 + (y / 4 % 2 == 0 ? -1 : 1);
                tex.SetPixel(x, y, Mathf.Abs(x - centre) <= 1 ? light : Mathf.Abs(x - centre) == 2 ? dark : clear);
            }
            tex.Apply();
            return _placeholder = Sprite.Create(tex, new Rect(0, 0, 16, 32), new Vector2(0.5f, 0.5f), 8f);
        }
    }
}
