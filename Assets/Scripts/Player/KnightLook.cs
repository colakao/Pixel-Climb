using UnityEngine;

namespace Player
{
    /// <summary>
    /// The knight's look (art from Art/Hero_anim.ase and Art/Hero.ase): idle animation, plus the sword on his
    /// back and the shield in front. The sword disappears while it's thrown (Boomerang) and is back when caught.
    /// All pieces are full 32x32 canvases with the same pivot, so they line up and flip together.
    /// The sword and shield hang on springs: they trail the knight's movement (stay low when he jumps, float up
    /// while he falls, dip when he lands, swing against sideways moves), so they feel carried, not glued on.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class KnightLook : MonoBehaviour
    {
        public Sprite[] idle;
        public float frameTime = 0.2f;
        [Tooltip("Plunge: wind-up pose (during the freeze before the drop), then the bash pose while falling")]
        public Sprite windup, plunge;
        [Tooltip("Plunge sword: raised blade-up over the head in the wind-up, blade-down under him while he drops. "
                 + "Pivots on the hilt")]
        public Sprite swordUp, swordDown;
        [Tooltip("Where the hilt goes (cells from the knight's pivot): raised in the wind-up, held under him in the bash")]
        public Vector2 swordUpAt = new Vector2(0f, 1.1f), swordDownAt = new Vector2(0f, -0.45f);
        [Tooltip("Getting up after the plunge lands, played once")]
        public Sprite[] recover;
        public float recoverFrameTime = 0.06f;
        [Tooltip("Rolling, looped while airborne")]
        public Sprite[] roll;
        public float rollFrameTime = 0.06f;
        [Tooltip("Walking on the ground (KnightRoll: tap / hold). Frames follow the distance covered, so faster = quicker steps")]
        public Sprite[] walk;
        [Tooltip("Cells walked per walk frame")]
        public float walkStride = 1.2f;
        public Sprite sword, shield;
        [Tooltip("Hanging on a vine (WallCling), back to the vine, facing the room. The sword is hidden; the shield is "
                 + "the hand holding the vine")]
        public Sprite cling;
        [Tooltip("Where the shield goes while hanging, in cells from its usual place: x toward the vine, y up")]
        public Vector2 clingShieldAt = new Vector2(3f / 8f, 9f / 8f);
        private WallCling _cling;
        [Tooltip("How far the gear trails per unit of speed (cells per cell/s)")]
        public float lag = 0.025f;
        [Tooltip("Farthest the gear trails from its place, in cells (8 px each)")]
        public float maxLag = 0.45f;
        [Tooltip("Spring stiffness / damping (lower damping = more wobble)")]
        public float swordStiffness = 90f, shieldStiffness = 130f, damping = 9f;

        private SpriteRenderer _body, _sword, _shield, _plungeSword;
        private Boomerang _boomerang;
        private KnightAttack _attack;
        private KnightRoll _roll;
        private PlayerController _player;
        private float _recoverAt = -10f;
        private float _walked; // distance walked this time, picks the walk frame
        private Rigidbody2D _rb;
        private Vector2 _swordOff, _swordVel, _shieldOff, _shieldVel;

        private void Start() // after SquashStretch has made its Visual child
        {
            _body = GetComponent<SpriteRenderer>();
            _boomerang = GetComponent<Boomerang>();
            _attack = GetComponent<KnightAttack>();
            _player = GetComponent<PlayerController>();
            if (_attack != null) _attack.PlungeLanded += _ => _recoverAt = Time.time;
            _rb = GetComponent<Rigidbody2D>();
            var parent = transform.Find("Visual") ?? transform;
            int order = parent.GetComponent<SpriteRenderer>()?.sortingOrder ?? _body.sortingOrder;
            _sword = Piece("Sword", sword, parent, order - 1);   // behind the body
            _shield = Piece("Shield", shield, parent, order + 1); // in front
            _plungeSword = Piece("Plunge sword", swordDown ?? swordUp, parent, order + 1);
            if (_plungeSword != null) _plungeSword.enabled = false;
        }

        private static SpriteRenderer Piece(string name, Sprite sprite, Transform parent, int order)
        {
            if (sprite == null) return null;
            var sr = new GameObject(name).AddComponent<SpriteRenderer>();
            sr.transform.SetParent(parent, false);
            sr.sprite = sprite;
            sr.sortingOrder = order;
            return sr;
        }

        private void Update()
        {
            bool clinging = cling != null && _player != null && _player.Clinging;
            bool posed = clinging ? Show(cling) : PickPose(); // a pose drawn without the gear (plunge, recovery, roll)
            ShowPlungeSword();
            if (_sword != null)
            {
                _sword.flipX = _body.flipX;
                _sword.enabled = !posed && (_boomerang == null || !_boomerang.IsOut);
            }
            if (_shield != null)
            {
                _shield.flipX = _body.flipX;
                _shield.enabled = !posed || clinging;
            }
            if (clinging)
            {
                // The shield holds the vine. Kept as the spring's position, so letting go swings it back into place.
                if (_cling == null) _cling = GetComponent<WallCling>(); // added at runtime by AimJumpInput
                int side = _cling != null ? _cling.Side : (_body.flipX ? -1 : 1);
                _shieldOff = new Vector2(side * clingShieldAt.x, clingShieldAt.y);
                _shieldVel = Vector2.zero;
                if (_shield != null) _shield.transform.localPosition = _shieldOff;
                return;
            }

            // Gear on springs: the rest position moves against the velocity; the spring chases it with some wobble.
            float dt = Mathf.Min(Time.deltaTime, 1f / 30f);
            Vector2 target = _rb != null ? Vector2.ClampMagnitude(-_rb.linearVelocity * lag, maxLag) : Vector2.zero;
            Spring(ref _swordOff, ref _swordVel, target, swordStiffness, dt);
            Spring(ref _shieldOff, ref _shieldVel, target, shieldStiffness, dt);
            if (_sword != null) _sword.transform.localPosition = _swordOff;
            if (_shield != null) _shield.transform.localPosition = _shieldOff;
        }

        /// <summary>The sword in the plunge: up over his head during the wind-up freeze, pointing down as he drops.</summary>
        private void ShowPlungeSword()
        {
            if (_plungeSword == null) return;
            bool plunging = _attack != null && _attack.IsPlunging;
            bool raised = plunging && _attack.InPlungeWindup && swordUp != null;
            _plungeSword.enabled = plunging && (raised || swordDown != null);
            if (!_plungeSword.enabled) return;
            _plungeSword.sprite = raised ? swordUp : swordDown;
            _plungeSword.sortingOrder = _body.sortingOrder + (raised ? -1 : 1); // raised: behind the helmet
            _plungeSword.transform.localPosition = raised ? swordUpAt : swordDownAt;
        }

        /// <summary>Sets the body sprite. Returns true for the poses that hide the sword and shield.</summary>
        private bool PickPose()
        {
            bool plunging = _attack != null && _attack.IsPlunging;
            if (plunging && windup != null && _attack.InPlungeWindup) return Show(windup);
            if (plunging && plunge != null) return Show(plunge);
            int r = (int)((Time.time - _recoverAt) / recoverFrameTime);
            if (recover != null && r >= 0 && r < recover.Length) return Show(recover[r]);
            if (roll != null && roll.Length > 0 && _player != null && !_player.IsGrounded)
                return Show(roll[(int)(Time.time / rollFrameTime) % roll.Length]);
            if (_roll == null) _roll = GetComponent<KnightRoll>(); // added at runtime by AimJumpInput
            if (walk != null && walk.Length > 0 && _roll != null && _roll.IsRolling)
            {
                // Steps follow the distance covered; the sword and shield stay on (not a "posed" frame).
                _walked += Mathf.Abs(_rb != null ? _rb.linearVelocity.x : 0f) * Time.deltaTime;
                _body.sprite = walk[(int)(_walked / walkStride) % walk.Length];
                return false;
            }
            _walked = 0f;
            if (idle != null && idle.Length > 0) _body.sprite = idle[(int)(Time.time / frameTime) % idle.Length];
            return false;
        }

        private bool Show(Sprite s)
        {
            _body.sprite = s;
            return true;
        }

        private void Spring(ref Vector2 pos, ref Vector2 vel, Vector2 target, float k, float dt)
        {
            vel += (k * (target - pos) - damping * vel) * dt;
            pos += vel * dt;
            pos = Vector2.ClampMagnitude(pos, maxLag * 1.5f);
        }
    }
}
