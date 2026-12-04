using UnityEngine;

namespace Player
{
    /// <summary>
    /// Walking on the ground (AimJumpInput drives it; KnightLook draws it): a tap moves a short burst toward the tap;
    /// holding keeps going and speeds up until you let go. Walking off an edge stops the walk and he falls with the speed
    /// he had. WallBounce leaves him alone while walking (it would stop him dead on the floor) and stops the walk at a wall.
    /// (Not the air spin: that's KnightLook.roll.)
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(PlayerController))]
    public class KnightWalk : MonoBehaviour
    {
        [Tooltip("Tap: walk speed (cells/s) and how long the burst lasts (s); 6.5 x 0.15 = about 1 cell, for fine positioning")]
        public float tapSpeed = 6.5f, tapTime = 0.15f;
        [Tooltip("Hold: starting speed, top speed (cells/s) and how fast it speeds up (cells/s per s)")]
        public float holdSpeed = 7f, maxSpeed = 16f, accel = 12f;

        public bool IsWalking => _dir != 0;

        private int _dir;
        private float _speed, _until;
        private bool _held;
        private PlayerController _player;
        private Rigidbody2D _rb;

        private void Awake()
        {
            _player = GetComponent<PlayerController>();
            _rb = GetComponent<Rigidbody2D>();
            _player.Jumped += _ => Stop();
        }

        /// <summary>Short burst toward dir (-1 left, 1 right).</summary>
        public void Tap(int dir)
        {
            _dir = dir;
            _speed = tapSpeed;
            _held = false;
            _until = Time.time + tapTime;
        }

        /// <summary>Keeps walking toward dir while the finger is down (call every frame); speeds up over time.</summary>
        public void Hold(int dir)
        {
            if (!_held) _speed = Mathf.Max(_speed, holdSpeed);
            _dir = dir;
            _held = true;
        }

        public void Release()
        {
            if (!_held) return;
            _rb.linearVelocity = new Vector2(0f, _rb.linearVelocity.y);
            Stop();
        }

        public void Stop()
        {
            _dir = 0;
            _held = false;
            _speed = 0f;
        }

        private void FixedUpdate()
        {
            if (_dir == 0) return;
            if (!_player.IsGrounded) { Stop(); return; } // off an edge: fall, keeping the speed
            if (!_held && Time.time > _until)
            {
                _rb.linearVelocity = new Vector2(0f, _rb.linearVelocity.y);
                Stop();
                return;
            }
            if (_held) _speed = Mathf.MoveTowards(_speed, maxSpeed, accel * Time.fixedDeltaTime);
            _rb.linearVelocity = new Vector2(_dir * _speed, Mathf.Min(_rb.linearVelocity.y, 0f));
        }
    }
}
