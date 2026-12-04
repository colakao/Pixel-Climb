using UnityEngine;

namespace Player
{
    /// <summary>
    /// New-game feel: bounce off walls, stop dead on landing. Use with a zero-friction physics material
    /// (friction is what made the knight stick to walls).
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class WallBounce : MonoBehaviour
    {
        [Tooltip("Share of sideways speed kept after hitting a wall (0 = stop, 1 = full bounce). Unused while hop is on")]
        [Range(0f, 1f)] public float bounce = 0.6f;
        [Tooltip("Hitting a wall in the air = a small jump away from it, instead of a physics bounce. Once per jump, at any "
                 + "speed or angle, rising or falling; the next wall he just stops against. Landing or a new jump allows another")]
        public bool hop = true;
        [Tooltip("Hop off a wall (jumps aimed level or up): sideways speed, and the least upward speed")]
        public float hopSide = 9f, hopUp = 15f;
        [Tooltip("Jumps aimed down: the hop mirrors the angle in instead (you leave the wall still falling, so you can "
                 + "zig-zag down). Share of the speed kept")]
        [Range(0f, 1f)] public float hopKeep = 0.75f;
        [Tooltip("Hop speed limits, cells/s: slow hits still leave the wall, fast ones don't fling you across the room")]
        public float hopMinSpeed = 6f, hopMaxSpeed = 16f;
        [Tooltip("Least share of the hop that goes sideways, so a steep hit still pushes off instead of sliding along")]
        [Range(0f, 1f)] public float hopMinSide = 0.3f;
        [Tooltip("Sideways speed toward the wall needed to hop off it (cells/s); tiny, so only brushing past doesn't count")]
        public float minHopSpeed = 0.1f;
        [Tooltip("Only walls this close to where the jump started (cells) hop you off; further away you just stop against "
                 + "them, so every hop is one you aimed for. Level files can override it (hopRange)")]
        public float hopRange = 10f;
        [Tooltip("A jump counts as aimed down (mirrored hop) only this many degrees or more below level")]
        public float downAngle = 20f;

        [Header("Corners")]
        [Tooltip("A jump aimed down from the ground slides along the floor up to this far (cells) to get off its edge, "
                 + "then falls along its arc. Further than that, it stops like before")]
        public float ledgeSlide = 1.5f;
        [Tooltip("Clipping a stone corner in the air by up to this much (cells; 1/8 = one pixel) slips past it instead of "
                 + "stopping or hopping. Never through a wall: only where shifting that little clears the way")]
        public float cornerSlip = 0.25f;

        /// <summary>This jump was aimed downward (it gets the mirrored hop).</summary>
        public bool JumpedDown { get; private set; }

        private Rigidbody2D _rb;
        private Collider2D _body;
        private bool _sliding;   // jumped down from the ground: sliding to the floor's edge first
        private float _slideVy, _slideFromX;
        private Vector2 _jumpFrom; // body centre where this jump started
        private Vector2 _before; // velocity before this physics step

        public event System.Action Hopped;
        private GroundCheck _ground;
        private float _jumpedAt = -10f;
        private bool _boost; // this jump's one wall hop is still unused
        private KnightWalk _walk;
        private WallCling _cling; // added at runtime by AimJumpInput

        private bool Walking
        {
            get
            {
                if (_walk == null) _walk = GetComponent<KnightWalk>(); // added at runtime by AimJumpInput
                return _walk != null && _walk.IsWalking;
            }
        }

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _body = GetComponent<Collider2D>();
            _ground = GetComponent<GroundCheck>();
            var pc = GetComponent<PlayerController>();
            if (pc != null) pc.Jumped += _ =>
            {
                _jumpedAt = Time.time;
                _boost = true;
                var v = _rb.linearVelocity; // Launch has already set it
                JumpedDown = AimedDown(v);
                _jumpFrom = _body != null ? (Vector2)_body.bounds.center : _rb.position;
                // Aimed down while standing: the floor under him would stop the jump at once. Slide off its edge first.
                _sliding = v.y < -0.01f && _body != null && FloorUnder(_body.bounds.center, _body.bounds.size);
                if (_sliding)
                {
                    _slideVy = v.y;
                    _slideFromX = _rb.position.x;
                    _rb.linearVelocity = new Vector2(v.x, 0f);
                }
            };
        }

        /// <summary>Jump direction clearly downward (downAngle or more below level): gets the mirrored hop.</summary>
        public bool AimedDown(Vector2 dir) => dir.sqrMagnitude > 0.0001f && dir.normalized.y <= -Mathf.Sin(downAngle * Mathf.Deg2Rad);

        /// <summary>Close enough to where the jump started for a wall to hop him off.</summary>
        public bool InHopRange(Vector2 jumpFrom, Vector2 at) => (at - jumpFrom).sqrMagnitude <= hopRange * hopRange;

        private LayerMask Mask => _ground != null ? _ground.layerMask : (LayerMask)~0;

        /// <summary>Anything to stand on right under a body of this size (full width, so a toe on the edge counts).</summary>
        public bool FloorUnder(Vector2 centre, Vector2 size)
        {
            var hits = Physics2D.OverlapBoxAll(new Vector2(centre.x, centre.y - size.y / 2f - 0.04f),
                new Vector2(size.x * 0.98f, 0.06f), 0f, Mask);
            foreach (var h in hits)
                if (!h.isTrigger && h.attachedRigidbody != _rb) return true;
            return false;
        }

        /// <summary>
        /// Corner slip: the body (centre, size) moving by delta would hit something at hitPoint. Tries shifting it up to
        /// cornerSlip across the motion, a pixel at a time, away from the hit; returns the first shift that clears the way
        /// (clearAt says if a shifted body is free and can make the move), or zero. Shared with the aim arc.
        /// </summary>
        public Vector2 SlipOffset(Vector2 centre, Vector2 hitPoint, Vector2 delta, System.Func<Vector2, bool> clearAt)
        {
            if (cornerSlip <= 0f || delta.sqrMagnitude < 1e-8f) return Vector2.zero;
            var dir = delta.normalized;
            var away = centre - hitPoint;
            for (float s = 0.125f; s <= cornerSlip + 0.001f; s += 0.125f)
            {
                // Shift sideways only when moving up or down a fair bit, and up or down only when moving sideways.
                if (Mathf.Abs(dir.y) > 0.3f && Mathf.Abs(away.x) > 0.001f)
                {
                    var off = new Vector2(Mathf.Sign(away.x) * s, 0f);
                    if (clearAt(off)) return off;
                }
                if (Mathf.Abs(dir.x) > 0.3f && Mathf.Abs(away.y) > 0.001f)
                {
                    var off = new Vector2(0f, Mathf.Sign(away.y) * s);
                    if (clearAt(off)) return off;
                }
            }
            return Vector2.zero;
        }

        private readonly RaycastHit2D[] _castHits = new RaycastHit2D[64];
        private readonly Collider2D[] _overlaps = new Collider2D[8];

        /// <summary>First stone (not a one-way ledge, not a trigger) the body would hit moving by delta.</summary>
        private RaycastHit2D Cast(Vector2 centre, Vector2 size, Vector2 delta)
        {
            int n = BoxSweep.Cast(centre, size, delta, _castHits, delta.magnitude, Mask); // not BoxCast: it misses the stone
            RaycastHit2D best = default;
            for (int i = 0; i < n; i++)
            {
                var h = _castHits[i];
                if (h.collider.isTrigger || h.collider.usedByEffector || h.collider.attachedRigidbody == _rb) continue;
                if (Vector2.Dot(delta, h.normal) >= 0f) continue; // moving away from it, or along it
                if (best.collider == null || h.distance < best.distance) best = h;
            }
            return best;
        }

        private bool Blocked(Vector2 centre, Vector2 size)
        {
            int n = Physics2D.OverlapBoxNonAlloc(centre, size, 0f, _overlaps, Mask);
            for (int i = 0; i < n; i++)
            {
                var c = _overlaps[i];
                if (!c.isTrigger && !c.usedByEffector && c.attachedRigidbody != _rb) return true;
            }
            return false;
        }

        /// <summary>
        /// In the air, about to clip a corner by a pixel or two: the shift that gets the body (centre, bodySize, moving at v)
        /// past it before the next physics step of dt, or zero. Shared with the aim arc, so the arc slips where he will.
        /// </summary>
        public Vector2 CornerSlip(Vector2 centre, Vector2 bodySize, Vector2 v, float dt)
        {
            if (cornerSlip <= 0f || v.sqrMagnitude < 1f) return Vector2.zero;
            var size = bodySize - Vector2.one * 0.04f; // a hair smaller: walls he's flush with don't count
            var delta = v * dt * 1.5f;
            var hit = Cast(centre, size, delta);
            if (hit.collider == null) return Vector2.zero;
            return SlipOffset(centre, hit.point, delta,
                o => !Blocked(centre + o, size) && Cast(centre + o, size, delta).collider == null);
        }

        private void SlipPastCorners()
        {
            if (_body == null) return;
            var off = CornerSlip(_body.bounds.center, _body.bounds.size, _rb.linearVelocity, Time.fixedDeltaTime);
            if (off != Vector2.zero) _rb.position += off;
        }

        private void FixedUpdate()
        {
            if (_sliding)
            {
                // Sliding to the floor's edge (jumped down from the ground): flat, no landing stop, then the jump's fall.
                var sv = _rb.linearVelocity;
                if (_body == null || !FloorUnder(_body.bounds.center, _body.bounds.size))
                {
                    _sliding = false;
                    _rb.linearVelocity = new Vector2(sv.x, _slideVy);
                }
                else if (Mathf.Abs(_rb.position.x - _slideFromX) > ledgeSlide || Mathf.Abs(sv.x) < 0.01f || Walking)
                {
                    _sliding = false; // the floor goes on (or a wall): stops, as a jump into the floor always did
                    _rb.linearVelocity = Vector2.zero;
                }
                else _rb.linearVelocity = new Vector2(sv.x, 0f);
                _before = _rb.linearVelocity;
                return;
            }
            if (!Walking && _ground != null && !_ground.IsTouchingGround()) SlipPastCorners();

            // Feet on the ground and barely moving up or down = standing: stop dead. Catches angled/corner landings,
            // and near-flat jumps that never really leave the floor (a tiny upward speed kept them gliding, because
            // "grounded" turns off while rising and gravity is off while grounded).
            var v = _rb.linearVelocity;
            if (!Walking && _ground != null && Time.time - _jumpedAt > 0.1f && v.y <= 1f && _ground.IsTouchingGround())
                _rb.linearVelocity = new Vector2(0f, Mathf.Min(v.y, 0f));
            _before = _rb.linearVelocity;
            // Back on the ground: this jump is over, its hop with it (the next jump gives a new one).
            if (Time.time - _jumpedAt > 0.1f && _ground != null && _ground.IsGrounded()) _boost = false;
        }

        /// <summary>
        /// Velocity off a wall (normalX: 1 = wall on his left, -1 = on his right). Jumps aimed level or up: the fixed hop
        /// (hopSide away, at least hopUp up). Jumps aimed down: the incoming direction mirrored across the wall, at
        /// hopKeep of the speed (clamped). Shared with the aim arc, so the arc shows the real hop.
        /// </summary>
        public Vector2 HopVelocity(Vector2 before, float normalX, bool aimedDown)
        {
            if (!aimedDown) return new Vector2(Mathf.Sign(normalX) * hopSide, Mathf.Max(before.y, hopUp));
            var dir = before.sqrMagnitude > 0.0001f ? before.normalized : Vector2.up;
            dir = new Vector2(Mathf.Max(Mathf.Abs(dir.x), hopMinSide), dir.y);
            dir = new Vector2(Mathf.Sign(normalX) * dir.normalized.x, dir.normalized.y);
            return dir * Mathf.Clamp(before.magnitude * hopKeep, hopMinSpeed, hopMaxSpeed);
        }

        private void OnCollisionEnter2D(Collision2D c) => Handle(c, true);

        private void OnCollisionStay2D(Collision2D c) => Handle(c, false);

        private void Handle(Collision2D c, bool first)
        {
            bool ledge = c.collider.usedByEffector; // one-way wooden ledge: you land on it, never bounce off its side
            if (Walking)
            {
                // Walking: the floor doesn't stop him; a wall in front ends the walk.
                for (int i = 0; i < c.contactCount; i++)
                {
                    var n = c.GetContact(i).normal;
                    if (!ledge && Mathf.Abs(n.x) > 0.7f && Mathf.Sign(_before.x) == -Mathf.Sign(n.x))
                    {
                        _walk.Stop();
                        _rb.linearVelocity = new Vector2(0f, _rb.linearVelocity.y);
                    }
                }
                return;
            }
            if (_sliding) return; // sliding to the floor's edge: the floor under him isn't a landing
            if (_cling == null) _cling = GetComponent<WallCling>();
            for (int i = 0; i < c.contactCount; i++)
            {
                var n = c.GetContact(i).normal;
                if (n.y > 0.7f && _rb.linearVelocity.y <= 0.01f)
                {
                    _rb.linearVelocity = Vector2.zero; // landed: no sliding
                    return;
                }
                // Vines hold you instead of hopping you off.
                if (!ledge && Mathf.Abs(n.x) > 0.7f && _cling != null && _cling.OnWallHit(n.x, first)) return;
                float minSpeed = hop ? minHopSpeed : 0.1f;
                // Hop: also when the jump starts already touching the wall (no new contact then); _boost keeps it to one.
                bool inRange = !hop || _body == null || InHopRange(_jumpFrom, _body.bounds.center);
                if (!ledge && inRange && (hop ? _boost : first) && Mathf.Abs(n.x) > 0.7f && Mathf.Abs(_before.x) > minSpeed && Mathf.Sign(_before.x) == -Mathf.Sign(n.x))
                {
                    _boost = false; // one hop per jump
                    _rb.linearVelocity = hop
                        ? HopVelocity(_before, n.x, JumpedDown)
                        : new Vector2(-_before.x * bounce, _rb.linearVelocity.y);
                    if (hop) Hopped?.Invoke();
                    return;
                }
            }
        }
    }
}
