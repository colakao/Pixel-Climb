namespace Player
{
    using UnityEngine;

    /// <summary>
    /// Is the knight standing on something: a thin box under his feet overlaps stone or a ledge. An overlap test, not a
    /// box cast: in this Unity version (6000.3) box casts miss the stone's composite collider (see BoxSweep).
    /// </summary>
    public class GroundCheck : MonoBehaviour
    {
        public Collider2D col;

        public LayerMask layerMask;
        [Tooltip("How far below the feet still counts as standing (cells)")]
        public float maxDistance;

        [Tooltip("Width of the check as a share of the body. Below 1 so touching a wall doesn't count as ground.")]
        public float widthScale = 1f;
        [Tooltip("Not grounded while moving up (passing through a one-way ledge isn't standing on it).")]
        public bool ignoreWhenRising;

        private const float Band = 0.05f; // the box reaches this far above and (plus maxDistance) below the feet
        private readonly Collider2D[] _hits = new Collider2D[8];
        private Rigidbody2D _rb;

        private void Awake() => _rb = GetComponent<Rigidbody2D>();

        /// <summary>Feet touching something to stand on, whatever the speed (IsGrounded says no while rising).</summary>
        public bool IsTouchingGround()
        {
            if (col == null) return false;
            var b = col.bounds;
            var centre = new Vector2(b.center.x, b.min.y - maxDistance / 2f);
            var size = new Vector2(b.size.x * widthScale, Band * 2f + maxDistance);
            int n = Physics2D.OverlapBoxNonAlloc(centre, size, 0f, _hits, layerMask);
            for (int i = 0; i < n; i++)
            {
                var c = _hits[i];
                // Not triggers, not himself, and not a ledge he's dropping through (AimJumpInput ignores it for a moment).
                if (c.isTrigger || c == col || Physics2D.GetIgnoreCollision(col, c)) continue;
                return true;
            }
            return false;
        }

        public bool IsGrounded()
        {
            if (ignoreWhenRising && _rb != null && _rb.linearVelocity.y > 0.1f) return false;
            return IsTouchingGround();
        }

        private void OnDrawGizmos()
        {
            if (col == null) return;
            var b = col.bounds;
            Gizmos.color = Application.isPlaying && IsTouchingGround() ? Color.red : Color.yellow;
            Gizmos.DrawWireCube(new Vector2(b.center.x, b.min.y - maxDistance / 2f),
                new Vector2(b.size.x * widthScale, Band * 2f + maxDistance));
        }
    }
}
