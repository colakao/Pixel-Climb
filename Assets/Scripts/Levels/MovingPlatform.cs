using Player;
using UnityEngine;

namespace Levels
{
    /// <summary>'P' run: a one-way platform sliding side to side, turning at stone. Carries the knight standing on it.</summary>
    public class MovingPlatform : MonoBehaviour
    {
        public float speed = 3f;

        private Rigidbody2D _rb;
        private BoxCollider2D _box;
        private int _dir = 1;
        private int _floorMask;

        public static void Create(int x, int y, int len, Sprite sprite, Transform parent)
        {
            var go = new GameObject($"Moving platform {x},{y}") { layer = Mathf.Max(0, LayerMask.NameToLayer("Floor")) };
            go.transform.SetParent(parent, false);
            float thick = LevelLayout.LedgeThickness;
            go.transform.localPosition = new Vector3(x + len / 2f, y + 1f - thick / 2f, 0f);
            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            var box = go.AddComponent<BoxCollider2D>();
            box.size = new Vector2(len, thick);
            box.usedByEffector = true;
            var eff = go.AddComponent<PlatformEffector2D>();
            eff.useColliderMask = false;
            eff.surfaceArc = 140f;
            int n = Mathf.Max(1, (len + 3) / 4);
            for (int i = 0; i < n; i++)
            {
                float px = Mathf.Min(x + 4 * i, x + len - 4) + 2f;
                var sr = new GameObject("Piece").AddComponent<SpriteRenderer>();
                sr.transform.SetParent(go.transform, false);
                sr.transform.localPosition = new Vector3(px - (x + len / 2f), thick / 2f, 0f);
                sr.sprite = sprite;
                sr.sortingOrder = 0;
            }
            var m = go.AddComponent<MovingPlatform>();
            m._rb = rb;
            m._box = box;
            m._floorMask = LayerMask.GetMask("Floor");
            m._dir = (x / 3) % 2 == 0 ? 1 : -1;
        }

        private void FixedUpdate()
        {
            var b = _box.bounds;
            var ahead = new Vector2(_dir > 0 ? b.max.x : b.min.x, b.center.y);
            foreach (var h in Physics2D.RaycastAll(ahead, Vector2.right * _dir, 0.15f, _floorMask))
                if (h.collider != _box && !h.collider.usedByEffector && !h.collider.isTrigger) { _dir = -_dir; break; }

            Vector2 delta = Vector2.right * (_dir * speed * Time.fixedDeltaTime);
            _rb.MovePosition(_rb.position + delta);

            // Carry the knight (no friction in this game, so he wouldn't ride along on his own).
            var p = PlayerController.Instance;
            if (p == null || !p.IsGrounded) return;
            var pb = p.GetComponent<Collider2D>().bounds;
            if (pb.max.x > b.min.x && pb.min.x < b.max.x && Mathf.Abs(pb.min.y - b.max.y) < 0.15f)
                p._rb.position += delta;
        }
    }
}
