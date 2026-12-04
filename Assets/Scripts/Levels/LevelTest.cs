using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Player;
using UnityEngine;
using UnityEngine.Networking;

namespace Levels
{
    /// <summary>
    /// Level test scene: downloads levels from the level server and lets you play them.
    /// - Cell castles ("Castle_Cells (cells)"): a random castle built from 20x20 cell pieces (CellLevelGen). New = another one.
    ///   The camera is always centred on the knight; outside the rooms and the map is black.
    /// - Levels: fixed level files (the Level Painter's).
    /// The job: get the loot ('Q') and bring it out through the door you came in by ('S').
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
            public bool cells; // cell castle (CellLevelGen); otherwise a fixed level
            public string Label => cells ? $"{name} (cells)" : name;
            public string Folder => cells ? "cells" : "levels";
            public string ResFolder => cells ? "Cells" : "Levels";
        }

        private readonly List<Entry> _entries = new List<Entry>();
        private int _index;
        private int _seed = 1;
        private LevelGrid _grid;
        private LevelMaps _maps;
        private Vector3 _start;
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
        private Rect _room;             // room the knight is in (cell castles)
        private int _checkpointRoom;    // cell castles: every room is a checkpoint (its entry), once you land in it
        [Tooltip("Seconds the knight blinks and can't be hurt after an enemy hits him (he stays where he is)")]
        public float hurtSafeTime = 1.2f;
        private Vector3 _camBase;       // camera position without the shake
        private float _shakeUntil, _shakeTime, _shakeAmp;
        [Tooltip("Camera shake on a jump, in tiles: at the weakest and at a full-power jump")]
        public float shakeWeak = 0.08f, shakeStrong = 0.44f; // cells (8 px art each)


        // The job: get the loot ('Q'), then bring it out through the door ('S').
        [Tooltip("Hits the loot takes before it's ruined. Each hit while you carry it costs one instead of one of your lives")]
        public int lootCondition = 3;
        private bool _hasLoot;          // this level has loot: the job is to bring it out
        private float _runStart, _runTime = -1f; // job clock (game time); _runTime set when the job is done
        [Tooltip("Full pay for this many seconds per row of the level (up and back down), unless the level sets parTime")]
        public float secondsPerRow = 1.5f;
        [Tooltip("Past the par time, pay drains to this share (0-1) over another par time. Time alone never fails the job")]
        public float minPay = 0.3f;
        private float _par;

        private float JobTime => _runTime >= 0f ? _runTime : Time.time - _runStart;

        /// <summary>Share of the pay left (0-1): full until the par time, then down to minPay over another par time.</summary>
        private float PayShare(float t) => _par <= 0f ? 1f : Mathf.Lerp(1f, minPay, (t - _par) / _par);

        private float UiScale => Screen.width / RefWidth;
        private bool OnCells => _entries.Count > 0 && _entries[_index].cells;

        private IEnumerator Start()
        {
            Application.targetFrameRate = 60;
            _defaultJump = player.jumpForce;
            _defaultGravity = player.gravity;
            var wb = player.GetComponent<WallBounce>();
            _defaultBounce = wb != null ? wb.bounce : 0f;
            player.Jumped += OnJumped;
            var attack = player.GetComponent<KnightAttack>();
            if (attack != null) attack.PlungeLanded += OnPlungeLanded;
            Gate.Opened += OnGateOpened;
            Gate.Started += OnFightStarted;
            Pickup.Collected += OnPickup;
            Loot.PickedUp += OnLootPickedUp;
            _maps = LevelMaps.Create(transform);
            LevelHazard.PlayerHit += OnPlayerHit;
            Checkpoint.Reached += OnCheckpoint;
            AimJumpInput.IgnoreScreenPoint = p => p.y > Screen.height - BarHeight * UiScale;
            _seed = Random.Range(1, 100000);

            yield return FetchList();
#if UNITY_EDITOR
            SelectPaintedLevel();
#endif
            yield return Load();
        }

        private void OnDestroy()
        {
            LevelHazard.PlayerHit -= OnPlayerHit;
            Checkpoint.Reached -= OnCheckpoint;
            Gate.Opened -= OnGateOpened;
            Gate.Started -= OnFightStarted;
            Pickup.Collected -= OnPickup;
            Loot.PickedUp -= OnLootPickedUp;
            if (player != null) player.Jumped -= OnJumped;
            if (player != null && player.TryGetComponent<KnightAttack>(out var attack)) attack.PlungeLanded -= OnPlungeLanded;
            AimJumpInput.IgnoreScreenPoint = null;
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
            if (Loot.Carried != null) { HurtLoot(sendBack); return; }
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

        /// <summary>
        /// While you carry it, the loot takes the hits. sendBack (spikes, falling out) still puts you back at the last
        /// checkpoint; otherwise you stay put and blink. Ruined: the job failed, start over.
        /// </summary>
        private void HurtLoot(bool sendBack)
        {
            var l = Loot.Carried;
            l.condition--;
            Debris.Burst(l.transform.position + Vector3.up * 1.5f, new Color32(255, 90, 110, 255), 10);
            if (l.condition <= 0)
            {
                _deaths++;
                Flash("The loot is ruined!");
                StartRun();
                return;
            }
            Flash(l.condition == 1 ? "Loot: one more hit and it's ruined!" : $"Loot damaged: {Mathf.RoundToInt(100f * l.condition / lootCondition)}%");
            if (sendBack) Respawn();
            else _safeUntil = Time.time + hurtSafeTime;
        }

        /// <summary>Got it: the door opens, and checkpoints count again on the way out.</summary>
        private void OnLootPickedUp(Vector3 spot)
        {
            Loot.Carried.condition = lootCondition;
            _checkpoint = spot;
            foreach (var cp in _maps.Props.GetComponentsInChildren<Checkpoint>()) cp.Activate(false);
            if (Door.Current != null) Door.Current.SetOpen(true); // the way out
            Flash("Got it! Now get out");
        }

        private float Feet
        {
            get
            {
                var body = player.GetComponent<Collider2D>();
                return body != null ? body.bounds.min.y : player.transform.position.y;
            }
        }

        private static string Clock(float seconds) => $"{(int)(seconds / 60f)}:{(int)(seconds % 60f):00}";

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
            }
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
            Loot.ClearCarried();
            _maps.Clear();
            _start = LevelLayout.Build(_grid, tiles, _maps);
            _checkpoint = _start;
            _checkpointRoom = 0;
            _maxLives = _grid.Data.lives > 0 ? _grid.Data.lives : 3;
            _lives = _maxLives;
            _cleared = false;
            _hasLoot = _maps.Props.GetComponentInChildren<Loot>() != null;
            _runStart = Time.time;
            _runTime = -1f;
            _par = _grid.Data.parTime > 0f ? _grid.Data.parTime : Mathf.Round(_grid.Height * secondsPerRow / 5f) * 5f;
            Respawn();
        }

        private void Respawn()
        {
            var body = player.GetComponent<Collider2D>();
            float half = body != null ? body.bounds.extents.y : 0.5f;
            player.Respawn(_checkpoint + Vector3.up * (half + 0.02f));
            _safeUntil = Time.time + 1f;
            player.GetComponent<PlayerBuffs>()?.Clear(); // temporary items end when you lose a life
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
                foreach (var s in list.cells ?? new string[0]) _entries.Add(new Entry { name = s, cells = true });
                foreach (var l in list.levels ?? new string[0]) _entries.Add(new Entry { name = l });
            }
            if (_entries.Count == 0) // offline: what's built into the APK
            {
                foreach (var a in Resources.LoadAll<TextAsset>("Cells").OrderBy(a => a.name))
                    _entries.Add(new Entry { name = a.name, cells = true });
                foreach (var a in Resources.LoadAll<TextAsset>("Levels").OrderBy(a => a.name))
                    _entries.Add(new Entry { name = a.name });
            }
#if UNITY_EDITOR
            // The Level Painter's level is always in the list (it may not be on the server yet).
            string painted = UnityEditor.SessionState.GetString(PainterNameKey, "");
            if (painted != "" && !_entries.Any(e => !e.cells && e.name == painted)) _entries.Add(new Entry { name = painted });
#endif
            _index = Mathf.Max(0, _entries.FindIndex(e => e.Label == current));
        }

#if UNITY_EDITOR
        /// <summary>Set by the Level Painter's Play button: this level's JSON, played instead of the server's copy until
        /// play mode ends.</summary>
        public const string PainterNameKey = "PixelClimb.Painter.Name", PainterJsonKey = "PixelClimb.Painter.Json";

        private static string PainterJson(Entry entry)
        {
            if (entry.cells || entry.name != UnityEditor.SessionState.GetString(PainterNameKey, "")) return null;
            string json = UnityEditor.SessionState.GetString(PainterJsonKey, "");
            return json != "" ? json : null;
        }

        /// <summary>Opens on the painted level when play mode was started from the Level Painter.</summary>
        private void SelectPaintedLevel()
        {
            string painted = UnityEditor.SessionState.GetString(PainterNameKey, "");
            int i = _entries.FindIndex(e => !e.cells && e.name == painted);
            if (painted != "" && i >= 0) _index = i;
        }
#endif

        private IEnumerator Load()
        {
            if (_entries.Count == 0) { _status = "No levels found"; yield break; }
            _busy = true;
            var entry = _entries[_index];
            string folder = entry.Folder;
            string json = null, error = null, source;
#if UNITY_EDITOR
            json = PainterJson(entry);
#endif
            if (json != null) source = "Level Painter";
            else
            {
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
                    what = $"{entry.name} seed {_seed}, {info}";
                }
                else _grid = new LevelGrid(json);
                player.jumpForce = _grid.Data.jumpForce > 0 ? _grid.Data.jumpForce : _defaultJump;
                player.gravity = _grid.Data.gravity > 0 ? _grid.Data.gravity : _defaultGravity;
                var aim = player.GetComponent<AimJumpInput>();
                if (aim != null)
                {
                    aim.landingGrace = _grid.Data.landingGrace > 0 ? _grid.Data.landingGrace : 0.06f;
                    aim.minPower = _grid.Data.minPower > 0 ? _grid.Data.minPower : 0.4f;
                    aim.airJumps = _grid.Data.airJumps >= 0 ? _grid.Data.airJumps : 1;
                    aim.aimSlowMo = _grid.Data.aimSlowMo > 0 ? _grid.Data.aimSlowMo : 0.15f;
                }
                var bounce = player.GetComponent<WallBounce>();
                if (bounce != null)
                {
                    bounce.bounce = _grid.Data.wallBounce > 0 ? _grid.Data.wallBounce : _defaultBounce;
                    bounce.hopRange = _grid.Data.hopRange > 0 ? _grid.Data.hopRange : 10f;
                }
                cam.backgroundColor = Color.black; // no sky at the sides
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
            bool carrying = Loot.Carried != null;
            if (HasRooms && player.IsGrounded)
            {
                int room = RoomIndex(player.transform.position);
                if (!carrying && room > _checkpointRoom)
                {
                    _checkpointRoom = room;
                    _checkpoint = RoomEntry(room);
                    Flash("Checkpoint");
                }
                else if (carrying && room >= 0 && room < _checkpointRoom)
                {
                    // On the way down: where you first land in a lower room (a room's entry is at its bottom).
                    _checkpointRoom = room;
                    _checkpoint = new Vector3(player.transform.position.x, Feet, 0f);
                    Flash("Checkpoint");
                }
            }
            // Job done: out through the door with the loot.
            if (!_cleared && Loot.Carried != null && player.IsGrounded &&
                Mathf.Abs(player.transform.position.x - _start.x) < 2f && Mathf.Abs(Feet - _start.y) < 1f)
            {
                _cleared = true;
                _runTime = Time.time - _runStart;
                int c = Mathf.RoundToInt(100f * Loot.Carried.condition / lootCondition);
                Flash("Got out!");
                _status = $"Out in {Clock(_runTime)} (par {Clock(_par)}): {Mathf.RoundToInt(PayShare(_runTime) * 100f)}% pay, " +
                          $"loot {c}%, {_deaths} deaths. Restart or New.";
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
            Vector2 want = _aimInput != null ? _aimInput.AimLook * (lookDist * aimLookScale) : Vector2.zero;
            _lean = Vector2.Lerp(_lean, want, 1f - Mathf.Exp(-(want == Vector2.zero ? 6f : 4f) * dt));
            // Always centred on the knight, even at the map edges (outside the map is black).
            float tx = TargetCameraX() + _lean.x, ty = TargetCameraY() + _lean.y;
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
        [Tooltip("Share of aimLook actually used (also scales the level files' value)")]
        public float aimLookScale = 0.4f;
        private Vector2 _lean;
        private AimJumpInput _aimInput;

        private void FitCamera()
        {
            if (HasRooms && _grid.Data.viewTiles <= 0f) // no zoom set: whole room on screen, below the bar
                cam.orthographicSize = Mathf.Max(_room.height / (2f * (1f - BarShare)), _room.width / (2f * cam.aspect));
            else
                cam.orthographicSize = VisibleWide / (2f * cam.aspect);
        }

        // Always centred on the knight, in rooms and at the map edges.
        private float TargetCameraX() => player.transform.position.x;

        // The bar covers the top of the screen: centre the knight in the part below it.
        private float TargetCameraY() => player.transform.position.y + cam.orthographicSize * BarShare;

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
            GUI.enabled = !_busy && OnCells;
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
            string job = "";
            if (_hasLoot)
            {
                string her = Loot.Carried != null ? $"loot {Mathf.RoundToInt(100f * Loot.Carried.condition / lootCondition)}%"
                    : "find the loot";
                float t = JobTime;
                string pay = t <= _par ? $"{Clock(_par - t)} for full pay" : $"pay {Mathf.RoundToInt(PayShare(t) * 100f)}%";
                job = $"{her}  ·  {pay}  ·  ";
            }
            GUI.Label(new Rect(12, 94, w - 182, 56), $"Lives {_lives}/{_maxLives}  ·  {job}deaths {_deaths}  ·  {_status}", label);
            var small = new GUIStyle(GUI.skin.button) { fontSize = 20 };
            GUI.enabled = !_busy && _grid != null;
            // Stone fill: the patterns in turn from the default (stars), then off (the old brick look). Turning it on or
            // off rebuilds the level.
            string fillLabel = ChowderFill.On ? $"Fill: {ChowderFill.Names[ChowderFill.Pattern]}" : "Fill: off";
            if (GUI.Button(new Rect(w - 162, 96, 152, 48), fillLabel, small))
            {
                bool wasOn = ChowderFill.On;
                int next = (ChowderFill.Pattern + 1) % ChowderFill.Names.Length;
                if (!wasOn) { ChowderFill.On = true; ChowderFill.SetPattern(ChowderFill.DefaultPattern); }
                else if (next == ChowderFill.DefaultPattern) ChowderFill.On = false;
                else ChowderFill.SetPattern(next);
                if (wasOn != ChowderFill.On) StartRun();
            }
            GUI.enabled = true;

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
            yield return Load(); // same seed: see your edits on the same castle
        }

        [System.Serializable]
        private class LevelList
        {
            public string[] levels;
            public string[] cells;
        }
    }
}
