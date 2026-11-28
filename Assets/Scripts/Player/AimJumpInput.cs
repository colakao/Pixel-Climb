using UnityEngine;

namespace Player
{
    /// <summary>
    /// Controls (like POINPY): swipe anywhere to aim; time slows down while you aim; release to jump at full power the
    /// way you swiped (only the direction changes). The ground jump is free; in the air you have `airJumps` extra jumps,
    /// refilled when you touch the ground (and when the sword hits something).
    /// Tap: on the ground, throw the sword toward the tap (Boomerang); in the air, plunge down sword first (KnightAttack).
    /// Swipe straight down while standing on a wooden ledge = drop through it.
    /// The arc stops where it would hit stone, shows the hop off walls, and turns red if it would hit spikes.
    /// Used by the level test scene; MainGameplay keeps the original tap-to-jump PlayerInput.
    /// </summary>
    public class AimJumpInput : MonoBehaviour
    {
        public PlayerController player;
        [Tooltip("Layers the arc stops on (stone, ledges, spikes)")]
        public LayerMask arcMask = ~0;
        public int maxDots = 40;
        [Tooltip("Seconds of flight between two dots")]
        public float dotStep = 0.045f;
        public Color arcColor = new Color(1f, 0.85f, 0.35f, 0.95f);
        public Color emptyColor = new Color(0.6f, 0.6f, 0.7f, 0.6f); // no jumps left
        public Color dangerColor = new Color(0.85f, 0.34f, 0.39f, 0.95f);
        [Tooltip("Extra jumps in the air, refilled on the ground (upgrades can raise it)")]
        public int airJumps = 1;
        [Tooltip("Time scale while aiming (0.3 = 30% speed)")]
        public float aimSlowMo = 0.3f;
        [Tooltip("Swipe shorter than this (cells) cancels the jump")]
        public float cancelRadius = 0.8f;
        [Tooltip("A press released quicker than this (real seconds) without moving is a tap")]
        public float tapTime = 0.25f;
        [Tooltip("A swipe within this many degrees of straight down, on a wooden ledge, drops through it")]
        public float dropAngle = 35f;
        [Tooltip("Finger moved this share of the screen height = aiming (not a tap)")]
        public float swipeLength = 0.035f;
        [Tooltip("Kept for the level files; the jump is always full power now")]
        public float minPower = 0.4f;
        [Tooltip("Kept for the level files (unused)")]
        public float landingGrace = 0.06f, landingBuffer = 1f;

        public int AirJumpsLeft { get; private set; }

        /// <summary>Direction of the jump being aimed (unit vector), or zero when not aiming. The camera leans this way.</summary>
        public Vector2 AimLook { get; private set; }

        private bool _pressed, _aiming;
        private Vector2 _start;
        private float _pressedAt;
        private float _power = 1f;
        private KnightAttack _attack;

        private SpriteRenderer[] _dots;
        private Vector2 _aim;
        private Camera _cam;
        private readonly RaycastHit2D[] _hits = new RaycastHit2D[8];

        private void Awake()
        {
            // 2x2 px dot at 8 px per unit, matching the pixel art.
            var tex = new Texture2D(2, 2) { filterMode = FilterMode.Point };
            tex.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
            tex.Apply();
            var sprite = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f), 8f);

            _dots = new SpriteRenderer[maxDots];
            for (int i = 0; i < maxDots; i++)
            {
                var go = new GameObject("Arc dot");
                go.transform.SetParent(transform, false);
                _dots[i] = go.AddComponent<SpriteRenderer>();
                _dots[i].sprite = sprite;
                _dots[i].sortingOrder = 20;
                go.SetActive(false);
            }
        }

        private void Start()
        {
            if (_attack == null) _attack = GetComponent<KnightAttack>();
            if (_attack != null) _attack.DiveHit += RefillAirJumps;
        }

        public void RefillAirJumps() => AirJumpsLeft = airJumps;

        private void Update()
        {
            if (player == null) player = PlayerController.Instance;
            if (_cam == null) _cam = Camera.main;
            if (player == null || _cam == null) return;

            bool grounded = player.IsGrounded;
            if (grounded) AirJumpsLeft = airJumps;
            AimLook = Vector2.zero;

            if (!ReadPointer(out var phase, out var screen)) return;
            bool released = phase == TouchPhase.Ended || phase == TouchPhase.Canceled;

            if (phase == TouchPhase.Began)
            {
                if (PlayerInput.IgnoreScreenPoint?.Invoke(screen) ?? false) return;
                _pressed = true;
                _aiming = false;
                _start = screen;
                _pressedAt = Time.unscaledTime;
            }
            if (!_pressed) return;

            // The swipe in world units, measured on the screen (the camera may move while you aim).
            float unitsPerPixel = 2f * _cam.orthographicSize / Screen.height;
            _aim = (screen - _start) * unitsPerPixel;
            bool moved = (screen - _start).magnitude / Screen.height >= swipeLength;
            bool canJump = grounded || AirJumpsLeft > 0;

            if (!_aiming && moved)
            {
                _aiming = true;
                HitStop.SlowMo(aimSlowMo);
            }

            if (!released)
            {
                if (!_aiming) return;
                bool dropping = Vector2.Angle(_aim, Vector2.down) < dropAngle && LedgesUnderFeet().Length > 0;
                if (_aim.magnitude >= cancelRadius && !dropping)
                {
                    DrawArc(canJump);
                    AimLook = _aim.normalized;
                }
                else HideDots();
                return;
            }

            // Released.
            _pressed = false;
            HideDots();
            HitStop.SlowMo(1f);
            if (_aiming)
            {
                if (_aim.magnitude < cancelRadius) return; // swiped back to the start: cancel
                bool drop = Vector2.Angle(_aim, Vector2.down) < dropAngle && LedgesUnderFeet().Length > 0;
                if (drop) { StartCoroutine(DropThrough()); return; }
                if (!grounded)
                {
                    if (AirJumpsLeft <= 0) return;
                    AirJumpsLeft--;
                }
                player.Launch(_aim, _power);
                JumpEffect(grounded);
            }
            else if (Time.unscaledTime - _pressedAt < tapTime)
            {
                if (grounded) Throw(screen);
                else Plunge();
            }
        }

        /// <summary>Small dust at his feet on a ground jump; a burst ring of white pixels on an air jump.</summary>
        private void JumpEffect(bool grounded)
        {
            var col = player.GetComponent<Collider2D>();
            Vector2 centre = col != null ? (Vector2)col.bounds.center : (Vector2)player.transform.position;
            if (grounded)
            {
                float feetY = col != null ? col.bounds.min.y : centre.y;
                Levels.Dust.Jump(new Vector2(centre.x, feetY), _aim);
            }
            else Levels.Dust.AirRing(centre, _aim);
        }

        private void Plunge()
        {
            if (_attack == null) _attack = player.GetComponent<KnightAttack>();
            if (_attack != null) _attack.Plunge();
        }

        private void OnDisable() => HitStop.SlowMo(1f);

        /// <summary>Wooden (one-way) ledges right under the knight's feet.</summary>
        private Collider2D[] LedgesUnderFeet()
        {
            if (_body == null) _body = player.GetComponent<Collider2D>();
            if (_body == null || !player.IsGrounded) return System.Array.Empty<Collider2D>();
            var b = _body.bounds;
            var hits = Physics2D.OverlapBoxAll(new Vector2(b.center.x, b.min.y - 0.1f), new Vector2(b.size.x * 0.9f, 0.2f),
                0f, player.layerMask);
            return System.Array.FindAll(hits, c => c.usedByEffector);
        }

        /// <summary>Falls through the ledge under the feet: ignores it for a moment and pushes down.</summary>
        private System.Collections.IEnumerator DropThrough()
        {
            var ledges = LedgesUnderFeet();
            foreach (var l in ledges) Physics2D.IgnoreCollision(_body, l, true);
            player._rb.linearVelocity = new Vector2(0f, -8f);
            yield return new WaitForSeconds(0.3f);
            foreach (var l in ledges)
                if (l != null && _body != null) Physics2D.IgnoreCollision(_body, l, false);
        }

        private Vector2 BodyCentre()
        {
            if (_body == null) _body = player.GetComponent<Collider2D>();
            return _body != null ? (Vector2)_body.bounds.center : (Vector2)player.transform.position;
        }

        private Boomerang _boomerang;

        private void Throw(Vector2 screen)
        {
            if (_boomerang == null) _boomerang = player.GetComponent<Boomerang>();
            if (_boomerang != null) _boomerang.Throw(_cam.ScreenToWorldPoint(screen));
        }

        /// <summary>First touch, or the mouse in the Editor.</summary>
        private static bool ReadPointer(out TouchPhase phase, out Vector2 screen)
        {
            if (Input.touchCount > 0)
            {
                var t = Input.GetTouch(0);
                phase = t.phase;
                screen = t.position;
                return true;
            }
            screen = Input.mousePosition;
            if (Input.GetMouseButtonDown(0)) { phase = TouchPhase.Began; return true; }
            if (Input.GetMouseButtonUp(0)) { phase = TouchPhase.Ended; return true; }
            if (Input.GetMouseButton(0)) { phase = TouchPhase.Moved; return true; }
            phase = TouchPhase.Canceled;
            return false;
        }

        private void DrawArc(bool canJump)
        {
            Vector2 p = player.transform.position;
            Vector2 v = _aim.normalized * (player.jumpForce * _power);
            var g = new Vector2(0f, -player.gravity);
            bool danger = false;
            int shown = 0;

            for (int i = 0; i < maxDots; i++)
            {
                Vector2 next = p + v * dotStep + 0.5f * g * dotStep * dotStep;
                var hit = FirstHit(p, next, v.y > 0f);
                if (hit.collider != null)
                {
                    if (hit.collider.isTrigger) { danger = true; break; } // spikes
                    if (_bounce == null) _bounce = player.GetComponent<WallBounce>();
                    if (Mathf.Abs(hit.normal.x) > 0.7f && _bounce != null)
                    {
                        // Show what happens at the wall, as WallBounce will do it: a small hop off it.
                        p = hit.centroid + hit.normal * 0.01f;
                        v = _bounce.hop ? new Vector2(Mathf.Sign(hit.normal.x) * _bounce.hopSide, Mathf.Max(v.y, _bounce.hopUp))
                                        : new Vector2(-v.x * _bounce.bounce, v.y);
                        continue;
                    }
                    if (hit.normal.y < -0.7f)
                    {
                        p = hit.centroid + hit.normal * 0.01f; // head hits a ceiling: stops rising
                        v.y = 0f;
                        continue;
                    }
                    break; // lands
                }
                v += g * dotStep;
                p = next;
                if (i % 2 == 1) // every other step, so the dots read as a dotted line
                {
                    _dots[shown].transform.position = p;
                    _dots[shown].gameObject.SetActive(true);
                    shown++;
                }
            }

            for (int i = 0; i < maxDots; i++)
            {
                if (i >= shown) { _dots[i].gameObject.SetActive(false); continue; }
                var c = danger ? dangerColor : canJump ? arcColor : emptyColor;
                c.a *= Mathf.Lerp(1f, 0.35f, shown > 1 ? i / (float)(shown - 1) : 0f);
                _dots[i].color = c;
            }
        }

        /// <summary>
        /// First thing the player's whole body would hit moving from a to b (not just its centre, so a shown
        /// landing is a real landing). One-way ledges only count when landing on top of them.
        /// </summary>
        private RaycastHit2D FirstHit(Vector2 a, Vector2 b, bool rising)
        {
            if (_body == null) _body = player.GetComponent<Collider2D>();
            // Slightly smaller than the body so the floor it stands on doesn't count as a hit.
            var size = _body != null ? (Vector2)_body.bounds.size * new Vector2(0.95f, 0.9f) : new Vector2(0.6f, 0.8f);
            var delta = b - a;
            int n = Physics2D.BoxCastNonAlloc(a, size, 0f, delta.normalized, _hits, delta.magnitude, arcMask);
            RaycastHit2D best = default;
            for (int i = 0; i < n; i++)
            {
                var h = _hits[i];
                if (h.collider.attachedRigidbody != null && h.collider.attachedRigidbody.gameObject == player.gameObject) continue;
                if (h.collider.GetComponent<PlatformEffector2D>() != null && (rising || h.distance <= 0f || h.normal.y < 0.5f))
                    continue;
                if (best.collider == null || h.distance < best.distance) best = h;
            }
            return best;
        }

        private Collider2D _body;
        private WallBounce _bounce;

        private void HideDots()
        {
            foreach (var d in _dots) d.gameObject.SetActive(false);
        }
    }
}
