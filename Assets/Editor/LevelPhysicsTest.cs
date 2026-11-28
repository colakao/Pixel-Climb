using System.IO;
using System.Linq;
using Levels;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Pixel Climb > Test One-Way Ledges: builds Level_01 in a temp scene and fires a knight-sized body straight up
/// from story 1 through the ledge above. Passes if it gets above the ledge.
/// </summary>
public static class LevelPhysicsTest
{
    [MenuItem("Pixel Climb/Test One-Way Ledges")]
    public static void Run()
    {
        bool ok = Trial("level build (LevelMaps)", null);
        ok = StageParity() && ok;
        if (Application.isBatchMode && !ok) EditorApplication.Exit(1);
    }

    /// <summary>C# StageGenerator must match LevelServer/stage.py (same seed, same stage), so previews match the game.</summary>
    private static bool StageParity()
    {
        var set = JsonUtility.FromJson<LayerSet>(File.ReadAllText("Assets/Resources/Layers/Castle.json"));
        bool ok = true;
        foreach (int seed in new[] { 1, 42, 9999 })
        {
            string pyPath = System.Environment.GetEnvironmentVariable("PARITY_DIR") + $"/parity_{seed}.json";
            if (!File.Exists(pyPath)) { Debug.Log($"[PhysicsTest] parity seed {seed}: skipped (no {pyPath})"); continue; }
            var py = JsonUtility.FromJson<LevelData>(File.ReadAllText(pyPath));
            var cs = StageGenerator.Generate(set, seed, out _);
            bool same = py.rows.SequenceEqual(cs.rows) && py.layerRects.SequenceEqual(cs.layerRects);
            Debug.Log($"[PhysicsTest] parity seed {seed}: {(same ? "PASS" : "FAIL")} ({cs.rows.Length} rows)");
            ok &= same;
        }
        return ok;
    }

    private static bool Trial(string name, System.Action<GameObject> control)
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var tiles = AssetDatabase.LoadAssetAtPath<LevelTiles>("Assets/Resources/LevelTiles.asset");
        var grid = new LevelGrid(File.ReadAllText("Assets/Resources/Levels/Level_01.json"));
        var maps = LevelMaps.Create(null);
        LevelLayout.Build(grid, tiles, maps);
        if (control != null)
        {
            // Replace the ledge tiles under test with a plain collider.
            for (int cx = 16; cx <= 21; cx++) maps.Platforms.SetTile(new Vector3Int(cx, 17, 0), null);
            control(new GameObject("Control ledge"));
        }
        foreach (var c in Object.FindObjectsByType<TilemapCollider2D>(FindObjectsSortMode.None)) c.ProcessTilemapChanges();
        foreach (var c in Object.FindObjectsByType<CompositeCollider2D>(FindObjectsSortMode.None)) c.GenerateGeometry();

        var oldMode = Physics2D.simulationMode;
        var oldGravity = Physics2D.gravity;
        Physics2D.simulationMode = SimulationMode2D.Script;
        Physics2D.gravity = new Vector2(0f, -40f); // half-size cells: physics doubled
        try
        {
            var body = new GameObject("Body") { layer = LayerMask.NameToLayer("Player") };
            body.transform.position = new Vector3(19f, 10.94f, 0f); // on the story-1 one-way ledges (row 9)
            var rb = body.AddComponent<Rigidbody2D>();
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            body.AddComponent<BoxCollider2D>().size = new Vector2(1.4f, 1.8f);
            Physics2D.SyncTransforms();

            for (int i = 0; i < 40; i++) Physics2D.Simulate(0.02f);
            float settled = rb.position.y, maxY = 0f;
            rb.linearVelocity = new Vector2(0f, 30f);
            for (int i = 0; i < 150; i++)
            {
                Physics2D.Simulate(0.02f);
                maxY = Mathf.Max(maxY, rb.position.y);
            }
            float first = rb.position.y;
            // Second jump: from that ledge up through the story-2 passage (another ledge run).
            rb.linearVelocity = new Vector2(0f, 30f);
            for (int i = 0; i < 150; i++) Physics2D.Simulate(0.02f);
            float second = rb.position.y;
            bool passed = Mathf.Abs(first - 18.9f) < 0.15f && Mathf.Abs(second - 26.9f) < 0.15f;
            Debug.Log($"[PhysicsTest] {name}: {(passed ? "PASS" : "FAIL")} start y={settled:F2}, after jump 1 y={first:F2} " +
                      $"(want 18.9), after jump 2 y={second:F2} (want 26.9), max y={maxY:F2}");
            return passed;
        }
        finally
        {
            Physics2D.simulationMode = oldMode;
            Physics2D.gravity = oldGravity;
        }
    }
}
