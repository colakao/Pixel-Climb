using UnityEngine;
using UnityEngine.EventSystems;
using Core;

namespace Player
{
    public class PlayerController : MonoBehaviour
    {
        public static PlayerController Instance { get; private set; }

        [Header("Physics")]
        public float gravity = 9.81f;
        public float jumpForce;

        [Header("Raycast Variables")]
        public Vector2 rayOriginOffset;
        public LayerMask layerMask;
        public float rayDistance;

        [Header("Game Over")]
        public float speedToDie;

        [HideInInspector] public Rigidbody2D _rb;
        /// <summary>Hanging on a vine (WallCling): no gravity.</summary>
        [HideInInspector] public bool Clinging;
        public bool IsGrounded => _check != null && _check.IsGrounded();
        private GroundCheck _check;
        private SpriteRenderer _sprite;
        private bool secondJumpActive;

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
            Gravity();
            DieCondition();
            SpriteDirection();
        }

        void SpriteDirection()
        {
            if (_rb.linearVelocity.x > 0)
                _sprite.flipX = true;
            else if (_rb.linearVelocity.x < 0)
                _sprite.flipX = false;
        }

        void DieCondition()
        {
            // No GameManager in the level test scene.
            if (_rb.linearVelocity.y <= -speedToDie && GameManager.Instance != null)
                GameManager.Instance.GameOver();
        }
        void Gravity()
        {
            if (!_check.IsGrounded() && !Clinging)
                _rb.linearVelocity += Vector2.down * gravity * Time.deltaTime;

            if (_check.IsGrounded() && secondJumpActive == false)
                secondJumpActive = true;
        }

        public void UpdateJump(Vector2 direction)
        {
            //if (transform.parent != null) transform.SetParent(null);
            //_rb.velocity = Vector2.zero;
            if (_check.IsGrounded() && !EventSystem.current.IsPointerOverGameObject(0) && Time.timeScale != 0)
            {
                _rb.linearVelocity = direction.normalized * jumpForce;
            }
            else if (secondJumpActive && !EventSystem.current.IsPointerOverGameObject(0) && Time.timeScale != 0 && _rb.linearVelocity.y > -gravity)
            {
                secondJumpActive = false;
                _rb.linearVelocity = Vector2.zero;
                _rb.linearVelocity = Vector2.down * gravity;
            }
        }

        /// <summary>Fired by Jump with its power (0-1): camera shake, squash and stretch.</summary>
        public event System.Action<float> Jumped;

        /// <summary>Slingshot jump (level test controls): power 0-1 of jumpForce. Only from the ground.</summary>
        public void Jump(Vector2 direction, float power)
        {
            if (!_check.IsGrounded() || Time.timeScale == 0) return;
            power = Mathf.Clamp01(power);
            _rb.linearVelocity = direction.normalized * (jumpForce * power);
            Jumped?.Invoke(power);
        }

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

        private void OnCollisionEnter2D(Collision2D collision)
        {
            if (collision.gameObject.GetComponent<Platform>())
                transform.SetParent(collision.transform);
        }

        private void OnCollisionExit2D(Collision2D collision)
        {
            if (collision.gameObject.GetComponent<Platform>())
                transform.parent = null;
        }
    }
}