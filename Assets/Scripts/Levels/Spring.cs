using Player;
using UnityEngine;

namespace Levels
{
    /// <summary>'J': a spring on the floor. Land on it (or touch it falling) and it launches you straight up.</summary>
    public class Spring : MonoBehaviour
    {
        [Tooltip("Launch speed, cells/s (30 = a full-power jump; 34 reaches about 14 cells)")]
        public float force = 34f;

        private Sprite[] _frames;
        private SpriteRenderer _sr;
        private float _firedAt = -10f;

        public static void Create(int x, int y, Sprite[] frames, Transform parent)
        {
            var go = new GameObject($"Spring {x},{y}");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(x + 0.5f, y, 0f);
            var s = go.AddComponent<Spring>();
            s._frames = frames;
            s._sr = new GameObject("Sprite").AddComponent<SpriteRenderer>();
            s._sr.transform.SetParent(go.transform, false); // bottom-centre pivot
            s._sr.sprite = frames != null && frames.Length > 0 ? frames[0] : null;
            s._sr.sortingOrder = 3;
            var box = go.AddComponent<BoxCollider2D>();
            box.isTrigger = true;
            box.size = new Vector2(1.8f, 0.9f);
            box.offset = new Vector2(0f, 0.45f);
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            var p = other.GetComponent<PlayerController>();
            if (p == null || Time.time - _firedAt < 0.25f || p._rb.linearVelocity.y > 0.5f) return;
            _firedAt = Time.time;
            p._rb.linearVelocity = new Vector2(p._rb.linearVelocity.x * 0.6f, force);
        }

        private void Update()
        {
            if (_frames == null || _frames.Length == 0) return;
            float t = Time.time - _firedAt;
            // frames 3-7: the spring shooting up; frame 0: at rest
            _sr.sprite = t < 0.3f && _frames.Length >= 8 ? _frames[3 + Mathf.Min(4, (int)(t / 0.3f * 5f))] : _frames[0];
        }
    }
}
