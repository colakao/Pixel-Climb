using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Levels;
using Player;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Tilemaps;
using Debug = UnityEngine.Debug;

/// <summary>
/// Level tools. Levels live in Assets/Resources/Levels/*.json (rows of characters, see LevelLayout).
/// - Build Level 01: tiles + Assets/Scenes/Level_01.unity to look at in the Editor.
/// - Build Level Test Scene: playable scene that downloads levels from the level server.
/// - Upload Levels: pushes every level JSON to https://pixelclimb-levels.web.app.
/// - Build Level Test APK: separate app (com.quit2design.pixelclimb.levels) with only the test scene.
/// No doors: stories connect through one-way ledges (jump up through them) and holes (drop down).
/// </summary>
public static class LevelBuilder
{
    private const string TilesetPath = "Assets/Textures/Tilesets/Castle_Tileset.png";
    private const string BigTilesetPath = "Assets/Textures/Tilesets/Castle_Tileset_Big.png"; // 16 px art, drawn at 2x2 cells (from Art/Castle_Tileset_Bigger2.psd)
    private const string BirdPath = "Assets/Textures/Tilesets/Condor.png"; // from Art/Tileset Guide/Bird.ase (Art/export_art.py)
    private const string TilesDir = "Assets/Tiles/Castle";
    private const string LevelTilesPath = "Assets/Resources/LevelTiles.asset";
    private const string Level01Json = "Assets/Resources/Levels/Level_01.json";
    private const string Level01Scene = "Assets/Scenes/Level_01.unity";
    private const string TestScene = "Assets/Scenes/LevelTest.unity";
    private const string TestApkPath = "Builds/PixelClimb-levels.apk";
    private const string TestPackage = "com.quit2design.pixelclimb.levels";
    private const int TileSize = 8; // tile art is 8x8 px; every sprite is imported at 8 px per unit (1 unit = 1 cell)

    // The knight from Mockup_01 (12x15 px).
    private const string KnightPath = "Assets/Textures/Player/Knight_Idle_0.png"; // from Art/Hero_anim.ase (Art/export_art.py)
    private const string KnightDir = "Assets/Textures/Player/";
    // Shared pivot of the 32x32 knight canvases: body centre x = 17 px, collider bottom on the outline's bottom edge.
    private static readonly Vector2 KnightPivot = new Vector2(17f / 32f, 8.2f / 32f);
    private const string KnightMaterialPath = "Assets/Materials/Knight.physicsMaterial2D";


    [MenuItem("Pixel Climb/Build Level 01")]
    public static void Build()
    {
        var tiles = PrepareTiles();
        var grid = new LevelGrid(File.ReadAllText(Level01Json));

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var cam = NewCamera();
        cam.orthographicSize = grid.Height / 2f + 1.5f;
        cam.transform.position = new Vector3(grid.Width / 2f, grid.Height / 2f, -10f);

        var maps = LevelMaps.Create(null);
        LevelLayout.Build(grid, tiles, maps);

        EditorSceneManager.SaveScene(scene, Level01Scene);
        Debug.Log($"[LevelBuilder] Built {Level01Scene} ({grid.Width}x{grid.Height} tiles).");
    }

    [MenuItem("Pixel Climb/Build Level Test Scene")]
    public static void BuildTestScene()
    {
        var tiles = PrepareTiles();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var cam = NewCamera();
        cam.orthographicSize = 10f;
        cam.transform.position = new Vector3(6f, 10f, -10f);

        var es = new GameObject("EventSystem");
        es.AddComponent<EventSystem>();
        es.AddComponent<StandaloneInputModule>();

        var player = new GameObject("Player") { layer = LayerMask.NameToLayer("Player") };
        SetUpSinglePixelArt(KnightPath, KnightPivot);
        var sr = player.AddComponent<SpriteRenderer>();
        sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(KnightPath); // faces left; PlayerController flips it
        sr.sortingOrder = 10;
        var rb = player.AddComponent<Rigidbody2D>();
        rb.gravityScale = 0f; // PlayerController applies its own gravity
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        rb.constraints = RigidbodyConstraints2D.FreezeRotation;
        rb.sharedMaterial = KnightMaterial();
        var box = player.AddComponent<BoxCollider2D>();
        box.size = new Vector2(1.4f, 1.8f); // knight body in cells; LevelServer/check_level.py uses the same size
        box.offset = Vector2.zero; // centred on the pivot (AddComponent auto-fits it to the 32x32 canvas, ~1 cell too high)
        var floorMask = (LayerMask)LayerMask.GetMask("Floor");
        var controller = player.AddComponent<PlayerController>();
        controller.gravity = 40f;
        controller.jumpForce = 30f; // the level JSON can override this
        controller.layerMask = floorMask;
        controller.rayOriginOffset = new Vector2(0f, 0.2f);
        controller.rayDistance = 0.6f;
        controller.speedToDie = 80f;
        var ground = player.AddComponent<GroundCheck>();
        ground.col = box;
        ground.layerMask = floorMask;
        ground.maxDistance = 0.01f;
        ground.widthScale = 0.85f;      // touching a wall isn't standing on ground
        ground.ignoreWhenRising = true; // passing up through a ledge isn't standing on it
        player.AddComponent<WallBounce>().bounce = 0.6f;
        var sword = player.AddComponent<KnightAttack>(); // swipe/tap in the air: sword dive
        sword.reach = new Vector2(2.8f, 2.6f);
        sword.forward = 1.2f;
        sword.diveSpeed = 32f;
        player.AddComponent<SquashStretch>().hardLanding = 30f; // stretch on jump, squash on landing
        var aim = player.AddComponent<AimJumpInput>(); // slingshot: drag back to aim, release to jump
        aim.player = controller;
        aim.airJumps = 1; // POINPY-style: one extra jump in the air, refilled on the ground
        var boomerang = player.AddComponent<Boomerang>(); // tap: the sword flies to the nearest enemy and comes back
        boomerang.swordSprite = LoadIfExists(KnightDir + "Sword.png", new Vector2(0.5f, 0.5f));
        boomerang.stoneMask = floorMask;
        var look = player.AddComponent<KnightLook>(); // idle animation, sword on the back, shield
        look.idle = new[] { KnightPath, KnightDir + "Knight_Idle_1.png" }
            .Select(p => LoadIfExists(p, KnightPivot)).Where(s => s != null).ToArray();
        look.frameTime = 0.2f;
        Sprite Knight(string name) => LoadIfExists(KnightDir + name + ".png", KnightPivot);
        Sprite[] Frames(string name, int n) =>
            Enumerable.Range(0, n).Select(i => Knight($"{name}_{i}")).Where(s => s != null).ToArray();
        look.windup = Knight("Knight_Windup"); // plunge: frozen wind-up, then the bash pose while dropping
        look.plunge = Knight("Knight_Bash");
        look.recover = Frames("Knight_Recover", 3);
        // Plunge sword (Art/export_art.py turns the thrown sword): pivot on the hilt, 4 of 9 px across.
        look.swordDown = LoadIfExists(KnightDir + "Knight_SwordDown.png", new Vector2(4f / 9f, 1f));
        look.swordUp = LoadIfExists(KnightDir + "Knight_SwordUp.png", new Vector2(5f / 9f, 0f));
        look.roll = Frames("Knight_Roll", 4);
        look.walk = Frames("Knight_Walk", 4); // moving on the ground (tap / hold, KnightRoll)
        look.cling = Knight("Knight_Cling");  // hanging on a vine (WallCling); the shield is the grabbing hand
        look.sword = LoadIfExists(KnightDir + "Knight_Sword.png", KnightPivot);
        look.shield = LoadIfExists(KnightDir + "Knight_Shield.png", KnightPivot);
        LoadIfExists(KnightDir + "Knight_Hand.png", KnightPivot); // imported for later (hands)
        // Arc stops on stone/ledges (Floor) and spikes (Default).
        player.GetComponent<AimJumpInput>().arcMask = LayerMask.GetMask("Floor", "Default");

        var test = new GameObject("Level Test").AddComponent<LevelTest>();
        test.tiles = tiles;
        test.player = controller;
        test.cam = cam;

        EditorSceneManager.SaveScene(scene, TestScene);
        Debug.Log($"[LevelBuilder] Built {TestScene}.");
    }

    [MenuItem("Pixel Climb/Upload Levels")]
    public static void UploadLevels()
    {
        var psi = new ProcessStartInfo("python", "-I LevelServer/upload_levels.py")
        {
            WorkingDirectory = Directory.GetCurrentDirectory(),
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        using (var p = Process.Start(psi))
        {
            string output = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
            p.WaitForExit();
            if (p.ExitCode == 0) Debug.Log("[LevelBuilder] Levels uploaded.\n" + output);
            else Debug.LogError("[LevelBuilder] Upload failed.\n" + output);
        }
    }

    [MenuItem("Pixel Climb/Build Level Test APK")]
    public static void BuildTestApk()
    {
        BuildTestScene();
        PixelClimbSetup.ApplyAndroidSettings();

        var android = UnityEditor.Build.NamedBuildTarget.Android;
        string package = PlayerSettings.GetApplicationIdentifier(android);
        string product = PlayerSettings.productName;
        bool customKeystore = PlayerSettings.Android.useCustomKeystore;
        bool appBundle = EditorUserBuildSettings.buildAppBundle;

        BuildReport report;
        try
        {
            // Its own app, so it installs next to the real game instead of replacing it.
            PlayerSettings.SetApplicationIdentifier(android, TestPackage);
            PlayerSettings.productName = "Pixel Climb Levels";
            PlayerSettings.Android.useCustomKeystore = false;
            EditorUserBuildSettings.buildAppBundle = false;
            report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { TestScene },
                locationPathName = TestApkPath,
                target = BuildTarget.Android,
                options = BuildOptions.Development,
            });
        }
        finally
        {
            PlayerSettings.SetApplicationIdentifier(android, package);
            PlayerSettings.productName = product;
            PlayerSettings.Android.useCustomKeystore = customKeystore;
            EditorUserBuildSettings.buildAppBundle = appBundle;
            AssetDatabase.SaveAssets();
        }

        Debug.Log($"[LevelBuilder] Test APK {report.summary.result}: {report.summary.totalErrors} errors, " +
                  $"{report.summary.totalSize / (1024 * 1024)} MB -> {TestApkPath}");
        if (Application.isBatchMode && report.summary.result != BuildResult.Succeeded)
            EditorApplication.Exit(1);
    }

    /// <summary>No friction (it made the knight stick to walls); WallBounce handles bouncing and stopping on landing.</summary>
    private static PhysicsMaterial2D KnightMaterial()
    {
        var mat = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(KnightMaterialPath);
        if (mat == null)
        {
            mat = new PhysicsMaterial2D("Knight");
            AssetDatabase.CreateAsset(mat, KnightMaterialPath);
        }
        mat.friction = 0f;
        mat.bounciness = 0f;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Camera NewCamera()
    {
        var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        return cam;
    }

    /// <summary>Imports the tileset, makes one Tile asset per cell, and fills Resources/LevelTiles.asset.</summary>
    private const string PlaceholderDir = "Assets/Textures/Placeholder/";

    /// <summary>Frames of a horizontal strip (or grid), left to right, top to bottom.</summary>
    private static Sprite[] Strip(string file, int w, int h, Vector2 pivot)
    {
        string path = PlaceholderDir + file;
        if (!File.Exists(path)) return new Sprite[0];
        string prefix = Path.GetFileNameWithoutExtension(file);
        SliceSheet(path, w, prefix, h, pivot);
        var all = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToDictionary(s => s.name);
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        var list = new List<Sprite>();
        for (int r = 0; r < tex.height / h; r++)
        for (int c = 0; c < tex.width / w; c++)
            if (all.TryGetValue($"{prefix}_r{r}_c{c}", out var s)) list.Add(s);
        return list.ToArray();
    }

    /// <summary>Placeholder sprites (from the reference packs) for the new mechanics. See Assets/Textures/Placeholder/README.md.</summary>
    private static void LoadPlaceholders(LevelTiles asset)
    {
        var top = new Vector2(0.5f, 1f);
        var bottom = new Vector2(0.5f, 0f);
        var centre = new Vector2(0.5f, 0.5f);
        asset.crumble = Strip("Crumble.png", 32, 16, top);
        asset.spring = Strip("Spring.png", 24, 16, bottom);
        asset.fan = Strip("Fan.png", 32, 16, bottom);
        asset.saw = Strip("Saw.png", 32, 32, centre);
        asset.brick = Strip("Brick.png", 32, 32, centre);
        asset.arrowTrap = Strip("ArrowTrap.png", 16, 16, top);
        asset.movingPlatform = Strip("MovingPlatform.png", 32, 8, top);
        asset.potion = Strip("Potion.png", 16, 16, centre);
        var chars = Strip("Kenney_Characters.png", 24, 24, bottom);
        asset.bat = chars.Length >= 27 ? new[] { chars[24], chars[25], chars[26], chars[25] } : new Sprite[0];
        asset.shooter = chars.Length >= 18 ? new[] { chars[15], chars[16], chars[17], chars[16] } : new Sprite[0];
        asset.railDot = LoadIfExists(PlaceholderDir + "RailDot.png", centre);
        asset.swordIcon = LoadIfExists(KnightDir + "Sword.png", centre);
    }

    /// <summary>A pixel-art sprite if the file is there (art made outside, e.g. in Aseprite), else null.</summary>
    private static Sprite LoadIfExists(string path, Vector2 pivot)
    {
        if (!File.Exists(path)) return null;
        SetUpSinglePixelArt(path, pivot);
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static LevelTiles PrepareTiles()
    {
        SetUpTileset();
        SetUpSinglePixelArt(BirdPath, new Vector2(0.5f, 0f)); // feet, centred
        var tiles = CreateTiles();

        var asset = AssetDatabase.LoadAssetAtPath<LevelTiles>(LevelTilesPath);
        if (asset == null)
        {
            asset = ScriptableObject.CreateInstance<LevelTiles>();
            AssetDatabase.CreateAsset(asset, LevelTilesPath);
        }
        int rows = tiles.Keys.Max(k => k.Item1) + 1;
        asset.tiles = new Tile[rows * LevelTiles.Columns];
        foreach (var pair in tiles) asset.tiles[pair.Key.Item1 * LevelTiles.Columns + pair.Key.Item2] = pair.Value;
        asset.bird = AssetDatabase.LoadAssetAtPath<Sprite>(BirdPath);
        // Plus the vine (drawn off the 16 px grid, x 70-79, rows 96-127 from the top): its own 16x32 sprite.
        int bigHeight = AssetDatabase.LoadAssetAtPath<Texture2D>(BigTilesetPath).height;
        SliceSheet(BigTilesetPath, 16, "CastleBig", extra: new[] { ("CastleBig_vine", new Rect(65, bigHeight - 128, 16, 32)) });
        LoadPlaceholders(asset);
        var bigSprites = AssetDatabase.LoadAllAssetsAtPath(BigTilesetPath).OfType<Sprite>().ToDictionary(s => s.name);
        asset.big = new Sprite[LevelTiles.BigColumns * (bigHeight / 16)];
        for (int i = 0; i < asset.big.Length; i++)
            asset.big[i] = bigSprites.TryGetValue($"CastleBig_r{i / LevelTiles.BigColumns}_c{i % LevelTiles.BigColumns}", out var bs) ? bs : null;
        asset.vine = bigSprites.TryGetValue("CastleBig_vine", out var vine) ? vine : null;
        asset.enemyFrames = new[] { "Assets/Textures/Enemies/Slime_0.png", "Assets/Textures/Enemies/Slime_1.png" }
            .Select(path =>
            {
                SetUpSinglePixelArt(path, new Vector2(0.5f, 1f / 12f)); // feet on the floor
                return AssetDatabase.LoadAssetAtPath<Sprite>(path);
            }).ToArray();
        asset.hpPillFull = LoadIfExists("Assets/Textures/Enemies/HP_Pill_Full.png", new Vector2(0.5f, 0f));
        asset.hpPillEmpty = LoadIfExists("Assets/Textures/Enemies/HP_Pill_Empty.png", new Vector2(0.5f, 0f));
        asset.enemyHitFrames = new[] { "Assets/Textures/Enemies/Slime_0_Hit.png", "Assets/Textures/Enemies/Slime_1_Hit.png" }
            .Select(path =>
            {
                SetUpSinglePixelArt(path, new Vector2(0.5f, 1f / 12f));
                return AssetDatabase.LoadAssetAtPath<Sprite>(path);
            }).ToArray();
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssets();
        return asset;
    }

    private static void PixelArtSettings(TextureImporter imp)
    {
        imp.textureType = TextureImporterType.Sprite;
        imp.spritePixelsPerUnit = TileSize;
        imp.filterMode = FilterMode.Point;
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        imp.mipmapEnabled = false;
        imp.alphaIsTransparency = true;
    }

    private static void SetUpSinglePixelArt(string path, Vector2 pivot)
    {
        AssetDatabase.ImportAsset(path);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        PixelArtSettings(imp);
        imp.spriteImportMode = SpriteImportMode.Single;
        var settings = new TextureImporterSettings();
        imp.ReadTextureSettings(settings);
        settings.spriteAlignment = (int)SpriteAlignment.Custom;
        settings.spritePivot = pivot;
        imp.SetTextureSettings(settings);
        imp.SaveAndReimport();
    }

    /// <summary>Pixel-art import settings, sliced into 16x16 sprites named Castle_r{row}_c{col} (row 0 = top).</summary>
    private static void SetUpTileset() => SliceSheet(TilesetPath, TileSize, "Castle");

    private static void SliceSheet(string sheetPath, int size, string prefix, int sizeY = 0, Vector2? pivot = null,
        (string name, Rect rect)[] extra = null)
    {
        int sw = size, sh = sizeY > 0 ? sizeY : size;
        AssetDatabase.ImportAsset(sheetPath);
        var imp = (TextureImporter)AssetImporter.GetAtPath(sheetPath);
        PixelArtSettings(imp);
        imp.spriteImportMode = SpriteImportMode.Multiple;
        imp.SaveAndReimport();

        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(sheetPath);
        int cols = tex.width / sw, rows = tex.height / sh;

        var factory = new SpriteDataProviderFactories();
        factory.Init();
        var dp = factory.GetSpriteEditorDataProviderFromObject(imp);
        dp.InitSpriteEditorDataProvider();

        // Keep existing sprite IDs so tiles and scenes stay linked across rebuilds.
        var existing = dp.GetSpriteRects().ToDictionary(r => r.name, r => r.spriteID);
        var rects = new List<SpriteRect>();
        for (int r = 0; r < rows; r++)
        for (int c = 0; c < cols; c++)
        {
            string name = $"{prefix}_r{r}_c{c}";
            rects.Add(new SpriteRect
            {
                name = name,
                rect = new Rect(c * sw, tex.height - (r + 1) * sh, sw, sh),
                alignment = pivot.HasValue ? SpriteAlignment.Custom : SpriteAlignment.Center,
                pivot = pivot ?? new Vector2(0.5f, 0.5f),
                spriteID = existing.TryGetValue(name, out var id) ? id : GUID.Generate(),
            });
        }
        foreach (var (name, rect) in extra ?? new (string, Rect)[0])
            rects.Add(new SpriteRect
            {
                name = name,
                rect = rect,
                alignment = SpriteAlignment.Center,
                pivot = new Vector2(0.5f, 0.5f),
                spriteID = existing.TryGetValue(name, out var id) ? id : GUID.Generate(),
            });
        dp.SetSpriteRects(rects.ToArray());
        dp.GetDataProvider<ISpriteNameFileIdDataProvider>()
            .SetNameFileIdPairs(rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)));
        dp.Apply();
        imp.SaveAndReimport();
    }

    private static Dictionary<(int, int), Tile> CreateTiles()
    {
        Directory.CreateDirectory(TilesDir);
        var sprites = AssetDatabase.LoadAllAssetsAtPath(TilesetPath).OfType<Sprite>().ToDictionary(s => s.name);
        var tiles = new Dictionary<(int, int), Tile>();
        foreach (var pair in sprites)
        {
            var parts = pair.Key.Split('_');
            int r = int.Parse(parts[1].Substring(1)), c = int.Parse(parts[2].Substring(1));
            string path = $"{TilesDir}/{pair.Key}.asset";
            var tile = AssetDatabase.LoadAssetAtPath<Tile>(path);
            if (tile == null)
            {
                tile = ScriptableObject.CreateInstance<Tile>();
                AssetDatabase.CreateAsset(tile, path);
            }
            tile.sprite = pair.Value;
            // Full-cell collision for stone, sprite shape for ledges and spikes.
            tile.colliderType = (r <= 3 || r == 8) && c <= 2 ? Tile.ColliderType.Grid : Tile.ColliderType.Sprite;
            EditorUtility.SetDirty(tile);
            tiles[(r, c)] = tile;
        }
        AssetDatabase.SaveAssets();
        return tiles;
    }
}
