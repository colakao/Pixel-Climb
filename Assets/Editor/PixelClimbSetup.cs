using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// One-click Android setup and test build for Pixel Climb on Unity 6.
/// Menu: Pixel Climb > ...  Batch mode: -executeMethod PixelClimbSetup.ApplyAndroidSettings
/// </summary>
public static class PixelClimbSetup
{
    // Reverse of the quit2design.com domain. Permanent once the app is on Google Play.
    private const string PackageName = "com.quit2design.pixelclimb";
    private const string CompanyName = "quit2design";
    private const string Version = "7.0";       // first Unity 6 build
    private const int VersionCode = 23;         // must go up on every store upload

    private const int MinApiLevel = 23;
    private const string DebugApkPath = "Builds/PixelClimb-debug.apk";

    // Play Games Services app ID (Play Console > Play Games Services > Configuration).
    private const string PlayGamesAppId = "111772869255";

    [MenuItem("Pixel Climb/Set Up Play Games")]
    public static void SetupPlayGames()
    {
        // Same as Window > Google Play Games > Setup > Android Setup: writes the
        // plugin's AndroidManifest (APP_ID) and GameInfo. Achievement IDs stay in GPGSIds.cs.
        bool ok = GooglePlayGames.Editor.GPGSAndroidSetupUI.PerformSetup(
            webClientId: string.Empty, appId: PlayGamesAppId, nearbySvcId: null); // null skips Nearby setup
        Debug.Log($"[Setup] Play Games setup: {(ok ? "OK" : "FAILED")}");

        if (ok) FixPlayGamesAndroidLib();
    }

    private const string PlayGamesLibDir = "Assets/Plugins/Android/GooglePlayGamesManifest.androidlib";
    private const string PlayGamesNamespace = "com.google.example.games.mainlibproj";

    // The plugin's generated androidlib predates Android Gradle Plugin 8, which needs a
    // namespace in build.gradle and rejects the package attribute in the manifest.
    private static void FixPlayGamesAndroidLib()
    {
        string manifestPath = System.IO.Path.Combine(PlayGamesLibDir, "AndroidManifest.xml");
        if (System.IO.File.Exists(manifestPath))
        {
            string manifest = System.IO.File.ReadAllText(manifestPath);
            string cleaned = System.Text.RegularExpressions.Regex.Replace(
                manifest, @"\s+package=""[^""]*""", string.Empty);
            if (cleaned != manifest)
                System.IO.File.WriteAllText(manifestPath, cleaned);
        }

        string gradlePath = System.IO.Path.Combine(PlayGamesLibDir, "build.gradle");
        System.IO.File.WriteAllText(gradlePath,
$@"// Written by PixelClimbSetup: AGP 8 needs a namespace for this library.
apply plugin: 'com.android.library'

android {{
    namespace '{PlayGamesNamespace}'
    compileSdk 36
    buildToolsVersion = '36.0.0' // the version bundled with Unity 6000.3

    defaultConfig {{
        minSdk {MinApiLevel}
    }}

    sourceSets {{
        main {{
            manifest.srcFile 'AndroidManifest.xml'
        }}
    }}

    lint {{
        abortOnError false
    }}
}}
");
        AssetDatabase.Refresh();
        Debug.Log("[Setup] Play Games androidlib patched for AGP 8.");
    }

    [MenuItem("Pixel Climb/Apply Android Settings")]
    public static void ApplyAndroidSettings()
    {
        var android = NamedBuildTarget.Android;

        PlayerSettings.SetApplicationIdentifier(android, PackageName);
        PlayerSettings.companyName = CompanyName;
        PlayerSettings.bundleVersion = Version;
        if (PlayerSettings.Android.bundleVersionCode < VersionCode)
            PlayerSettings.Android.bundleVersionCode = VersionCode;

        // Google Play requires 64-bit builds, which need IL2CPP.
        PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARMv7 | AndroidArchitecture.ARM64;

        if ((int)PlayerSettings.Android.minSdkVersion < MinApiLevel)
            PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)MinApiLevel;

        // Highest installed: keeps up with Google Play's yearly target API requirement.
        PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;

        AssetDatabase.SaveAssets();
        SetupPlayGames();

        Debug.Log($"[Setup] backend={PlayerSettings.GetScriptingBackend(android)} " +
                  $"arch={PlayerSettings.Android.targetArchitectures} " +
                  $"minSdk={PlayerSettings.Android.minSdkVersion} " +
                  $"targetSdk={PlayerSettings.Android.targetSdkVersion} " +
                  $"id={PlayerSettings.GetApplicationIdentifier(android)} " +
                  $"version={PlayerSettings.bundleVersion} ({PlayerSettings.Android.bundleVersionCode})");

        ResolveAndroidDependencies();
    }

    [MenuItem("Pixel Climb/Build Debug APK")]
    public static void BuildDebugApk()
    {
        ApplyAndroidSettings();

        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();

        // Debug builds sign with Unity's debug key; the release keystore setting is restored after.
        bool usedCustomKeystore = PlayerSettings.Android.useCustomKeystore;
        PlayerSettings.Android.useCustomKeystore = false;
        // A real .apk you can sideload; the store build setting (App Bundle) is restored after.
        bool usedAppBundle = EditorUserBuildSettings.buildAppBundle;
        EditorUserBuildSettings.buildAppBundle = false;

        BuildReport report;
        try
        {
            report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = DebugApkPath,
                target = BuildTarget.Android,
                options = BuildOptions.Development
            });
        }
        finally
        {
            PlayerSettings.Android.useCustomKeystore = usedCustomKeystore;
            EditorUserBuildSettings.buildAppBundle = usedAppBundle;
            AssetDatabase.SaveAssets();
        }

        Debug.Log($"[Setup] Build {report.summary.result}: {report.summary.totalErrors} errors, " +
                  $"{report.summary.totalSize / (1024 * 1024)} MB -> {DebugApkPath}");

        if (Application.isBatchMode && report.summary.result != BuildResult.Succeeded)
            EditorApplication.Exit(1);
    }

    /// <summary>
    /// Installs the LevelPlay Android SDK and Unity Ads adapter (what Ads Mediation >
    /// Network Manager does). LevelPlay only does this on its own when the package is
    /// added from an open Editor. Batch mode: run WITHOUT -quit; exits when done.
    /// </summary>
    [MenuItem("Pixel Climb/Install LevelPlay SDK")]
    public static void InstallLevelPlaySdk()
    {
        _ = InstallLevelPlaySdkAsync();
    }

    private static async System.Threading.Tasks.Task InstallLevelPlaySdkAsync()
    {
        int exitCode = 0;
        try
        {
            const System.Reflection.BindingFlags Any =
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static;

            var asm = AppDomain.CurrentDomain.GetAssemblies().First(a => a.GetName().Name == "Unity.LevelPlay.Editor");
            var servicesType = asm.GetType("Unity.Services.LevelPlay.Editor.EditorServices", true);
            var services = servicesType.GetProperty("Instance", Any).GetValue(null);
            var logger = servicesType.GetProperty("LevelPlayLogger", Any).GetValue(services);
            var networkManager = servicesType.GetProperty("LevelPlayNetworkManager", Any).GetValue(services);

            var installerType = asm.GetType("Unity.Services.LevelPlay.Editor.SdkInstaller", true);
            var installer = Activator.CreateInstance(installerType, Any, null, new[] { logger, networkManager }, null);

            foreach (var step in new[] { "PreInstallAsync", "InstallLatestIronSourceSdkAsync", "InstallUnityAdsAdapterAsync" })
            {
                var method = installerType.GetMethod(step, Any);
                var args = method.GetParameters().Select(p => p.HasDefaultValue ? p.DefaultValue : null).ToArray();
                Debug.Log($"[Setup] LevelPlay: {step}...");
                await (System.Threading.Tasks.Task)method.Invoke(installer, args);
            }

            AssetDatabase.Refresh();
            var installed = System.IO.Directory.Exists("Assets/LevelPlay/Editor")
                ? System.IO.Directory.GetFiles("Assets/LevelPlay/Editor", "*.xml")
                : Array.Empty<string>();
            Debug.Log($"[Setup] LevelPlay dependency files: {(installed.Length == 0 ? "NONE" : string.Join(", ", installed))}");
            if (installed.Length == 0) exitCode = 1;
            else ResolveAndroidDependencies();
        }
        catch (Exception e)
        {
            Debug.LogError($"[Setup] LevelPlay install failed: {e}");
            exitCode = 1;
        }

        if (Application.isBatchMode)
            EditorApplication.Exit(exitCode);
    }

    // External Dependency Manager (shipped with the Play Games plugin) pulls the
    // Android libraries LevelPlay and Play Games need into the Gradle templates.
    private static void ResolveAndroidDependencies()
    {
        var resolver = AppDomain.CurrentDomain.GetAssemblies()
            .Select(a => a.GetType("GooglePlayServices.PlayServicesResolver"))
            .FirstOrDefault(t => t != null);

        var resolveSync = resolver?.GetMethod("ResolveSync", new[] { typeof(bool) });
        if (resolveSync == null)
        {
            Debug.LogWarning("[Setup] Android Resolver not found. Run Assets > External Dependency Manager > Android Resolver > Force Resolve.");
            return;
        }

        bool ok = (bool)resolveSync.Invoke(null, new object[] { true });
        Debug.Log($"[Setup] Android dependency resolve: {(ok ? "OK" : "FAILED")}");
    }
}
