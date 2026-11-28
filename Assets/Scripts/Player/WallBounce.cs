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
        [Tooltip("Hitting a wall while still rising from a jump = a small jump away from it, instead of a physics bounce. "
                 + "Touching a wall on the way down does nothing: the hop is part of the jump's push, not a free wall jump")]
        public bool hop = true;
        public float hopSide = 9f, hopUp = 15f;
        [Tooltip("Only this many seconds after a jump can a wall hop him back: the jump's first push, not the whole arc")]
        public float hopWindow = 0.3f;
        [Tooltip("Sideways speed toward the wall needed to hop off it (cells/s). Brushing past or a steep jump = no hop")]
        public float minHopSpeed = 4f;

        private Rigidbody2D _rb;
        private Vector2 _before; // velocity before this physics step

        public event System.Action Hopped;
        private GroundCheck _ground;
        private float _jumpedAt = -10f;
        private bool _boost; // a jump's first push: only then does a wall hop him back, once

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
            if (_ground != null && Time.time - _jumpedAt > 0.1f && v.y <= 1f && _ground.IsTouchingGround())
                _rb.linearVelocity = new Vector2(0f, Mathf.Min(v.y, 0f));
            _before = _rb.linearVelocity;
            float sinceJump = Time.time - _jumpedAt;
            if (sinceJump > hopWindow || (_before.y <= 0f && sinceJump > 0.05f)) _boost = false; // the push is spent
        }

        private void OnCollisionEnter2D(Collision2D c) => Handle(c, true);

        private void OnCollisionStay2D(Collision2D c) => Handle(c, false);

        private void Handle(Collision2D c, bool first)
        {
            bool ledge = c.collider.usedByEffector; // one-way wooden ledge: you land on it, never bounce off its side
            for (int i = 0; i < c.contactCount; i++)
            {
                var n = c.GetContact(i).normal;
                if (n.y > 0.7f && _rb.linearVelocity.y <= 0.01f)
                {
                    _rb.linearVelocity = Vector2.zero; // landed: no sliding
                    return;
                }
                float minSpeed = hop ? minHopSpeed : 0.1f;
                if (!ledge && first && (_boost || !hop) && Mathf.Abs(n.x) > 0.7f && Mathf.Abs(_before.x) > minSpeed && Mathf.Sign(_before.x) == -Mathf.Sign(n.x))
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
