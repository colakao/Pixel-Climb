# Pixel Climb: design notes

Ideas only. Nothing here is being programmed yet.

## Direction: climber + RPG (2026-11-26)

- The player character becomes a **knight**.
- We throw the knight up the tower. When he lands up top, he **fights whatever creature is there**.
- Win: he continues climbing. Lose: he dies (run over, or the revive ad).
- **Not a creature on every platform**: too much. Encounters should be spaced out.
- At some point the knight needs **a little room to move**: open areas, not only single platforms.

## Refined: vertical tower climber (2026-11-26)

Not a dungeon crawler. A **tower climber**: the exploration is vertical. No hunting for keys or solving puzzles to find the way. Inspiration for the feel: precision platformers and rhythm-action runners (Celeste, Geometry Dash). Inspiration only, not a copy.

Two core parts of the game:

### 1. Climbing (exploration)
- Like the current game, but more complex.
- Each stretch is a **spatial puzzle you cross with skill** until the next fight.
- **The rising water is not in every level** (maybe in some).

### 2. Fighting
- **Same controls as climbing**: press to show the arc, release to jump.
- Attack by **dashing into** the creature, or **tapping to drop onto** it from above.
- **More mechanics during fights**: to be designed.

## World, map and run structure (2026-11-26)

### The tower
- A **castle many, many stories high**, going past the clouds, kilometers up.
- The **map is a miniature of that castle**: you see the whole tower and where you are on it.
- **A bird flies the knight to each level** of the tower (travel between levels / map screen).

### Rogue-lite structure
- Strong rogue-lite feel.
- Design rule for every section: **two paths**.
  - **Quick and safe:** goes straight to the enemies.
  - **Risky:** harder to cross, but has **rewards** that help in combat: boosts like **cards, amulets, or weapon upgrades**.
- The choice is always: save health and time, or risk it for power before the fight.

### Stages, floors, checkpoints, death
- **Stage = 1 to 10 floors**, depending on difficulty. Each stage ends in a **boss fight**.
- **Clearing a stage unlocks the next one**: you start the stage above at floor 1. Tower progress is kept.
- **Checkpoints** inside the climbing floors, and one before the boss fight.
- **Lives:** about 3 deaths (whatever the player can take before reaching 0).
- **At 0, two choices:**
  1. **Watch an ad** → revive at **50% health**, carry on from the checkpoint.
  2. **Quit** → spend on **upgrades** → restart the stage from floor 1.
- So permanent upgrades exist between attempts (meta progression), next to the run-only boosts from risky paths.
- Assumed: after quitting you restart **the current stage**, not the bottom of the tower.

### Rewards: two kinds
- **Coins (permanent upgrades):** mainly from **monsters**, plus **random chests** found along the way.
- **Climbing floors give only temporary upgrades**: risky-path boosts last **until you die**, then they're gone.

## Earlier ideas (still on the table)

- **Upgrades + more characters**: rewarded ads could pay out coins for upgrades.
- **New art style**: decide after the gameplay direction is settled.
- **A map instead of an endless climb**: the "room to move" idea above may be the first step toward this.

## Open questions

1. ~~Combat style~~: answered. Real-time, same aim-and-release jump, dash into or drop onto creatures.
2. Which extra fight mechanics (dodging attacks, weak spots, hazards in the arena, creature patterns)?
3. How often do fights happen: at the end of each climbing section, by height, something else?
4. Handmade levels or generated? Floors with an end, or endless?
5. ~~What carries over~~: answered. Coins (monsters, chests) buy permanent upgrades: **health and damage only, for now**. Floor boosts last until death.
7. Metroidvania / procedural: see "Parked / under discussion" below.

## Notebook sketch 01 (2026-11-26)

Notes written on the page:
- "…ival soulslike" (top cut off; maybe "survival soulslike")
- **Higher Garden × The Forest × Souls series**
- **Stylized chat system**: dialogue box with a hexagon character portrait
- **Implied Jesus protagonist? Carpenter, heaven, you know.**

The level drawn on that page was built, then dropped by the user (2026-11-26). Replaced by Level 01 below.

## No doors (2026-11-26)

Movement is only jumping, so **no doors and no keys**. Stories connect through **passages**:
- **Up:** a gap in the ceiling with a one-way wooden ledge. Jump up through it and land on it.
- **Down:** an open hole in the floor. Drop through it.

## Level 01: 3-story tower (2026-11-26)

Layout `Assets/Resources/Levels/Level_01.json` (playable in the Level Test app, see README), scene `Assets/Scenes/Level_01.unity`, preview `Art/Tileset Guide/Level_01_Preview.png`. 12×31 tiles: 10 tiles inside plus 1-tile walls, floors every 8 rows, sky outside the tower.
Version 2 (the first version couldn't be finished: 2-wide passages had to be entered diagonally under low ceilings).
- **Story 1:** start on the left, jump the spike strip; a hole right after it drops to the **basement chest** (one-way passage back up). Ledge, then passage up on the right.
- **Story 2:** spike strip, floating stone block over it, passage up on the left.
- **Story 3:** spikes, 2-tile safe spot, more spikes, ceiling spikes over the first strip, ledge, passage up through the roof.
- **Roof:** the **bird** waits outside, under the sky (the exit).
- **Jump:** speed **15**, gravity 20 (~5.6 tiles max height). Checked with `LevelServer/check_level.py`: finishable in 7 jumps, tightest jump has 7° of aim that works.

### Level rules (learned from version 1)
- Passages up are **3 wide** and sit **right above somewhere you can stand**, at most **4 tiles up** (top to top).
- Every jump on the main route should have **≥ 6° of aim** that works. The upload script refuses levels that can't be finished.

## Screen size (16 px = 1 unit)

- Game is portrait. Current camera (ortho size 7): **224 px tall**, 126 px wide on 9:16 phones, ~103 px on modern 9:19.5–9:20 phones.
- Proposed for the new game: **180×320 px** (11.25×20 tiles). Scales ×6 to 1080×1920 exactly. Keep key stuff in the middle **148 px** for tall phones. Needs camera ortho size 10.
- Levels stay **≤12 tiles wide** (fits the portrait screen) and scroll **vertically**. Level 01 is 12×31 tiles, about 1.5 screens tall.

## Comparable games (checked 2026-11-26)

**Main reference (user, 2026-11-27): POINPY** (Devolver, by the creator of Downwell; Google Play). User: "realmente el referente más directo. Es entretenido, me gusta la música. El arte es simple pero está pulido." Vertical climber played with one hand. Take from it: the bar for polish (simple art, finished feel), music, and fun per minute.

Other pieces:
- **BloodHopper** (in development): vertical roguelite, charge jump where you pick your arc, landing on enemies kills them. Closest on mechanics; watch it.
- **Jump King**: charge-and-release vertical climbing, no combat.
- **Downwell**: vertical roguelite, stomping enemies (goes down, not up).
- **Slay the Spire**: tower climb with path choices (card game).
- **Dead Cells**: levels built from handmade chunks.
- **TowerClimb** (Steam, 2016): closest in theme. Fully procedural vertical roguelike platformer, PC, regular run-and-jump controls, new worlds add new mechanics. Differs from us: no aim-arc jump, combat not the core, no stages/bosses/checkpoints/meta upgrades, not mobile.
- Mobile: Climb Knight (one-button tower climber), Phantom Tower (100-floor action roguelike), Darkest Rogue (slingshot-aim turn-based RPG).

Our mix: aim-arc jump used for both climbing and combat, castle tower above the clouds, safe/risky paths, stage bosses that unlock abilities, mobile with revive ads.

## Parked / under discussion

- **Metroidvania:** raised 2026-11-26, flagged as scope creep. A metroidvania means one big handmade connected map with backtracking. That clashes with stages + rogue-lite paths and costs months more. Possible small version: **abilities unlocked from bosses (e.g. dash) that open new risky paths** in later stages.
- **Procedural levels:** fits rogue-lite. Precision platforming needs hand-tuned jumps, so the realistic version is **handmade room chunks stitched together in random order**, not fully generated levels.

## Decided (2026-11-26)

- **Level building: premade chunks, shuffled** (details below): tags per chunk, ~15–20 chunks per theme, handmade boss arenas and special rooms.
- **Bosses unlock abilities** (e.g. the dash) that open new risky paths in later stages. The only metroidvania element; no big connected map.
- **Art:** castle aesthetic. 16×16 tiles, 16 pixels per unit. Starter tileset: `Assets/Textures/Tilesets/Castle_Tileset.png` (guide in `Art/Tileset Guide/`).

## Mood board

`Art/Moodboard/` (notes on each image in its README). Direction asked for: **more rugged, weathered, prettier** than Mockup_01. First reference: dark teal weathered bricks, rust streaks, hanging cages.

## Art style: Mockup_01 (2026-11-26)

Reference: `Art/Tileset Guide/Mockup_01.ase` (user's mockup, 180×320). The tileset was redone to match it.
- **Flat fills, no texture.** Stone = one indigo with a **1 px lighter edge** only on sides that face open air. Outer corners bevelled (darker corner pixel + 3 edge pixels).
- Only big stone masses get the odd **lighter stone block**; floating blocks stay plain.
- **Background:** near wall is the darkest colour (also the camera colour). Big **round-topped arches** show a lighter far wall, with a row of small arched windows in an even lighter tone. Very dark arches = doorways.
- **Openings to light-blue sky** cut into the stone, with curved tops.
- **Wood** (ledges, door, ladder): 4 browns, plank 4 px thick + 1 px shadow, diagonal brace to the wall.
- Spikes small (≈5 px), one steel grey. Knight ≈12×15 px, grey armour with red plume.
- Palette: VOID (34,32,52), FAR (63,63,116), FAR_L (96,96,153), FILL (55,48,116), EDGE (71,64,139), SKY (160,208,225), steel (155,173,183), woods (151,94,67)/(143,86,59)/(128,75,50)/(102,57,49), red (217,87,99)/(128,23,41). Gold and fire colours were added by me (not in the mockup yet).
- Open: blocks in the mockup are drawn at **20–21 px**; the tileset grid is **16 px**. Knight is ~12×15 (current player frames are 20×20).

## Procedural stages from layers (2026-11-26, built)

User's sketch: a stage is **4–6 layers** stacked. Each layer is a **20×8** room with an **entry in the floor** and an **exit in the ceiling**. Layers connect wherever their exit/entry line up, so the tower comes out **crooked, on purpose** (it's part of the style).
- Layer set: `Assets/Resources/Layers/Castle.json` (10 layers). `E` = entry (3 wide, bottom row, a one-way ledge you land on), `X` = exit (3 wide, top row).
- Rule: something to stand on at most 4 tiles under the exit (row 4 from the bottom).
- Generator: `StageGenerator.cs` (game) and `LevelServer/stage.py` (previews), same random numbers, so a **seed** gives the same stage in both. Stage = random count 4–6, random order, no repeats, roof + bird on the last exit.
- First layer: you start on its entry. Last layer: roof with the bird above its exit.
- Every layer is checked by the simulator before upload (all 10 pass; hardest jump in each has 10°–62° of aim).
- Examples: `Art/Tileset Guide/Stage_Examples.png` (seeds 1, 2, 3).
- 2026-11-27: layers changed to **14×8** (user: "probemos de 14"). Camera always centred on the knight. Zoom from `viewTiles` in the file (11.7 tiles across = 20% closer than before).
- **Enemy (slime):** `M` in a layer. Walks side to side, turns at walls, edges and spikes. Touch = lose a life; land on it from above = it dies and you bounce. In 6 of the 10 layers. Speed `enemySpeed` (2 tiles/s).
- **Checkpoints:** flag at the entry of every 2nd layer (`checkpointEvery`), or `F` anywhere. Touch it to make it your respawn point.
- 2026-11-27 (later): layers are now **14×14** (8 tall was too cramped). Any size works; arches repeat every 7 rows.
- **Rule: at least 2 tiles of vertical space** everywhere (no 1-tall gaps). Checked on upload (`check_level.gap_problems`).
- **Slime bounce** lowered to 30% of the jump (`stompBounce`); 60% was throwing the knight into spikes.
- **Attack:** tap in the air = sword slash in front of the knight (kills slimes). Replaces the old drop.
- **Landing grace:** a tap within 0.2 s of landing (`landingGrace`) attacks instead of starting a jump (it's almost surely a late air-attack tap).
- User finds the controls weird but keeps them for now.
- **2026-11-27: slingshot controls** (from the user's sketch, replaces hold-and-aim-at-finger):
  - On the ground: press and drag **back**; the arc shows the jump the opposite way. Longer pull = stronger jump (40% to 100% of `jumpForce`, `minPower`; full power at a pull of 25% of the screen height). Release near where you pressed = cancel.
  - In the air: **swipe** toward where you want to attack, or **tap** the spot. The first attack of each jump is a **dive**: the knight lunges that way sword first (`diveSpeed` 16), kills what he runs into and bounces up a little (`stompBounce`). Later attacks in the same jump are plain swings.
  - Dives never go upward (aiming up = sideways), so they can't be used to climb past level design.
  - The simulator still checks with full-power jumps only; shorter jumps only add options, so a level that passes stays finishable.
- **2026-11-27: rooms, Binding of Isaac style** (user: "cada pieza es una pieza fija... cámara fija"):
  - Each layer is now a **room of 10×20** (fits a portrait phone whole). **Fixed camera per room**: it shows the whole room below the button bar and slides to the next room when the knight goes through the exit. Outside the rooms is dark, no sky. About 15% closer than the old 11.7-tiles-wide view.
  - Rooms still connect exit (top) to entry (bottom) of the next, so the climb reads as one castle.
  - **Arena rooms** (`"arena": true`, 3 of them): several slimes; the exit is **barred until every enemy in the room is dead** ("Room cleared!"). Every 3rd room is an arena (`arenaEvery`), so a stage has 1–2. The checkpoint flag lands at the entry of room 3, right before the first arena.
  - **Flying = attacking:** touching an enemy while airborne (jumping into it, landing on it) hits it for 1 hp. If it dies you bounce up a little; if it survives, it hits back (lose a life). On the ground, touching = lose a life. The sword dive always hits safely.
  - **Big slime** (`N`): 2 hp, purple, 40% bigger, slower. Body-slamming it costs a life unless you've already hit it once (dive first, then land on it).
  - Simulator: 10 platform rooms + 3 arenas all finishable; tightest jump per room 9°–35° of aim.
- **2026-11-27: game feel (juice)**
  - **Camera shake on jump**, stronger and longer with a stronger pull (0.04 to 0.22 tiles, 0.08 to 0.2 s).
  - **Squash and stretch**: the knight stretches on jump (up to 35% taller at full power) and squashes on landing (more after a longer fall). Drawn on a child sprite so the collider never changes.
  - **Hit**: freeze frame (0.06 s on a hit, 0.09 s on a kill) and the creature shows as a white silhouette for 0.1 s. A kill shows white, then disappears.
  - **Arc colour by power**: pale blue at a weak pull, gold at full power. Red still means spikes.
  - **Half-size tiles (2026-11-27, later):** tile art is now 8×8 px (1 cell = 1 unit). The knight, enemies and physics doubled in cell units (collider 1.4×1.8, jumpForce 30, gravity 40, dive 32), so on screen they look the same. Rooms are 20×40 cells with walls half as thick (more room inside), **platforms every 6 cells** (= 3 old tiles; full jump reaches ~11), exits/entries 4 cells. Min vertical gap 4 cells (= the old 2). Old 16 px tileset kept at `Art/Tileset Guide/Castle_Tileset_16px.png`; the 8 px one is a downscale (placeholder). Level_01 was upscaled 2×.
  - **Controls v3 (2026-11-27):** ground drag = slingshot · **tap (ground or air) = boomerang sword** (flies to the nearest enemy in the room, hits it, comes back; one sword at a time; no target = flies forward 7 cells) · air swipe = dash/dive. The user's word "haptics" meant gesture controls (swipes, not on-screen buttons), not vibration.
  - **Platforms at most ~2 knight heights apart:** tiers every 4 cells (knight is 1.8 tall). Min vertical gap is now 3 cells. The simulator now tries 4 pull strengths (50–100%) at 2° steps, not only full power.
  - **User's art in (2026-11-27):** `Art/Hero_anim.ase` (2-frame idle, 0.2 s per frame), `Art/Hero.ase` (sword on the back, shield in front), `Art/Hero_Adds.ase` (hand, imported for later), `Art/Enemy_health.ase` (pills: dark = empty, red = full, gold = not used yet). Export with `python -I Art/export_art.py` (reads .ase directly), then rebuild the APK. The sword on the knight's back disappears while it's thrown.
  - **Controls v4 (2026-11-27): ground = aim at the finger** (no more drag-back slingshot). Hold where you want to jump; the arc goes from the knight toward the finger; farther finger = stronger jump (full power at 7 cells, `minPower` right next to him). Release on the knight to cancel. A quick press (< 0.18 s, no movement) is a tap = sword throw.
  - **Feet fix:** the knight's collider was ~1 cell above the art (Unity auto-fitted its offset to the 32×32 canvas), so he looked sunk to the waist. Offset now 0.
  - **Platforms every 3 cells** (user: still too high, always needed full-power jumps). Two platforms in a row never share columns, so there are no tunnels under 3 cells. Rooms are written as left/centre/right tier sequences.
  - **Bigger castle art** (user: "scale the map up a lot, it all looks toyish... keep the hero and maintain the object height of things... but scale up sprites"): the 16 px tileset (`Castle_Tileset_Big.png`) is drawn at 2×2 cells for the back wall with arches, a thick outer wall beside each room, wooden planks and chests. Knight, enemies and all gameplay heights unchanged. 1-cell stone (walls, floors, stone platforms) and spikes stay 8 px so what you see is what you collide with. Mock: `Art/Tileset Guide/Big_Art_Preview.png`.
  - **Controls v5:** the ground aim follows the drag (from where you pressed to where the finger is), not finger-vs-knight, so small finger moves are enough. Full power at a 5-cell drag; under 0.8 cells cancels. **Drag straight down (within 35°) on a wooden ledge = drop through it.**
  - **Parallax back wall:** one big-art back wall behind the whole stage, following the camera at 40% (depth) plus 12% of the knight's offset (the camera is fixed per room, so this keeps the depth visible). Sprite masks show it only inside rooms; the outer walls don't move. Tunable on the `Parallax` component (`depth`, `heroInfluence`).
  - **Camera moves again** (user: so the parallax makes sense): it follows the knight (looking 3 cells up) but never shows past his room's walls; `viewTiles` 15 = cells across (25% closer than the old whole-room view). Room changes still slide. Parallax is camera-only now.
  - **Tap = throw toward the tapped spot**, up to `swordRange` cells (6; meant to be upgradeable). Comes back at that point, or early on hitting an enemy or stone. No more auto-targeting.
  - **Death recalls the sword** instantly (no waiting for the boomerang to fly back).
  - **No sliding:** feet touching the ground with vertical speed ≤ 1 = standing, stop dead (except the first 0.1 s of a jump). The real cause of the slide: near-flat jumps never left the floor and kept a tiny upward speed, so "grounded" was off (rising) while gravity was off too, and the knight glided.
  - **Gear on springs (secondary motion, user's Skyrim reference):** sword and shield trail the movement (low on the jump, up while falling, dip on landing, swing against sideways moves). Tunable on KnightLook: `lag`, `maxLag`, stiffness, `damping`.
  - **Exit boost:** going up through a room's exit gives a push (once per jump) so the feet clear the next room's entry ledge by 1 cell (`exitBoostClearance`).
  - **Every room is a checkpoint:** land in a new room and dying puts you back at its entry (no flags). Lives stay (3; out of lives = stage restarts).
  - **Sword reach nerfed** (user: "sword reach is ridiculous there's no challenge"): 16 → 6 cells (`swordRange` in the layer JSON), slower, forward throw 4 cells, stone blocks it and it won't target enemies behind stone.
  - **Slime death:** white flash, then bursts into pixel bits (placeholder).
  - **Enemy health pills:** one pill per hp over the head, overlapping 1 art px like lego (up to 3; 4+ needs another display, later). User draws the art in Aseprite: `Assets/Textures/Enemies/HP_Pill_Full.png` and `HP_Pill_Empty.png` (pivot bottom centre, 8 px per unit). Placeholder 4×3 px pills until then.
  - **Wooden ledges never bounce you off their sides** (WallBounce ignores one-way ledges; their one-way arc is now 140° instead of 170°).
  - **Rebound instead of a forced death:** flying into an enemy that survives (big slime) knocks you back and up; no life lost. User: "quisiera que uno muriera por culpa propia, no porque el nivel está diseñado de forma de que uno está obligado a perder vida."
  - **Landing grace cut to 0.06 s** (was 0.2; user kept getting attacks on the ground). And a press while falling with the ground less than 1 tile below waits for the landing and becomes a slingshot, instead of a dive.
- **Lives:** 3 per run (`lives`). Die = back to the last checkpoint. Lose all 3 = the stage restarts from the bottom (enemies back, flags reset). 1 s of safety after respawning.

## Level building: premade chunks, shuffled

User's take: fully procedural puzzles would be boring. Instead: **premade connector pieces, jumbled in different orders, with monsters placed in set arrangements.**

How it could work:
- **Chunks** are handmade climbing sections, each one tested to be fun.
- Each chunk is tagged: **difficulty**, **path type** (safe / risky), and **entry/exit spots** so only matching pieces connect.
- **Monster encounters are premade formations** (e.g. "2 bats + 1 slime"), each with a difficulty. The game picks one that fits the floor.
- **Boss arenas and special rooms stay fully handmade**, always the same.
- Risk: after many runs players start recognizing chunks. More chunks per stage theme = more variety. Starting target: roughly 15–20 chunks per theme.
6. Does the bird let you pick which level to go to, or is it always the next one up?

## Next direction (2026-11-27): combat rooms, maze floors, catalogue

User likes the controls overall (still testing some details). Two changes wanted:

- **Combat rooms look and play different from climbing rooms.** A big open box with a few platforms; shooters on the platforms, slimes on the floor. You enter, a short pause, then enemies pop in one by one (puff) and the fight starts; the exit opens when all are dead. This also leaves room to give combat-only moves later (user still evaluating; not now).
- **Castle floors less vertical: a small maze per floor.** Go up, then left or right, sometimes down. **Choices between two paths: a risky one** (hazards, can die) **that rewards a temporary item, and a safe one.** Making every floor's route interesting is the main goal.

### References

- **Spelunky:** each level is a grid of rooms (4×4). A guaranteed path snakes through it (sideways, then down); the rest are optional side rooms. Turned upward, it gives exactly "climb, go left/right, sometimes back down" with optional branches.
- **Hades:** combat rooms where enemies appear with a telegraph (a mark on the floor, then they pop in). Each exit door shows its reward before you pick it: a clear risky-vs-safe choice.
- **Dead Cells:** timed doors (reward if you're fast), cursed chests (big reward, but one hit kills you for a while), challenge rooms.
- **Downwell:** enemies split into stompable and unstompable (red), which fits our "flying into it = attack" rule. Side caves with shops and bonuses.
- **Celeste:** a catalogue of traversal objects (springs, crumbling blocks, moving blocks, wind, bubbles).
- **Binding of Isaac / Rogue Legacy:** room types (treasure, shop, challenge, secret, boss) and locked combat rooms.

### Catalogue: what we have vs. what's common

Have: stone, one-way wooden ledges, floor and ceiling spikes, slime (1 hp), big slime (2 hp), chests (decor), barred arena exits, room checkpoints.

**Platforms and terrain (traversal)**
1. Crumbling platform: falls 0.5–1 s after you land on it.
2. Spring / bounce pad: high jump, fixed direction.
3. Moving platform (side to side, up and down).
4. Breakable wall (sword or dive): secret path or treasure.
5. Updraft / wind: pushes your arc, so aiming matters more.
6. Sticky wall patch: you cling and re-aim from the wall.
7. Key + barred gate (gate, not a door: you jump through once it's open).
8. Fall-through floor / pit shaft (the "go back down" part of the maze).

**Hazards**
1. Saw blade on a rail.
2. Arrow or dart trap in a wall (fires on a timer or when you pass).
3. Flame jet on a timer (on/off rhythm).
4. Falling spike (drops when you pass under it).
5. Crusher (slams down, then rises slowly).
6. Swinging blade / pendulum.
7. Rising danger (lava or water climbing the shaft): pressure to keep moving.

**Enemies (by role)**
1. Shooter: archer or mage on a platform, fires from range (the combat-room enemy the user described).
2. Flyer: bat in a wave pattern, or swooping at you.
3. Spiky / unstompable: flying into it hurts; only the thrown sword works.
4. Hopper: jumps toward you.
5. Shielded: blocks from the front; hit from behind or above.
6. Charger: rushes along its floor when you're on it.
7. Spawner / nest: makes slimes until destroyed.
8. Ceiling dropper: a spider that drops when you're below.
9. Bomber: explodes when killed (stay clear).

**Temporary items (rewards on the risky path)**
1. Shield bubble: absorbs 1 hit.
2. Long sword: more throw range (the planned range upgrade).
3. Extra air jump (for N jumps or one floor).
4. Slow-motion aiming while holding.
5. Heart: +1 life.
6. Piercing sword: passes through enemies.
7. Coins / gems for permanent upgrades between runs.

**Room types**
1. Path rooms: up shaft, sideways corridor, drop room.
2. Fork room: two exits, risky vs safe (show the reward icon at the risky exit, like Hades).
3. Treasure / secret room (behind a breakable wall).
4. Combat room (open box, enemies pop in, exit opens when cleared).
5. Shop / rest room.
6. Challenge room (timed or no-damage, for a reward).
7. Boss room at the end of a stage.

### Batch 1 built (2026-11-27): new pieces, placeholder art

User: "mete todo para agregarle variedad al juego". Placeholder sprites from the reference packs (`Assets/Textures/Placeholder/`, see its README; the trap pack is non-commercial only, so replace before release).

| Char | Piece | Behaviour |
|---|---|---|
| `c` | Crumbling ledge | Shakes 0.5 s after you stand on it, falls, back after 3 s |
| `P` | Moving platform | One-way, slides side to side, turns at stone, carries you |
| `J` | Spring | Touch it falling: launches you ~14 cells up |
| `W` | Fan | 10-cell updraft column: you float up |
| `K` | Breakable bricks (2×2) | Solid; the sword (thrown or dive) breaks them |
| `O` | Saw on a rail | Slides along its whole row between walls; touch = hit |
| `D` | Drop spike | Hangs from a ceiling; shakes and falls when you pass under; comes back |
| `A` | Arrow trap | Under a ceiling; fires an arrow down every 2.4 s (arrows stop at ledges) |
| `b` | Bat | Flies side to side in a wave; 1 hp |
| `H` | Shooter (spiky) | Stands still, fires at you when it can see you; flying into it hurts, only the sword works |
| `+` `u` `x` | Heart / shield / long sword | +1 life / blocks one hit (pops you up) / +4 throw range; shield and sword last until you lose a life |

- **Combat rooms redone:** open, 25 tall, platforms every 4 cells on alternating sides. Enemies are hidden until you land in the room, then pop in one by one ("Fight!"), and the bars open when all are dead. Three arenas mixing slimes, bats and shooters.
- **9 new rooms:** Springs, Moving planks, Crumble climb, Saw sweep, Updraft, Arrow gallery, Bat cave, Treasure (bricks + items), Mixed.
- The simulator counts crumbling ledges and moving platforms (at their start) as ledges, bricks and arrow traps as stone, and ignores the rest.
- Next: batch 2, maze floors with a risky/safe fork.

## Direction change (2026-11-27): 30 days, levels, RPG hero

User: same gameplay as POINPY, but the goal is an **RPG hero you level up and buy weapons for**. **Deadline: 30 days or less (by ~2026-12-27).** **Not a roguelike anymore: handmade levels.** Cut art scope hard; art effort goes to the **hero and his weapons**, platforms stay simple. Tired of purple.

- **Environment art:** Kenney 1-Bit Platformer Pack (CC0, 16 px, white on transparent), recoloured to two colours per world. Enemies, spikes, fans, springs, platforms, keys, doors, hearts and gems all come from it. Mock: `Art/Reference/Palette_Concepts.png` (4 palettes, knight in full colour on top).
- **Hero + weapons:** the user's own art, full colour, the only detailed art in the game.
- **Levels:** a level = a fixed list of rooms (the room system and simulator stay; the random stacking goes).

### Cell-grid levels (2026-11-27, from the user's sketch)

User: too many spikes and pass-through ledges; wants levels that move you side to side, up and down. Sketch: 4 cells (2×2), each a path piece (straight, L, T, rotated), with at least one entry and one exit joining the previous block.

- **Grid 2 cells wide; every 2×2 block is a chunk** (camera bounds and checkpoint). The path climbs from the bottom: in each row it may cross sideways, then goes up. Extra links (50% per chunk) make T pieces and second routes; cells left out become dead-end side rooms with a reward.
- **Cell 20×20.** Open sides: U ceiling gap (x 7–12), D one-way hatch (same x; drag down to drop through), L/R doorway at floor level (y 1–5). Stone slabs inside; wooden ledges only as hatches.
- **11 pieces** in `Assets/Resources/Cells/Castle_Cells.json`, written and checked by `LevelServer/cells.py` (every open side reaches every other in the simulator). Mirrored pieces cover L↔R.
- **Only slimes hurt:** no spikes or traps in these levels. **Slimes spit:** they stop, puff up for 0.4 s and lob a glob in an arc when they can see you within 10 cells (every ~3 s).
- In the test app: "Castle_Cells (cells)", first in the list; New = another layout.

### Controls v6: POINPY style (2026-11-27)

User's description of POINPY: jumps refill on the ground (more later); aiming slows time; hitting a wall = a small extra jump, not a physics bounce; the jump is always full power, only the direction changes; tap = bash down (here: sword plunge like Toon Link's down-air).

- **Swipe anywhere** to aim (direction of the swipe); **time slows to 30%** while aiming (`aimSlowMo`); release = full-power jump. Swipe back to the start = cancel.
- **Ground jump is free; `airJumps` extra jumps in the air** (1 for now; upgrades later), refilled on landing and when the sword hits something. The arc turns grey with no jumps left.
- **Wall hop:** touching a wall in the air = a hop away from it (9 side, 15 up), shown in the arc.
- **Tap in the air = plunge:** straight down at 36 cells/s, sword first; hitting an enemy bounces you up (55% of a jump) and refills air jumps. **Tap on the ground = throw the sword** (kept so there's a ranged attack).
- Swipe straight down on a wooden ledge still drops through it.
- The simulator checks cell pieces with full-power jumps and wall hops only (no air jumps counted); all 11 pass.
- Parameters are first guesses. Plan: measure POINPY from a screen recording (frames) and tune.

## Assets to reuse

- All current art is editable: PNGs plus 11 `.aseprite` sources in `Assets/Textures/`. 16 pixels per unit, player frames 20×20.
- Cal (current player) would be replaced or reskinned as the knight.

## Hallway cells, camera lean, slime aggro (2026-11-28)

- **Cells are drawn, not slab-built** (`LevelServer/cells.py`, `art()`): tunnels, shafts, shelves and pockets carved
  out of stone. 13 pieces: DU snake, DU chimney, LR bridge, LR two lanes (safe upper lane with a heart vs. lower lane
  with a slime), RU zigzag, DR vault, DRU fork, LRU chimney, DLR hall, DLRU hub, D nook, U pit, R nook.
  Rules: floors at most ~9 cells apart (a full jump rises ~11), tunnels at least 4 tall, openings at the fixed spots.
- **Camera lean while aiming**: the camera slides `aimLook` cells (default 5, level file can override) toward the
  aimed direction, in real time (not slowed), and may peek past the room. Clamped to the level edges.
- **Slime**: windup 1.2 s. Get farther than `loseRange` (13) or behind stone during the windup and it gives up.

## Chunk path: side exits, no straight climbs (2026-11-28)

- The level is a path of 2x2-cell chunks on a grid `chunkCols` (2) chunks wide. Each step goes **up or sideways**
  (`sideChance` 0.4), never down, never back into a used chunk. The last chunk exits up through the roof.
- Inside a chunk the **exit cell is never above the entry cell**. When the column is forced (entering from below
  in the same column as a side exit, ~1 in 4 levels), the path makes a U-turn through the other column instead.
- Chunks off the path are solid stone. `roomEntries` in the level data = respawn spot per chunk (just inside its
  entry). `Assets/Editor/CellSmoke.cs` checks 200 seeds (every cell gets a piece, every respawn stands on floor).
- 4-5 chunks per level now (was 3-4) since some go sideways.

## Vines, vine shafts, puzzle rooms, big slimes (2026-11-30, user's sketch)

- **Vines (`V` in a piece = stone covered in vines; art: the vine in `Castle_Tileset_Big.png`, sliced as `CastleBig_vine`).**
  Touch a vine in the air (jump into it, or fall along it) and the knight **clings**: he stops, no gravity, jumps
  refill. The next jump goes from the vine like from the ground (free, doesn't use the air jump). Jumping straight up
  a vine climbs it (he grabs again when he starts to fall). Tap = drop off with a plunge. Vines never wall-hop you;
  plain stone still does. A hanging knight counts as standing for enemies: a bat touching him hurts.
  Code: `Player/WallCling.cs`, `Levels/Vine.cs`; tunables `regrabDelay` (0.2 s), `reach`.
- **Room order:** `roomPattern` in `Castle_Cells.json` = `slime,puzzle,slime,vine` (repeats along the path).
  - **Puzzle rooms:** puzzle pieces only (fall back to slime pieces for a missing shape), one route: no branches, no
    side rooms (unused cells are stone). Pieces: RU spike pit (the sketch: spike floor, ceiling spikes, slime on a
    floating platform, vine up the wall to the exit), DR vine pillar, LR vine pillar, DU spike shelf.
  - **Vine rooms (vertical):** the path climbs into them and out of them; one straight shaft 2 cells tall (40), the other
    column stone. Pieces: DU vine zigzag, DU vine chimney, with bats patrolling across.
- **Big slime:** `bigSlimeChance` 0.5 = half the slime rooms turn one of their slimes into a big slime (`N`).
- Simulator: `V` is stone, and touching it moving in or falling = a cling spot you jump from. Every piece passes. Some
  puzzle pieces can also be crossed without vines by a well-timed wall hop (the vine is the easy way).

## Stone art, finer taps, sunken spikes (2026-12-01)
- **Stone from the user's PSD** (`Art/Castle_Tileset_Big.psd`, exported to `Castle_Tileset_Big.png`; rows 0-2, cols 0-2 = one 48×48 block): cut into 8 px pieces, 1 cell each. Border pieces are what the knight stands on or hits; 1 cell of brick inside them; the middle is the void. The void also fills everything outside the rooms (no collider). Each cell is drawn from 4 quarters picked by its neighbours (`LevelLayout.StoneArt`, `LevelTiles.Stone`), so 1-cell-thin ledges and pillars get edges on both sides. Inner (concave) corners have no art yet: they reuse the outer corner block.
- **Tap moves ~1 cell** (was 3) for fine positioning: `KnightRoll.tapSpeed` 6.5 × `tapTime` 0.15.
- **Spikes sit one cell lower than the floor beside them** (user: "spikes only in lowered platforms, so that they're not sitting on the same level"): `cells.py` `sink_spikes` moves every floor `^` down into the stone under it. Cell pieces only; stage layers (`Layers/Castle.json`) and `Level_01` unchanged.
- **Tileset v2: `Art/Castle_Tileset_Bigger.psd`** (256×256, exported to `Assets/Textures/Tilesets/Castle_Tileset_Big.png`; the code reads tiles by position, so moving things in the PSD means updating `LevelLayout`): stone block 48×48 at 0,0, room corners at 0,48 / 16,48 / 32,48 / 0,64, the 8×8 platform set (3×3 at 0,80; 4×4 at 24,64; single at 0,104), planks 64-111,0, back wall 128-175,0 and 144,80, chest 176,16, vine 72,96.
- **Two stone sets** (user: "full block at 16x16 ... and half tiles 8x8 ... combine them"): stone 3+ cells thick uses the big block (border, brick band, void, room corners); stone 1-2 cells thick (platforms) uses the 8×8 3×3 like a normal 3×3 (a 1-tall platform is its top row). Where a 1-tall platform meets a wall, the wall cell takes the 3×3's top middle (user's choice, no extra tile).
- `Art/Level Grids/`: every room piece, stage layer and Level_01 on a 16 px grid, flat colours, for drawing levels by hand (`make_level_grids.py`).

## Tile rules, 16 px stone (2026-12-02)
- User: tiles must join with the right piece for each combination, middles repeat; drawn by the user, not generated art.
- **Tileset v3: `Art/Castle_Tileset_Bigger2.psd`** (144×192, exported to `Assets/Textures/Tilesets/Castle_Tileset_Big.png`, same name so references stay): 48×48 block 0,0; 1-cell extenders 16×8 at 48,32 / 48,40 and 8×16 at 48,48 / 56,48; room corners 0,48 / 16,48 / 32,48 / 0,64; 3×3 8 px set 0,80; 32×32 set 24,64; clean 16×16 void 24,96; pillar 40,96-143; stairs 0-40,104-136; platforms and the walls they meet 0-80,144-191; planks 64-111,0; back wall 128,0, arches 96,128 / 112,128, arch top 112,48; chest 80,160; vine 65,96 (16×32).
- `Art/Tile Rules/make_16_only.py`: every situation a 16 px tile can be in is a case; each case has its tile from the sheet. Tests `Test_16px_*.png`; `make_8_mock.py` does the same at the real 8 px cells (16 px pieces plus 8 px strips for odd lengths, tests `Test_8px_*.png`). Reference only, the game reads none of it (user: no album, it's just a reference). User approved the 16 px look on 2026-12-02. The game still draws the old 8 px stone; next: an 8 px mock with the same case logic (extenders first, then stairs).
- `Art/psd_read.py`: reads .psd layers (Pillow only reads the saved preview and skips ZIP layers).
