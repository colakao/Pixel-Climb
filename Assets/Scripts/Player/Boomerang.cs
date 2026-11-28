using System.Collections.Generic;
using UnityEngine;

namespace Player
{
    /// <summary>
    /// Tap = throw the sword like a boomerang toward the tapped spot, up to `range` cells (upgradeable later),
    /// then it comes back. It turns back early when it hits an enemy or stone. One sword: no new throw until it's back.
    /// It hits anything it touches on the way (each enemy once per trip). Stone stops it (it comes back), and it
    /// only targets enemies it can see (no stone in between). Wooden ledges don't block it.
    /// </summary>
    public class Boomerang : MonoBehaviour
    {
        /// <summary>Set by the level: true if a point is in play (the knight's room). Null = everything counts.</summary>
        public static System.Func<Vector2, bool> InPlay;

        [Tooltip("Cells: how far it looks for a target (the level JSON's swordRange overrides it)")]
        public float range = 6f;
        public float outSpeed = 24f, backSpeed = 30f;
        [Tooltip("Cells it flies forward when there is no target")]
        public float missDistance = 4f;
        [Tooltip("Thrown sword art; null = a drawn placeholder")]
        public Sprite swordSprite;
        public LayerMask stoneMask;
        public float hitRadius = 1f;
        public float spin = 1440f; // degrees per second
        public float maxTime = 2.5f;

        public bool IsOut => _state != State.Held;

        private enum State { Held, Going, Returning }
        private State _state;
        private Transform _sword;
        private Transform _target;
        private Vector2 _point;
        private float _t;
        private readonly HashSet<IAttackable> _hit = new HashSet<IAttackable>();
        private SpriteRenderer _body;

        private void Awake()
        {
            _body = GetComponent<SpriteRenderer>();
            var sr = new GameObject("Boomerang sword").AddComponent<SpriteRenderer>();
            sr.sprite = swordSprite != null ? swordSprite : MakeSwordSprite();
            sr.sortingOrder = 16;
            _sword = sr.transform;
            _sword.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_sword != null) Destroy(_sword.gameObject);
        }

        private Vector2 Hand => (Vector2)transform.position + Vector2.up * 0.2f;

        /// <summary>Back in the knight's hand at once (he died: no waiting for the sword to fly back).</summary>
        public void Recall()
        {
            _state = State.Held;
            _target = null;
            if (_sword != null) _sword.gameObject.SetActive(false);
        }

        /// <summary>Throws the sword toward a world point (capped at range). False if it's already out.</summary>
        public bool Throw(Vector2 toward)
        {
            if (IsOut) return false;
            _target = null;
            Vector2 d = toward - Hand;
            if (d.sqrMagnitude < 0.01f)
                d = Vector2.right * (_body != null && _body.flipX ? 1f : -1f); // tapped on him: straight ahead
            _point = Hand + d.normalized * Mathf.Min(d.magnitude, range);
            if (_body != null && Mathf.Abs(d.x) > 0.1f) _body.flipX = d.x > 0f; // turn to the throw (art faces left)
            _sword.position = Hand;
            _sword.gameObject.SetActive(true);
            _state = State.Going;
            _t = 0f;
            _hit.Clear();
            return true;
        }

        private Transform NearestEnemy()
        {
            Transform best = null;
            float bestD = range;
            foreach (var mb in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            {
                if (!(mb is IAttackable a) || !a.Alive) continue;
                Vector2 p = Centre(mb.transform);
                if (InPlay != null && !InPlay(p)) continue;
                float d = Vector2.Distance(Hand, p);
                if (d >= bestD || StoneBetween(Hand, p)) continue;
                if (d < bestD)
                {
                    bestD = d;
                    best = mb.transform;
                }
            }
            return best;
        }

        /// <summary>Stone (not wooden ledges) on the line between two points.</summary>
        private bool StoneBetween(Vector2 a, Vector2 b)
        {
            foreach (var h in Physics2D.LinecastAll(a, b, stoneMask))
                if (!h.collider.usedByEffector && !h.collider.isTrigger) return true;
            return false;
        }

        private bool InStone(Vector2 p)
        {
            foreach (var c in Physics2D.OverlapPointAll(p, stoneMask))
                if (!c.usedByEffector && !c.isTrigger) return true;
            return false;
        }

        private static Vector2 Centre(Transform t)
        {
            var c = t.GetComponent<Collider2D>();
            return c != null && c.enabled ? (Vector2)c.bounds.center : (Vector2)t.position;
        }

        private void Update()
        {
            if (_state == State.Held) return;
            _t += Time.deltaTime;
            _sword.Rotate(0f, 0f, -spin * Time.deltaTime);

            if (_state == State.Going)
            {
                bool targetGone = _target != null && (!_target.gameObject.activeInHierarchy ||
                                                      !(_target.GetComponent<IAttackable>()?.Alive ?? false));
                if (targetGone) _target = null;
                Vector2 goal = _target != null ? Centre(_target) : _point;
                _sword.position = Vector2.MoveTowards(_sword.position, goal, outSpeed * Time.deltaTime);
                if (HitThings() || Vector2.Distance(_sword.position, goal) < 0.2f || targetGone || _t > maxTime ||
                    InStone(_sword.position))
                {
                    _state = State.Returning;
                    _hit.Clear(); // the way back can hit again
                }
            }
            else
            {
                _sword.position = Vector2.MoveTowards(_sword.position, Hand, backSpeed * Time.deltaTime);
                HitThings();
                if (Vector2.Distance(_sword.position, Hand) < 0.6f || _t > maxTime * 2f)
                {
                    _state = State.Held;
                    _sword.gameObject.SetActive(false);
                }
            }
        }

        /// <summary>Hits what the sword touches. True if it hit the target (time to come back).</summary>
        private bool HitThings()
        {
            bool hitTarget = false;
            foreach (var c in Physics2D.OverlapCircleAll(_sword.position, hitRadius))
            {
                foreach (var a in c.GetComponents<IAttackable>())
                {
                    if (!a.Alive || _hit.Contains(a)) continue;
                    _hit.Add(a);
                    a.TakeHit();
                    hitTarget = true; // hit something: come back
                }
            }
            return hitTarget;
        }

        /// <summary>12x12 px sword pointing up-right: light blade with a dark edge, gold guard, brown grip.</summary>
        private static Sprite MakeSwordSprite()
        {
            var tex = new Texture2D(12, 12) { filterMode = FilterMode.Point };
            var clear = new Color(0, 0, 0, 0);
            var blade = new Color32(226, 232, 240, 255);
            var edge = new Color32(120, 128, 150, 255);
            var guard = new Color32(214, 170, 72, 255);
            var grip = new Color32(110, 70, 44, 255);
            for (int y = 0; y < 12; y++)
            for (int x = 0; x < 12; x++)
                tex.SetPixel(x, y, clear);
            for (int i = 4; i <= 10; i++)
            {
                tex.SetPixel(i, i, blade);
                tex.SetPixel(i + 1, i, edge);
                tex.SetPixel(i, i + 1 > 11 ? 11 : i + 1, edge);
            }
            tex.SetPixel(11, 11, blade);
            for (int i = 0; i < 5; i++) tex.SetPixel(1 + i, 5 - i, guard); // cross guard
            tex.SetPixel(2, 2, grip);
            tex.SetPixel(1, 1, grip);
            tex.SetPixel(0, 0, guard); // pommel
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, 12, 12), new Vector2(0.5f, 0.5f), 8f);
        }
    }
}
