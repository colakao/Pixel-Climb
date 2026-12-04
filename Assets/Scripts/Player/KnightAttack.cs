using UnityEngine;

namespace Player
{
    /// <summary>Something the knight's sword can hit (enemies).</summary>
    public interface IAttackable
    {
        void TakeHit();
        bool Alive { get; }
    }

    /// <summary>
    /// The plunge, the knight's only sword attack (tap in the air, see AimJumpInput): the game freezes for a beat, then
    /// he drops straight down sword first. Whatever he lands on or runs into on the way takes a hit and bounces him up;
    /// hitting the ground shakes the camera and shows the recovery pose. Flying into an enemy (Enemy) is the other attack.
    /// </summary>
    public class KnightAttack : MonoBehaviour
    {
        [Tooltip("Plunge hit box: size, and how far below his centre it sits")]
        public Vector2 reach = new Vector2(1.4f, 1.3f);
        public float forward = 0.6f;
        [Tooltip("Plunge: speed straight down, and the bounce (share of the jump) after hitting something with it")]
        public float plungeSpeed = 36f, plungeBounce = 0.55f;
        [Tooltip("Freeze frame before the plunge drops, seconds: the wind-up that makes it hit hard")]
        public float plungeFreeze = 0.12f;
        [Tooltip("Freeze frame when the plunge hits the ground, seconds: sells the impact")]
        public float plungeLandFreeze = 0.08f;

        /// <summary>The plunge hit something (refills air jumps).</summary>
        public event System.Action PlungeHit;
        public bool IsPlunging => _plunging;
        /// <summary>The frozen beat before the plunge drops (KnightLook shows the wind-up pose).</summary>
        public bool InPlungeWindup => _plunging && Time.unscaledTime < _windupUntil;
        /// <summary>The plunge hit the ground (argument: where his feet landed). Camera shake, recovery pose.</summary>
        public event System.Action<Vector2> PlungeLanded;

        private bool _plunging;
        private float _windupUntil;
        private PlayerController _player;

        private void Awake() => _player = GetComponent<PlayerController>();

        /// <summary>Starts the plunge (in the air only). No slash effect: the knight's own plunge pose shows it.</summary>
        public void Plunge()
        {
            if (_player == null || _player.IsGrounded || _plunging) return;
            _plunging = true;
            _player._rb.linearVelocity = Vector2.down * plungeSpeed;
            _windupUntil = Time.unscaledTime + plungeFreeze;
            if (plungeFreeze > 0f) HitStop.Freeze(plungeFreeze);
        }

        /// <summary>Called by an enemy the knight touches: during a plunge the enemy takes the hit and he bounces.</summary>
        public bool TryPlungeHit(IAttackable target)
        {
            if (!_plunging) return false;
            target.TakeHit();
            Bounce();
            return true;
        }

        private void FixedUpdate()
        {
            if (!_plunging) return;
            if (_player != null && _player.IsGrounded) LandPlunge();
            else if (HitBelow()) Bounce();
        }

        /// <summary>Plunge meets the ground: freeze frame, dust, stone chips, then the recovery pose.</summary>
        private void LandPlunge()
        {
            var col = GetComponent<Collider2D>();
            var feet = col != null ? new Vector2(col.bounds.center.x, col.bounds.min.y) : (Vector2)transform.position;
            _plunging = false;
            if (plungeLandFreeze > 0f) HitStop.Freeze(plungeLandFreeze);
            Levels.Dust.Impact(feet);
            Levels.Debris.Burst(feet + Vector2.up * 0.1f, new Color(0.8f, 0.8f, 0.85f), 8);
            PlungeLanded?.Invoke(feet);
        }

        private bool HitBelow()
        {
            Vector2 centre = (Vector2)transform.position + Vector2.down * forward;
            bool any = false;
            foreach (var c in Physics2D.OverlapBoxAll(centre, reach, 0f))
                foreach (var target in c.GetComponents<IAttackable>())
                {
                    target.TakeHit();
                    any = true;
                }
            return any;
        }

        private void Bounce()
        {
            _plunging = false;
            var v = _player._rb.linearVelocity;
            _player._rb.linearVelocity = new Vector2(v.x * 0.3f, _player.jumpForce * plungeBounce);
            PlungeHit?.Invoke();
        }
    }
}
