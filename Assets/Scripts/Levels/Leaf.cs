using UnityEngine;

namespace Levels
{
    /// <summary>
    /// Vine leaves: a few pop out of the vine when the knight grabs it (Rustle), more come loose and flutter down
    /// when he jumps off (Shed). Each leaf swings side to side as it falls, flips like a turning leaf, and fades out.
    /// Colours are the vine art's three greens. Runs on game time, like Dust.
    /// </summary>
    public class Leaf : MonoBehaviour
    {
        private static readonly Color[] Greens =
        {
            new Color32(67, 179, 27, 255),
            new Color32(75, 132, 54, 255),
            new Color32(58, 92, 46, 255),
        };

        private static Sprite _sprite;

        private SpriteRenderer _sr;
        private Vector2 _v;
        private float _life, _age, _swing, _phase, _fall;
        private Color _c;

        /// <summary>Grab: a few leaves knocked out of the vine at the knight's side, toward the room.</summary>
        public static void Rustle(Vector2 at, int side, int count = 4)
        {
            for (int i = 0; i < count; i++)
            {
                var v = new Vector2(-side * Random.Range(1.5f, 3.5f), Random.Range(0.5f, 2.5f));
                Spawn(at + new Vector2(0f, Random.Range(-0.4f, 0.4f)), v, Random.Range(0.7f, 1.1f));
            }
        }

        /// <summary>Jump off: leaves torn loose along the knight's height, drifting down and away from the wall.</summary>
        public static void Shed(Vector2 at, int side, int count = 7)
        {
            for (int i = 0; i < count; i++)
            {
                var v = new Vector2(-side * Random.Range(0.3f, 2f), Random.Range(-0.5f, 1.5f));
                Spawn(at + new Vector2(0f, Random.Range(-0.5f, 0.5f)), v, Random.Range(1.1f, 1.8f));
            }
        }

        private static void Spawn(Vector2 at, Vector2 v, float life)
        {
            if (_sprite == null) _sprite = MakeSprite();
            var go = new GameObject("Leaf");
            go.transform.position = at;
            var l = go.AddComponent<Leaf>();
            l._sr = go.AddComponent<SpriteRenderer>();
            l._sr.sprite = _sprite;
            l._sr.sortingOrder = 15; // over the vine and the knight
            l._c = Greens[Random.Range(0, Greens.Length)];
            l._sr.color = l._c;
            l._v = v;
            l._life = life;
            l._swing = Random.Range(1.2f, 2.2f);   // side-to-side speed of the swing
            l._phase = Random.Range(0f, Mathf.PI * 2f);
            l._fall = Random.Range(1.2f, 2f);       // top falling speed: leaves float
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _age += dt;
            float k = _age / _life;
            if (k >= 1f)
            {
                Destroy(gameObject);
                return;
            }
            // The first push dies off fast; then gravity, capped low, and a swing like a falling leaf.
            _v.x *= Mathf.Exp(-4f * dt);
            _v.y = Mathf.Max(_v.y - 9f * dt, -_fall);
            float sway = Mathf.Sin(_phase + _age * _swing * Mathf.PI * 2f) * 1.6f;
            transform.position += (Vector3)((_v + new Vector2(sway, 0f)) * dt);
            // Turning over: thin when seen edge-on, at the ends of each swing.
            float turn = Mathf.Abs(Mathf.Cos(_phase + _age * _swing * Mathf.PI * 2f));
            transform.localScale = new Vector3(1f, turn > 0.4f ? 1f : 0.5f, 1f);
            var c = _c;
            c.a = k < 0.55f ? 1f : 1f - (k - 0.55f) / 0.45f;
            _sr.color = c;
        }

        /// <summary>3x2 px leaf, 8 px per unit like all art.</summary>
        private static Sprite MakeSprite()
        {
            var tex = new Texture2D(3, 2) { filterMode = FilterMode.Point };
            var clear = new Color(0, 0, 0, 0);
            tex.SetPixels(new[] { clear, Color.white, Color.white, Color.white, Color.white, clear });
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, 3, 2), new Vector2(0.5f, 0.5f), 8f);
        }
    }
}
