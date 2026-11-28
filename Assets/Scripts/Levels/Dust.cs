using UnityEngine;

namespace Levels
{
    /// <summary>
    /// Pixel dust: puffs rolling out along the ground (plunge landing, smaller on a ground jump) and a ring of
    /// white pixels bursting out in mid air (air jump).
    /// Placeholder drawn in code: swap in a sprite later via Dust.sprite.
    /// Runs on game time, so a freeze frame holds the first puff on screen before it spreads.
    /// </summary>
    public class Dust : MonoBehaviour
    {
        /// <summary>Puff art. Null = a code-drawn 6x6 px round puff.</summary>
        public static Sprite sprite;

        private static readonly Color Light = new Color32(232, 226, 214, 255);
        private static readonly Color Shade = new Color32(176, 168, 160, 255);

        private SpriteRenderer _sr;
        private Vector2 _v;
        private float _life, _age, _size;
        private Color _c;

        /// <summary>Puffs rolling out both ways from feet (the knight's feet on the ground).</summary>
        public static void Impact(Vector2 feet, int perSide = 4, float speed = 9f)
        {
            if (sprite == null) sprite = MakePuff();
            for (int side = -1; side <= 1; side += 2)
            for (int i = 0; i < perSide; i++)
            {
                float t = perSide > 1 ? i / (perSide - 1f) : 0f; // 0 = fast and far, 1 = slow and close
                var at = feet + new Vector2(side * Random.Range(0.1f, 0.4f), Random.Range(0f, 0.25f));
                var v = new Vector2(side * speed * Mathf.Lerp(1f, 0.35f, t), Random.Range(0.6f, 2.2f));
                Spawn(at, v, Mathf.Lerp(0.9f, 1.4f, t) * Random.Range(0.85f, 1.15f), Random.Range(0.3f, 0.45f),
                    i % 2 == 0 ? Light : Shade);
            }
            Spawn(feet + Vector2.up * 0.3f, Vector2.up * 1.5f, 1.6f, 0.3f, Light); // the big puff in the middle
        }

        /// <summary>Small puff on a ground jump: two little clouds each way, kicked away from the jump.</summary>
        public static void Jump(Vector2 feet, Vector2 jumpDir)
        {
            if (sprite == null) sprite = MakePuff();
            float lean = Mathf.Clamp(-jumpDir.normalized.x, -1f, 1f) * 2f; // kicked back, against the jump
            for (int side = -1; side <= 1; side += 2)
            for (int i = 0; i < 2; i++)
            {
                var at = feet + new Vector2(side * Random.Range(0.05f, 0.25f), Random.Range(0f, 0.15f));
                var v = new Vector2(side * Random.Range(2.5f, 4.5f) + lean, Random.Range(0.3f, 1.2f));
                Spawn(at, v, Random.Range(0.5f, 0.75f), Random.Range(0.2f, 0.3f), i == 0 ? Light : Shade);
            }
        }

        /// <summary>
        /// Air jump: a ring of white pixels bursting out around the knight, flattened across the jump direction
        /// (seen edge-on, like the air he pushed off), drifting back the way he came.
        /// </summary>
        public static void AirRing(Vector2 centre, Vector2 jumpDir, int count = 12, float speed = 7f)
        {
            if (sprite == null) sprite = MakePuff();
            var d = jumpDir.sqrMagnitude > 0.0001f ? jumpDir.normalized : Vector2.up;
            var across = new Vector2(-d.y, d.x);
            var at = centre - d * 0.6f; // under his feet, relative to the jump
            for (int i = 0; i < count; i++)
            {
                float a = i * Mathf.PI * 2f / count;
                var dir = across * Mathf.Cos(a) + d * (Mathf.Sin(a) * 0.3f);
                Spawn(at + dir * 0.2f, dir * speed - d * 1.5f, 0.34f, 0.28f, Color.white);
            }
        }

        private static void Spawn(Vector2 at, Vector2 v, float size, float life, Color c)
        {
            var go = new GameObject("Dust");
            go.transform.position = at;
            var d = go.AddComponent<Dust>();
            d._sr = go.AddComponent<SpriteRenderer>();
            d._sr.sprite = sprite;
            d._sr.sortingOrder = 14;
            d._sr.color = c;
            d._c = c;
            d._v = v;
            d._size = size;
            d._life = life;
            go.transform.localScale = Vector3.one * size;
        }

        private void Update()
        {
            _age += Time.deltaTime;
            float k = _age / _life;
            if (k >= 1f)
            {
                Destroy(gameObject);
                return;
            }
            _v.x *= Mathf.Exp(-7f * Time.deltaTime); // drag: shoots out, then hangs
            _v.y *= Mathf.Exp(-3f * Time.deltaTime);
            transform.position += (Vector3)(_v * Time.deltaTime);
            // Grows a little, then shrinks away; snapped to whole art pixels so it stays crisp.
            float s = _size * (k < 0.3f ? Mathf.Lerp(0.7f, 1.1f, k / 0.3f) : Mathf.Lerp(1.1f, 0.2f, (k - 0.3f) / 0.7f));
            s = Mathf.Max(1f / 6f, Mathf.Round(s * 6f) / 6f);
            transform.localScale = new Vector3(s, s, 1f);
            var c = _c;
            c.a = k < 0.6f ? 1f : 1f - (k - 0.6f) / 0.4f;
            _sr.color = c;
        }

        /// <summary>6x6 px round puff (white, tinted per puff), 8 px per unit like all art.</summary>
        private static Sprite MakePuff()
        {
            string[] rows =
            {
                ".####.",
                "######",
                "######",
                "######",
                "######",
                ".####.",
            };
            var tex = new Texture2D(6, 6) { filterMode = FilterMode.Point };
            for (int y = 0; y < 6; y++)
            for (int x = 0; x < 6; x++)
                tex.SetPixel(x, 5 - y, rows[y][x] == '#' ? Color.white : new Color(0, 0, 0, 0));
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, 6, 6), new Vector2(0.5f, 0.5f), 8f);
        }
    }
}
