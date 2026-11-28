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

## Level testing (no new APK per change)

Separate app **Pixel Climb Levels** (`com.quit2design.pixelclimb.levels`, installs next to the real game). It downloads levels from **https://pixelclimb-levels.web.app** (Firebase Hosting site `pixelclimb-levels` in project `idle-grinder-mobile`, caching off).

1. Edit a level in `Assets/Resources/Levels/*.json`, or a layer set in `Assets/Resources/Layers/*.json` (20×8 layers stacked at random into stages; legend inside each file; `jumpForce` / `gravity` / `wallBounce` tune the jump)
2. Upload: double-click `LevelServer/upload_levels.cmd` (or Unity menu **Pixel Climb > Upload Levels**). It first plays each level with the game's physics (`LevelServer/check_level.py`) and refuses to upload one that can't be finished. Run `python -I LevelServer/check_level.py <level.json>` to see how forgiving each jump is.
3. In the app, tap **Reload** (same stage seed, so you see your edit). `<` / `>` switch between "Castle (random)" and fixed levels, **New** builds another random stage, **Restart** goes back to the start

Preview stages without the phone: `python -I LevelServer/stage.py Assets/Resources/Layers/Castle.json <seed> out.json`, then the `--preview` command below on `out.json`. Seeds match the game.

Controls in this app are the new ones: hold to show the jump arc toward your finger, release to jump (arc turns red over spikes, shows wall bounces), tap in the air to drop. Walls bounce you back (`WallBounce`, 60% of sideways speed, `wallBounce` in the level JSON), landings stop dead, knight material has no friction. The real game keeps tap-to-jump and its friction.

Firebase App Distribution app ID for this app: `1:635141948259:android:1eaa466b6f55dbda804956`.

One-way ledges: each run of `-` gets its own collider (Unity decides one-way per collider pair, so one shared tilemap collider made every ledge solid once you stood on any). **Pixel Climb > Test One-Way Ledges** checks two chained jumps through ledges in Level 01.

Offline, the app uses the level copies built into the APK. Rebuild the APK (**Pixel Climb > Build Level Test APK** → `Builds/PixelClimb-levels.apk`) only when code or tiles change.
Preview image of a level, drawn with the tileset as it is now: `python -I "Art/Tileset Guide/make_tileset.py" --preview Assets/Textures/Tilesets/Castle_Tileset.png "Art/Tileset Guide" Assets/Resources/Levels/Level_01.json`. Without `--preview` the script regenerates (overwrites) the tileset.

## Pixel Climb editor menu

- **Apply Android Settings**: package, version, IL2CPP/64-bit, API levels, then Play Games setup and dependency resolve
- **Set Up Play Games**: Play Games Android setup with app ID `111772869255`, patched for Android Gradle Plugin 8
- **Install LevelPlay SDK**: installs the LevelPlay Android SDK and Unity Ads adapter
- **Build Debug APK**: all of the above, then a development APK

## Open before release

1. **Google Play developer account:** the old one was deleted for inactivity. New one being created 2026-11-26 with the business Gmail: Personal type, developer name `quit2design`, monetization OFF (Google would show the home address publicly). EU trader status declared as non-trader. Before the public release with ads: get a virtual office / mail-forwarding street address, turn monetization on, and switch to trader status with that address. Personal accounts need a 14-day closed test with 12+ testers before production.
2. **Play Games (leaderboard + 6 achievements):** the old config (app ID `111772869255`, IDs in `Assets/Scripts/GPGSIds.cs`) is tied to the old package name `com.DefaultCompany.FirstAndroidPublish`, so sign-in fails and no scores are posted. Recreate in Play Console for `com.quit2design.pixelclimb`, then regenerate `GPGSIds.cs` and update the app ID in `PixelClimbSetup.cs`.
3. **Ads, remaining:** privacy policy URL, GDPR consent prompt, and any dashboard test mode turned off.
4. **Release keystore:** Player Settings still points to an old-PC path (`C:/Users/Joaquin/.../user.keystore`). Make or recover a keystore before the first Play Store upload.

## Ads setup (done 2026-11-26, tested working)

- Unity org: **quit2design** (renamed from the personal org)
- LevelPlay App Key `29eeb46ed`, Rewarded ad unit `Revive` = `cwziclsrfvph10pj` (in `AdManager.cs`)
- Unity Ads bidder `Unity Bidding Revive`, Game ID `6233604` (auto-created; old Game ID `4085919` no longer used)
- ironSource Ads direct demand was sunset 2026-04-30, so Unity Ads is the network that fills
- `isTestAd` on the AdManager object opens the LevelPlay test suite. Keep it off for tester and store builds.

## Roadmap ideas (after release)

See [`DESIGN.md`](DESIGN.md): climber + RPG (a knight fights creatures up top), upgrades, characters, new art, rooms/map.

## Notes

- TextMeshPro shaders in `Assets/Plugins/TextMesh Pro/Shaders` are the Unity 6 versions. The TMP 3.0 ones made all text invisible.
- Rewarded ad flow (`AdManager`): the revive prompt only shows when an ad is loaded (`MenuManager.OnGameOver`). If the ad fails or the player closes it early, the run restarts instead of staying paused.
- Smooth movement: 60 fps set in `GameManager.Awake`, player Rigidbody2D interpolation on, Cinemachine Brain on Smart Update.
