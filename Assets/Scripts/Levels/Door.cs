using UnityEngine;

namespace Levels
{
    /// <summary>
    /// The castle door at the start ('S'): where the knight comes in, and the way out with the loot. Closed while
    /// he goes in; opens (warm light inside) once he has the loot, so the exit reads at a glance. 2x3 cells, behind the
    /// knight. Placeholder art drawn in code.
    /// </summary>
    public class Door : MonoBehaviour
    {
        /// <summary>The door of the level being played (null if none).</summary>
        public static Door Current { get; private set; }

        private SpriteRenderer _sr;

        public static void Create(int x, int y, Transform parent)
        {
            var go = new GameObject("Door");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(x + 0.5f, y, 0f); // bottom centre on the start cell's floor
            var d = go.AddComponent<Door>();
            d._sr = go.AddComponent<SpriteRenderer>();
            d._sr.sortingOrder = 3; // over the back wall, behind the knight and the props
            d.SetOpen(false);
            Current = d;
        }

        public void SetOpen(bool open) => _sr.sprite = open ? Open : Closed;

        private void OnDestroy()
        {
            if (Current == this) Current = null;
        }

        private static Sprite _open, _closed;
        private static Sprite Open => _open != null ? _open : _open = Make(true);
        private static Sprite Closed => _closed != null ? _closed : _closed = Make(false);

        /// <summary>16x24 px: a stone arch; inside, planks with iron bands (closed) or light (open).</summary>
        private static Sprite Make(bool open)
        {
            const int w = 16, h = 24;
            var tex = new Texture2D(w, h) { filterMode = FilterMode.Point };
            var stone = new Color32(112, 106, 130, 255);
            var mortar = new Color32(78, 72, 96, 255);
            var wood = new Color32(122, 74, 42, 255);
            var plank = new Color32(86, 52, 30, 255);
            var iron = new Color32(58, 58, 70, 255);
            var gold = new Color32(232, 196, 84, 255);
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f);
                bool outer = y < 16 || Vector2.Distance(p, new Vector2(8f, 16f)) < 8f;
                bool inner = x >= 2 && x < 14 && (y < 16 || Vector2.Distance(p, new Vector2(8f, 16f)) < 6f);
                Color32 c = new Color32(0, 0, 0, 0);
                if (outer && !inner)
                    c = (y % 4 == 0 || (x + y / 4 * 2) % 5 == 0) ? mortar : stone; // blocks of the arch
                else if (inner && !open)
                {
                    c = x == 5 || x == 8 || x == 11 ? plank : wood;
                    if (y == 4 || y == 13) c = iron;
                    if ((x == 11 || x == 12) && y == 9) c = gold; // handle
                }
                else if (inner)
                {
                    // Daylight outside, brighter toward the bottom; the door leaf swung against the left jamb.
                    float k = y / (float)h;
                    c = Color32.Lerp(new Color32(255, 226, 150, 255), new Color32(240, 170, 90, 255), k);
                    if (x <= 3) c = x == 3 ? plank : wood;
                }
                tex.SetPixel(x, y, c);
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0f), 8f);
        }
    }
}
