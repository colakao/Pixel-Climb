using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Levels;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Pixel Climb > Level Painter: paint a level in the Scene view with the game's own art. You paint the characters of a
/// level file (stone, ledges, spikes, enemies...) and after every stroke the level is rebuilt with LevelLayout, the same
/// code the game uses, so the stone joins up by itself (edges, corners, thin 8 px platforms) as the shape grows.
/// Saves Assets/Resources/Levels/&lt;name&gt;.json: only "rows" changes, the file's other settings are kept.
/// Play opens the level test scene on this level (the local copy, not the server's). The preview is never saved.
/// </summary>
public class LevelPainter : EditorWindow
{
    private const string LevelsDir = "Assets/Resources/Levels";
    private const string TestScene = "Assets/Scenes/LevelTest.unity";
    private const string PreviewName = "Level Painter (preview)";

    private struct Brush
    {
        public char ch;
        public string label;
        public Color color;

        public Brush(char ch, string label, Color color)
        {
            this.ch = ch;
            this.label = label;
            this.color = color;
        }
    }

    private static readonly Color Stone = new Color(0.55f, 0.5f, 0.9f), Wood = new Color(0.85f, 0.6f, 0.3f),
        Danger = new Color(1f, 0.35f, 0.35f), Enemy = new Color(0.5f, 1f, 0.4f), Item = new Color(1f, 0.9f, 0.3f),
        Erase = new Color(1f, 1f, 1f);

    // Characters from LevelLayout's legend.
    private static readonly (string group, Brush[] brushes)[] Palette =
    {
        ("Terreno", new[]
        {
            new Brush('#', "Piedra", Stone),
            new Brush('-', "Plataforma madera", Wood),
            new Brush('V', "Piedra con enredadera", new Color(0.4f, 0.9f, 0.5f)),
            new Brush('c', "Plataforma que se rompe", Wood),
            new Brush('P', "Plataforma móvil", Wood),
            new Brush('.', "Borrar", Erase),
        }),
        ("Peligros", new[]
        {
            new Brush('^', "Pinchos", Danger),
            new Brush('v', "Pinchos de techo", Danger),
            new Brush('o', "Sierra fija", Danger),
            new Brush('O', "Sierra en riel", Danger),
            new Brush('D', "Pincho que cae", Danger),
            new Brush('A', "Trampa de flechas", Danger),
        }),
        ("Enemigos", new[]
        {
            new Brush('M', "Slime", Enemy),
            new Brush('N', "Slime grande", Enemy),
            new Brush('b', "Murciélago", Enemy),
            new Brush('H', "Tirador", Enemy),
        }),
        ("Nivel y objetos", new[]
        {
            new Brush('S', "Puerta: entrada y salida", Item),
            new Brush('Q', "Botín (llévalo de vuelta a la puerta)", new Color(0.95f, 0.3f, 0.4f)),
            new Brush('F', "Checkpoint", Item),
            new Brush('T', "Antorcha", Item),
            new Brush('J', "Resorte", Item),
            new Brush('W', "Ventilador", Item),
            new Brush('K', "Ladrillo rompible 2x2", Item),
            new Brush('G', "Reja (arena)", Item),
            new Brush('+', "Corazón", Item),
            new Brush('u', "Escudo", Item),
        }),
    };

    private const string Terrain = "#-V^v.";

    [SerializeField] private string levelName = "";
    [SerializeField] private string sourceJson = "";             // the file as loaded, to keep its other settings
    [SerializeField] private List<string> rows = new List<string>(); // top row first, as in the file
    [SerializeField] private int brush = '#';
    [SerializeField] private bool painting = true, showGrid = true, showLetters = true, dirty;
    [SerializeField] private string newName = "Level_02";
    [SerializeField] private int newWidth = 24, newHeight = 60, sizeW, sizeH;

    private GameObject _preview;
    private LevelMaps _maps;
    private Vector2 _scroll;
    private Vector2Int _hover, _last;
    private Vector2Int? _rectStart;
    private string[] _files = new string[0];
    private int _fileIndex;

    private int Width => rows.Count == 0 ? 0 : rows.Max(r => r.Length);
    private int Height => rows.Count;
    private string PathOf(string name) => $"{LevelsDir}/{name}.json";

    [MenuItem("Pixel Climb/Level Painter")]
    public static void Open() => GetWindow<LevelPainter>("Level Painter");

    private void OnEnable()
    {
        titleContent = new GUIContent("Level Painter");
        SceneView.duringSceneGui += OnSceneGUI;
        Undo.undoRedoPerformed += OnUndo;
        EditorApplication.playModeStateChanged += OnPlayMode;
        RefreshFiles();
        if (rows.Count > 0 && !EditorApplication.isPlayingOrWillChangePlaymode) Rebuild();
    }

    private void OnDisable()
    {
        SceneView.duringSceneGui -= OnSceneGUI;
        Undo.undoRedoPerformed -= OnUndo;
        EditorApplication.playModeStateChanged -= OnPlayMode;
        DestroyPreview();
    }

    private void OnDestroy()
    {
        if (dirty && rows.Count > 0 &&
            EditorUtility.DisplayDialog("Level Painter", $"{levelName} tiene cambios sin guardar.", "Guardar", "Descartar"))
            Save();
    }

    private void OnFocus() => RefreshFiles();

    private void OnUndo()
    {
        dirty = true;
        Rebuild();
        Repaint();
    }

    private void OnPlayMode(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingEditMode) DestroyPreview(); // the level test builds its own
        if (state == PlayModeStateChange.EnteredEditMode && rows.Count > 0) Rebuild();
    }

    private void RefreshFiles()
    {
        _files = Directory.Exists(LevelsDir)
            ? Directory.GetFiles(LevelsDir, "*.json").Select(Path.GetFileNameWithoutExtension).OrderBy(n => n).ToArray()
            : new string[0];
        _fileIndex = Mathf.Max(0, Array.IndexOf(_files, levelName));
    }

    // ---- Window ----

    private void OnGUI()
    {
        _scroll = EditorGUILayout.BeginScrollView(_scroll);
        FileGUI();
        if (rows.Count == 0)
        {
            EditorGUILayout.HelpBox("Abrí un nivel o creá uno nuevo.", MessageType.Info);
            EditorGUILayout.EndScrollView();
            return;
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField($"{levelName}{(dirty ? "  * sin guardar" : "")}   ({Width} x {Height})", EditorStyles.boldLabel);
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Guardar", GUILayout.Height(28))) Save();
            if (GUILayout.Button("▶ Probar", GUILayout.Height(28))) Later(Play);
            if (GUILayout.Button("Encuadrar", GUILayout.Height(28))) FrameLevel();
        }

        EditorGUILayout.Space();
        painting = EditorGUILayout.ToggleLeft("Pintar en la Scene view", painting, EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Click / arrastrar: pintar\nShift + arrastrar: rectángulo\nCtrl + click: borrar\n" +
                                "Ctrl + Z: deshacer\nAlt + arrastrar / rueda: mover la cámara", MessageType.None);

        foreach (var (group, brushes) in Palette)
        {
            EditorGUILayout.LabelField(group, EditorStyles.miniBoldLabel);
            for (int i = 0; i < brushes.Length; i += 2)
                using (new EditorGUILayout.HorizontalScope())
                    for (int j = i; j < Mathf.Min(i + 2, brushes.Length); j++)
                        BrushButton(brushes[j]);
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Vista", EditorStyles.miniBoldLabel);
        EditorGUI.BeginChangeCheck();
        showGrid = EditorGUILayout.ToggleLeft("Cuadrícula", showGrid);
        showLetters = EditorGUILayout.ToggleLeft("Letras sobre enemigos y objetos", showLetters);
        if (EditorGUI.EndChangeCheck()) SceneView.RepaintAll();

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Tamaño (crece hacia arriba y a la derecha)", EditorStyles.miniBoldLabel);
        if (sizeW <= 0) { sizeW = Width; sizeH = Height; }
        using (new EditorGUILayout.HorizontalScope())
        {
            sizeW = EditorGUILayout.IntField("Ancho", sizeW);
            sizeH = EditorGUILayout.IntField("Alto", sizeH);
        }
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Aplicar tamaño")) { int w = sizeW, h = sizeH; Later(() => Resize(w, h)); }
            if (GUILayout.Button("+10 filas arriba")) Later(() => Resize(Width, Height + 10));
        }

        EditorGUILayout.Space();
        if (GUILayout.Button("Subir niveles al servidor"))
        {
            Later(() =>
            {
                if (dirty) Save();
                if (EditorUtility.DisplayDialog("Subir niveles",
                        "Sube TODOS los niveles de Assets/Resources/Levels a pixelclimb-levels.web.app (los revisa check_level.py primero).",
                        "Subir", "Cancelar"))
                    EditorApplication.ExecuteMenuItem("Pixel Climb/Upload Levels");
            });
        }
        EditorGUILayout.EndScrollView();
    }

    private void FileGUI()
    {
        EditorGUILayout.LabelField("Archivo", EditorStyles.miniBoldLabel);
        using (new EditorGUILayout.HorizontalScope())
        {
            _fileIndex = EditorGUILayout.Popup(_fileIndex, _files);
            GUI.enabled = _files.Length > 0;
            if (GUILayout.Button("Abrir", GUILayout.Width(70)))
            {
                string file = _files[_fileIndex];
                Later(() => { if (ConfirmDiscard()) Load(file); });
            }
            GUI.enabled = true;
        }
        using (new EditorGUILayout.HorizontalScope())
        {
            newName = EditorGUILayout.TextField(newName);
            newWidth = EditorGUILayout.IntField(newWidth, GUILayout.Width(36));
            GUILayout.Label("x", GUILayout.Width(10));
            newHeight = EditorGUILayout.IntField(newHeight, GUILayout.Width(36));
            if (GUILayout.Button("Nuevo", GUILayout.Width(70)))
            {
                string n = newName.Trim();
                int w = newWidth, h = newHeight;
                Later(() => { if (ConfirmDiscard()) New(n, w, h); });
            }
        }
    }

    private void BrushButton(Brush b)
    {
        var old = GUI.backgroundColor;
        bool on = brush == b.ch;
        GUI.backgroundColor = on ? b.color : Color.Lerp(b.color, Color.gray, 0.6f);
        string text = b.ch == '.' ? b.label : $"{b.ch}  {b.label}";
        if (GUILayout.Toggle(on, text, "Button", GUILayout.Height(24)) && !on)
        {
            brush = b.ch;
            SceneView.RepaintAll();
        }
        GUI.backgroundColor = old;
    }

    /// <summary>Runs after this GUI pass: dialogs, scene changes and new layouts mid-OnGUI break the layout.</summary>
    private static void Later(Action a) => EditorApplication.delayCall += () => a();

    private bool ConfirmDiscard() =>
        !dirty || rows.Count == 0 ||
        EditorUtility.DisplayDialog("Level Painter", $"{levelName} tiene cambios sin guardar. ¿Descartarlos?", "Descartar", "Cancelar");

    // ---- Files ----

    private void Load(string name)
    {
        string path = PathOf(name);
        sourceJson = File.ReadAllText(path);
        var data = JsonUtility.FromJson<LevelData>(sourceJson);
        if (data?.rows == null || data.rows.Length == 0)
        {
            EditorUtility.DisplayDialog("Level Painter", $"{path} no tiene \"rows\".", "OK");
            return;
        }
        Undo.RecordObject(this, "Abrir nivel");
        levelName = name;
        int w = data.rows.Max(r => r.Length);
        rows = data.rows.Select(r => r.PadRight(w, '.')).ToList();
        sizeW = Width;
        sizeH = Height;
        dirty = false;
        Rebuild();
        FrameLevel();
    }

    private void New(string name, int w, int h)
    {
        if (name.Length == 0 || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            EditorUtility.DisplayDialog("Level Painter", "Nombre de archivo no válido.", "OK");
            return;
        }
        if (File.Exists(PathOf(name)))
        {
            EditorUtility.DisplayDialog("Level Painter", $"{name} ya existe: abrilo con Abrir.", "OK");
            return;
        }
        w = Mathf.Clamp(w, 8, 200);
        h = Mathf.Clamp(h, 8, 400);
        Undo.RecordObject(this, "Nuevo nivel");
        levelName = name;
        sourceJson = "{\n \"legend\": \"Made with Pixel Climb > Level Painter. Characters: see LevelLayout.\",\n" +
                     " \"jumpForce\": 30,\n \"gravity\": 40,\n \"airJumps\": 1,\n \"viewTiles\": 15,\n \"rows\": []\n}\n";
        // Walls 2 cells thick at the sides, a floor 2 cells thick, the start in the middle; open at the top.
        rows = new List<string>();
        for (int y = h - 1; y >= 0; y--)
        {
            var line = new char[w];
            for (int x = 0; x < w; x++) line[x] = y < 2 || x < 2 || x >= w - 2 ? '#' : '.';
            if (y == 2) line[w / 2] = 'S';
            rows.Add(new string(line));
        }
        sizeW = w;
        sizeH = h;
        Save();
        RefreshFiles();
        Rebuild();
        FrameLevel();
    }

    private void Save()
    {
        if (rows.Count == 0) return;
        Directory.CreateDirectory(LevelsDir);
        var sb = new StringBuilder("\"rows\": [\n");
        for (int i = 0; i < rows.Count; i++) sb.Append("  \"").Append(rows[i]).Append(i < rows.Count - 1 ? "\",\n" : "\"\n");
        sb.Append(" ]");
        string block = sb.ToString();
        var re = new Regex("\"rows\"\\s*:\\s*\\[[^\\]]*\\]");
        string json = string.IsNullOrEmpty(sourceJson) ? "{\n \"rows\": []\n}\n" : sourceJson;
        json = re.IsMatch(json) ? re.Replace(json, _ => block, 1) : json.TrimEnd().TrimEnd('}').TrimEnd() + ",\n " + block + "\n}\n";
        string path = PathOf(levelName);
        File.WriteAllText(path, json);
        AssetDatabase.ImportAsset(path);
        sourceJson = json;
        dirty = false;
        Repaint();
    }

    private void Play()
    {
        Save();
        SessionState.SetString(LevelTest.PainterNameKey, levelName);
        SessionState.SetString(LevelTest.PainterJsonKey, sourceJson);
        if (SceneManager.GetActiveScene().path != TestScene)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(TestScene);
        }
        EditorApplication.isPlaying = true;
    }

    // ---- Editing ----

    private char At(int x, int y)
    {
        if (x < 0 || y < 0 || x >= Width || y >= Height) return '.';
        string row = rows[Height - 1 - y];
        return x < row.Length ? row[x] : '.';
    }

    private bool Set(int x, int y, char c)
    {
        if (x < 0 || y < 0 || x >= Width || y >= Height || At(x, y) == c) return false;
        int r = Height - 1 - y;
        var line = rows[r].PadRight(Width, '.').ToCharArray();
        line[x] = c;
        rows[r] = new string(line);
        return true;
    }

    /// <summary>Paints one cell. There is one start: painting S moves it.</summary>
    private bool Paint(Vector2Int cell, char c)
    {
        if (cell.x < 0 || cell.y < 0 || cell.x >= Width || cell.y >= Height) return false;
        if (c == 'S' || c == 'Q') // only one start and one loot
            for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
                if (At(x, y) == c) Set(x, y, '.');
        return Set(cell.x, cell.y, c);
    }

    /// <summary>Every cell on the line from a to b, so a fast drag leaves no gaps.</summary>
    private bool PaintLine(Vector2Int a, Vector2Int b, char c)
    {
        bool changed = false;
        int n = Mathf.Max(Mathf.Abs(b.x - a.x), Mathf.Abs(b.y - a.y));
        for (int i = 1; i <= n; i++)
        {
            float t = i / (float)n;
            changed |= Paint(new Vector2Int(Mathf.RoundToInt(Mathf.Lerp(a.x, b.x, t)), Mathf.RoundToInt(Mathf.Lerp(a.y, b.y, t))), c);
        }
        return changed;
    }

    private bool FillRect(Vector2Int a, Vector2Int b, char c)
    {
        if (c == 'S' || c == 'Q') return Paint(b, c);
        bool changed = false;
        for (int y = Mathf.Min(a.y, b.y); y <= Mathf.Max(a.y, b.y); y++)
        for (int x = Mathf.Min(a.x, b.x); x <= Mathf.Max(a.x, b.x); x++)
            changed |= Set(x, y, c);
        return changed;
    }

    /// <summary>New size, keeping the bottom-left corner where it is (new rows go on top, new columns on the right).</summary>
    private void Resize(int w, int h)
    {
        w = Mathf.Clamp(w, 8, 200);
        h = Mathf.Clamp(h, 8, 400);
        if (w == Width && h == Height) return;
        Undo.RecordObject(this, "Cambiar tamaño");
        var bottomUp = Enumerable.Reverse(rows).ToList();
        var next = new List<string>();
        for (int y = 0; y < h; y++)
        {
            string row = y < bottomUp.Count ? bottomUp[y] : "";
            next.Add(row.Length >= w ? row.Substring(0, w) : row.PadRight(w, '.'));
        }
        next.Reverse();
        rows = next;
        sizeW = w;
        sizeH = h;
        dirty = true;
        Rebuild();
    }

    private void Changed()
    {
        dirty = true;
        Rebuild();
        Repaint();
    }

    // ---- Preview ----

    private LevelData Data()
    {
        LevelData d = null;
        if (!string.IsNullOrEmpty(sourceJson))
            try { d = JsonUtility.FromJson<LevelData>(sourceJson); }
            catch (ArgumentException) { }
        d ??= new LevelData();
        d.rows = rows.ToArray();
        return d;
    }

    private void Rebuild()
    {
        if (rows.Count == 0 || EditorApplication.isPlayingOrWillChangePlaymode) return;
        var tiles = Resources.Load<LevelTiles>("LevelTiles");
        if (tiles == null)
        {
            Debug.LogError("[Level Painter] Assets/Resources/LevelTiles.asset is missing (Pixel Climb > Build Level Test Scene makes it).");
            return;
        }
        if (_preview == null || _maps == null)
        {
            DestroyPreview();
            _preview = new GameObject(PreviewName);
            _maps = LevelMaps.Create(_preview.transform);
        }
        _maps.Clear();
        LevelLayout.StoneInEditor = true;
        try { LevelLayout.Build(new LevelGrid(Data()), tiles, _maps); }
        catch (Exception e) { Debug.LogException(e); }
        finally { LevelLayout.StoneInEditor = false; }
        // Never saved with the scene, never picked by a click in the Scene view.
        foreach (var t in _preview.GetComponentsInChildren<Transform>(true))
        {
            t.gameObject.hideFlags = HideFlags.DontSave;
            SceneVisibilityManager.instance.DisablePicking(t.gameObject, false);
        }
        SceneView.RepaintAll();
    }

    private void DestroyPreview()
    {
        // Also any left over from before a script reload (the reference is lost then, the object isn't).
        foreach (var go in Resources.FindObjectsOfTypeAll<GameObject>())
            if (go != null && go.name == PreviewName && go.transform.parent == null && !EditorUtility.IsPersistent(go))
                DestroyImmediate(go);
        _preview = null;
        _maps = null;
    }

    private void FrameLevel()
    {
        var view = SceneView.lastActiveSceneView;
        if (view == null || rows.Count == 0) return;
        view.in2DMode = true;
        view.Frame(new Bounds(new Vector3(Width / 2f, Height / 2f), new Vector3(Width, Mathf.Min(Height, 40f))), false);
    }

    // ---- Scene view ----

    private Color BrushColor(char c)
    {
        foreach (var (_, brushes) in Palette)
        foreach (var b in brushes)
            if (b.ch == c) return b.color;
        return Color.white;
    }

    private void OnSceneGUI(SceneView view)
    {
        if (rows.Count == 0 || EditorApplication.isPlayingOrWillChangePlaymode) return;
        var e = Event.current;
        Vector2 world = HandleUtility.GUIPointToWorldRay(e.mousePosition).origin;
        var cell = new Vector2Int(Mathf.FloorToInt(world.x), Mathf.FloorToInt(world.y));
        if (cell != _hover && (e.type == EventType.MouseMove || e.type == EventType.MouseDrag))
        {
            _hover = cell;
            view.Repaint();
        }
        if (e.type == EventType.Repaint) DrawOverlay(e.control || e.command ? '.' : (char)brush);
        if (!painting) return;

        int id = GUIUtility.GetControlID(FocusType.Passive);
        if (e.type == EventType.Layout) HandleUtility.AddDefaultControl(id); // clicks paint instead of selecting
        if (e.alt || e.button != 0) return; // Alt / other buttons: Unity's own camera controls
        char c = e.control || e.command ? '.' : (char)brush;
        switch (e.type)
        {
            case EventType.MouseDown:
                GUIUtility.hotControl = id;
                Undo.RecordObject(this, "Pintar nivel");
                _last = cell;
                if (e.shift) _rectStart = cell;
                else if (Paint(cell, c)) Changed();
                e.Use();
                break;
            case EventType.MouseDrag when GUIUtility.hotControl == id:
                if (_rectStart == null && cell != _last && PaintLine(_last, cell, c)) Changed();
                _last = cell;
                e.Use();
                break;
            case EventType.MouseUp when GUIUtility.hotControl == id:
                if (_rectStart != null && FillRect(_rectStart.Value, cell, c)) Changed();
                _rectStart = null;
                GUIUtility.hotControl = 0;
                e.Use();
                break;
        }
    }

    private void DrawOverlay(char c)
    {
        int w = Width, h = Height;
        var z = Handles.zTest;
        Handles.zTest = UnityEngine.Rendering.CompareFunction.Always;
        if (showGrid)
        {
            Handles.color = new Color(1f, 1f, 1f, 0.07f);
            for (int x = 1; x < w; x++) Handles.DrawLine(new Vector3(x, 0), new Vector3(x, h));
            for (int y = 1; y < h; y++) Handles.DrawLine(new Vector3(0, y), new Vector3(w, y));
        }
        Handles.DrawSolidRectangleWithOutline(new Rect(0, 0, w, h), Color.clear, new Color(1f, 1f, 1f, 0.6f));

        if (showLetters)
        {
            var style = new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleCenter, fontSize = 11 };
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                char ch = At(x, y);
                if (Terrain.IndexOf(ch) >= 0) continue;
                style.normal.textColor = BrushColor(ch);
                Handles.Label(new Vector3(x + 0.5f, y + 0.75f), ch.ToString(), style);
            }
        }

        if (painting)
        {
            var col = BrushColor(c);
            var from = _rectStart ?? _hover;
            var r = new Rect(Mathf.Min(from.x, _hover.x), Mathf.Min(from.y, _hover.y),
                Mathf.Abs(_hover.x - from.x) + 1, Mathf.Abs(_hover.y - from.y) + 1);
            Handles.DrawSolidRectangleWithOutline(r, new Color(col.r, col.g, col.b, 0.25f), col);
        }
        Handles.zTest = z;
    }
}

/// <summary>The Painter's Play override lasts one play session.</summary>
[InitializeOnLoad]
internal static class LevelPainterPlayMode
{
    static LevelPainterPlayMode()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredEditMode) return;
            SessionState.EraseString(LevelTest.PainterNameKey);
            SessionState.EraseString(LevelTest.PainterJsonKey);
        };
    }
}
