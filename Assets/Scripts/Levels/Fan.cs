using Player;
using UnityEngine;

namespace Levels
{
    /// <summary>'W': a fan on the floor blowing a column of air upward; inside it the knight floats up.</summary>
    public class Fan : MonoBehaviour
    {
        public float lift = 75f;   // cells/s² up (gravity is 40)
        public float maxUp = 16f;  // top speed it pushes to
        public float height = 10f; // cells of wind above it

        private float _nextMote;

        public static void Create(int x, int y, Sprite[] frames, Transform parent)
        {
            var go = new GameObject($"Fan {x},{y}");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(x + 0.5f, y, 0f);
            SpriteLoop.Add(go.transform, frames, 16f, 3, Vector3.zero); // bottom-centre pivot
            var f = go.AddComponent<Fan>();
            var box = go.AddComponent<BoxCollider2D>();
            box.isTrigger = true;
            box.size = new Vector2(3f, f.height);
            box.offset = new Vector2(0f, f.height / 2f + 0.5f);
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            var p = other.GetComponent<PlayerController>();
            if (p == null) return;
            var v = p._rb.linearVelocity;
            p._rb.linearVelocity = new Vector2(v.x, Mathf.Min(v.y + lift * Time.fixedDeltaTime, Mathf.Max(v.y, maxUp)));
        }

        private void Update()
        {
            if (Time.time < _nextMote) return;
            _nextMote = Time.time + 0.07f;
            var at = (Vector2)transform.position + new Vector2(Random.Range(-1.4f, 1.4f), 1f);
            Debris.Mote(at, new Vector2(0f, Random.Range(8f, 13f)), new Color(1f, 1f, 1f, 0.6f), height / 11f);
        }
    }
}
