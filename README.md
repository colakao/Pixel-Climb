# Pixel-Climb
 Hypercasual vertical platformer.

## Project facts

- **Engine:** Unity 6000.3.10f1 (upgraded from 2020.3 on 2026-11-26, branch `unity6-upgrade`)
- **Package name:** `com.quit2design.pixelclimb` (permanent once on Google Play). Company: `quit2design`
- **Version:** 7.0 (23). Bump `VersionCode` in `Assets/Editor/PixelClimbSetup.cs` before every upload.
- **Android:** IL2CPP, ARMv7 + ARM64, min API 25, target API auto

## Test builds (Firebase App Distribution)

- Firebase project: `idle-grinder-mobile` (shared with Idle Grind and Santa Behind Schedule)
- App ID: `1:635141948259:android:6a32fd83df376035804956`
- Tester group: `probadores`

1. Unity menu **Pixel Climb > Build Debug APK** → `Builds/PixelClimb-debug.apk` (debug key, real APK)
2. Upload:
   ```
   firebase appdistribution:distribute "Builds/PixelClimb-debug.apk" --app 1:635141948259:android:6a32fd83df376035804956 --groups probadores --release-notes "..."
   ```

## Pixel Climb editor menu

- **Apply Android Settings**: package, version, IL2CPP/64-bit, API levels, then Play Games setup and dependency resolve
- **Set Up Play Games**: Play Games Android setup with app ID `111772869255`, patched for Android Gradle Plugin 8
- **Install LevelPlay SDK**: installs the LevelPlay Android SDK and Unity Ads adapter
- **Build Debug APK**: all of the above, then a development APK

## Open before release

1. **Ads:** create the app in the LevelPlay dashboard, paste the App Key and Rewarded Ad Unit ID into `AdManager` in `MainGameplay`. Ads stay off while empty.
2. **Play Games:** the old Play Console config (app ID `111772869255`) is tied to the old package name `com.DefaultCompany.FirstAndroidPublish`. Needs a new Play Games config for `com.quit2design.pixelclimb`.
3. **Release keystore:** Player Settings still points to an old-PC path (`C:/Users/Joaquin/.../user.keystore`). Make or recover a keystore before the first Play Store upload.

## Notes

- TextMeshPro shaders in `Assets/Plugins/TextMesh Pro/Shaders` are the Unity 6 versions. The TMP 3.0 ones made all text invisible.
- Rewarded ad flow (`AdManager`): if no ad can show, or the player closes it early, the run restarts instead of staying paused.
