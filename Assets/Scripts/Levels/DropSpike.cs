using Player;
using UnityEngine;

namespace Levels
{
    /// <summary>'D': a spike hanging from the ceiling. Walk under it: it shakes, then drops. Comes back after a while.</summary>
    public class DropSpike : MonoBehaviour
    {
        public float reach = 14f, shakeTime = 0.3f, respawn = 2.5f;

        private enum State { Hanging, Shaking, Falling, Gone }
        private State _state;
        private Vector3 _home;
        private float _since, _vy;
        private SpriteRenderer _sr;
        private int _floorMask;

        public static void Create(int x, int y, Sprite sprite, Transform parent)
        {
            var go = new GameObject($"Drop spike {x},{y}");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(x + 0.5f, y + 0.5f, 0f);
            var d = go.AddComponent<DropSpike>();
            d._sr = go.AddComponent<SpriteRenderer>();
            d._sr.sprite = sprite;
            d._sr.sortingOrder = 2;
            d._home = go.transform.localPosition;
            d._floorMask = LayerMask.GetMask("Floor");
            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            var box = go.AddComponent<BoxCollider2D>();
            box.isTrigger = true;
            box.size = new Vector2(0.7f, 0.8f);
            go.AddComponent<LevelHazard>();
        }

        private void Update()
        {
            float t = Time.time - _since;
            switch (_state)
            {
                case State.Hanging:
                    var p = PlayerController.Instance;
                    if (p == null) return;
                    Vector2 d = p.transform.position - transform.position;
                    if (Mathf.Abs(d.x) < 1.3f && d.y < 0f && -d.y < reach) { _state = State.Shaking; _since = Time.time; }
                    break;
                case State.Shaking:
                    transform.localPosition = _home + new Vector3(Random.Range(-0.08f, 0.08f), 0f, 0f);
                    if (t >= shakeTime) { _state = State.Falling; _since = Time.time; _vy = 0f; transform.localPosition = _home; }
                    break;
                case State.Falling:
                    _vy -= 40f * Time.deltaTime;
                    transform.localPosition += Vector3.up * (_vy * Time.deltaTime);
                    var tip = (Vector2)transform.position + Vector2.down * 0.45f;
                    if (Physics2D.OverlapPoint(tip, _floorMask) != null || transform.localPosition.y < _home.y - 60f)
                    {
                        Debris.Burst(tip, new Color32(200, 205, 215, 255), 6);
                        _state = State.Gone;
                        _since = Time.time;
                        _sr.enabled = false;
                        GetComponent<Collider2D>().enabled = false;
                    }
                    break;
                case State.Gone:
                    if (t >= respawn)
                    {
                        transform.localPosition = _home;
                        _sr.enabled = true;
                        GetComponent<Collider2D>().enabled = true;
                        _state = State.Hanging;
                    }
                    break;
            }
        }
    }
}
