# Fortgila — VR Battle Royale

Gorilla Tag-style arm-powered movement meets Fortnite-style battle royale:
30 players drop on one large island, loot weapons and materials, build walls,
floors, ramps and roofs, and fight through a shrinking storm. Built for the
**Meta Quest 3S** (standalone Android), with a Windows desktop build used for
development and automated testing.

Live checklist, test results and known bugs: [DEVELOPMENT_STATUS.md](DEVELOPMENT_STATUS.md).

## Latest changes (session 9)

- **Ground-contact hitbox halved**: the player body sphere in `GorillaPlayer` is
  now r 0.15 m with its center 0.15 m above the feet (was r 0.30 m / center
  0.30 m). It stays on the ground under the player; hand spheres are unchanged.
- **Imported weapon models**: all custom procedural gun models were removed.
  Weapons are imported `.glb` models from **vinish.dev** (CC BY 4.0, credit in
  `Assets/Fortgila/Resources/Weapons/CREDITS_WEAPONS.txt`, SETTINGS and here):
  pistol, assault rifle, SMG, shotgun, sniper, combat knife and LMG. They load
  via the glTFast 6.6.0 package with their own textures, real scale, +Z forward.
  The knife and LMG models are imported and mapped in `WeaponCatalog`, but the
  game has no knife/LMG weapon type yet (only pistol, SMG, rifle, shotgun and
  sniper exist in the network protocol).
- **Controller calibration during loading**: a calibration screen detects both
  Quest controllers, asks the player to hold them forward with palms down,
  captures each controller's pose, calculates a separate rotation offset per
  hand (clamped to 45 degrees), applies it to the virtual hands and saves it.
  The menu opens only after calibration is done or skipped. SETTINGS has a new
  **RECALIBRATE CONTROLLERS** button. The visible first-person hands now use
  the mapped hand rotation (grip -> hand axes -> calibration).

## What is in this folder

| Path | Contents |
|------|----------|
| `Assets/Fortgila/Scripts/` | All game code (C#): movement, weapons, building, inventory, loot, island, storm, UI, voice, networking |
| `Assets/Fortgila/Editor/FortgilaBuild.cs` | Editor setup, main-scene generator, Windows and Android builds |
| `Assets/Fortgila/Scenes/Main.unity` | The only scene; everything else is built at runtime by `GameManager` |
| `Assets/Fortgila/Resources/Shaders/` | Holder materials that keep URP shaders in the player build |
| `Assets/Fortgila/Resources/Weapons/` | Imported third-party weapon models (vinish.dev, CC BY 4.0) and their credits file |
| `Assets/XR/`, `Assets/Settings/` | OpenXR settings (Meta Quest Support, Touch controllers) and URP mobile pipeline |
| `Server/` | Authoritative Node.js WebSocket server, protocol doc and tests |
| `Tools/client-smoke.sh` | Runs the Windows test build against the local server |
| `Tools/screenshot.ps1` | Starts the Windows player and saves a screenshot (optional log marker wait) |
| `Builds/` | Build output (Windows test player, Android APK) |

## Technology

- **Unity 6000.0.85f2** (Unity 6 LTS), Universal Render Pipeline (URP 17.0.4).
- **OpenXR** via XR Plug-in Management (`com.unity.xr.openxr` 1.14.3) with the
  **Meta Quest Support** feature and **Oculus Touch Controller Profile**.
  No Meta XR SDK is required; hand and controller input is read through
  `UnityEngine.XR.InputDevices`.
- **Networking**: dedicated authoritative Node.js server (`ws` only), JSON over
  WebSocket. Protocol: [Server/PROTOCOL.md](Server/PROTOCOL.md).
- **Voice**: push-to-talk, PCM16 16 kHz, 40 ms binary frames relayed by the server.
- World, buildings, UI, effects and sound are generated from code at runtime.
  The only external art assets are the weapon models in
  `Assets/Fortgila/Resources/Weapons/` (vinish.dev, CC BY 4.0; imported with
  the `com.unity.cloud.gltfast` 6.6.0 package).

## Third-party credits

- Weapon 3D models: "Pistol", "Assault Rifle", "Submachine Gun", "Pump
  Shotgun", "Sniper Rifle", "Combat Knife" by vinish.dev
  (https://vinish.dev/free-3d-models/), CC BY 4.0; "Bipod Light Machine Gun"
  by vinish.dev (https://vinish.dev/free-3d-models/machine-guns-and-launchers/),
  CC BY 4.0. Files were renamed only.

## Requirements

1. **Unity 6000.0.85f2** with modules: *Android Build Support* (includes Android
   SDK & NDK Tools, OpenJDK). In Unity Hub: Installs → Add modules.
2. **Node.js 20+** for the server (tested on Node 24).
3. A **Meta Quest 3S** in Developer Mode, connected over Wi-Fi (or USB with ADB)
   to install the APK. Developer Mode is enabled in the Meta Horizon phone app:
   headset → Settings → Developer.

## 1. Play standalone on the Quest (no PC needed)

The match server is built into the app (`Assets/Fortgila/Scripts/Net/LocalServer.cs`).
On the headset the SERVER row shows **STANDALONE (this device)** by default and
**READY** starts a full 30-player match with bots inside the headset. No PC, no
network and no server process are needed.

### Optional: online play through the PC server

```bash
cd Fortgila/Server
npm install
npm start            # ws://0.0.0.0:7777, health check: http://127.0.0.1:7777/health
```

Environment variables: `PORT` (7777), `MAX_PLAYERS` (30), `BOT_FILL` (30, bots
fill empty slots so every match has 30 players), `LOBBY_COUNTDOWN_MS` (8000),
`STORM_SPEED` (1; >1 shortens storm phases for tests).

To join a PC server from the headset: press **CHANGE** next to SERVER and enter
`ws://<PC-LAN-IP>:7777` (same Wi-Fi, port 7777 allowed in the PC firewall).
Enter `local` (or just press **CHANGE** and type `standalone`) to go back to
offline play. For internet play, run the server on a host with a public
address and use `ws://` or a TLS proxy with `wss://`.

## 2. Open and build in Unity

Open the `Fortgila` folder in Unity 6000.0.85f2. Menu **Fortgila**:

1. **Setup Project** — layers, URP asset, player settings (IL2CPP, ARM64,
   min SDK 29, Vulkan + GLES3), OpenXR loader, Meta Quest Support + Touch
   profile, main scene and shader holders.
2. **Build Android APK** → `Builds/Android/Fortgila.apk`.
3. **Build Windows Test Player** → `Builds/Windows/Fortgila.exe`.

Batch mode (no editor window):

```bash
UNITY="/c/Program Files/Unity/Hub/Editor/6000.0.85f2/Editor/Unity.exe"
PROJ="$(pwd)/Fortgila"
"$UNITY" -batchmode -quit -projectPath "$PROJ" -logFile "$PROJ/Logs/winbuild.log" \
  -executeMethod Fortgila.EditorTools.FortgilaBuild.SetupAndBuildWindowsBatch
"$UNITY" -batchmode -quit -projectPath "$PROJ" -logFile "$PROJ/Logs/androidbuild.log" \
  -executeMethod Fortgila.EditorTools.FortgilaBuild.SetupAndBuildAndroidBatch
```

(Adjust `UNITY` to your editor install path.)

## Graphics and XR notes (session 4)

- World surfaces use PBR materials built at startup by `TexGen.cs` (128 px
  albedo + normal map from height + metallic/smoothness map): grass, sand,
  rock, snow, dirt, bark, foliage, plaster, shingles, trim, brick, wood,
  metal, glass, asphalt, concrete, water. Textures are cached per material.
- Buildings have foundations, plank floors, real door/window openings with
  frames and glass, brick or plaster walls, shingle gable roofs, chimneys and
  porches. Towns have asphalt cross roads, crates, barrels and stone blocks.
- Sun: warm directional light with soft shadows; ambient trilight, fog and a
  generated sky cubemap for reflections. Terrain meshes do not cast shadows
  (avoids shadow acne); props do.
- The PBR shader variants are kept in the Android build by textured holder
  materials in `Resources/Shaders` (`FortgilaBuild.SetupURP`). Without them
  every textured surface turns into a mirror in the built player.
- XR: the camera follows the OpenXR head pose every frame in `VRRig.TickXR`.
  The menu shows a status line (`XR: ACTIVE HEAD: OK LEFT: OK RIGHT: OK · FPS`).
- Test helpers: `-fortgilaSpawn x,z,yaw` moves the viewpoint;
  `-fortgilaFlatMats` paints terrain biomes in flat colours; `Tools/crop.ps1`,
  `Tools/shrink.ps1` prepare screenshots for review; `DumpTextures` (editor
  batch method) writes the generated maps to `Logs/textures`.

## Hand alignment, collider/movement repair, home screen (session 7)

- **Controller -> hand rotation mapping (`VRRig`)**: Unity XR reads
  `deviceRotation` from the OpenXR **grip** pose. In that pose fingers point
  along grip **-Y** (not +Z), and +X is the palm normal. The old code used the
  grip rotation directly as the hand bone rotation, so virtual hands pointed
  backward / rolled 90 degrees. Two constants (`GripToHandR`, `GripToHandL`,
  from the OpenXR grip pose definition) now map hand bone axes (fingers +Z,
  palm -Y, thumb -X right / +X left) to grip axes (fingers -Y, palm +X right /
  -X left, thumb -Z). Hand rotation = `anchor.rotation * map`; the first-person
  model, remote arms, and the weapon mount (now in the hand frame) all use it.
  Desktop axis test `HAND_MAP OK`.
- **Colliders**: audit (`PlayerColliderDebug`, test builds only) shows the
  player has **0 Unity colliders, 0 Rigidbodies, 0 CharacterControllers**.
  There is no chest collider, so the oversized-chest theory is not the cause.
  The code shapes are one body sphere (r 0.30, center 0.30 above feet) and two
  hand spheres (r 0.115). Test builds show them as red translucent spheres.
- **Floating / glitching fixes (`GorillaPlayer`)**: the body sphere no longer
  collides with walkable ground (floor/slope normals > 0.55 are handled only by
  the ground ray), so uneven terrain no longer pushes the body up every frame;
  `Physics.SyncTransforms()` runs before hand/ground queries so hand contact
  sees the current tracked pose; the body-to-head leash is 0.62 m so roomscale
  walking drags the body along; standing floor assist reaches to 1.02 m above
  the feet (full strength at 0.62 m) so a standing player can push the air near
  the floor to walk; a fast down stroke jumps (boost 1.7x, cap 9 m/s); pulling
  down on a wall climbs; GRIP still holds/climbs; resting hands never suspend
  gravity.
- **Gorilla Tag locomotion research**: Another Axiom GorillaLocomotion (MIT) —
  hand velocity history, body moves opposite to the hand on the surface, launch
  from averaged hand speed, head/arm reach checks; plus OpenXR grip pose spec.
  Adapted to this project's own XR rig and sphere body (no rigidbody or extra
  prefab).
- **New automated physics checks** (`PlayerPhysicsTest`, desktop test build):
  `HAND_MAP OK`, `COLLIDERS playerColliders=0`, `GROUND_PUSH OK` (hand on pad
  dragged back moves body +0.28 m forward), `JUMP OK` (rise 0.47 m, lands),
  `WALL_PUSH OK` (rise 0.42 m), `CLIMB_HOLD OK` (grip holds, dy 0.00),
  `CLIMB OK` (rise 0.39 m). Gravity/respawn checks now use the real terrain
  collider height.
- **Home screen (`UIManager.BuildMenu`)**: adjusted to the supplied reference —
  white FORTGILA logo, top tabs, currency chips, SEASON 4 strip, green LEVEL 3
  badge with 150/150 XP, BATTLE PASS card, TIER 1 bar, three reference daily
  challenges (+500, empty checkboxes), monkey on the glowing platform with
  four empty squad slots, right GAME MODE / SQUAD / CHANGE MODE / SQUAD FILL /
  yellow **READY** button, bottom GLOBAL / INSPECT CHALLENGES bar. Windows
  screenshot reviewed; VR click not yet tested on hardware.
- Not tested on a Quest 3S (no headset connected).

## Articulated player model, finger tracking, movement fix (session 6)

- **Articulated monkey (`MonkeyModel.cs`)**: static body + head mesh (no legs)
  plus two skinned arms (shoulder, upper arm, elbow, forearm, wrist, hand) and
  4 fingers × 3 joints + a 2-joint thumb per hand. 2-bone IK bends the elbows
  naturally (remote players and first person); skin weights are 1-bone for low
  Quest cost; materials: fur + skin (plus dark/eyeWhite/eye on the body).
- **Finger tracking (`VRRig.UpdateFingers`)**: analog trigger -> index, grip ->
  middle/ring/little fingers, thumb from grip + primary button, secondary
  button curls the outer fingers; all values are smoothed. Desktop keys: J =
  right trigger, K = right grip, E/F = right buttons, Shift/Ctrl = left
  trigger/grip, Q/R = left buttons.
- **First person**: `VRRig` builds a monkey body without the head inside the
  rig; `MonkeyModel.UpdateFirstPerson` solves both arm IK chains from the head
  to the controller poses each frame, hand rotation = controller rotation.
  Visible in the VR lobby and in matches (desktop: matches only).
- **Floating / glitching fix**: `VRRig` now applies ONE tracking-space offset
  (`originYOffset`: 0 in Floor mode, 1.55 m in Device mode) to the head AND
  both hands, and retries Floor tracking origin after XR starts. Before, the
  head was lifted but the hands stayed at ground level, so hands were always
  "touching" the ground. `GorillaPlayer` now always applies gravity: only a
  hand moving faster than 0.35 m/s pushes a surface; resting hands do nothing;
  GRIP on walls holds/climbs; low hand swings near the floor push off the
  ground so standing players can move; ground detection uses a downward ray
  with height-field fallback and sticks to floors/slopes.
- **Multiplayer arm sync**: `in`/`snap` messages carry optional `lrot`, `rrot`
  (hand rotation quaternion) and `lc/li/rc/ri` (finger curls); bots use the
  default swing. Updated in `Protocol.cs`, `LocalServer.cs`, `RemotePlayers.cs`
  and `Server/src/match.js`.
- Automated tests: new `GRAVITY OK` check in `AutoPilot` (body lifted 3 m,
  must fall and land on the floor), all earlier checks still pass, server
  tests 12/12. Not yet tested on a Quest 3S.

## Lobby, avatars, movement and weapons (session 5)

- **Lobby** (`UIManager.BuildMenu`): Fortnite Chapter 1 style screen — dark
  navy background, top tabs (LOBBY highlighted yellow), player panel on the
  left (level, XP bar, season, Battle Pass, daily challenges), the 3D monkey
  character on a glowing circular platform in the center, game mode panel on
  the right (SQUAD, SQUAD FILL) and the big yellow **READY** button (called
  PLAY before session 7). Only READY works; the tabs and lobby controls are
  visual placeholders. Old
  menu tools (NAME, SERVER, SETTINGS, UPDATE, QUIT) are small footer buttons.
- **Gorilla avatar** (`MonkeyModel.cs`): monkey head with brow, muzzle, eyes,
  nostrils, mouth, ears and fur tufts; rounded torso; two long arms with hands,
  fingers and thumbs; no legs. Built as combined meshes (3 renderers per
  player). Used for the lobby character, remote players and (hands + fur
  forearms) the first-person view.
- **Locomotion** (`GorillaPlayer.cs`): push and swing hands on the ground,
  walls, trees and buildings to move; GRIP on a wall climbs; fast downward push
  jumps; momentum is kept in the air; strong friction on the ground stops
  sliding; sphere body with overlap push-out and sub-stepped sphere-cast
  collision. `Island.SafeSpawn` and `GorillaPlayer.SafeRespawnCheck` keep the
  player on solid ground and put them back on land if they fall out of the
  world.
- **Weapons** (`WeaponCatalog.cs`): multi-part models (receiver, rails, barrel
  and muzzle brake, curved magazine, stock, grip, trigger group, sights,
  scope with glass). Left hand near the foregrip steadies the weapon (two-handed
  aim, lower spread). New PBR materials: fur, skin, dark, eyeWhite, eye,
  gunmetal, polymer.
- **Map**: lighthouse and keeper hut added on the south-east coast.

## Install or update from GitHub (no cable)

The lobby footer has an **UPDATE** button. It opens the GitHub release
page in the headset browser:

- Release page: `https://github.com/jkdka926-glitch/fortgila/releases/latest`
- Direct APK: `https://github.com/jkdka926-glitch/fortgila/releases/latest/download/Fortgila.apk`

On the Quest: open the link (or press **UPDATE · GITHUB** in the game), download
`Fortgila.apk`, open it from the browser downloads / Files app and confirm the
install. Allow "install unknown apps" for the browser the first time.

To publish a new version after a change: build the APK, then run

```bash
bash Fortgila/Tools/publish-release.sh            # tag v<date>-<time>
bash Fortgila/Tools/publish-release.sh v1.1 "Notes"
```

It commits and pushes the source to the public repository and uploads
`Builds/Android/Fortgila.apk` as a release asset (it uses the GitHub login
stored in the Windows git credential manager).

## 3. Install on the Quest 3S (USB cable, optional)

1. Start the server on a PC in the same Wi-Fi network; find its IP (`ipconfig`).
2. Connect the headset by USB and run:
   `Server/../<Android SDK>/platform-tools/adb.exe install -r Builds/Android/Fortgila.apk`
   (or copy the APK to the headset and open it from the file manager).
3. Start **Fortgila** from *Unknown Sources* in the app library.
4. Press **PLAY**. The match runs on the headset itself: a short countdown
   starts, then a 30-player match (you + 29 bots) starts on the island. For
   online play with the PC server, press **CHANGE** next to SERVER first and
   enter `ws://<PC-IP>:7777`.

## Controls (Quest Touch controllers)

| Action | Input |
|--------|-------|
| Move | Push or swing your hands against the ground, walls and trees (no joystick walking) |
| Climb | Put a hand on a surface and pull yourself up |
| Jump | Push off the ground with a fast downward/outward arm motion |
| Fire | Right trigger (hold for automatic weapons) |
| Reload | Left hand to the magazine, press **grip** to eject it, press **grip** at the mag well to insert a new one, then hold **grip** at the bolt and pull your left hand back to rack it |
| Pick up loot | **Grip** with a hand near a glowing loot beacon |
| Build mode | Left hand **Y** button opens the build palette (wall / floor / ramp / roof and wood / brick / metal) |
| Place / rotate / edit | In build mode: right **trigger** place, right **grip** rotate 90°, right **A** edit your wall (door, window, clear) |
| Break structures | Punch a structure with a fast hand motion (or shoot it) |
| Backpack | Left hand **X** button |
| Voice | Hold left **trigger** in a match (push to talk) |
| UI | Point your right hand at a panel and press **trigger** |

## Desktop test build (no headset)

The Windows player falls back to a desktop rig when no VR runtime is present:

- Mouse: look. The mouse cursor clicks lobby buttons (PLAY etc.).
  **W/A/S/D** are not used for walking (movement is arm-powered).
- Hold **left mouse** or **right mouse** and move the mouse to sweep the right
  hand; hold **Shift/Ctrl** to sweep the left hand. Sweep hands on the ground
  while moving to push yourself forward.
- **Left mouse / J**: fire (trigger). **Right mouse / K**: grip.
  **E**: primary (A). **F**: secondary. **Q / R**: left primary / secondary.
  **T**: menu. **Esc**: release/lock the mouse.
- Automated smoke test: `bash Fortgila/Tools/client-smoke.sh 25`
  (starts the server if needed, runs `Fortgila.exe -fortgilaTest`, prints
  `[FortgilaTest]` markers). Add `CLIENT_ARGS="-fortgilaTest -fortgilaScript"`
  to also run `AutoPilot`, which fires, loots, builds and destroys a wall
  through the real network path and logs `[FortgilaScript]` markers.

## How the systems work

- **Movement** (`GorillaPlayer.cs`): the rig root is a kinematic sphere moved
  by velocity. Each hand sphere that touches the world layer adds its velocity;
  the average hand velocity (scaled by *arm swing power* in Settings) becomes
  the player velocity, reversed (push off), with extra friction on the ground.
  GRIP on a vertical surface holds a climb; sphere-cast collision slides along
  walls and pushes the body out of overlaps. Water floats the player. A body
  that ends up below the terrain respawns on solid land.
- **Weapons** (`WeaponController.cs`, `WeaponCatalog.cs`): procedural models;
  hitscan shots go to the server, which validates weapon ownership, cooldown,
  ammo and range, then ray-casts player capsules for damage and headshots.
  Reloading is a physical 3-step gesture with the left hand.
- **Building** (`BuildSystem.cs`, `BuildPiece.cs`): 3 m grid snapping, ghost
  preview, instant local prediction replaced by the server's piece, 90° rotation,
  door/window edits, health per material, salvage on destroy.
- **Inventory** (`Inventory.cs`, `UIManager.cs`): server-authoritative counts
  for 5 weapon slots, 4 ammo types, 3 healing items and 3 building materials.
- **Island** (`Island.cs`): height-field island with mountains, lakes, a river,
  beaches, six towns with enterable/ruined buildings, forest clusters, watch
  towers, a pier and hidden cabins. Terrain and scenery are combined into 16
  chunk meshes with one collider each to keep draw calls low.
- **Storm** (`Server/src/storm.js`, `GameManager.UpdateStorm`): five phases; the
  server shrinks the circle and applies DPS outside it; the client renders the
  wall and HUD timer from snapshots.
- **Networking** (`NetClient.cs`, `GameManager.cs`, `RemotePlayers.cs`): client
  sends input at 15 Hz, server sends snapshots at 10 Hz; remote players are
  interpolated. `LocalServer.cs` is an in-app copy of the authoritative server
  (same JSON protocol, same rules; `NetClient` just uses the URL `local`), so
  the headset plays standalone, and the Node.js server in `Server/` is used
  only for online play.
- **Coordinates**: the server simulates a flat plane (y = 0 is the ground).
  The client sends positions as height above terrain and lifts snapshot/build
  positions back onto the island (`Island.ToFlat` / `FromFlat`), so hits,
  shots and building work the same on hills and mountains.

## Server tests

```bash
cd Fortgila/Server && npm test
```

Covers connection, matchmaking, 30-player start, input sanitizing, snapshots,
shooting, damage, eliminations, victory, loot, healing, building, storm, bots,
voice relay, disconnects and `/health`.

## Known limits

- No real Quest 3S device was available on the build machine: on-device frame
  rate, hand tracking, reload gestures, UI ray clicks and voice chat are not
  yet verified on hardware. The desktop test build exercises the network,
  inventory, weapon, loot and building code paths.
- The game is not code-signed and has no store listing; install it via ADB or
  the file manager in Developer Mode.
- One island map. Standalone matches are you + 29 bots; the PC server is one lobby
  at a time (humans + bots to 30).
- Voice chat is push-to-talk with raw PCM and only works in online matches (the
  in-app standalone server is single player, so voice is off there); on LAN it
  works, but on high-latency internet connections it uses roughly 32 kbps per
  speaker and has no jitter buffer.
- Bots move on a flat 2D plane (no climbing/vertical aim), use the gorilla
  avatar with a simple arm swing and do not show a weapon.
- Meta XR SDK specific features (hand tracking, passthrough, haptics) are not
  used; the game uses OpenXR + Touch controllers only.
