using Player;
using UnityEngine;

namespace Levels
{
    /// <summary>
    /// 'c' run: a one-way ledge that shakes when you stand on it, falls away after `delay` seconds and comes back
    /// after `respawn` seconds.
    /// </summary>
    public class CrumblePlatform : MonoBehaviour
    {
        public float delay = 0.5f, respawn = 3f;

        private enum State { Solid, Shaking, Gone }
        private State _state;
        private float _since;
        private BoxCollider2D _box;
        private Transform[] _parts;
        private Vector3[] _home;
        private SpriteRenderer[] _srs;
        private Sprite[] _frames;

        public static void Create(int x, int y, int len, Sprite[] frames, Transform parent)
        {
            var go = new GameObject($"Crumble {x},{y}") { layer = Mathf.Max(0, LayerMask.NameToLayer("Floor")) };
            go.transform.SetParent(parent, false);
            float thick = LevelLayout.LedgeThickness;
            go.transform.localPosition = new Vector3(x + len / 2f, y + 1f - thick / 2f, 0f);
            var box = go.AddComponent<BoxCollider2D>();
            box.size = new Vector2(len, thick);
            box.usedByEffector = true;
            var eff = go.AddComponent<PlatformEffector2D>();
            eff.useColliderMask = false;
            eff.surfaceArc = 140f;
            var c = go.AddComponent<CrumblePlatform>();
            c._box = box;
            c._frames = frames;
            int n = Mathf.Max(1, (len + 3) / 4); // one 4-cell sprite per piece
            c._parts = new Transform[n];
            c._home = new Vector3[n];
            c._srs = new SpriteRenderer[n];
            for (int i = 0; i < n; i++)
            {
                float px = Mathf.Min(x + 4 * i, x + len - 4) + 2f; // piece centre (cells)
                var sr = new GameObject("Piece").AddComponent<SpriteRenderer>();
                sr.transform.SetParent(go.transform, false);
                sr.transform.localPosition = new Vector3(px - (x + len / 2f), thick / 2f, 0f); // top-centre pivot
                sr.sprite = frames != null && frames.Length > 0 ? frames[0] : null;
                sr.sortingOrder = 0;
                c._parts[i] = sr.transform;
                c._home[i] = sr.transform.localPosition;
                c._srs[i] = sr;
            }
        }

        private void OnCollisionStay2D(Collision2D col)
        {
            if (_state != State.Solid || col.collider.GetComponent<PlayerController>() == null) return;
            if (col.collider.bounds.min.y < _box.bounds.max.y - 0.15f) return; // only standing on top
            _state = State.Shaking;
            _since = Time.time;
        }

        private void Update()
        {
            float t = Time.time - _since;
            switch (_state)
            {
                case State.Shaking:
                    for (int i = 0; i < _parts.Length; i++)
                    {
                        _parts[i].localPosition = _home[i] + new Vector3(Random.Range(-0.08f, 0.08f), 0f, 0f);
                        if (_frames != null && _frames.Length > 1) _srs[i].sprite = _frames[(int)(t * 16f) % _frames.Length];
                    }
                    if (t >= delay)
                    {
                        _state = State.Gone;
                        _since = Time.time;
                        _box.enabled = false;
                    }
                    break;
                case State.Gone:
                    for (int i = 0; i < _parts.Length; i++)
                    {
                        _parts[i].localPosition = _home[i] + Vector3.down * (t * t * 12f);
                        var col = _srs[i].color;
                        col.a = Mathf.Clamp01(1f - t / 0.4f);
                        _srs[i].color = col;
                    }
                    if (t >= respawn && !PlayerInside())
                    {
                        _state = State.Solid;
                        _box.enabled = true;
                        for (int i = 0; i < _parts.Length; i++)
                        {
                            _parts[i].localPosition = _home[i];
                            _srs[i].color = Color.white;
                            if (_frames != null && _frames.Length > 0) _srs[i].sprite = _frames[0];
                        }
                    }
                    break;
            }
        }

        private bool PlayerInside()
        {
            var p = PlayerController.Instance;
            if (p == null) return false;
            var b = _box.bounds;
            b.Expand(new Vector3(0.2f, 1.5f, 0f));
            return b.Intersects(p.GetComponent<Collider2D>().bounds);
        }
    }
}
