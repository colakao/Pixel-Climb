using Levels;
using UnityEngine;

namespace Player
{
    /// <summary>
    /// Vines: touching vine-covered stone in the air (jumping into it, or falling along it) = the knight clings there.
    /// He stops, gravity is off, and his jumps refill; the next jump goes from the vine like from the ground (AimJumpInput).
    /// A tap drops him off with a plunge. Plain stone keeps the wall hop (WallBounce); vines never hop you.
    /// Added at runtime by AimJumpInput, like KnightRoll.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class WallCling : MonoBehaviour
    {
        [Tooltip("Seconds after leaving a vine before falling along it grabs it again (jumping into it always grabs)")]
        public float regrabDelay = 0.2f;
        [Tooltip("How far past the body's side (cells) a vine still counts as touching")]
        public float reach = 0.08f;

        public bool IsClinging { get; private set; }

        /// <summary>-1 = vine on the left, 1 = on the right (only while clinging).</summary>
        public int Side { get; private set; }

        public event System.Action Clung;

        private Rigidbody2D _rb;
        private Collider2D _body;
        private PlayerController _player;
        private float _releasedAt = -10f;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _body = GetComponent<Collider2D>();
            _player = GetComponent<PlayerController>();
            if (_player != null) _player.Jumped += _ => Release();
        }

        /// <summary>Vine-covered stone touching the body's left (-1) or right (1) side.</summary>
        public bool VineAt(int side)
        {
            if (_body == null) return false;
            var b = _body.bounds;
            float x = side > 0 ? b.max.x : b.min.x - reach;
            // Most of the body's height, so brushing a vine's end with a foot or the head doesn't count.
            return Vine.Overlaps(new Rect(x, b.min.y + b.size.y * 0.15f, reach, b.size.y * 0.7f));
        }

        private bool Grounded => _player != null && _player.IsGrounded;

        /// <summary>
        /// Called by WallBounce when the knight touches a wall (wall normal x: 1 = wall on his left; first = new contact).
        /// True if that wall has vines: he clings, or at least doesn't hop. Sliding up along a vine (a jump straight up
        /// from it) doesn't grab until he falls, so jumping up a vine climbs it.
        /// </summary>
        public bool OnWallHit(float normalX, bool first)
        {
            int side = normalX > 0f ? -1 : 1;
            if (!VineAt(side)) return false;
            bool fresh = first || _rb.linearVelocity.y <= 0f;
            if (!IsClinging && !Grounded && fresh && Time.time - _releasedAt >= regrabDelay) Grab(side);
            return true;
        }

        private void Grab(int side)
        {
            IsClinging = true;
            Side = side;
            _rb.linearVelocity = Vector2.zero;
            if (_player != null)
            {
                _player.Clinging = true;
                var sprite = _player.GetComponent<SpriteRenderer>();
                if (sprite != null) sprite.flipX = side < 0; // back to the vine, facing the room (flipX = facing right)
            }
            if (_body != null)
            {
                var b = _body.bounds;
                Dust.Impact(new Vector2(side > 0 ? b.max.x : b.min.x, b.center.y), 2, 4f);
            }
            Clung?.Invoke();
        }

        public void Release()
        {
            if (!IsClinging) return;
            IsClinging = false;
            _releasedAt = Time.time;
            if (_player != null) _player.Clinging = false;
        }

        private void FixedUpdate()
        {
            if (IsClinging)
            {
                // Something moved him (jump, plunge, knockback, respawn) or the vine is gone: let go.
                if (_rb.linearVelocity.sqrMagnitude > 0.0001f || !VineAt(Side) || Grounded) Release();
                return;
            }
            // Falling along a vine grabs it (jumping into one is handled by WallBounce on the hit).
            if (Grounded || _rb.linearVelocity.y > 0f || Time.time - _releasedAt < regrabDelay) return;
            if (VineAt(-1)) Grab(-1);
            else if (VineAt(1)) Grab(1);
        }
    }
}
