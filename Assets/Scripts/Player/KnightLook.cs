using UnityEngine;

namespace Player
{
    /// <summary>
    /// The knight's look (art from Art/Hero_anim.ase and Art/Hero.ase): idle animation, plus the sword on his
    /// back and the shield in front. The sword disappears while it's thrown (Boomerang) and is back when caught.
    /// All pieces are full 32x32 canvases with the same pivot, so they line up and flip together.
    /// The sword and shield hang on springs: they trail the knight's movement (stay low when he jumps, float up
    /// while he falls, dip when he lands, swing against sideways moves), so they feel carried, not glued on.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class KnightLook : MonoBehaviour
    {
        public Sprite[] idle;
        public float frameTime = 0.2f;
        public Sprite sword, shield;
        [Tooltip("How far the gear trails per unit of speed (cells per cell/s)")]
        public float lag = 0.025f;
        [Tooltip("Farthest the gear trails from its place, in cells (8 px each)")]
        public float maxLag = 0.45f;
        [Tooltip("Spring stiffness / damping (lower damping = more wobble)")]
        public float swordStiffness = 90f, shieldStiffness = 130f, damping = 9f;

        private SpriteRenderer _body, _sword, _shield;
        private Boomerang _boomerang;
        private Rigidbody2D _rb;
        private Vector2 _swordOff, _swordVel, _shieldOff, _shieldVel;

        private void Start() // after SquashStretch has made its Visual child
        {
            _body = GetComponent<SpriteRenderer>();
            _boomerang = GetComponent<Boomerang>();
            _rb = GetComponent<Rigidbody2D>();
            var parent = transform.Find("Visual") ?? transform;
            int order = parent.GetComponent<SpriteRenderer>()?.sortingOrder ?? _body.sortingOrder;
            _sword = Piece("Sword", sword, parent, order - 1);   // behind the body
            _shield = Piece("Shield", shield, parent, order + 1); // in front
        }

        private static SpriteRenderer Piece(string name, Sprite sprite, Transform parent, int order)
        {
            if (sprite == null) return null;
            var sr = new GameObject(name).AddComponent<SpriteRenderer>();
            sr.transform.SetParent(parent, false);
            sr.sprite = sprite;
            sr.sortingOrder = order;
            return sr;
        }

        private void Update()
        {
            if (idle != null && idle.Length > 0)
                _body.sprite = idle[(int)(Time.time / frameTime) % idle.Length];
            if (_sword != null)
            {
                _sword.flipX = _body.flipX;
                _sword.enabled = _boomerang == null || !_boomerang.IsOut;
            }
            if (_shield != null) _shield.flipX = _body.flipX;

            // Gear on springs: the rest position moves against the velocity; the spring chases it with some wobble.
            float dt = Mathf.Min(Time.deltaTime, 1f / 30f);
            Vector2 target = _rb != null ? Vector2.ClampMagnitude(-_rb.linearVelocity * lag, maxLag) : Vector2.zero;
            Spring(ref _swordOff, ref _swordVel, target, swordStiffness, dt);
            Spring(ref _shieldOff, ref _shieldVel, target, shieldStiffness, dt);
            if (_sword != null) _sword.transform.localPosition = _swordOff;
            if (_shield != null) _shield.transform.localPosition = _shieldOff;
        }

        private void Spring(ref Vector2 pos, ref Vector2 vel, Vector2 target, float k, float dt)
        {
            vel += (k * (target - pos) - damping * vel) * dt;
            pos += vel * dt;
            pos = Vector2.ClampMagnitude(pos, maxLag * 1.5f);
        }
    }
}
