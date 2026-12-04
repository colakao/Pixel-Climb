using Player;
using UnityEngine;

namespace Levels
{
    /// <summary>
    /// Walks side to side; turns at walls, ledge edges and spikes.
    /// Touching it on the ground costs a life (you stay where you are). Touching it in the air (flying at it, landing on it) is an attack:
    /// it loses 1 hp. If that kills it, the knight bounces up a little; if it survives, he is knocked back
    /// (no life lost: dying should be your mistake, not forced by the level). The sword (dive) always hits safely.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class Enemy : MonoBehaviour, IAttackable
    {
        public float speed = 2f;
        [Tooltip("Bat: flies side to side in a wave instead of walking")]
        public bool flying;
        [Tooltip("Shooter: stands still and fires at the knight")]
        public bool shooter;
        [Tooltip("Spiky: flying into it hurts you; only the sword works")]
        public bool spiky;
        public float shootEvery = 2.6f, shootRange = 13f, shotSpeed = 10f;
        [Tooltip("Slime: now and then stops, puffs up and lobs a glob of spit at the knight")]
        public bool spits;
        public float spitEvery = 3f, spitRange = 10f, spitWindup = 1.2f; // windup = the warning before it spits
        [Tooltip("Slime: get this far away (or out of sight) while it puffs up and it gives up")]
        public float loseRange = 13f;
        [Tooltip("Share of the jump the knight bounces up after killing it in the air")]
        public float stompBounce = 0.3f;
        public int hp = 1;
        public Sprite[] frames;
        [Tooltip("White silhouettes of the frames, shown for a moment when hit")]
        public Sprite[] hitFrames;
        public float frameTime = 0.25f;
        [Tooltip("Freeze frame on a hit / on a kill, seconds")]
        public float hitStop = 0.06f, killStop = 0.09f;
        [Tooltip("How long it shows white after a hit (game time, after the freeze)")]
        public float flashTime = 0.1f;
        [Tooltip("Health pills over its head: full and empty. Null = placeholder pills")]
        public Sprite pillFull, pillEmpty;
        [Tooltip("Art pixels two stacked pills overlap (0 = touching, -1 = 1 px gap)")]
        public int pillOverlap = 0;

        public bool Alive => !_dying && gameObject.activeInHierarchy;

        private SpriteRenderer[] _pills;
        private int _maxHp;

        private Rigidbody2D _rb;
        private SpriteRenderer _sr;
        private BoxCollider2D _box;
        private int _dir = 1;
        private int _floorMask;
        private float _hurtUntil; // can't be hit twice by the same attack
        private float _flashUntil;
        private bool _dying;      // killed: shows white for flashTime, then disappears
        private Color _tint = Color.white;
        private float _baseY, _nextShot, _windupUntil = -1f;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _sr = GetComponent<SpriteRenderer>();
            _box = GetComponent<BoxCollider2D>();
            _floorMask = LayerMask.GetMask("Floor");
        }

        private void Start()
        {
            if (_sr != null) _tint = _sr.color;
            _baseY = _rb.position.y;
            _nextShot = Time.time + 1f + Random.value;
            _maxHp = Mathf.Max(1, hp);
            BuildPills();
        }

        /// <summary>One pill per hp, stacked upward over its head like lego, overlapping by pillOverlap art pixels.</summary>
        private void BuildPills()
        {
            if (pillFull == null) pillFull = PlaceholderPill(true);
            if (pillEmpty == null) pillEmpty = PlaceholderPill(false);
            var holder = new GameObject("HP");
            holder.transform.SetParent(transform, false);
            var s = transform.localScale;
            holder.transform.localScale = new Vector3(1f / s.x, 1f / s.y, 1f); // same pill size on big slimes
            float top = _box.offset.y + _box.size.y / 2f; // local, before scale
            holder.transform.localPosition = new Vector3(0f, top + 0.35f / s.y, 0f);
            float ppu = pillFull.pixelsPerUnit;
            float step = (pillFull.rect.height - pillOverlap) / ppu;
            _pills = new SpriteRenderer[_maxHp];
            for (int i = 0; i < _maxHp; i++)
            {
                var p = new GameObject($"Pill {i + 1}").AddComponent<SpriteRenderer>();
                p.transform.SetParent(holder.transform, false);
                p.transform.localPosition = new Vector3(0f, i * step, 0f);
                p.sortingOrder = 9 + i;
                _pills[i] = p;
            }
            UpdatePills();
        }

        private void UpdatePills()
        {
            if (_pills == null) return;
            for (int i = 0; i < _pills.Length; i++) _pills[i].sprite = i < hp ? pillFull : pillEmpty;
        }

        private static Sprite _phFull, _phEmpty;

        /// <summary>4x3 px rounded pill until the real art exists.</summary>
        private static Sprite PlaceholderPill(bool full)
        {
            if (full && _phFull != null) return _phFull;
            if (!full && _phEmpty != null) return _phEmpty;
            var tex = new Texture2D(4, 3) { filterMode = FilterMode.Point };
            var clear = new Color(0, 0, 0, 0);
            Color body = full ? new Color32(232, 76, 92, 255) : new Color32(60, 40, 56, 255);
            Color shine = full ? new Color32(255, 170, 170, 255) : new Color32(90, 64, 84, 255);
            for (int y = 0; y < 3; y++)
            for (int x = 0; x < 4; x++)
            {
                bool corner = (x == 0 || x == 3) && (y == 0 || y == 2);
                tex.SetPixel(x, y, corner ? clear : (y == 2 && x == 1 ? shine : body));
            }
            tex.Apply();
            var sp = Sprite.Create(tex, new Rect(0, 0, 4, 3), new Vector2(0.5f, 0f), 8f);
            if (full) _phFull = sp; else _phEmpty = sp;
            return sp;
        }

        private void FixedUpdate()
        {
            if (_dying) return;
            if (shooter) return; // stands still
            if (Time.time < _windupUntil) return; // puffing up to spit
            Vector2 pos = _rb.position;
            if (flying)
            {
                var fb = _box.bounds;
                foreach (var h in Physics2D.RaycastAll(new Vector2(pos.x, fb.center.y), Vector2.right * _dir, fb.extents.x + 0.2f, _floorMask))
                    if (!h.collider.usedByEffector && !h.collider.isTrigger) { _dir = -_dir; break; }
                float y = _baseY + Mathf.Sin(Time.time * 2.2f + pos.x) * 1.2f;
                _rb.MovePosition(new Vector2(pos.x + _dir * speed * Time.fixedDeltaTime, y));
                return;
            }
            var b = _box.bounds;
            float half = b.extents.x, midY = b.center.y;
            var front = new Vector2(pos.x + _dir * (half + 0.1f), midY);
            bool wall = Physics2D.Raycast(new Vector2(pos.x, midY), Vector2.right * _dir, half + 0.15f, _floorMask);
            bool ground = Physics2D.Raycast(front, Vector2.down, b.extents.y + 0.4f, _floorMask);
            bool spikes = false;
            foreach (var c in Physics2D.OverlapPointAll(new Vector2(front.x, b.min.y + 0.2f)))
                if (c.GetComponent<LevelHazard>() != null) spikes = true;
            if (wall || !ground || spikes) _dir = -_dir;

            _rb.MovePosition(pos + Vector2.right * (_dir * speed * Time.fixedDeltaTime));
        }

        private void Update()
        {
            if (_dying && Time.time >= _flashUntil)
            {
                Debris.Burst(_sr != null ? (Vector2)_sr.bounds.center : (Vector2)transform.position,
                    _tint == Color.white ? new Color32(214, 64, 80, 255) : _tint * new Color(0.85f, 0.4f, 0.5f));
                gameObject.SetActive(false);
                return;
            }
            if (_sr == null) return;
            bool flash = Time.time < _flashUntil;
            var set = flash && hitFrames != null && hitFrames.Length > 0 ? hitFrames : frames;
            if (set != null && set.Length > 0) _sr.sprite = set[(int)(Time.time / frameTime) % set.Length];
            _sr.flipX = _dir < 0;
            if (shooter) Shoot();
            if (spits) Spit();
            _sr.color = flash ? Color.white : _tint;
        }

        private void Spit()
        {
            var p = PlayerController.Instance;
            if (p == null || _dying) return;
            if (_windupUntil > 0f)
            {
                float left = _windupUntil - Time.time;
                if (left > 0f)
                {
                    if (!CanSee(p.transform.position, loseRange)) // got away: lose aggro
                    {
                        _sr.transform.localScale = _baseScale;
                        _windupUntil = -1f;
                        _nextShot = Time.time + 1f;
                        return;
                    }
                    float s = 1f + 0.25f * Mathf.Sin((spitWindup - left) / spitWindup * Mathf.PI); // puff up
                    _sr.transform.localScale = new Vector3(_baseScale.x * s, _baseScale.y / s, 1f);
                    return;
                }
                _sr.transform.localScale = _baseScale;
                _windupUntil = -1f;
                Vector2 from = (Vector2)_box.bounds.center + Vector2.up * 0.4f, to = p.transform.position;
                float t = Mathf.Clamp(Mathf.Abs(to.x - from.x) / 9f, 0.45f, 1.1f), g = 25f;
                var v = new Vector2((to.x - from.x) / t, (to.y - from.y) / t + 0.5f * g * t);
                Projectile.Lob(from, v, g, new Color(0.9f, 0.35f, 0.4f), transform.parent);
                _nextShot = Time.time + spitEvery + Random.value;
                return;
            }
            if (Time.time < _nextShot) return;
            Vector2 a = _box.bounds.center, b = p.transform.position;
            if (!CanSee(b, spitRange)) return;
            _dir = b.x > a.x ? 1 : -1; // turn to him
            _baseScale = _sr.transform.localScale;
            _windupUntil = Time.time + spitWindup;
        }

        private Vector3 _baseScale = Vector3.one;

        /// <summary>The knight is within range and no stone is in between.</summary>
        private bool CanSee(Vector2 target, float range)
        {
            Vector2 a = _box.bounds.center;
            if (Vector2.Distance(a, target) > range) return false;
            foreach (var h in Physics2D.LinecastAll(a, target, _floorMask))
                if (!h.collider.usedByEffector && !h.collider.isTrigger) return false;
            return true;
        }

        private void Shoot()
        {
            var p = PlayerController.Instance;
            if (p == null || _dying) return;
            Vector2 from = _box.bounds.center, to = p.transform.position;
            _sr.flipX = to.x > from.x; // face him
            if (Time.time < _nextShot) return;
            if (Vector2.Distance(from, to) > shootRange) return;
            foreach (var h in Physics2D.LinecastAll(from, to, _floorMask))
                if (!h.collider.usedByEffector && !h.collider.isTrigger) return; // stone in the way
            _nextShot = Time.time + shootEvery;
            Projectile.Fire(from, (to - from).normalized * shotSpeed, false, transform.parent);
        }

        /// <summary>Takes 1 hp (sword or air contact). Returns true if it died.</summary>
        public bool Damage()
        {
            if (_dying || Time.time < _hurtUntil) return hp <= 0;
            hp--;
            _hurtUntil = Time.time + 0.3f;
            _flashUntil = Time.time + flashTime;
            UpdatePills();
            if (hp <= 0)
            {
                _dying = true;
                _box.enabled = false; // can't touch or be hit while it flashes out
                if (_pills != null) foreach (var p in _pills) p.enabled = false;
            }
            HitStop.Freeze(hp <= 0 ? killStop : hitStop);
            if (_sr != null) Update(); // show the white frame during the freeze
            return hp <= 0;
        }

        public void TakeHit() => Damage();

        private void OnTriggerEnter2D(Collider2D other)
        {
            var player = other.GetComponent<PlayerController>();
            if (player == null) return;
            var sword = player.GetComponent<KnightAttack>();
            if (sword != null && sword.TryPlungeHit(this)) return; // plunged into it sword first
            if (Time.time < _hurtUntil) return;                 // just hit: no trade on the same touch

            if (spiky) { LevelHazard.Hit(false); return; }      // spikes: only the sword works

            if (!player.IsGrounded && !player.Clinging) // hanging on a vine counts as standing: touching hurts
            {
                // Flying into it is an attack.
                var v = player._rb.linearVelocity;
                if (Damage())
                {
                    player._rb.linearVelocity = new Vector2(v.x, Mathf.Max(v.y, player.jumpForce * stompBounce));
                }
                else
                {
                    // It survived: knocked back, away from it and a little up. No life lost.
                    float away = Mathf.Sign(player.transform.position.x - transform.position.x);
                    if (away == 0f) away = -Mathf.Sign(v.x);
                    player._rb.linearVelocity = new Vector2(away * player.jumpForce * 0.3f, player.jumpForce * 0.4f);
                }
                return;
            }
            LevelHazard.Hit(false); // touched on the ground: lose a life, but no trip back to the checkpoint
        }
    }
}
