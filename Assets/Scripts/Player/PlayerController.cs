using UnityEngine;

namespace Player
{
    /// <summary>
    /// The knight's body: gravity (off while clinging to a vine), the facing from his speed, jumps (Launch) and respawns.
    /// Input is AimJumpInput; walking KnightWalk; vines WallCling; walls WallBounce.
    /// </summary>
    public class PlayerController : MonoBehaviour
    {
        public static PlayerController Instance { get; private set; }

        [Header("Physics")]
        public float gravity = 9.81f;
        public float jumpForce;

        [Tooltip("Ground and stone layers (Floor): used by the vine climbing and ledge checks")]
        public LayerMask layerMask;

        [HideInInspector] public Rigidbody2D _rb;
        /// <summary>Hanging on a vine (WallCling): no gravity.</summary>
        [HideInInspector] public bool Clinging;
        public bool IsGrounded => _check != null && _check.IsGrounded();
        private GroundCheck _check;
        private SpriteRenderer _sprite;

        private void Awake()
        {
            if (Instance == null)
                Instance = this;
            else
                Destroy(this);

            _rb = GetComponent<Rigidbody2D>();
            _check = GetComponent<GroundCheck>();
            _sprite = GetComponent<SpriteRenderer>();
        }

        private void FixedUpdate()
        {
            if (!_check.IsGrounded() && !Clinging)
                _rb.linearVelocity += Vector2.down * gravity * Time.deltaTime;
            SpriteDirection();
        }

        private void SpriteDirection()
        {
            if (_rb.linearVelocity.x > 0)
                _sprite.flipX = true;
            else if (_rb.linearVelocity.x < 0)
                _sprite.flipX = false;
        }

        /// <summary>Fired by Launch with its power (0-1): camera shake, squash and stretch.</summary>
        public event System.Action<float> Jumped;

        /// <summary>Jump from anywhere (ground or an air jump): power 0-1 of jumpForce.</summary>
        public void Launch(Vector2 direction, float power)
        {
            if (Time.timeScale == 0) return;
            power = Mathf.Clamp01(power);
            _rb.linearVelocity = direction.normalized * (jumpForce * power);
            Jumped?.Invoke(power);
        }

        public void Respawn(Vector3 pos)
        {
            _rb.linearVelocity = Vector2.zero;
            transform.position = pos;
        }
    }
}
