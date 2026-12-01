using UnityEngine;

namespace Player
{
    /// <summary>
    /// New-game feel: bounce off walls, stop dead on landing. Use with a zero-friction physics material
    /// (friction is what made the knight stick to walls). MainGameplay doesn't use this.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class WallBounce : MonoBehaviour
    {
        [Tooltip("Share of sideways speed kept after hitting a wall (0 = stop, 1 = full bounce). Unused while hop is on")]
        [Range(0f, 1f)] public float bounce = 0.6f;
        [Tooltip("Hitting a wall in the air = a small jump away from it, instead of a physics bounce. Once per jump, at any "
                 + "speed or angle, rising or falling; the next wall he just stops against. Landing or a new jump allows another")]
        public bool hop = true;
        public float hopSide = 9f, hopUp = 15f;
        [Tooltip("Sideways speed toward the wall needed to hop off it (cells/s); tiny, so only brushing past doesn't count")]
        public float minHopSpeed = 0.1f;

        private Rigidbody2D _rb;
        private Vector2 _before; // velocity before this physics step

        public event System.Action Hopped;
        private GroundCheck _ground;
        private float _jumpedAt = -10f;
        private bool _boost; // this jump's one wall hop is still unused
        private KnightRoll _roll;
        private WallCling _cling; // added at runtime by AimJumpInput

        private bool Rolling
        {
            get
            {
                if (_roll == null) _roll = GetComponent<KnightRoll>(); // added at runtime by AimJumpInput
                return _roll != null && _roll.IsRolling;
            }
        }

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _ground = GetComponent<GroundCheck>();
            var pc = GetComponent<PlayerController>();
            if (pc != null) pc.Jumped += _ =>
            {
                _jumpedAt = Time.time;
                _boost = true;
            };
        }

        private void FixedUpdate()
        {
            // Feet on the ground and barely moving up or down = standing: stop dead. Catches angled/corner landings,
            // and near-flat jumps that never really leave the floor (a tiny upward speed kept them gliding, because
            // "grounded" turns off while rising and gravity is off while grounded).
            var v = _rb.linearVelocity;
            if (!Rolling && _ground != null && Time.time - _jumpedAt > 0.1f && v.y <= 1f && _ground.IsTouchingGround())
                _rb.linearVelocity = new Vector2(0f, Mathf.Min(v.y, 0f));
            _before = _rb.linearVelocity;
            // Back on the ground: this jump is over, its hop with it (the next jump gives a new one).
            if (Time.time - _jumpedAt > 0.1f && _ground != null && _ground.IsGrounded()) _boost = false;
        }

        private void OnCollisionEnter2D(Collision2D c) => Handle(c, true);

        private void OnCollisionStay2D(Collision2D c) => Handle(c, false);

        private void Handle(Collision2D c, bool first)
        {
            bool ledge = c.collider.usedByEffector; // one-way wooden ledge: you land on it, never bounce off its side
            if (Rolling)
            {
                // Rolling: the floor doesn't stop him; a wall in front ends the roll.
                for (int i = 0; i < c.contactCount; i++)
                {
                    var n = c.GetContact(i).normal;
                    if (!ledge && Mathf.Abs(n.x) > 0.7f && Mathf.Sign(_before.x) == -Mathf.Sign(n.x))
                    {
                        _roll.Stop();
                        _rb.linearVelocity = new Vector2(0f, _rb.linearVelocity.y);
                    }
                }
                return;
            }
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
                if (!ledge && (hop ? _boost : first) && Mathf.Abs(n.x) > 0.7f && Mathf.Abs(_before.x) > minSpeed && Mathf.Sign(_before.x) == -Mathf.Sign(n.x))
                {
                    _boost = false; // one hop per jump
                    _rb.linearVelocity = hop
                        ? new Vector2(n.x * hopSide, Mathf.Max(_before.y, hopUp))
                        : new Vector2(-_before.x * bounce, _rb.linearVelocity.y);
                    if (hop) Hopped?.Invoke();
                    return;
                }
            }
        }
    }
}
