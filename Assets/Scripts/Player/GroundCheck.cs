namespace Player
{
    using UnityEngine;

    public class GroundCheck : MonoBehaviour
    {
        private PlayerController _player;
        public Collider2D col;

        public LayerMask layerMask;
        public float maxDistance;

        [Tooltip("Width of the check as a share of the body. Below 1 so touching a wall doesn't count as ground.")]
        public float widthScale = 1f;
        [Tooltip("Not grounded while moving up (passing through a one-way ledge isn't standing on it).")]
        public bool ignoreWhenRising;

        private Vector3 boxCastSize;
        private Vector3 boxCastOrigin;
        private Rigidbody2D _rb;

        private void Awake()
        {
            _player = GetComponent<PlayerController>();
            _rb = GetComponent<Rigidbody2D>();
        }
        /// <summary>Feet touching something to stand on, whatever the speed (IsGrounded says no while rising).</summary>
        public bool IsTouchingGround()
        {
            var b = col.bounds;
            var size = new Vector2(b.size.x * widthScale, transform.lossyScale.y * .1f);
            return Physics2D.BoxCast(new Vector2(b.center.x, b.min.y), size, 0, Vector2.down, maxDistance, layerMask);
        }

        public bool IsGrounded()
        {
            if (ignoreWhenRising && _rb != null && _rb.linearVelocity.y > 0.1f) return false;
            boxCastSize = new Vector3(col.bounds.size.x * widthScale, transform.lossyScale.y * .1f, transform.lossyScale.z);
            boxCastOrigin = new Vector3(col.bounds.center.x, col.bounds.center.y - col.bounds.extents.y, col.bounds.center.z);
            RaycastHit2D hit2D = Physics2D.BoxCast(boxCastOrigin, boxCastSize, 0, Vector2.down, maxDistance, layerMask);
            bool isHit = hit2D;

            return isHit;
        }

        private void OnDrawGizmos()
        {
            boxCastSize = new Vector3(col.bounds.size.x * widthScale, transform.lossyScale.y * .1f, transform.lossyScale.z);
            boxCastOrigin = new Vector3(col.bounds.center.x, col.bounds.center.y - col.bounds.extents.y, col.bounds.center.z);
            RaycastHit2D hit2D = Physics2D.BoxCast(boxCastOrigin, boxCastSize, 0, Vector2.down, maxDistance, layerMask);
            bool isHit = hit2D;

            if (isHit)
            {
                Gizmos.color = Color.red;
                Gizmos.DrawWireCube((Vector2)boxCastOrigin + Vector2.down * hit2D.distance, boxCastSize);
            }
        }
    }
}
