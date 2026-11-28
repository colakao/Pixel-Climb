using UnityEngine;

namespace Levels
{
    /// <summary>'A': a shooter hanging under a ceiling, firing an arrow straight down every few seconds.</summary>
    public class ArrowTrap : MonoBehaviour
    {
        public float period = 2.4f, arrowSpeed = 16f;

        private Sprite[] _frames;
        private SpriteRenderer _sr;
        private float _next;

        public static void Create(int x, int y, Sprite[] frames, Transform parent)
        {
            var go = new GameObject($"Arrow trap {x},{y}");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(x + 0.5f, y + 1f, 0f);
            var a = go.AddComponent<ArrowTrap>();
            a._frames = frames;
            a._sr = go.AddComponent<SpriteRenderer>(); // top-centre pivot
            a._sr.sprite = frames != null && frames.Length > 0 ? frames[0] : null;
            a._sr.sortingOrder = 2;
            a._next = Time.time + 1f + (x % 4) * 0.5f; // not all in sync
        }

        private void Update()
        {
            float left = _next - Time.time;
            if (_frames != null && _frames.Length >= 4)
                _sr.sprite = left < 0.3f ? _frames[1 + Mathf.Clamp((int)((0.3f - left) / 0.1f), 0, 2)] : _frames[0];
            if (left > 0f) return;
            _next = Time.time + period;
            Projectile.Fire((Vector2)transform.position + Vector2.down * 1.6f, Vector2.down * arrowSpeed, true, transform.parent);
        }
    }
}
