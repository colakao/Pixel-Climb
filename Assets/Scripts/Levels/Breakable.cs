using Player;
using UnityEngine;

namespace Levels
{
    /// <summary>'K' (2x2 cells): a solid brick block. The sword (thrown or dive) breaks it.</summary>
    public class Breakable : MonoBehaviour, IAttackable
    {
        private Sprite[] _frames;
        private SpriteRenderer _sr;
        private BoxCollider2D _box;
        private bool _broken;
        private float _brokeAt;

        public bool Alive => !_broken;

        public static void Create(int x, int y, Sprite[] frames, Transform parent)
        {
            var go = new GameObject($"Brick {x},{y}") { layer = Mathf.Max(0, LayerMask.NameToLayer("Floor")) };
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(x + 1f, y + 1f, 0f);
            var b = go.AddComponent<Breakable>();
            b._frames = frames;
            b._sr = go.AddComponent<SpriteRenderer>();
            b._sr.sprite = frames != null && frames.Length > 0 ? frames[0] : null;
            b._sr.sortingOrder = 1;
            b._box = go.AddComponent<BoxCollider2D>();
            b._box.size = new Vector2(2f, 2f);
        }

        public void TakeHit()
        {
            if (_broken) return;
            _broken = true;
            _brokeAt = Time.time;
            _box.enabled = false;
            Debris.Burst(transform.position, new Color32(150, 90, 60, 255), 10);
        }

        private void Update()
        {
            if (!_broken) return;
            float t = Time.time - _brokeAt;
            int i = 1 + (int)(t * 18f);
            if (_frames == null || i >= _frames.Length) { Destroy(gameObject); return; }
            _sr.sprite = _frames[i];
        }
    }
}
