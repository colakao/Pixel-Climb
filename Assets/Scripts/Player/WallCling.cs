using Levels;
using UnityEngine;

namespace Player
{
    /// <summary>
    /// Vines: touching vine-covered stone in the air (jumping into it, or falling along it) = the knight clings there.
    /// He stops, gravity is off, and his jumps refill; the next jump goes from the vine like from the ground (AimJumpInput).
    /// Climbing (AimJumpInput drives it, like KnightWalk on the ground): a tap above or below him climbs about a cell
    /// that way; holding keeps climbing. Like a ladder: where the vine reaches the top of its wall (or a floor at the
    /// same height), climbing on takes him up over the edge and he stands there. At the bottom end he lets go. Aiming straight down lets go (Drop): he slips off, falls, and doesn't grab
    /// the same vine again on the way down.
    /// Plain stone keeps the wall hop (WallBounce); vines never hop you.
    /// Leaves: grabbing rustles the vine and knocks a few out; jumping off tears more loose (Levels.Leaf).
    /// Added at runtime by AimJumpInput, like KnightWalk.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class WallCling : MonoBehaviour
    {
        [Tooltip("Seconds after leaving a vine before falling along it grabs it again (jumping into it always grabs)")]
        public float regrabDelay = 0.2f;
        [Tooltip("How far past the body's side (cells) a vine still counts as touching")]
        public float reach = 0.08f;
        [Tooltip("Sideways push away from the vine when a tap lets go (cells/s)")]
        public float dropPush = 2f;

        [Tooltip("Climbing: tap speed (cells/s) and burst time (s), about 1 cell; hold speed (cells/s)")]
        public float climbTapSpeed = 6.5f, climbTapTime = 0.15f, climbSpeed = 6f;

        public bool IsClinging { get; private set; }
        public bool IsClimbing => _climbDir != 0;

        /// <summary>-1 = vine on the left, 1 = on the right (only while clinging).</summary>
        public int Side { get; private set; }

        public event System.Action Clung;

        private Rigidbody2D _rb;
        private Collider2D _body;
        private PlayerController _player;
        private float _releasedAt = -10f;
        private bool _dropped; // let go on purpose: no grabbing while still touching a vine
        private int _climbDir;  // 1 up, -1 down, 0 still
        private bool _climbHeld;
        private float _climbUntil;
        private bool _mantling;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _body = GetComponent<Collider2D>();
            _player = GetComponent<PlayerController>();
            if (_player != null) _player.Jumped += _ =>
            {
                if (IsClinging) Leaf.Shed(ContactPoint(Side), Side);
                Release();
            };
        }

        /// <summary>Vine-covered stone touching the body's left (-1) or right (1) side (dy: as if he were that much higher).</summary>
        public bool VineAt(int side, float dy = 0f)
        {
            if (_body == null) return false;
            var b = _body.bounds;
            float x = side > 0 ? b.max.x : b.min.x - reach;
            // Most of the body's height, so brushing a vine's end with a foot or the head doesn't count.
            return Vine.Overlaps(new Rect(x, b.min.y + dy + b.size.y * 0.15f, reach, b.size.y * 0.7f));
        }

        /// <summary>Tap while clinging: climb about a cell up (1) or down (-1).</summary>
        public void ClimbTap(int dir)
        {
            if (!IsClinging || _mantling) return;
            _climbDir = dir;
            _climbHeld = false;
            _climbUntil = Time.time + climbTapTime;
        }

        /// <summary>Finger held while clinging: keep climbing up (1) or down (-1). Call every frame.</summary>
        public void ClimbHold(int dir)
        {
            if (!IsClinging || _mantling) return;
            _climbDir = dir;
            _climbHeld = true;
        }

        public void ClimbStop()
        {
            _climbDir = 0;
            _climbHeld = false;
        }

        private void Climb()
        {
            if (!_climbHeld && Time.time > _climbUntil) { ClimbStop(); return; }
            float dy = _climbDir * (_climbHeld ? climbSpeed : climbTapSpeed) * Time.fixedDeltaTime;
            bool stop = _climbDir > 0 && !VineAt(Side, dy); // top of the vine
            var b = _body.bounds;
            var size = (Vector2)b.size - Vector2.one * 0.04f;
            // Going up, wooden ledges let him through; stone overhead (or a floor below) stops him.
            // (Overlap tests, not box casts: in this Unity version box casts miss the stone's composite collider.)
            if (Blocked((Vector2)b.center + Vector2.up * dy, size, _climbDir > 0)) stop = true;
            if (stop)
            {
                // End of the vine: if it reaches the top of its wall (or a floor), climb on over the edge like a ladder.
                if (_climbDir > 0 && LadderTop(out var to)) StartCoroutine(Mantle(to));
                ClimbStop();
                return;
            }
            _rb.position += Vector2.up * dy;
            // Climbed down past the vine's end: let go and fall (onto a floor: Grounded releases him).
            if (_climbDir < 0 && !VineAt(Side)) { ClimbStop(); Release(); }
        }

        /// <summary>
        /// Where the vine he's on ends at a floor: the top of its wall, or a floor at that height right above him (a
        /// wooden ledge). The floor must be level with the vine's top (within half a cell), so a vine that ends partway up
        /// a stone wall leads nowhere. Returns the body centre standing on it, reached straight up then over.
        /// </summary>
        private bool LadderTop(out Vector2 to)
        {
            to = default;
            var b = _body.bounds;
            var size = (Vector2)b.size - Vector2.one * 0.04f;
            float x = Side > 0 ? b.max.x : b.min.x - reach;
            float top = Vine.TopOf(new Rect(x, b.min.y, reach, b.size.y));
            if (float.IsNegativeInfinity(top)) return false;
            Vector2 c = b.center;
            float[] overs = { Side * (b.size.x / 2f + 0.1f), Side * 0.6f, 0f };
            foreach (float dx in overs)
            {
                // Floor surface there: rays down from above the vine's top, across his width; the highest hit counts.
                // (Rays, not a box cast: in this Unity version box casts miss the stone's composite collider.)
                float surface = float.NegativeInfinity;
                foreach (float k in new[] { -0.4f, 0f, 0.4f })
                {
                    var ray = Physics2D.Raycast(new Vector2(c.x + dx + k * size.x, top + 1.2f), Vector2.down, 2f, _player.layerMask);
                    if (ray.collider != null && !ray.collider.isTrigger && ray.distance > 0f) surface = Mathf.Max(surface, ray.point.y);
                }
                if (Mathf.Abs(surface - top) > 0.5f) continue;
                var p = new Vector2(c.x + dx, surface + b.size.y / 2f + 0.01f);
                if (p.y - c.y > b.size.y + 0.5f) continue;
                if (Blocked(new Vector2(c.x, p.y), size, true) || Blocked(p, size, false)) continue; // no room up there
                to = p;
                return true;
            }
            return false;
        }

        /// <summary>Anything solid in that box (oneWayFree: wooden ledges don't count, he can pass up through them).</summary>
        private bool Blocked(Vector2 centre, Vector2 size, bool oneWayFree)
        {
            foreach (var c in Physics2D.OverlapBoxAll(centre, size, 0f, _player.layerMask))
                if (!c.isTrigger && c != _body && !(oneWayFree && c.usedByEffector)) return true;
            return false;
        }

        /// <summary>Climbs on over the edge at climbing speed: straight up, then over onto the floor, then stands there.</summary>
        private System.Collections.IEnumerator Mantle(Vector2 toCentre)
        {
            _mantling = true;
            Vector2 offset = _rb.position - (Vector2)_body.bounds.center; // pivot vs body centre
            Vector2 to = toCentre + offset;
            var corner = new Vector2(_rb.position.x, to.y);
            foreach (var goal in new[] { corner, to })
                while (_rb.position != goal)
                {
                    yield return new WaitForFixedUpdate();
                    if (!IsClinging) { _mantling = false; yield break; } // jumped, hit or respawned meanwhile
                    _rb.position = Vector2.MoveTowards(_rb.position, goal, climbSpeed * Time.fixedDeltaTime);
                    _rb.linearVelocity = Vector2.zero;
                }
            _mantling = false;
            Release();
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
            if (!IsClinging && !Grounded && fresh && !_dropped && Time.time - _releasedAt >= regrabDelay) Grab(side);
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
                var at = ContactPoint(side);
                Dust.Impact(at, 2, 4f);
                Leaf.Rustle(at, side);
                var b = _body.bounds;
                Vine.Rustle(new Rect(at.x - 0.1f, b.min.y - 1f, 0.2f, b.size.y + 2f));
            }
            Clung?.Invoke();
        }

        /// <summary>Where his side meets the vine (side -1 = left, 1 = right), at mid height.</summary>
        private Vector2 ContactPoint(int side)
        {
            if (_body == null) return transform.position;
            var b = _body.bounds;
            return new Vector2(side > 0 ? b.max.x : b.min.x, b.center.y);
        }

        /// <summary>Tap while clinging: let go, slip off a little away from the wall and fall. False if not clinging.</summary>
        public bool Drop()
        {
            if (!IsClinging) return false;
            int side = Side;
            Leaf.Shed(ContactPoint(side), side, 3);
            Release();
            _dropped = true;
            _rb.linearVelocity = new Vector2(-side * dropPush, 0f);
            return true;
        }

        public void Release()
        {
            if (!IsClinging) return;
            IsClinging = false;
            ClimbStop();
            _releasedAt = Time.time;
            if (_player != null) _player.Clinging = false;
        }

        private void FixedUpdate()
        {
            if (IsClinging)
            {
                if (_mantling) return;
                // Something moved him (jump, plunge, knockback, respawn) or the vine is gone: let go.
                if (_rb.linearVelocity.sqrMagnitude > 0.0001f || !VineAt(Side) || Grounded) { Release(); return; }
                if (_climbDir != 0) Climb();
                return;
            }
            // After a drop: free to grab again once clear of every vine, or on landing.
            if (_dropped && (Grounded || (!VineAt(-1) && !VineAt(1)))) _dropped = false;
            // Falling along a vine grabs it (jumping into one is handled by WallBounce on the hit).
            if (_dropped || Grounded || _rb.linearVelocity.y > 0f || Time.time - _releasedAt < regrabDelay) return;
            if (VineAt(-1)) Grab(-1);
            else if (VineAt(1)) Grab(1);
        }
    }
}
