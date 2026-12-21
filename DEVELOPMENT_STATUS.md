# Fortgila — Development Status

Last updated: 2026-12-21 (session 4)

## Overall progress

**~85%** — Session 4 fixed the VR loading/tracking bug and rebuilt the look
of the island (PBR textures, normal maps, detailed buildings, lighting).
**Still not verified on a real Quest 3S:** the head-tracking fix, controller
clicks, arm-swing feel, climbing, reload gesture, microphone voice and
on-device FPS. Everything testable on this PC (Windows build, standalone E2E,
Android build, APK manifest) passes.

## Session 4 — VR loading fix + realism overhaul

### Priority 1: why the headset stayed "floating in the menu"
Found by reading the code (cannot be seen on desktop because the desktop rig
uses mouse look):

- [!] **Head pose was never applied in XR.** `VRRig.TickXR()` read the two hand
devices but never read the head device and never moved the camera. There was
no TrackedPoseDriver either. On the headset the camera stayed at the rig
origin (ground level) with no head tracking, so the menu could not be used
and Play could not start. -> Fixed in `VRRig.cs`: the camera now follows the
OpenXR head pose (`centerEyePosition/Rotation`) every frame, with floor-origin
setup and a device-origin height fallback.
- [x] **Controller discovery hardened**: hands are found by device
characteristics (Right/Left Controller | HeldInHand) with an XRNode fallback;
Quest Touch Plus controller profile enabled for Android in OpenXR.
- [x] **Head-gaze UI fallback**: if the right controller is not tracked the
menu pointer comes from the head, and either trigger clicks.
- [x] **Diagnostics on screen**: menu bottom line shows `XR: ACTIVE  HEAD: OK
LEFT: OK  RIGHT: OK  ·  <n> FPS` (and logs `[FortgilaXR]` lines every 3 s).
- [x] **Menu flow re-checked on Windows**: Play -> queued 3 s -> match starts
with 30 players and the player stands on the terrain (E2E below).
- [ ] Verify head tracking, controller clicks and Play on the real headset
(blocked: no Quest attached to this PC).

### Priority 2: graphics realism overhaul (done, reviewed on screenshots)
- [x] `TexGen.cs`: 18 procedural PBR surfaces generated on device (128x128
  albedo + normal map from height + metallic/smoothness map): grass, sand,
  rock, snow, dirt, bark, foliage x2, plaster, shingles, trim, brick, wood,
  metal, glass, asphalt road, concrete, water.
- [x] URP Lit PBR materials with base map, normal map, metallic map, roughness
  per surface; glass and water transparent; metal metallic + rust patches;
  reflection cubemap generated from the sky gradient.
- [x] Bug found: Unity stripped the normal-map/metallic-map shader variants in
  the built player, so every textured surface rendered as a mirror (washed
  out ground, plastic look). Fixed by textured holder materials in
  `Resources/Shaders` (`FortgilaBuild.SetupURP`).
- [x] Bug found: terrain meshes cast shadows and self-shadowed the whole
  ground (shadow acne, ground only got blue ambient). Fixed by splitting each
  chunk into a no-shadow-cast terrain mesh and a shadow-casting props mesh.
- [x] Bug found: interior wood floor was below the concrete plinth. Fixed.
- [x] World-projected UVs in `MeshBuilder` (constant texel density), smooth
  terrain vertex normals, smooth radial foliage normals, displaced rock and
  foliage blobs.
- [x] Buildings rebuilt: concrete plinth, plank floor, doors ajar in real door
  openings, framed glass windows, brick or plaster walls per building, gable
  shingle roofs with overhang/ridge, timber gables and barge boards, chimney,
  porch. Towers, dock, crates, barrels and stone blocks added to towns, town
  cross roads with asphalt.
- [x] Lighting: warm directional sun with soft shadows (2048 map, 60 m,
  1 cascade), trilight ambient, skybox, fog, sky reflection cubemap.
- [ ] Not done: post-processing bloom/lens glare, baked lightmaps, reflection
  probes, SSAO, LOD groups (see Priority 3 notes below).

### Priority 3: performance notes
- [x] Textures 128 px + mips (~5 MB total), shared materials (one per
  surface), merged 4x4 chunk meshes, terrain does not cast shadows, single
  shadow cascade, no HDR, no additional lights, MSAA 2x.
- [x] World generation time on this PC: 0.33 s (texture + mesh build).
- [/] Frame rate on this PC desktop build: 72 FPS cap shown in menu; real
  Quest 3S FPS not measured (no headset).
- [ ] Object pooling: loot/props already pooled or merged; no new pooling
  added this session.
- [ ] LOD / occlusion culling: not added; geometry is merged per chunk so
  Unity frustum-culls whole chunks.


## Deliverables

| Item | Path | State |
|------|------|-------|
| Android APK (Quest 3S, standalone) | `Fortgila/Builds/Android/Fortgila.apk` | Built from current source, ARM64, signed with debug key |
| Windows test player | `Fortgila/Builds/Windows/Fortgila.exe` | Built from current source |
| In-app match server | `Assets/Fortgila/Scripts/Net/LocalServer.cs` | Standalone play on the headset, tested on Windows |
| Dedicated server (online play) | `Fortgila/Server/` | 12/12 tests pass |
| Unity project | `Fortgila/` | Unity 6000.0.85f2, URP, OpenXR |
| Docs | `Fortgila/README.md`, `Fortgila/Server/PROTOCOL.md`, this file | Updated |

## Current task

Session 4 is built and published (GitHub release v1.1.0). Next: install on the
Quest 3S and verify head tracking, menu clicks, spawning on the ground, arm
movement and on-device FPS. The menu bottom line shows the XR status and FPS
(`XR: ACTIVE  HEAD: OK  LEFT: OK  RIGHT: OK  ·  <n> FPS`).

## Master checklist

Legend: `[ ]` not started, `[/]` in progress / partly tested, `[x]` completed and tested, `[!]` needs fixing

### Unity project setup
- [x] Unity 6000.0.85f2 project with URP; packages resolve (URP 17.0.4, OpenXR 1.14.3, XR Management 4.5.4)
- [x] All client scripts compile (no `error CS`; batch-mode exit 0)
- [x] Main scene `Assets/Fortgila/Scenes/Main.unity` with `GameManager`
- [x] Editor tooling: `Fortgila/Setup Project`, `Build Android APK`, `Build Windows Test Player`

### Quest 3S compatibility / standalone
- [x] Android Build Support, OpenJDK 17, SDK (platforms 35/36, build-tools 36.0.0), NDK r27c, CMake 3.22.1 installed; Unity detects them
- [x] Player settings: IL2CPP, ARM64 only, min SDK 29, target SDK 36, Vulkan + GLES3, package `com.fortgila.game`
- [x] OpenXR loader + Meta Quest Support + Oculus Touch Controller Profile enabled (Android and Standalone)
- [x] APK manifest verified with `aapt` (permissions, `vr.headtracking`, `arm64-v8a`) and `apksigner` (debug cert) — previous build; manifest settings unchanged this session
- [x] **Standalone mode**: default server on the headset is "local" (the in-app server); no PC, no Wi‑Fi, no server process needed
- [x] Standalone mode tested on Windows through the real client network code: full match with 29 bots, all gameplay actions, death, spectating, results (no server process running)
- [ ] Install and run on a real Quest 3S (blocked: no headset attached, Developer Mode / ADB device not available here)

### Gorilla Tag movement
- [x] Arm-swing / push-off locomotion code (`GorillaPlayer.cs`) compiles and runs every frame in the desktop client without errors
- [ ] Climbing, jumping by arm motion, push-off feel (needs a headset / interactive test)
- [x] Desktop fallback rig (mouse look, mouse-drag hands) works for automated tests
- [/] Arm swing power setting wired to `GorillaPlayer.IgnoreArmPower`

### VR physics
- [-] Hand sphere contact against the World layer and velocity transfer implemented; not yet felt in VR
- [-] Sphere-cast body collision with wall sliding implemented; not yet tested on slopes interactively
- [-] Water float/wade implemented; not yet tested interactively

### Weapon handling
- [x] Procedural models for pistol, SMG, rifle, shotgun, sniper (`WeaponCatalog.cs`)
- [x] Equip / holster / switch flow verified (`held=ar`, `held=sniper`, `held=smg` after pickup)
- [/] First-person pose tuned (`restPos`), still blocky primitives

### Shooting and reloading
- [x] Hitscan fire through the network path: pistol shot accepted, ammo 36 → 35 (both standalone and online modes)
- [x] Flat-plane fix: client sends height above terrain and flat aim direction, so shots and hits work on hills/mountains (`Island.ToFlat` / `FlatDir` / `FromFlat`)
- [/] Recoil, tracers, muzzle flash code compiled; visual effect not reviewed in motion
- [ ] Manual reload gesture (eject mag, insert mag, rack bolt) — code exists (`WeaponController.ReloadTick`), never exercised
- [x] Server hit validation, damage, headshots, shield, kills, victory (server tests + bots damage the player in client runs)

### Building mechanics
- [x] Wall placement: cost 10 deducted, piece spawned in world (standalone and online)
- [x] Wall edit to door: damage −25 % applied, HUD/log confirmed (standalone and online)
- [x] Structures take damage and break: wood wall (112 hp after edit) broken in 2 hits of 60, salvage +5 materials (standalone and online)
- [/] Ghost preview, 3 m snapping, 90° rotation, window edit: code exists, not yet exercised by the test
- [x] Build positions are sent as height above terrain, so building on hills passes the server range check

### Inventory system
- [x] Inventory sync verified: starting pistol + 36 light ammo, pickup updates, weapon equip
- [/] Backpack panel code exists; not yet clicked/verified on screen
- [x] Drop materials: wood −10, new loot pile appeared on the ground (lootCount 257 → 258), verified in both modes
- [x] Heal items: pickup (bandage / medkit), USE button action verified — item count down, HP/shield updated by server

### Loot system
- [x] 260 loot items spawned on match start and created in the client
- [x] Pickup verified: wood (45), rifle, SMG, sniper, medkit, bandage; beacons removed
- [x] Loot on terrain keeps correct height (client places from x/z; server uses horizontal distance)

### Island map
- [x] Procedural island generated at runtime; reviewed in screenshots: grass hills, rocky mountain, trees, cabins, lake, shore, ocean, sky
- [x] 6 towns, abandoned buildings, watch towers, pier, hidden cabins, lakes, river, forest clusters generated (code)

### Storm system
- [x] Server phases, shrinking, DPS and elimination (server tests and Node server; in-app server has the same logic)
- [x] Storm eliminated the player in a full match run (placement 17 of 30) and bots took storm damage (fast-storm standalone run)
- [x] HUD shows storm timer and SAFE/OUTSIDE state
- [/] Purple storm wall cylinder implemented; not yet seen in a screenshot

### Multiplayer networking
- [x] Dedicated Node.js WebSocket server (`ws` only), 12/12 tests
- [x] Online mode (PC server) re-tested with the flat-plane change: all gameplay markers OK, 0 errors
- [x] **In-app server** (`LocalServer.cs`): same JSON protocol as the Node server; welcome, queue, start, snapshots, inventory, fx, damage, elim, death, end, loot, build messages all verified
- [x] Remote players are lifted onto terrain from flat server positions (`Island.FromFlat`), so bots and spectated players stand on the hills instead of at sea level
- [/] Remote weapon/held item sync via snapshot `held` field (data flows; remote weapon model not rendered)
- [ ] Two real human clients in one match
- [/] Voice chat: server relay tested; client capture/playback compiled; disabled in standalone mode; not tested with microphones

### 30-player matches
- [x] 30 players (29 bots for one human), deterministic spawns and loot, storm, eliminations, victory (Node server + in-app server)
- [x] Full match played to the results screen (standalone mode, fast storm): `DEATH placement=29 by=Bananaman` → `MATCH_END winner=Tower placement=29`
- [x] Bot avatars rendered on the island in the spectate screenshot

### Matchmaking
- [x] Queue + lobby countdown (Node server tested; in-app server 3 s countdown verified by log `queued count=1 startsIn=3000` and `MATCH_STARTED`)

### User interface
- [x] Main menu, HUD rendered and readable in screenshots
- [x] SERVER row shows `STANDALONE (this device)` when in local mode; `CHANGE` accepts `local` / `standalone` / `solo` or a `ws://` address
- [x] Results screen reviewed: ELIMINATED, winner, placement #29/30, kills, top 5 list, RETURN TO MENU button
- [x] Spectate camera now stands on the terrain next to the spectated player (water-level bug fixed)
- [x] Left hand **Y / X** now really switches spectated players (was shown but not wired)
- [/] Lobby, Settings, Backpack, Build palette panels constructed at startup without errors; not individually screenshotted
- [ ] Mobile keyboard input for name/server on Quest (`TouchScreenKeyboard`) on device

### Audio
- [x] Procedural SFX bank (17 synthesized clips) initialized without errors
- [ ] Sounds listened to in VR (cannot verify on this machine)
- [/] Voice chat client implemented (push-to-talk left trigger, 16 kHz PCM16, 40 ms frames, spatial playback)

### Graphics optimization
- [x] URP mobile pipeline asset assigned; shadows, fog, procedural sky; terrain and scenery merged into 16 chunk meshes with one collider each
- [x] Shaders kept in build via holder materials in `Resources/Shaders`
- [/] In-app server cost on the headset (29 bots, 260 loot, 10 Hz snapshots) not measured on device
- [ ] Android device frame rate at 72 Hz target (blocked: no headset)

### Testing
- [x] Server: `npm test` → 12 pass, 0 fail
- [x] Unity compile (batch mode)
- [x] Windows online E2E (`Tools/client-smoke.sh` + AutoPilot): INV, FIRE, LOOT, BUILD, EDIT, BUILD_DESTROY, WEAPON_PICKUP, HEAL_PICKUP, USE, DROP, AUTOPILOT_DONE — all OK, 0 errors
- [x] Windows standalone E2E (`-fortgilaLocal -fortgilaTest -fortgilaScript`, no server process): all of the above OK
- [x] Windows standalone full match (`-fortgilaLocal -fortgilaFastStorm -fortgilaScript`): death → spectate → results; screenshot reviewed
- [x] Windows online full match with fast storm (`STORM_SPEED=8`): death by storm → spectate → `MATCH_END winner=Fang placement=17`; results screenshot reviewed
- [x] Screenshot review: main menu, in-match HUD, results screen (standalone)
- [ ] On-device test on Quest 3S

### APK building and distribution
- [x] `Fortgila/Builds/Android/Fortgila.apk` rebuilt from current source (includes the **UPDATE · GITHUB** menu button)
- [x] Source published to public repo `https://github.com/jkdka926-glitch/fortgila`
- [x] Release `v1.0.0` with asset `Fortgila.apk` (32,300,243 bytes); download checked without login: HTTP 200, same size
- [x] Menu button **UPDATE · GITHUB** opens `https://github.com/jkdka926-glitch/fortgila/releases/latest` in the browser (button seen in Windows menu screenshot; opening on the headset not tested)
- [x] `Tools/publish-release.sh` — one command to commit, push and upload a new APK release
- [ ] Download + install from the GitHub link inside the Quest browser (needs the headset)

## Completed features (tested)

**Standalone run (no server process), log markers:**
- `[FortgilaTest] boot ok, target local local=True`
- `[Fortgila] welcome id=1 online=1` / `queued count=1 startsIn=3000`
- `[FortgilaTest] MATCH_STARTED id=m1 you=1 players=30 bots=29 loot=260`
- `[FortgilaTest] SNAPS_OK count=5 alive=30 stormR=520`
- `INV weapons=pistol light=36` · `FIRE OK 36→35` · `LOOT OK kind=wood mats=45/0/0`
- `BUILD OK pieces=1` · `EDIT OK edit=door hp=112` · `BUILD_DESTROY OK hits=2 mats=40/0/0`
- `WEAPON_PICKUP OK kind=ar held=ar` · `HEAL_PICKUP OK kind=medkit` · `USE OK items 2→1`
- `DROP OK kind=wood n=10 lootCount 257→258` · `AUTOPILOT_DONE`

**Standalone full match (fast storm):** `MATCH_STARTED` … eliminated by Bananaman at placement 29 → `MATCH_END winner=Tower youWon=False placement=29`. Screenshot: results screen on the mountain slope with a bot avatar nearby, lake and shore behind.

**Online run (PC Node server), all markers OK**, including `USE OK item=bandage items 1→0 hp=94`.

**Session 4 checks (after the XR + graphics changes):**
- Unity compile + Windows build: OK (0 errors). Android build: OK (0 errors), APK 32,697,627 bytes, sha256 `9d3426291c4ffc40…`, ARM64, SDK 29/36, VR category + headtracking + OpenXR permissions present.
- Standalone E2E on Windows: all steps OK again (`FIRE OK 36→35`, `LOOT OK brick`, `BUILD OK`, `EDIT OK edit=door hp=188`, `BUILD_DESTROY OK hits=4`, `WEAPON_PICKUP OK ar`, `HEAL_PICKUP OK bandage`, `USE OK`, `DROP OK`, `AUTOPILOT_DONE`), no exceptions.
- World generated in 0.33 s (textures + meshes) on this PC. Menu shows `72 FPS` cap and the XR status line.
- Screenshots reviewed: menu (beach, grass and rock hill, village), town street (brick hall with framed glass windows, wooden door, concrete plinth, asphalt road, dirt ground, trees), interior (brick walls, plank floor), flat-colour diagnostic views.
- Not tested on the Quest 3S: head tracking, controller buttons, Play click, spawn height, arm movement, on-device FPS.

## Known bugs / risks

- Everything VR-hardware-specific is untested: hand tracking input on Quest, reload
  gestures, controller UI clicks, microphone permission flow and voice playback,
  real frame rate, and the CPU cost of running the in-app server (bots + snapshots)
  alongside rendering on the headset.
- Online play with more than one human is untested (matches are one lobby; bots fill).
- Voice chat is not active in standalone mode (single player) and is untested with microphones.
- Bots walk in 2D on the island and do not climb; they have simple capsule avatars and
  do not show their weapon.
- Weapon models are blocky primitives; hands are simple shapes.
- Storm wall visual not yet seen; lobby, backpack, settings and build palette screens
  not yet screenshotted; manual reload gesture not exercised.
- In-app server ignores the shared storm phases under `-fortgilaFastStorm` only (test flag).
- Recovery from a lost connection in online mode returns to the menu and reconnects; not separately tested.
- APK is signed with the Unity debug keystore; for distribution configure your own keystore.
- Terrain does not cast shadows (prevents self-shadowing of the ground); hills do not shadow valleys.
- No post-processing (bloom/lens glare), baked lightmaps, reflection probes or LOD groups yet.
- Foliage, rocks and buildings are merged into per-chunk meshes; no per-object culling inside a chunk.
- Debug-only flags for screenshots: `-fortgilaSpawn x,z,yaw` (move viewpoint), `-fortgilaFlatMats` (flat terrain colours).

## Important decisions

- Engine: Unity 6000.0.85f2, URP, OpenXR (Meta Quest Support + Oculus Touch
  Controller Profile). No Meta XR SDK; input read from `UnityEngine.XR.InputDevices`.
- **Two server implementations, one protocol:** `Server/` (Node.js, for online play
  on a PC/internet host) and `Assets/Fortgila/Scripts/Net/LocalServer.cs` (in-app,
  same rules, for standalone play). `NetClient` picks the in-app one when the URL is
  `local` (default on Android), otherwise it opens a WebSocket.
- Server space is a flat plane (y = 0 = ground). Client converts with
  `Island.ToFlat` (player position, shot origin, flat aim direction, build position)
  and `Island.FromFlat` (remote players, build pieces). Loot is placed on terrain
  by the client from x/z.
- Runtime-generated world, weapons, UI, audio and FX; only shader holder materials are assets.
- Test flags: `-fortgilaTest` (auto-queue), `-fortgilaScript` (AutoPilot gameplay actions),
  `-fortgilaLocal` (force in-app server on Windows), `-fortgilaFastStorm` (fast storm, implies local).
  Server env: `PORT`, `MAX_PLAYERS`, `BOT_FILL`, `LOBBY_COUNTDOWN_MS`, `STORM_SPEED`.

## Next steps

1. Install the new APK (GitHub release v1.1.0 or `adb install -r`), start
   **Fortgila** from Unknown Sources. The menu bottom line must read
   `XR: ACTIVE  HEAD: OK  LEFT: OK  RIGHT: OK`. Point with the right controller
   and press TRIGGER on **PLAY**: after 3 s the match starts with you standing on
   the island. Check movement, climbing, reloading, UI clicks, frame rate.
2. If the in-app server is slow on device: reduce bot tick cost, snapshot rate or
   loot count for standalone.
3. Test online mode from the headset against the PC server (SERVER → CHANGE →
   `ws://<PC-IP>:7777`), including voice.
4. Screenshot/review the lobby, backpack, build palette, settings panels; polish
   weapon/avatar models; exercise the manual reload and build rotation in AutoPilot.
5. Update this document after each step.
