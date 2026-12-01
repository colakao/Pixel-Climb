using UnityEngine;

namespace Levels
{
    /// <summary>
    /// 'O': a spinning saw sliding back and forth along a rail (the row between two walls). 'o': a saw spinning in place.
    /// Touch = hit.
    /// </summary>
    public class Saw : MonoBehaviour
    {
        public float speed = 4f;

        private float _min, _max;
        private int _dir = 1;
        private Rigidbody2D _rb;

        /// <summary>A saw that spins where it is (o).</summary>
        public static void CreateFixed(int x, int y, Sprite[] frames, Transform parent)
        {
            var s = Spawn(x, y, frames, parent);
            s.speed = 0f;
            s._min = s._max = x + 0.5f;
        }

        public static void Create(int x, int y, int railMin, int railMax, Sprite[] frames, Sprite railDot, Transform parent)
        {
            for (int rx = railMin; rx <= railMax; rx++) // the rail: a dotted line
            {
                var dot = new GameObject("Rail").AddComponent<SpriteRenderer>();
                dot.transform.SetParent(parent, false);
                dot.transform.localPosition = new Vector3(rx + 0.5f, y + 0.5f, 0f);
                dot.sprite = railDot;
                dot.sortingOrder = 1;
            }
            var s = Spawn(x, y, frames, parent);
            s._min = railMin + 1.2f;
            s._max = railMax + 1f - 1.2f;
            s._dir = x % 2 == 0 ? 1 : -1;
        }

        private static Saw Spawn(int x, int y, Sprite[] frames, Transform parent)
        {
            var go = new GameObject($"Saw {x},{y}");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(x + 0.5f, y + 0.5f, 0f);
            var loop = SpriteLoop.Add(go.transform, frames, 20f, 4, Vector3.zero);
            loop.transform.localScale = new Vector3(0.6f, 0.6f, 1f); // ~2.4 cells across
            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            var col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 0.95f;
            go.AddComponent<LevelHazard>();
            var s = go.AddComponent<Saw>();
            s._rb = rb;
            return s;
        }

        private void FixedUpdate()
        {
            var p = _rb.position;
            p.x += _dir * speed * Time.fixedDeltaTime;
            if (p.x > _max) { p.x = _max; _dir = -1; }
            if (p.x < _min) { p.x = _min; _dir = 1; }
            _rb.MovePosition(p);
        }
    }
}
