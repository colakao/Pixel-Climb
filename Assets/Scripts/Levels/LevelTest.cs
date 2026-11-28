using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Player;
using UnityEngine;
using UnityEngine.Networking;

namespace Levels
{
    /// <summary>
    /// Level test scene: downloads levels and layer sets from the level server and lets you play them.
    /// - Stages ("Castle (random)"): 4-6 rooms from a layer set, stacked at random. New = another random stage.
    ///   Fixed camera per room (like Binding of Isaac): it shows the whole room the knight is in and slides
    ///   to the next room when he goes through the exit. Outside the rooms is dark.
    /// - Levels: fixed level files.
    /// Reload pulls the latest upload, no new APK needed. Falls back to the copies in Resources when offline.
    /// Upload with LevelServer/upload_levels.cmd (or Pixel Climb > Upload Levels).
    /// </summary>
    public class LevelTest : MonoBehaviour
    {
        public string serverUrl = "https://pixelclimb-levels.web.app";
        public LevelTiles tiles;
        public PlayerController player;
        public Camera cam;
        [Tooltip("Tiles visible across the screen when the level file has no viewTiles")]
        public float defaultTilesWide = 23.4f;

        private const float RefWidth = 720f; // UI is laid out for a 720 px wide screen and scaled
        private const float BarHeight = 150f;

        private struct Entry
        {
            public string name;
            public bool stage;
            public bool cells; // cell-grid level (CellLevelGen)
            public string Label => cells ? $"{name} (cells)" : stage ? $"{name} (random)" : name;
            public string Folder => cells ? "cells" : stage ? "layers" : "levels";
            public string ResFolder => cells ? "Cells" : stage ? "Layers" : "Levels";
        }

        private readonly List<Entry> _entries = new List<Entry>();
        private int _index;
        private int _seed = 1;
        private LevelGrid _grid;
        private LevelMaps _maps;
        private Vector3 _start;
        private float _goalY = float.MaxValue;
        private bool _cleared;
        private string _status = "Loading...";
        private string _flash;          // short message (checkpoint, out of lives)
        private float _flashUntil;
        private int _deaths;
        private int _lives, _maxLives = 3;
        private Vector3 _checkpoint;    // where the knight respawns
        private float _safeUntil;       // brief invulnerability after respawning or an enemy hit
        private bool _blinking;
        private bool _busy;
        private float _defaultJump, _defaultGravity, _defaultBounce;
        private Color _defaultBackground;
        private Rect _room;             // room the camera shows (stages)
        private int _checkpointRoom;    // stages: every room is a checkpoint (its entry), once you land in it
        private int _boostedRoom = -1;  // room whose exit already gave the boost on this jump
        [Tooltip("Cells above the next room's entry ledge the exit boost carries the knight's feet")]
        public float exitBoostClearance = 1f;
        [Tooltip("Seconds the knight blinks and can't be hurt after an enemy hits him (he stays where he is)")]
        public float hurtSafeTime = 1.2f;
        private Vector3 _camBase;       // camera position without the shake
        private float _shakeUntil, _shakeTime, _shakeAmp;
        [Tooltip("Camera shake on a jump, in tiles: at the weakest and at a full-power jump")]
        public float shakeWeak = 0.08f, shakeStrong = 0.44f; // cells (8 px art each)
        private static readonly Color RoomDark = new Color32(18, 15, 24, 255);

        private float UiScale => Screen.width / RefWidth;
        private bool OnStage => _entries.Count > 0 && _entries[_index].stage;

        private IEnumerator Start()
        {
            Application.targetFrameRate = 60;
            _defaultJump = player.jumpForce;
            _defaultGravity = player.gravity;
            var wb = player.GetComponent<WallBounce>();
            _defaultBounce = wb != null ? wb.bounce : 0f;
            _defaultBackground = cam.backgroundColor;
            player.Jumped += OnJumped;
            var attack = player.GetComponent<KnightAttack>();
            if (attack != null) attack.PlungeLanded += OnPlungeLanded;
            Boomerang.InPlay = p => !HasRooms || _room.Contains(p); // the sword only goes after enemies in this room
            Gate.Opened += OnGateOpened;
            Gate.Started += OnFightStarted;
            Pickup.Collected += OnPickup;
            _maps = LevelMaps.Create(transform);
            LevelHazard.PlayerHit += OnPlayerHit;
            Checkpoint.Reached += OnCheckpoint;
            PlayerInput.IgnoreScreenPoint = p => p.y > Screen.height - BarHeight * UiScale;
            _seed = Random.Range(1, 100000);

            yield return FetchList();
            yield return Load();
        }

        private void OnDestroy()
        {
            LevelHazard.PlayerHit -= OnPlayerHit;
            Checkpoint.Reached -= OnCheckpoint;
            Gate.Opened -= OnGateOpened;
            Gate.Started -= OnFightStarted;
            Pickup.Collected -= OnPickup;
            if (player != null) player.Jumped -= OnJumped;
            if (player != null && player.TryGetComponent<KnightAttack>(out var attack)) attack.PlungeLanded -= OnPlungeLanded;
            Boomerang.InPlay = null;
            PlayerInput.IgnoreScreenPoint = null;
        }

        /// <summary>
        /// Lose a life. Spikes and falling out (sendBack) put you back at the last checkpoint; enemies and their
        /// shots don't: you stay where you are and blink, safe, for a moment. Out of lives: start over.
        /// </summary>
        private void OnPlayerHit() => OnPlayerHit(true);

        private void OnPlayerHit(bool sendBack)
        {
            if (_cleared || Time.time < _safeUntil) return;
            var buffs = player.GetComponent<PlayerBuffs>();
            if (buffs != null && buffs.Shield)
            {
                // The shield takes the hit: pop up out of danger, a moment of safety, no life lost.
                buffs.Shield = false;
                _safeUntil = Time.time + 1f;
                player._rb.linearVelocity = new Vector2(player._rb.linearVelocity.x * 0.3f, 20f);
                Flash("Shield broke!");
                return;
            }
            _deaths++;
            _lives--;
            if (_lives <= 0)
            {
                Flash("Out of lives: back to the start");
                StartRun();
                return;
            }
            Flash(_lives == 1 ? "Last life!" : $"{_lives} lives left");
            if (sendBack) Respawn();
            else _safeUntil = Time.time + hurtSafeTime;
        }

        /// <summary>Blink the knight while he can't be hurt (after a hit or a respawn).</summary>
        private void BlinkWhileSafe()
        {
            bool safe = Time.time < _safeUntil;
            if (!safe && !_blinking) return;
            _blinking = safe;
            float a = safe && Mathf.Repeat(Time.time, 0.12f) < 0.06f ? 0.25f : 1f;
            foreach (var sr in player.GetComponentsInChildren<SpriteRenderer>())
            {
                var c = sr.color;
                if (c.a > 0.9f || c.a < 0.3f) sr.color = new Color(c.r, c.g, c.b, a); // leave see-through extras alone
            }
        }

        private void OnCheckpoint(Checkpoint cp)
        {
            foreach (var other in _maps.Props.GetComponentsInChildren<Checkpoint>()) other.Activate(false);
            cp.Activate(true);
            _checkpoint = cp.RespawnPoint;
            Flash("Checkpoint!");
        }

        private void OnGateOpened() => Flash("Room cleared!");

        private void OnFightStarted() => Flash("Fight!");

        private PlayerBuffs Buffs => player.GetComponent<PlayerBuffs>() ?? player.gameObject.AddComponent<PlayerBuffs>();

        private void OnPickup(Pickup.Kind kind)
        {
            switch (kind)
            {
                case Pickup.Kind.Heart:
                    _lives++;
                    Flash("+1 life");
                    break;
                case Pickup.Kind.Shield:
                    Buffs.Shield = true;
                    Flash("Shield!");
                    break;
                case Pickup.Kind.LongSword:
                    Buffs.swordBonus = 4f;
                    ApplySwordRange();
                    Flash("Long sword!");
                    break;
            }
        }

        private void ApplySwordRange()
        {
            var boomerang = player.GetComponent<Boomerang>();
            if (boomerang == null || _grid == null) return;
            float baseRange = _grid.Data.swordRange > 0 ? _grid.Data.swordRange : 6f;
            boomerang.range = baseRange + (player.GetComponent<PlayerBuffs>()?.swordBonus ?? 0f);
        }

        /// <summary>Stronger jump, stronger and longer shake.</summary>
        private void OnPlungeLanded(Vector2 feet)
        {
            _shakeAmp = shakeStrong;
            _shakeTime = 0.18f;
            _shakeUntil = Time.time + _shakeTime;
        }

        private void OnJumped(float power)
        {
            _shakeAmp = Mathf.Lerp(shakeWeak, shakeStrong, power * power);
            _shakeTime = Mathf.Lerp(0.08f, 0.2f, power);
            _shakeUntil = Time.time + _shakeTime;
        }

        private void Flash(string message)
        {
            _flash = message;
            _flashUntil = Time.time + 1.5f;
        }

        /// <summary>Fresh run: rebuild the level (enemies back, flags off), full lives, at the start.</summary>
        private void StartRun()
        {
            _maps.Clear();
            _start = LevelLayout.Build(_grid, tiles, _maps);
            _checkpoint = _start;
            _checkpointRoom = 0;
            _maxLives = _grid.Data.lives > 0 ? _grid.Data.lives : 3;
            _lives = _maxLives;
            _cleared = false;
            Respawn();
        }

        private void Respawn()
        {
            var body = player.GetComponent<Collider2D>();
            float half = body != null ? body.bounds.extents.y : 0.5f;
            player.Respawn(_checkpoint + Vector3.up * (half + 0.02f));
            _safeUntil = Time.time + 1f;
            player.GetComponent<Boomerang>()?.Recall(); // the sword is back in his hand at once
            player.GetComponent<PlayerBuffs>()?.Clear(); // temporary items end when you lose a life
            ApplySwordRange();
            _boostedRoom = -1;
        }

        private static string NoCache(string url) => $"{url}?t={System.DateTime.UtcNow.Ticks}";

        private IEnumerator Download(string path, System.Action<string, string> done)
        {
            using (var req = UnityWebRequest.Get(NoCache($"{serverUrl}/{path}")))
            {
                req.timeout = 8;
                yield return req.SendWebRequest();
                done(req.result == UnityWebRequest.Result.Success ? req.downloadHandler.text : null, req.error);
            }
        }

        private IEnumerator FetchList()
        {
            string json = null;
            yield return Download("levels/index.json", (text, _) => json = text);
            var list = json != null ? JsonUtility.FromJson<LevelList>(json) : null;
            string current = _entries.Count > 0 ? _entries[_index].Label : null;
            _entries.Clear();
            if (list != null)
            {
                foreach (var s in list.cells ?? new string[0]) _entries.Add(new Entry { name = s, stage = true, cells = true });
                foreach (var s in list.stages ?? new string[0]) _entries.Add(new Entry { name = s, stage = true });
                foreach (var l in list.levels ?? new string[0]) _entries.Add(new Entry { name = l });
            }
            if (_entries.Count == 0) // offline: what's built into the APK
            {
                foreach (var a in Resources.LoadAll<TextAsset>("Cells").OrderBy(a => a.name))
                    _entries.Add(new Entry { name = a.name, stage = true, cells = true });
                foreach (var a in Resources.LoadAll<TextAsset>("Layers").OrderBy(a => a.name))
                    _entries.Add(new Entry { name = a.name, stage = true });
                foreach (var a in Resources.LoadAll<TextAsset>("Levels").OrderBy(a => a.name))
                    _entries.Add(new Entry { name = a.name });
            }
            _index = Mathf.Max(0, _entries.FindIndex(e => e.Label == current));
        }

        private IEnumerator Load()
        {
            if (_entries.Count == 0) { _status = "No levels found"; yield break; }
            _busy = true;
            var entry = _entries[_index];
            string folder = entry.Folder;
            string json = null, error = null, source;
            yield return Download($"{folder}/{entry.name}.json", (text, err) => { json = text; error = err; });
            if (json != null)
            {
                source = $"server {System.DateTime.Now:HH:mm:ss}";
            }
            else
            {
                json = Resources.Load<TextAsset>($"{entry.ResFolder}/{entry.name}")?.text;
                source = $"built-in copy ({error})";
            }

            try
            {
                if (json == null) throw new System.Exception("not on the server or in the build");
                string what = entry.name;
                if (entry.cells)
                {
                    var set = JsonUtility.FromJson<CellSet>(json);
                    if (set?.cells == null || set.cells.Length == 0) throw new System.Exception("no cells");
                    var data = CellLevelGen.Generate(set, _seed, out var info);
                    _grid = new LevelGrid(data);
                    _goalY = data.rows.Length - 3f; // through the top exit
                    what = $"{entry.name} seed {_seed}, {info}";
                }
                else if (entry.stage)
                {
                    var set = JsonUtility.FromJson<LayerSet>(json);
                    if (set?.layers == null || set.layers.Length == 0) throw new System.Exception("no layers");
                    var data = StageGenerator.Generate(set, _seed, out var names);
                    _grid = new LevelGrid(data);
                    _goalY = data.rows.Length - 3f; // through the last room's exit
                    what = $"{entry.name} seed {_seed}, {names.Length} layers";
                }
                else
                {
                    _grid = new LevelGrid(json);
                    _goalY = float.MaxValue;
                }
                player.jumpForce = _grid.Data.jumpForce > 0 ? _grid.Data.jumpForce : _defaultJump;
                player.gravity = _grid.Data.gravity > 0 ? _grid.Data.gravity : _defaultGravity;
                var aim = player.GetComponent<AimJumpInput>();
                if (aim != null)
                {
                    aim.landingGrace = _grid.Data.landingGrace > 0 ? _grid.Data.landingGrace : 0.06f;
                    aim.minPower = _grid.Data.minPower > 0 ? _grid.Data.minPower : 0.4f;
                    aim.airJumps = _grid.Data.airJumps >= 0 ? _grid.Data.airJumps : 1;
                    aim.aimSlowMo = _grid.Data.aimSlowMo > 0 ? _grid.Data.aimSlowMo : 0.3f;
                }
                var sword = player.GetComponent<KnightAttack>();
                if (sword != null)
                {
                    sword.diveSpeed = _grid.Data.diveSpeed > 0 ? _grid.Data.diveSpeed : 32f;
                    sword.hitBounce = _grid.Data.stompBounce > 0 ? _grid.Data.stompBounce : 0.3f;
                }
                var boomerang = player.GetComponent<Boomerang>();
                if (boomerang != null) boomerang.range = _grid.Data.swordRange > 0 ? _grid.Data.swordRange : 6f;
                var bounce = player.GetComponent<WallBounce>();
                if (bounce != null) bounce.bounce = _grid.Data.wallBounce > 0 ? _grid.Data.wallBounce : _defaultBounce;
                cam.backgroundColor = HasRooms ? RoomDark : _defaultBackground;
                _deaths = 0;
                StartRun();
                SnapCamera();
                _status = $"{what}  ·  {source}";
            }
            catch (System.Exception e)
            {
                _status = $"{entry.name}: {e.Message}";
            }
            _busy = false;
        }

        private void Update()
        {
            if (_grid == null) return;
            if (player.transform.position.y < -6f) OnPlayerHit();
            BlinkWhileSafe();
            if (HasRooms) ExitBoost();
            if (HasRooms && player.IsGrounded)
            {
                int room = RoomIndex(player.transform.position);
                if (room > _checkpointRoom)
                {
                    _checkpointRoom = room;
                    _checkpoint = RoomEntry(room);
                    Flash("Checkpoint");
                }
            }
            if (!_cleared && (player.IsGrounded || HasRooms) && player.transform.position.y > _goalY)
            {
                _cleared = true;
                Flash("Cleared!");
                _status = $"Cleared! {_deaths} deaths. Tap New for another stage.";
            }
        }

        private void LateUpdate()
        {
            if (_grid == null) return;
            UpdateRoom();
            FitCamera();
            var p = _camBase;
            // Real time: the camera keeps its speed while aiming slows the game down.
            float dt = Time.unscaledDeltaTime;
            float k = 1f - Mathf.Exp(-(HasRooms ? 9f : 6f) * dt);
            // Lean toward the jump being aimed, so you see where you'll land (may peek past the room).
            if (_aimInput == null) _aimInput = player.GetComponent<AimJumpInput>();
            float lookDist = _grid.Data.aimLook > 0f ? _grid.Data.aimLook : aimLook;
            Vector2 want = _aimInput != null ? _aimInput.AimLook * lookDist : Vector2.zero;
            _lean = Vector2.Lerp(_lean, want, 1f - Mathf.Exp(-(want == Vector2.zero ? 6f : 4f) * dt));
            float tx = TargetCameraX() + _lean.x, ty = TargetCameraY() + _lean.y;
            float halfW = cam.orthographicSize * cam.aspect, halfH = cam.orthographicSize;
            if (_grid.Width > 2f * halfW) tx = Mathf.Clamp(tx, halfW, _grid.Width - halfW);
            ty = Mathf.Clamp(ty, halfH, Mathf.Max(halfH, _grid.Height + 4f - halfH));
            p.x = Mathf.Lerp(p.x, tx, k);
            p.y = Mathf.Lerp(p.y, ty, k);
            _camBase = p;
            if (Time.time < _shakeUntil)
            {
                float fade = (_shakeUntil - Time.time) / _shakeTime;
                p += (Vector3)(Random.insideUnitCircle * (_shakeAmp * fade));
            }
            cam.transform.position = p;
        }

        // Zoom comes from the level / layer file ("viewTiles"), so it can be tuned from the server.
        private float VisibleWide => _grid.Data.viewTiles > 0f ? _grid.Data.viewTiles : defaultTilesWide;

        private bool HasRooms => _grid?.Data.layerRects != null && _grid.Data.layerRects.Length >= 4;

        // Share of the screen height the button bar covers; rooms are fitted into the space below it.
        private float BarShare => Mathf.Clamp(BarHeight * UiScale / Screen.height, 0f, 0.5f);

        /// <summary>The room the knight is in. Outside every room (past the last exit) the camera keeps the last one.</summary>
        private void UpdateRoom()
        {
            if (!HasRooms) return;
            var r = _grid.Data.layerRects;
            var p = player.transform.position;
            for (int i = 0; i + 3 < r.Length; i += 4)
                if (p.x >= r[i] && p.x < r[i] + r[i + 2] && p.y >= r[i + 1] && p.y < r[i + 1] + r[i + 3])
                    _room = new Rect(r[i], r[i + 1], r[i + 2], r[i + 3]);
        }

        /// <summary>
        /// Going up through a room's exit gives a push, so the knight always makes it onto the next room's entry
        /// ledge instead of falling back down. Once per jump.
        /// </summary>
        private void ExitBoost()
        {
            if (player.IsGrounded) { _boostedRoom = -1; return; }
            var rb = player._rb;
            if (rb.linearVelocity.y <= 0f) return;
            Vector2 p = player.transform.position;
            int room = RoomIndex(p);
            if (room < 0 || room == _boostedRoom) return;
            var r = _grid.Data.layerRects;
            float top = r[room * 4 + 1] + r[room * 4 + 3]; // the next room's entry ledge row
            var body = player.GetComponent<Collider2D>();
            float half = body != null ? body.bounds.extents.y : 0.9f;
            if (p.y + half < top - 2.5f) return;          // head not at the exit yet
            int cx = Mathf.FloorToInt(p.x), exitRow = (int)top - 1;
            if (_grid.At(cx, exitRow) == '#') return;     // under the ceiling, not the gap
            _boostedRoom = room;
            float target = top + 1f + exitBoostClearance + half; // centre height: feet above the ledge
            float rise = target - p.y;
            if (rise <= 0f) return;
            float need = Mathf.Sqrt(2f * player.gravity * rise);
            if (rb.linearVelocity.y < need)
                rb.linearVelocity = new Vector2(rb.linearVelocity.x * 0.5f, need);
        }

        private int RoomIndex(Vector2 p)
        {
            var r = _grid.Data.layerRects;
            for (int i = 0; i + 3 < r.Length; i += 4)
                if (p.x >= r[i] && p.x < r[i] + r[i + 2] && p.y >= r[i + 1] && p.y < r[i + 1] + r[i + 3])
                    return i / 4;
            return -1;
        }

        /// <summary>Middle of a room's entry ledge (its bottom row), where you respawn after dying in that room.</summary>
        private Vector3 RoomEntry(int room)
        {
            var e = _grid.Data.roomEntries;
            if (e != null && room * 2 + 1 < e.Length) return new Vector3(e[room * 2] + 0.5f, e[room * 2 + 1], 0f);
            var r = _grid.Data.layerRects;
            int x0 = r[room * 4], y0 = r[room * 4 + 1], w = r[room * 4 + 2];
            float sum = 0f;
            int n = 0;
            for (int x = x0; x < x0 + w; x++)
                if (_grid.At(x, y0) == '-') { sum += x + 0.5f; n++; }
            return n > 0 ? new Vector3(sum / n, y0 + 1f, 0f) : _checkpoint;
        }

        [Tooltip("Cells the camera leans toward the jump you're aiming (level files can override: aimLook)")]
        public float aimLook = 5f;
        private Vector2 _lean;
        private AimJumpInput _aimInput;

        [Tooltip("Stages: cells the camera looks above the knight (you climb, so show more of what's up)")]
        public float lookUp = 3f;

        private void FitCamera()
        {
            if (HasRooms && _grid.Data.viewTiles <= 0f) // no zoom set: whole room on screen, below the bar
                cam.orthographicSize = Mathf.Max(_room.height / (2f * (1f - BarShare)), _room.width / (2f * cam.aspect));
            else
                cam.orthographicSize = VisibleWide / (2f * cam.aspect);
        }

        // Stages: follows the knight but never shows past the walls of his room (centred if the room is smaller
        // than the view). Levels: always centred on the knight.
        private float TargetCameraX()
        {
            float x = player.transform.position.x;
            if (!HasRooms) return x;
            float half = cam.orthographicSize * cam.aspect;
            return _room.width <= 2f * half ? _room.center.x : Mathf.Clamp(x, _room.xMin + half, _room.xMax - half);
        }

        private float TargetCameraY()
        {
            if (!HasRooms) return player.transform.position.y;
            // The bar covers the top of the screen: fit the room into the part below it.
            float bar = cam.orthographicSize * BarShare, half = cam.orthographicSize - bar;
            float y = player.transform.position.y + lookUp;
            float centre = _room.height <= 2f * half ? _room.center.y : Mathf.Clamp(y, _room.yMin + half, _room.yMax - half);
            return centre + bar;
        }

        private void SnapCamera()
        {
            UpdateRoom();
            FitCamera();
            cam.transform.position = new Vector3(TargetCameraX(), TargetCameraY(), cam.transform.position.z);
            _camBase = cam.transform.position;
        }

        private void OnGUI()
        {
            float s = UiScale;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
            float w = RefWidth;

            var label = new GUIStyle(GUI.skin.label) { fontSize = 22, wordWrap = true };
            label.normal.textColor = Color.white;
            var button = new GUIStyle(GUI.skin.button) { fontSize = 28 };

            GUI.Box(new Rect(0, 0, w, BarHeight), GUIContent.none);
            GUI.enabled = !_busy;
            if (GUI.Button(new Rect(10, 10, 90, 80), "<", button) && _entries.Count > 0)
            {
                _index = (_index + _entries.Count - 1) % _entries.Count;
                StartCoroutine(Load());
            }
            if (GUI.Button(new Rect(108, 10, 200, 80), _busy ? "..." : "Reload", button))
                StartCoroutine(ReloadAll());
            if (GUI.Button(new Rect(316, 10, 90, 80), ">", button) && _entries.Count > 0)
            {
                _index = (_index + 1) % _entries.Count;
                StartCoroutine(Load());
            }
            GUI.enabled = !_busy && OnStage;
            if (GUI.Button(new Rect(414, 10, 140, 80), "New", button))
            {
                _seed = Random.Range(1, 100000);
                StartCoroutine(Load());
            }
            GUI.enabled = !_busy;
            if (GUI.Button(new Rect(562, 10, 148, 80), "Restart", button) && _grid != null)
            {
                _deaths = 0;
                StartRun();
            }
            GUI.enabled = true;
            GUI.Label(new Rect(12, 94, w - 24, 56), $"Lives {_lives}/{_maxLives}  ·  deaths {_deaths}  ·  {_status}", label);

            if (_flash != null && Time.time < _flashUntil)
            {
                var big = new GUIStyle(GUI.skin.label) { fontSize = 44, alignment = TextAnchor.MiddleCenter };
                big.normal.textColor = Color.white;
                GUI.Label(new Rect(0, BarHeight + 40, w, 80), _flash, big);
            }
        }

        private IEnumerator ReloadAll()
        {
            yield return FetchList();
            yield return Load(); // same seed: see your edits on the same stage
        }

        [System.Serializable]
        private class LevelList
        {
            public string[] levels;
            public string[] stages;
            public string[] cells;
        }
    }
}
