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
    /// Sword attack toward a direction (swipe or tap in the air, see AimJumpInput).
    /// In the air the first attack of each jump is a dive: the knight lunges that way, sword first,
    /// and anything he runs into dies and bounces him up a little. Dives never go up (no climbing with them).
    /// On the ground (tap right after landing) it is a plain swing with no lunge.
    /// </summary>
    public class KnightAttack : MonoBehaviour
    {
        public float cooldown = 0.25f;
        public Vector2 reach = new Vector2(1.4f, 1.3f);
        public float forward = 0.6f;
        public float slashTime = 0.12f;
        [Tooltip("Speed of the dive, tiles per second")]
        public float diveSpeed = 16f;
        [Tooltip("Seconds the dive keeps its sword out")]
        public float diveTime = 0.35f;
        [Tooltip("Share of the jump the knight bounces up after a dive hits something")]
        public float hitBounce = 0.3f;
        [Tooltip("Plunge (tap in the air): speed straight down, and the bounce after hitting something with it")]
        public float plungeSpeed = 36f, plungeBounce = 0.55f;
        [Tooltip("Freeze frame before the plunge drops, seconds: the wind-up that makes it hit hard")]
        public float plungeFreeze = 0.12f;
        [Tooltip("Freeze frame when the plunge hits the ground, seconds: sells the impact")]
        public float plungeLandFreeze = 0.08f;

        /// <summary>The sword hit something during a dive or plunge (refills air jumps).</summary>
        public event System.Action DiveHit;
        public bool IsPlunging => _plunging;
        /// <summary>The frozen beat before the plunge drops (KnightLook shows the wind-up pose).</summary>
        public bool InPlungeWindup => _plunging && Time.unscaledTime < _windupUntil;
        /// <summary>The plunge hit the ground (argument: where his feet landed). Camera shake, recovery pose.</summary>
        public event System.Action<Vector2> PlungeLanded;
        private bool _plunging;
        private float _windupUntil;

        public bool IsDiving => _diveUntil > Time.time;

        private SpriteRenderer _body, _slash;
        private PlayerController _player;
        private float _ready, _hideAt, _diveUntil;
        private bool _diveUsed;
        private Vector2 _slashDir = Vector2.right;

        private void Awake()
        {
            _body = GetComponent<SpriteRenderer>();
            _player = GetComponent<PlayerController>();
            _slash = new GameObject("Slash").AddComponent<SpriteRenderer>();
            _slash.transform.SetParent(transform, false);
            _slash.sprite = MakeSlashSprite();
            _slash.sortingOrder = 15;
            _slash.enabled = false;
        }

        /// <summary>Attack toward dir (world space). Lunges if airborne and the dive is still unused this jump.</summary>
        public void Attack(Vector2 dir)
        {
            if (Time.time < _ready || dir.sqrMagnitude < 0.0001f) return;
            _ready = Time.time + cooldown;
            dir.Normalize();

            bool airborne = _player != null && !_player.IsGrounded;
            var lunge = new Vector2(dir.x, Mathf.Min(dir.y, 0f));
            if (airborne && !_diveUsed && lunge.sqrMagnitude > 0.04f)
            {
                _diveUsed = true;
                dir = lunge.normalized;
                _player._rb.linearVelocity = dir * diveSpeed;
                _diveUntil = Time.time + diveTime;
            }

            if (Mathf.Abs(dir.x) > 0.1f && _body != null) _body.flipX = dir.x > 0f; // art faces left; flipX = right
            ShowSlash(dir, IsDiving ? diveTime : slashTime);
            HitInFront();
        }

        /// <summary>
        /// Tap in the air: the game freezes for a beat, then the knight drops straight down sword first.
        /// Hits whatever it lands on. No slash effect: the knight's own plunge pose (KnightLook.plunge) shows it.
        /// </summary>
        public void Plunge()
        {
            if (_player == null || _player.IsGrounded || _plunging) return;
            _plunging = true;
            _player._rb.linearVelocity = Vector2.down * plungeSpeed;
            _diveUntil = Time.time + 3f; // until he lands
            _slashDir = Vector2.down;    // aims the hit box; the slash sprite stays hidden
            _slash.enabled = false;
            _windupUntil = Time.unscaledTime + plungeFreeze;
            if (plungeFreeze > 0f) HitStop.Freeze(plungeFreeze);
        }

        /// <summary>Called by an enemy the knight touches: during a dive the enemy dies and the knight bounces.</summary>
        public bool TryDiveHit(IAttackable target)
        {
            if (!IsDiving) return false;
            target.TakeHit();
            Bounce();
            return true;
        }

        private void FixedUpdate()
        {
            if (_player != null && _player.IsGrounded)
            {
                _diveUsed = false;
                if (_plunging) LandPlunge();
                if (IsDiving && _player._rb.linearVelocity.y <= 0f) EndDive();
            }
            if (IsDiving && HitInFront()) Bounce();
        }

        /// <summary>Plunge meets the ground: freeze frame, dust, stone chips, then the recovery pose.</summary>
        private void LandPlunge()
        {
            var feet = FeetPosition();
            EndDive();
            if (plungeLandFreeze > 0f) HitStop.Freeze(plungeLandFreeze);
            Levels.Dust.Impact(feet);
            Levels.Debris.Burst(feet + Vector2.up * 0.1f, new Color(0.8f, 0.8f, 0.85f), 8);
            PlungeLanded?.Invoke(feet);
        }

        private Vector2 FeetPosition()
        {
            var col = GetComponent<Collider2D>();
            return col != null ? new Vector2(col.bounds.center.x, col.bounds.min.y) : (Vector2)transform.position;
        }

        private void Update()
        {
            if (_slash.enabled && Time.time >= _hideAt) _slash.enabled = false;
        }

        private bool HitInFront()
        {
            Vector2 centre = (Vector2)transform.position + _slashDir * forward;
            float angle = Mathf.Atan2(_slashDir.y, _slashDir.x) * Mathf.Rad2Deg;
            bool any = false;
            foreach (var c in Physics2D.OverlapBoxAll(centre, reach, angle))
                foreach (var target in c.GetComponents<IAttackable>())
                {
                    target.TakeHit();
                    any = true;
                }
            return any;
        }

        private void Bounce()
        {
            float share = _plunging ? plungeBounce : hitBounce;
            EndDive();
            var v = _player._rb.linearVelocity;
            _player._rb.linearVelocity = new Vector2(v.x * 0.3f, _player.jumpForce * share);
            DiveHit?.Invoke();
        }

        private void EndDive()
        {
            _diveUntil = 0f;
            _plunging = false;
            _hideAt = Mathf.Min(_hideAt, Time.time + 0.05f);
        }

        private void ShowSlash(Vector2 dir, float time)
        {
            _slashDir = dir;
            _slash.transform.localPosition = dir * forward;
            _slash.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
            _slash.enabled = true;
            _hideAt = Time.time + time;
        }

        /// <summary>16x16 pixel crescent, facing right.</summary>
        private static Sprite MakeSlashSprite()
        {
            var tex = new Texture2D(16, 16) { filterMode = FilterMode.Point };
            var clear = new Color(0, 0, 0, 0);
            var edge = new Color(0.93f, 0.95f, 1f, 1f);
            var soft = new Color(0.63f, 0.82f, 0.88f, 0.85f);
            for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(3f, 8f));
                Color c = clear;
                if (x > 4 && d > 8.5f && d <= 10f) c = edge;
                else if (x > 4 && d > 7f && d <= 8.5f) c = soft;
                tex.SetPixel(x, y, c);
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, 16, 16), new Vector2(0.5f, 0.5f), 8f); // 8 px per unit like all art
        }
    }
}
