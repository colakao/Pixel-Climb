using UnityEngine;

namespace Player
{
    /// <summary>
    /// Controls: slingshot. Drag anywhere to aim; time slows down while you aim; release to jump at full power the
    /// opposite way you dragged (pull down = jump up; only the direction changes). Release back at the start or on
    /// the knight = cancel. The ground jump is free; in the air you have `airJumps` extra jumps,
    /// refilled when you touch the ground (and when the plunge hits something).
    /// Tap: on the ground, walk toward the tap (KnightWalk); hold still on the ground = keep walking, faster and faster.
    /// In the air, a tap plunges down sword first (KnightAttack). On a vine, a tap or hold above or below him climbs (WallCling); aiming straight down lets go.
    /// Pull straight up (aim down) while standing on a wooden ledge = drop through it.
    /// The arc stops where it would hit stone, shows the hop off walls, and turns red if it would hit spikes.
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
        [Tooltip("Wall hop: the solid marker where he'll hop off the wall, and the arc after the hop")]
        public Color hopColor = new Color(0.35f, 0.95f, 1f, 1f);
        [Tooltip("Extra jumps in the air, refilled on the ground (upgrades can raise it)")]
        public int airJumps = 1;
        [Tooltip("Time scale while aiming (0.15 = 15% speed)")]
        public float aimSlowMo = 0.15f;
        [Tooltip("Swipe shorter than this (cells) cancels the jump")]
        public float cancelRadius = 0.8f;
        [Tooltip("Finger back within this many cells of the knight cancels the jump")]
        public float heroCancelRadius = 1.5f;
        [Tooltip("Holding still on the ground this long (real seconds) starts walking")]
        public float holdDelay = 0.15f;
        [Tooltip("A press released quicker than this (real seconds) without moving is a tap")]
        public float tapTime = 0.25f;
        [Tooltip("Aiming within this many degrees of straight down (pulling up), on a wooden ledge, drops through it")]
        public float dropAngle = 35f;
        [Tooltip("Finger moved this share of the screen height = aiming (not a tap)")]
        public float swipeLength = 0.035f;
        [Tooltip("Kept for the level files; the jump is always full power now")]
        public float minPower = 0.4f;
        [Tooltip("Kept for the level files (unused)")]
        public float landingGrace = 0.06f, landingBuffer = 1f;

        public int AirJumpsLeft { get; private set; }

        /// <summary>Screen points to ignore (the level test scene's button bar). Null = none.</summary>
        public static System.Func<Vector2, bool> IgnoreScreenPoint;

        /// <summary>Direction of the jump being aimed (unit vector), or zero when not aiming. The camera leans this way.</summary>
        public Vector2 AimLook { get; private set; }

        private bool _pressed, _aiming, _blocked, _walking, _climbing, _groundJump;
        private float _launchedAt = -1f;
        private Vector2 _start;
        private float _pressedAt;
        private float _power = 1f;
        private KnightAttack _attack;
        private WallCling _cling;

        private SpriteRenderer[] _dots;
        private Vector2 _aim;
        private Camera _cam;
        private readonly RaycastHit2D[] _hits = new RaycastHit2D[64];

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
                _dots[i].sortingOrder = 1000; // on top of everything, walls included
                go.SetActive(false);
            }

            // Wall hop marker: 6x6 px square with a dark rim, solid (never fades), so the hop reads at a glance.
            var mtex = new Texture2D(6, 6) { filterMode = FilterMode.Point };
            var rim = new Color(0.08f, 0.1f, 0.15f, 1f);
            for (int y = 0; y < 6; y++)
            for (int x = 0; x < 6; x++)
                mtex.SetPixel(x, y, x == 0 || y == 0 || x == 5 || y == 5 ? rim : Color.white);
            mtex.Apply();
            var marker = new GameObject("Hop marker");
            marker.transform.SetParent(transform, false);
            _hopMarker = marker.AddComponent<SpriteRenderer>();
            _hopMarker.sprite = Sprite.Create(mtex, new Rect(0, 0, 6, 6), new Vector2(0.5f, 0.5f), 8f);
            _hopMarker.sortingOrder = 1001; // over the arc dots
            marker.SetActive(false);
        }

        private SpriteRenderer _hopMarker;

        private void Start()
        {
            if (_attack == null) _attack = GetComponent<KnightAttack>();
            if (_attack != null) _attack.PlungeHit += RefillAirJumps;
        }

        private WallCling Cling
        {
            get
            {
                if (_cling == null && player != null && !player.TryGetComponent(out _cling))
                    _cling = player.gameObject.AddComponent<WallCling>();
                return _cling;
            }
        }

        public void RefillAirJumps() => AirJumpsLeft = airJumps;

        private void Update()
        {
            if (player == null) player = PlayerController.Instance;
            if (_cam == null) _cam = Camera.main;
            if (player == null || _cam == null) return;

            bool grounded = player.IsGrounded;
            // On a vine: like standing (free jump, jumps refilled), but no walking or dropping through ledges.
            bool clinging = Cling != null && Cling.IsClinging;
            if (grounded || clinging) AirJumpsLeft = airJumps;
            // The free ground jump stays banked after walking (or dropping) off a ledge, until a jump spends it.
            // Ignore the ground for a moment after a launch: the feet still touch it for a frame or two.
            if ((grounded || clinging) && Time.time - _launchedAt > 0.1f) _groundJump = true;
            AimLook = Vector2.zero;

            if (!ReadPointer(out var phase, out var screen)) return;
            bool released = phase == TouchPhase.Ended || phase == TouchPhase.Canceled;

            if (phase == TouchPhase.Began)
            {
                if (IgnoreScreenPoint?.Invoke(screen) ?? false) return;
                _pressed = true;
                _aiming = false;
                _blocked = false;
                _walking = false;
                _climbing = false;
                _start = screen;
                _pressedAt = Time.unscaledTime;
            }
            if (!_pressed) return;

            // Holding still on the ground = walking toward the finger (faster the longer you hold). Once walking,
            // this press only steers the walk; it never turns into a jump.
            // Same on a vine, up or down: tap = about a cell, hold = keep climbing. Never turns into a jump.
            if (_climbing)
            {
                if (!clinging) { _climbing = false; _pressed = false; return; }
                if (!released) { Cling.ClimbHold(VerticalOf(screen)); return; }
                _pressed = false;
                _climbing = false;
                if (Time.unscaledTime - _pressedAt < tapTime) Cling.ClimbTap(VerticalOf(screen));
                else Cling.ClimbStop();
                return;
            }

            if (_walking)
            {
                if (!released) { Walk.Hold(SideOf(screen)); return; }
                _pressed = false;
                _walking = false;
                // Let go within a tap's time: still the tap's short burst, not a dead stop.
                if (Time.unscaledTime - _pressedAt < tapTime) Walk.Tap(SideOf(screen));
                else Walk.Release();
                return;
            }

            // Slingshot: pull back, jump the opposite way. In world units, measured on the screen
            // (the camera may move while you aim).
            float unitsPerPixel = 2f * _cam.orthographicSize / Screen.height;
            _aim = (_start - screen) * unitsPerPixel;
            bool moved = (screen - _start).magnitude / Screen.height >= swipeLength;
            bool canJump = grounded || clinging || _groundJump || AirJumpsLeft > 0;
            // Pulled back to the start, or the finger is back on the knight: cancel.
            bool cancel = _aim.magnitude < cancelRadius ||
                          ((Vector2)_cam.WorldToScreenPoint(BodyCentre()) - screen).magnitude * unitsPerPixel < heroCancelRadius;

            if (!_aiming && moved)
            {
                _aiming = true;
                HitStop.SlowMo(aimSlowMo);
            }

            if (!released)
            {
                if (!_aiming)
                {
                    if (grounded && Time.unscaledTime - _pressedAt >= holdDelay)
                    {
                        _walking = true;
                        Walk.Hold(SideOf(screen));
                    }
                    else if (clinging && Time.unscaledTime - _pressedAt >= holdDelay)
                    {
                        _climbing = true;
                        Cling.ClimbHold(VerticalOf(screen));
                    }
                    return;
                }
                bool dropping = Vector2.Angle(_aim, Vector2.down) < dropAngle && (clinging || LedgesUnderFeet().Length > 0);
                if (!cancel && !dropping)
                {
                    _blocked = !DrawArc(canJump);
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
                if (cancel) return;
                if (clinging && Vector2.Angle(_aim, Vector2.down) < dropAngle) { Cling.Drop(); return; } // let go of the vine
                bool drop = Vector2.Angle(_aim, Vector2.down) < dropAngle && LedgesUnderFeet().Length > 0;
                if (drop) { StartCoroutine(DropThrough()); return; }
                if (_blocked) return; // aimed straight down into the floor (red stub): nothing to jump

                if (!grounded && !clinging && !_groundJump)
                {
                    if (AirJumpsLeft <= 0) return;
                    AirJumpsLeft--;
                }
                _groundJump = false;
                _launchedAt = Time.time;
                player.Launch(_aim, _power);
                JumpEffect(grounded);
                if (clinging) AirJumpsLeft = airJumps; // leaving a vine doesn't cost the air jump
            }
            else if (Time.unscaledTime - _pressedAt < tapTime)
            {
                if (grounded) Walk.Tap(SideOf(screen));
                else if (clinging) Cling.ClimbTap(VerticalOf(screen)); // on a vine: climb a step
                else Plunge();
            }
        }

        private KnightWalk _walk;

        private KnightWalk Walk
        {
            get
            {
                if (_walk == null && !player.TryGetComponent(out _walk)) _walk = player.gameObject.AddComponent<KnightWalk>();
                return _walk;
            }
        }

        /// <summary>1 if the finger is above the knight on screen, -1 if below.</summary>
        private int VerticalOf(Vector2 screen) => screen.y >= _cam.WorldToScreenPoint(BodyCentre()).y ? 1 : -1;

        /// <summary>-1 if the finger is left of the knight on screen, 1 if right.</summary>
        private int SideOf(Vector2 screen) => screen.x >= _cam.WorldToScreenPoint(BodyCentre()).x ? 1 : -1;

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

        [Tooltip("Dots in the short stub shown when the arc ends at once (red when aimed down into the floor)")]
        public int blockedDots = 4;
        [Tooltip("Cells between the dots of the blocked stub")]
        public float blockedSpacing = 0.5f;

        /// <summary>
        /// Draws the jump arc. False when it is blocked at once: then shows a short red stub the way you aim.
        /// It plays the jump out the way the physics will: in physics ticks (HitStop.BaseFixedStep), gravity added to the
        /// speed each tick before the move (PlayerController), the whole body box, corner slips and the wall hop from
        /// WallBounce itself. (It used to take bigger steps along the exact curve with a smaller box, so it promised
        /// clearances and hops that the real jump, a little lower, didn't get.)
        /// </summary>
        private bool DrawArc(bool canJump)
        {
            if (_bounce == null) _bounce = player.GetComponent<WallBounce>();
            if (_body == null) _body = player.GetComponent<Collider2D>();
            const float dt = HitStop.BaseFixedStep;
            int steps = Mathf.CeilToInt(maxDots * dotStep / dt); // same flight time as before
            float dotEvery = 2f * dotStep;                       // seconds between shown dots
            Vector2 bodySize = BodySize;
            Vector2 p = BodyCentre();
            Vector2 toPivot = (Vector2)player.transform.position - p; // dots are drawn at the pivot, as before
            Vector2 v = _aim.normalized * (player.jumpForce * _power);
            var g = new Vector2(0f, -player.gravity);
            bool danger = false, hitWall = false, hopped = false;
            int shown = 0, hopDot = -1; // first dot after the wall hop
            Vector2 hopAt = default;
            bool aimedDown = _bounce != null && _bounce.AimedDown(v);
            Vector2 jumpFrom = p;
            // As WallBounce does it: aimed down while standing = slide to the floor's edge first, then fall.
            bool sliding = v.y < -0.01f && _bounce != null && _body != null && player.IsGrounded && _bounce.FloorUnder(p, bodySize);
            bool slideFailed = false;
            float slideFrom = p.x, t = 0f, nextDot = dotEvery;

            void Dot(Vector2 at)
            {
                t += dt;
                if (t < nextDot || shown >= maxDots) return;
                nextDot += dotEvery;
                _dots[shown].transform.position = at + toPivot;
                _dots[shown].gameObject.SetActive(true);
                shown++;
            }

            for (int i = 0; i < steps && shown < maxDots; i++)
            {
                if (sliding)
                {
                    // Flat along the floor, no gravity (he's standing), with the jump's speed kept for the fall.
                    Vector2 along = p + new Vector2(v.x * dt, 0f);
                    if (FirstHit(p, along, false).collider != null || Mathf.Abs(along.x - slideFrom) > _bounce.ledgeSlide)
                    {
                        slideFailed = true; // a wall, or the floor goes on: the jump just stops (blocked)
                        break;
                    }
                    p = along;
                    sliding = _bounce.FloorUnder(p, bodySize);
                    Dot(p);
                    continue;
                }
                v += g * dt;
                // Clipping a stone corner by a pixel or two: slip past it, as WallBounce does before each physics step.
                // (Not while his feet are on the floor, like WallBounce.)
                if (_bounce != null)
                {
                    var slip = _bounce.CornerSlip(p, bodySize, v, dt);
                    if (slip != Vector2.zero && !_bounce.FloorUnder(p, bodySize)) p += slip;
                }
                Vector2 next = p + v * dt;
                var hit = FirstHit(p, next, v.y > 0f);
                if (hit.collider != null)
                {
                    if (hit.collider.isTrigger) { danger = true; break; } // spikes
                    // Vines: the arc ends where he'd grab them.
                    if (Mathf.Abs(hit.normal.x) > 0.7f && Levels.Vine.Overlaps(new Rect(hit.point - hit.normal * 0.1f - Vector2.one * 0.05f, Vector2.one * 0.1f)))
                    {
                        hitWall = true;
                        break;
                    }
                    if (Mathf.Abs(hit.normal.x) > 0.7f && _bounce != null)
                    {
                        // Show what happens at the wall, as WallBounce will do it: one hop off the first wall of the
                        // jump (any angle, rising or falling). The next wall: the arc ends there.
                        hitWall = true;
                        p = hit.centroid + hit.normal * 0.01f;
                        if (!_bounce.hop) v = new Vector2(-v.x * _bounce.bounce, v.y);
                        else if (!hopped && Mathf.Abs(v.x) > _bounce.minHopSpeed && _bounce.InHopRange(jumpFrom, p))
                        {
                            hopped = true;
                            hopAt = p;
                            hopDot = shown;
                            v = _bounce.HopVelocity(v, hit.normal.x, aimedDown);
                        }
                        else break;
                        Dot(p);
                        continue;
                    }
                    if (hit.normal.y < -0.7f)
                    {
                        p = hit.centroid + hit.normal * 0.01f; // head hits a ceiling: stops rising
                        v.y = 0f;
                        Dot(p);
                        continue;
                    }
                    break; // lands
                }
                p = next;
                Dot(p);
            }

            // Blocked only when aiming down into the floor right away. Into a wall is fine: you jump at it / hop off it.
            bool blocked = slideFailed || (shown == 0 && !hitWall && _aim.y < 0f);
            if (slideFailed) danger = true;
            if (shown == 0)
            {
                // Straight line from the knight the way you aim, through the wall (the dots draw on top).
                Vector2 dir = _aim.normalized, from = BodyCentre();
                shown = Mathf.Min(blockedDots, maxDots);
                for (int i = 0; i < shown; i++)
                {
                    _dots[i].transform.position = from + dir * (0.6f + blockedSpacing * i);
                    _dots[i].gameObject.SetActive(true);
                }
                if (blocked) danger = true;
            }

            for (int i = 0; i < maxDots; i++)
            {
                if (i >= shown) { _dots[i].gameObject.SetActive(false); continue; }
                bool afterHop = hopDot >= 0 && i >= hopDot;
                var c = danger ? dangerColor : !canJump ? emptyColor : afterHop ? hopColor : arcColor;
                c.a *= Mathf.Lerp(1f, 0.35f, shown > 1 ? i / (float)(shown - 1) : 0f);
                _dots[i].color = c;
            }

            // Where he'll hop off the wall: a solid square at his centre at that moment, shown for the whole aim.
            bool showHop = hopped && !blocked;
            _hopMarker.gameObject.SetActive(showHop);
            if (showHop)
            {
                _hopMarker.transform.position = hopAt;
                _hopMarker.color = danger ? dangerColor : canJump ? hopColor : emptyColor;
            }
            return !blocked;
        }

        /// <summary>
        /// First thing the player's whole body would hit moving from a to b (not just its centre, so a shown
        /// landing is a real landing). One-way ledges only count when landing on top of them.
        /// </summary>
        private RaycastHit2D FirstHit(Vector2 a, Vector2 b, bool rising)
        {
            if (_body == null) _body = player.GetComponent<Collider2D>();
            // The body less a hair (0.02 a side), so the floor and walls it rests against don't count as hits. It used to be
            // 10% shorter, which let the arc pass under ledge corners his head really hits.
            var size = BodySize - Vector2.one * 0.04f;
            var delta = b - a;
            int n = BoxSweep.Cast(a, size, delta, _hits, delta.magnitude, arcMask); // not BoxCast: it misses the stone
            RaycastHit2D best = default;
            for (int i = 0; i < n; i++)
            {
                var h = _hits[i];
                if (h.collider.attachedRigidbody != null && h.collider.attachedRigidbody.gameObject == player.gameObject) continue;
                // A surface you're moving away from (e.g. the wall you just hopped off, touching at the start) isn't a hit.
                if (Vector2.Dot(delta, h.normal) >= 0f) continue;
                if (h.collider.GetComponent<PlatformEffector2D>() != null && (rising || h.distance <= 0f || h.normal.y < 0.5f))
                    continue;
                if (best.collider == null || h.distance < best.distance) best = h;
            }
            return best;
        }

        private Collider2D _body;
        private WallBounce _bounce;
        private Vector2 BodySize => _body != null ? (Vector2)_body.bounds.size : new Vector2(1.4f, 1.8f);

        private void HideDots()
        {
            foreach (var d in _dots) d.gameObject.SetActive(false);
            if (_hopMarker != null) _hopMarker.gameObject.SetActive(false);
        }
    }
}
