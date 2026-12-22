# Fortgila — Development Status

Last updated: 2026-12-21 (session 9)

## Session 9 — Ground-contact hitbox halved, imported weapon models, controller calibration

Status: code implemented, Windows build + automated desktop tests pass, Android
APK built. **NOT tested on a Quest 3S** (no headset on this PC), so every
in-headset test item stays open.

### 1. Ground-contact hitbox cut in half
- The ground-contact hitbox is the player **body sphere** in `GorillaPlayer.cs`
  (there is no Unity collider on the player: audit shows 0 player colliders,
  0 Rigidbody, 0 CharacterController).
- Original size (session 8): radius **0.30 m**, center **0.30 m** above the feet
  (diameter 0.60 m, 0.60 m tall sphere sitting on the floor).
- New size: radius **0.15 m**, center **0.15 m** above the feet (50% of the old
  dimensions). The sphere stays on the ground under the player and stays below
  the arms/torso. Hand spheres (r 0.115 m) are unchanged.
- Overlap check: the body sphere (0.00 - 0.30 m) never overlaps the hand
  spheres; no other player colliders exist. `PlayerColliderDebug` now logs
  `bodySphere=r0.15 centerOffset=0.15`.
- Verified on desktop: GRAVITY OK, RESPAWN OK, GROUND_PUSH OK, JUMP OK,
  WALL_PUSH OK, CLIMB_HOLD OK, CLIMB OK. Not verified inside VR.

### 2. Custom weapon models removed, imported third-party models used
- All procedural gun code (boxes/cylinders/tubes) was removed from
  `WeaponCatalog.cs`. No gun geometry is made in code any more.
- Source: **vinish.dev** free weapon models, **CC BY 4.0** (credit required,
  commercial use allowed, no login). Files: `Assets/Fortgila/Resources/Weapons/`.
- Imported with the **glTFast 6.6.0** Unity package, original PBR textures and
  materials, real size in metres, +Z forward, grip down. Measured lengths match
  the asset pages (pistol 0.205 m, SMG 0.704 m, rifle 0.883 m, shotgun 1.027 m,
  sniper 1.327 m, LMG 1.18 m, knife 0.33 m); scale factor 1.00 on all.
- Models:
  - pistol.glb - "Pistol" (active weapon `pistol`)
  - ar.glb - "Assault Rifle" (active weapon `ar`)
  - smg.glb - "Submachine Gun" (active weapon `smg`)
  - shotgun.glb - "Pump Shotgun" (active weapon `shotgun`)
  - sniper.glb - "Sniper Rifle" (active weapon `sniper`)
  - lmg.glb - "Bipod Light Machine Gun" (imported + catalog entry, see note)
  - knife.glb - "Combat Knife" (imported + catalog entry, see note)
- Gameplay integration: real `Magazine` / `Slide` / `Pump` / `Charging_Handle` /
  `Bolt` nodes are used for recoil and reload checks; empty anchor transforms
  mark muzzle, magazine, bolt and foregrip. Weapon holder stays in the hand
  frame; rest offset unchanged. First match screenshot shows the imported
  textured pistol in the right hand.
- Credit: `Assets/Fortgila/Resources/Weapons/CREDITS_WEAPONS.txt`, README and
  the in-game SETTINGS panel.
- **Note:** the game has no LMG or knife weapon type yet (only pistol, SMG,
  rifle, shotgun, sniper exist in the network protocol). Their models are
  imported and mapped in `WeaponCatalog`, but they are not selectable in a
  match. Adding new weapon types (knife melee) would change gameplay and the
  server protocol, so that was not done here.

### 3. Automatic controller calibration during loading
- New `Player/ControllerCalibration.cs`, created by `GameManager`, UI panel in
  `UIManager` (`BuildCalibration`).
- Loading shows the calibration panel instead of the menu. It detects both
  Quest controllers (tracked pose valid), asks the player to hold both
  controllers in front of them pointing forward, palms down, waits until they
  are still, captures the grip rotation of EACH hand separately, calculates a
  rotation offset per hand (mapped grip pose -> fingers forward / palm down,
  clamped to 45 degrees so a hand can never flip upside down) and applies it.
- Offsets are saved in PlayerPrefs (`fg_calL_*`, `fg_calR_*`) and loaded at
  every start. The menu opens only after calibration is done or skipped. If no
  controllers are found after 10 s the panel shows a clear message and offers
  RETRY / SKIP. Tracking loss during capture goes back to waiting safely; in
  play the last valid pose is kept and saved offsets apply again when tracking
  returns.
- Recalibration: SETTINGS -> RECALIBRATE CONTROLLERS runs the same flow again.
- Fix found on the way: the visible first-person hands (`MonkeyModel.
  UpdateFirstPerson`) were still driven by the RAW grip rotation, not by the
  mapped hand rotation. They now use `worldRot` (grip -> hand axes ->
  calibration), the same as aiming and network sync.

### Session 9 checklists
Ground hitbox:
- [x] Identify ground-contact collider (body sphere in GorillaPlayer)
- [x] Record original collider dimensions (r 0.30 m, center 0.30 m above feet)
- [x] Reduce ground-contact hitbox to 50% (r 0.15 m, center 0.15 m)
- [x] Verify player reaches and stays on the ground (desktop GRAVITY / RESPAWN OK)
- [x] Test normal movement (desktop GROUND_PUSH / WALL_PUSH / CLIMB OK)
- [x] Test jumping (desktop JUMP OK)
- [ ] Test normal movement inside VR (no headset on this PC)
- [ ] Test running and jumping inside VR

Weapon models:
- [x] Search for existing pistol models
- [x] Search for existing assault rifle models
- [x] Search for existing SMG models
- [x] Search for existing sniper models
- [x] Search for existing shotgun models
- [x] Search for existing LMG models
- [x] Search for existing knife models
- [x] Verify asset licenses (vinish.dev, CC BY 4.0; credited in credits file, README, settings)
- [x] Import selected models (glTFast 6.6.0; WEAPON_MODEL logs real sizes, scale 1.00)
- [x] Configure VR hand positioning (holder in hand frame, anchors for muzzle/mag/bolt/foregrip; desktop screenshot reviewed, VR not tested)
- [ ] Test weapon interactions in VR (firing, reload, two-handed aim not tested in headset)
- [!] LMG and knife models imported but not selectable (no LMG/knife weapon type in the game protocol)

Controller calibration:
- [x] Create loading calibration interface
- [x] Detect Quest controllers (tracked left/right, timeout message, RETRY / SKIP)
- [x] Calibrate left hand (independent offset)
- [x] Calibrate right hand (independent offset)
- [x] Calculate rotation offsets (mapped grip pose -> fingers forward, palm down; 45 degree clamp)
- [x] Correct wrist and palm direction (applied to aim, network, first-person arms)
- [x] Save calibration (PlayerPrefs, loaded on every start)
- [x] Add recalibration setting (SETTINGS -> RECALIBRATE CONTROLLERS)
- [x] Desktop check: CALIBRATION OK (offsets applied per hand)
- [ ] Test calibration inside Quest 3S
- [ ] Verify hands match real controller orientation in Quest 3S

## Session 8 — Standing hands can move the player (ground assist reach)

User report: "I still can't move cause my hands can't reach the ground."

Root cause: the standing ground assist only counted a hand push when the hand
was below 1.02 m above the feet, and gave full power only below 0.62 m
(crouching / touching the floor). Real standing hand height is about
0.85 - 1.15 m (waist / hip), so a normal arm swing almost never produced a
push (gain < 0.15 = ignored) and the jump check needed more than 2.2 m/s of
upward launch. In the headset the player could swing the arms all day and the
body did not move.

Fix (`GorillaPlayer.cs`):
- `GroundReach` 0.62 -> 1.10 m: full power at hip height and below.
- `GroundAssistReach` 1.02 -> 1.55 m: fade out near the shoulders.
- gain gate 0.15 -> 0.03: a hand at chest height still pushes a little.
- `JumpSpeed` 2.2 -> 1.70: a normal downward stroke while standing jumps.

Verification (this PC): Windows build 0 errors; E2E `HAND_MAP OK`,
`GROUND_PUSH OK move=(0.00, 0.00, 0.14)`, `JUMP OK rise=0.36 landed=True`
(now a waist-height stroke 1.05 -> 0.72 m, not a floor touch),
`WALL_PUSH OK rise=0.42`, `CLIMB_HOLD OK dy=0.00`, `CLIMB OK rise=0.39`,
`GRAVITY OK`, `RESPAWN OK`, `AUTOPILOT_DONE`; Android APK rebuilt
(`Builds/Android/Fortgila.apk`).

Still untested: real Quest 3S feel (push speed, jump height, hand heights).

### Session 8 checklist
- [x] Root cause found (ground assist window below standing hand height)
- [x] Ground assist raised to hip/chest height, jump threshold lowered
- [x] Desktop physics test at waist height (JUMP) passes
- [x] Windows + Android builds pass
- [ ] Real Quest 3S: standing arm swings move the player
- [ ] Real Quest 3S: downward stroke jumps, wall grip climbs
- [ ] Tune `IgnoreArmPower` / `JumpSpeed` if the movement feels too weak or too strong

## Session 7 — Hand alignment, collider/movement repair, home screen

Status: code implemented, Windows build + automated tests pass, Android APK
built. **NOT tested on a Quest 3S** (no headset/ADB device on this PC), so all
headset-only items stay blocked / untested.

### Root causes found in the code
1. **Wrong hand rotation source.** `VRRig` read `deviceRotation`, which Unity
   XR fills from the OpenXR **grip** pose. In the grip pose the fingers point
   along **-Y** and +X is the palm normal; the code used the raw grip rotation
   as the hand bone rotation (hand bone: fingers +Z, palm -Y). Result: virtual
   hands pointed backward and rolled about 90 degrees, so the user had to
   twist the real controller to make them look right.
2. **No chest collider.** Collider audit: the player has 0 Unity colliders,
   0 Rigidbodies, 0 CharacterControllers. The "oversized chest collider"
   theory is not the cause. Body = code sphere r 0.30 (center 0.30 above
   feet), hands = code spheres r 0.115.
3. **Ground sphere push-up.** `GorillaPlayer.PushOutOfGeometry` pushed the
   body sphere out of uneven terrain every frame (upward normal), fighting
   `GroundCheck` and causing hover / shaking near the ground.
4. **Stale physics transforms.** Hand and rig transforms changed in
   `VRRig.Tick` but physics queries ran the same frame without
   `Physics.SyncTransforms()`, so hand contact / ground rays could use stale
   poses.
5. **Standing players could not push the floor.** Ground assist started only
   below 0.70 m; hands hang at about 0.8-1.0 m, so a standing player had no
   way to push off the floor and move.

### Fixes and new systems
- [x] Controller -> hand mapping constants (`VRRig.GripToHandR/L`) derived from
  the OpenXR grip pose definition; hand world rotation = grip * map; first
  person, remote arms and weapon mount (hand frame) updated. Desktop axis test
  `HAND_MAP OK` (R fingers (0,-1,0) palm (1,0,0); L fingers (0,-1,0) palm
  (-1,0,0); grip -Y equals hand fingers). [ ] On-device check.
- [x] Player collider audit + debug spheres in test builds
  (`PlayerColliderDebug`): `COLLIDERS playerColliders=0 uiPanelColliders=7
  rigidbodies=0 charControllers=0 chestCollider=none bodySphere=r0.30
  centerOffset=0.30 handSphere=r0.115`. Debug spheres seen in desktop
  screenshot of a test match.
- [x] Movement / floating (`GorillaPlayer`): walkable ground ignored by body
  sphere collision (normals > 0.55 handled only by the ground ray);
  `Physics.SyncTransforms()` before hand/ground queries; body-to-head leash
  0.62 m for roomscale walking; ground assist reach 1.02 m (full at 0.62 m);
  jump threshold 2.2 m/s with 1.7x boost (cap 9 m/s); pulling down on a wall
  climbs; GRIP hold unchanged; resting hands never suspend gravity.
- [x] Locomotion research: Another Axiom GorillaLocomotion (MIT) principles
  (hand sticks to surface, body moves opposite hand velocity, launch from hand
  speed, arm reach limit, head collision) and OpenXR grip pose spec; adapted
  to this project's own XR rig and sphere body.
- [x] Automated physics checks (desktop): `GRAVITY OK` drop 3.00 m lands,
  `RESPAWN OK`, `GROUND_PUSH OK` moved (0, 0.04, 0.28), `JUMP OK` rise 0.47
  landed, `WALL_PUSH OK` rise 0.42, `CLIMB_HOLD OK` dy 0.00, `CLIMB OK`
  rise 0.39. All older E2E markers still OK; server tests 12/12.
- [x] First-person / remote hands use the mapped rotation; weapon holder
  mounted with the hand mapping. Desktop match screenshot reviewed.
- [x] Home screen (`UIManager.BuildMenu`) rebuilt to the supplied reference:
  white logo + tabs + currency chips, SEASON 4 strip, green LEVEL 3 badge
  150/150 XP, BATTLE PASS card, TIER 1 bar, three reference daily challenges
  with +500 and empty checkboxes, monkey on glowing platform with four empty
  squad slots, GAME MODE / SQUAD / CHANGE MODE / SQUAD FILL, yellow READY
  button, GLOBAL / INSPECT CHALLENGES bottom bar. Desktop screenshot reviewed;
  READY still calls `RequestQueue()`. [ ] VR check (pointer click/readability).
- [x] Windows build 0 errors; Android build 0 errors `Builds/Android/Fortgila.apk`.
- [!] Blocked: Quest 3S on-device test — no headset connected to this PC.

### Section 7 required checklist
- [x] Investigate controller rotation mismatch
- [/] Fix left wrist alignment (spec-derived mapping + desktop axis test; VR check pending)
- [/] Fix right wrist alignment (same)
- [/] Fix palm orientation (mapping gives palm +X right / -X left of grip; VR check pending)
- [/] Fix finger orientation (fingers along grip -Y; VR check pending)
- [ ] Test natural controller positions — blocked: no headset
- [x] Inspect player colliders (audit + debug spheres)
- [x] Investigate oversized chest collider theory (disproven: no chest collider)
- [x] Fix ground detection (ray + height field, SyncTransforms, desktop tests OK)
- [x] Fix gravity (`GRAVITY OK`)
- [/] Fix floating (terrain push-up removed; desktop OK; VR check pending)
- [/] Fix movement glitches (desktop physics tests OK; VR feel pending)
- [x] Research Gorilla Tag-style Unity locomotion
- [x] Implement improved locomotion (adapted to existing rig; desktop tests OK)
- [x] Test ground pushing (`GROUND_PUSH OK`)
- [x] Test climbing (`CLIMB_HOLD OK`, `CLIMB OK`)
- [x] Test jumping (`JUMP OK`)
- [x] Test wall pushing (`WALL_PUSH OK`)
- [ ] Test Quest 3S controller tracking — blocked: no headset
- [x] Recreate supplied home UI reference (Windows screenshot reviewed)
- [/] Test the home UI inside VR — blocked: no headset (readable on desktop only)
- [x] Build and test the project (Windows E2E, server 12/12, Android APK)

Not done yet / open risks:
- No on-device check was possible. Hand mapping is derived from the OpenXR grip
  pose spec and matches the axis test, but real Quest controller poses, wrist
  feel, finger input and menu pointer clicks still need a headset run.
- Pushing feel in VR (swing speed, jump height, climb speed) is untested.
- Remote human arms use the same mapping and were only tested by the axis test
  and compile.

## Session 6 — Player model, arm tracking and movement fix

Status: code implemented, Windows build + automated tests pass, Android APK
built. **NOT tested on a Quest 3S** (no headset is connected to this PC), so
the headset items below stay untested.

### Root cause of the floating / glitching bug (found in the code)
1. `VRRig.TickXR` lifted ONLY the head by 1.5 m when the XR tracking origin was
   not Floor (`if (!floorOrigin && hp.y < 1.2f) hp.y += 1.5f;`) while both hand
   poses stayed in raw device-origin space (about 0 = ground level of the rig).
   The tracked hands were therefore inside the terrain on every frame.
2. `GorillaPlayer.CheckHand` counted ANY overlapping hand as a push, even a
   resting / jittering one. With hands in the ground `contacts > 0` every frame,
   so gravity was never applied, `grounded` was forced false and the velocity
   was blended towards the tracking jitter: the body hovered, shook and could
   not push off (the hands could not move because the body followed them).
3. Ground detection used a `SphereCast` that fails while the body sphere
   already overlaps the ground (slopes, spawn, build pieces), so `grounded`
   flickered.
4. `TrySetTrackingOriginMode(Floor)` was attempted once in `Build()` before the
   XR subsystem was ready and never retried.

### Fixes and new systems
- [x] XR origin: one `originYOffset` (0 in Floor mode, 1.55 m in Device mode) is
  now applied to the head AND both hand anchors; Floor mode is retried every
  second until it succeeds; origin, offset, head and hand heights are logged
  (`[FortgilaXR]`). Tested on desktop only. [ ] On-device origin check.
- [x] Movement (`GorillaPlayer.cs` rebuilt):
  - gravity always runs; a hand only pushes when it moves faster than 0.35 m/s
  - resting/jittering hands do nothing, so they cannot suspend the body
  - GRIP on a wall/tree/building holds and climbs; without grip you slide
  - standing ground assist: a low moving hand (below 0.70 m above the feet)
    pushes off the floor even without touching geometry
  - jump boost capped, speed capped, water floats, safe respawn kept
  - ground detection: downward ray from the body center with height-field
    fallback, sticks to floors/slopes within 0.5 m, small-penetration floor
- [x] Desktop test `[FortgilaScript] GRAVITY OK drop=3.00`: body lifted 3 m and
  let go fell back and landed on the floor (`y=7.63 groundY=7.64 grounded=True`).
- [x] Spawn test `SPAWN ... groundHit=True blocked=False` + `RESPAWN OK`.
- [x] Articulated monkey (`MonkeyModel.cs` rewritten): body/head mesh (no legs)
  plus two skinned arms with shoulder, upper arm, elbow, forearm, wrist and
  hand bones; 4 fingers × 3 joints + 2-joint thumb per hand; 2-bone analytic
  IK with a pole vector for natural elbow bends; rounded joint geometry so
  joints do not separate; materials fur + skin. Lobby screenshot reviewed.
- [x] Finger tracking: analog `trigger` -> index, `grip` -> middle/ring/little,
  `secondary` button -> extra curl, `primary` button + grip -> thumb; smooth
  lerp (`VRRig.UpdateFingers`). Code + compile only. [ ] On-device finger check.
- [x] First-person (`VRRig` + `MonkeyModel.UpdateFirstPerson`): body without
  the head, both arms IK from the tracked head to the controller poses with
  wrist rotation = controller rotation, fingers driven by the inputs; old
  floating hand meshes removed; visible in the lobby in VR and in matches
  (desktop match screenshot reviewed). [ ] VR check.
- [x] Third-person / multiplayer: remote avatars are the new articulated
  monkey; bots use `DefaultArms` swing + finger curl by weapon; humans use
  snapshot hand IK with hand rotation quaternion and finger curls. Protocol
  `in` and `snap` extended with optional `lrot`, `rrot`, `lc`, `li`, `rc`, `ri`
  in `Protocol.cs`, `LocalServer.cs` and `Server/src/match.js`; server tests
  12/12 pass. [ ] Not yet seen on a second headset / client.
- [x] Windows build (0 errors), standalone E2E (FIRE, LOOT, BUILD, EDIT,
  BUILD_DESTROY, WEAPON_PICKUP, HEAL_PICKUP, USE, DROP, GRAVITY, RESPAWN all OK,
  no exceptions), Android build OK (arm64-v8a APK).
- [!] Blocked: Quest 3S on-device test — no headset/ADB device on this PC.

### Section 7 verification checklist
- [x] Player spawns at the correct height (desktop spawn log: 0.25 m above
  ground; ground reached) — [ ] on headset
- [x] Gravity works (desktop `GRAVITY OK`) — [ ] on headset
- [x] Player reaches the ground (desktop) — [ ] on headset
- [x] Player no longer floats (desktop landing, origin/hand offset fix) —
  [ ] on headset
- [/] Player no longer glitches (resting-hand gravity bug removed; needs VR run)
- [/] Player can move (code rebuilt; needs VR arm-swing run)
- [/] Arms follow controller tracking (code; needs VR run)
- [/] Elbows bend naturally (IK in code; FP render checked on desktop)
- [/] Wrists rotate correctly (controller rotation in code; needs VR run)
- [/] Fingers move individually (5 curl channels in code; needs VR run)
- [/] Triggers control finger movement (analog trigger -> index; needs VR run)
- [/] Buttons control finger movement (primary/secondary mapped; needs VR run)
- [/] Grip controls finger movement (grip -> middle/ring/little + thumb; needs VR run)
- [/] Hands interact with surfaces (push / wall / grip climbing code; needs VR run)
- [/] Gorilla-style locomotion works (code + desktop gravity test; needs VR run)
- [/] Multiplayer arm animations synchronize (protocol fields + server tests;
  needs a second client in the world)

Not done yet / open risks:
- No on-device check was possible. If the headset is in Floor mode with a badly
  calibrated Guardian floor, the eyes still follow the XR floor height.
- Pushing with the hands in VR (swing feel, climb, jump) is untested.
- Remote human hand rotations were only compiled and covered by server tests.

## Overall progress

**~92%** — Session 5 added the Fortnite-style lobby (the only working button is
the yellow PLAY button), the gorilla player model (monkey head, torso, long
arms, no legs), rebuilt gorilla locomotion and the safe-respawn fix for the
fall-through bug, rebuilt the weapon models and added fur/skin/gunmetal/polymer
materials. Session 6 replaced the model with an articulated skinned monkey
(shoulder/elbow/wrist joints, 5 fingers × 3 joints), added controller finger
tracking, a first-person body with IK arms, synced hand rotation/finger curl
for remote players, and rebuilt XR origin handling and Gorilla movement to fix
the floating/glitching bug.
**Still not verified on a real Quest 3S:** head tracking, XR floor origin,
controller clicks, finger tracking, arm-swing feel, climbing, reload gesture,
microphone voice and on-device FPS. Everything testable on this PC (Windows
build, standalone E2E including gravity and fall-through respawn tests, server
tests, Android build) passes.

## Session 5 — Lobby UI + VR battle royale overhaul

### Lobby (main menu)
- [x] Fortnite Chapter 1 style lobby in `UIManager.BuildMenu` (1600x900 canvas,
  scaled to fill the view in VR and on desktop): dark navy background with a
  gradient and radial lighting, top navigation bar with LOBBY (yellow,
  selected), BATTLE PASS, CHALLENGES, LOCKER, ITEM SHOP, PROFILE, LEADERBOARDS,
  STORE; left player panel (level 27 badge, XP bar, player name, status,
  season card, Battle Pass tier + bar, 3 daily challenges with icons and
  progress bars); right game mode panel (GAME MODE, big SQUAD box, mode icons,
  CHANGE MODE, SQUAD FILL ON); big yellow PLAY button bottom-right with dark
  text, shadow, hover scale and press animation.
- [x] Center 3D gorilla character (`MonkeyModel`) standing on a glowing circular
  platform (dark disc, pulsing glow disc, bright ring, faint light beam, warm
  point light), idle sway animation, name above the model and status below it.
- [x] PLAY calls `GameManager.RequestQueue()` and starts the match through the
  existing matchmaking flow (queued -> MATCHMAKING screen -> match). All other
  tabs and controls are visual placeholders (hover only, no action).
- [x] Existing menu tools kept as small footer buttons: NAME, SERVER, SETTINGS,
  UPDATE (GitHub), QUIT; the XR/FPS diagnostic line is still shown.
- [x] Lobby reviewed in Windows screenshots (character face, platform, panels,
  PLAY). Desktop test mode uses the mouse cursor to click lobby buttons; the
  floating desktop hands are hidden in the lobby.
- [/] VR: right-hand pointer clicks PLAY on the headset — not yet tested on hardware.

### Requested overhaul checklist
- [x] Player model redesign — `MonkeyModel.cs`: combined procedural meshes
  (body+head, one shared arm mesh) with fur, skin, dark, eye-white and eye
  materials; monkey face with brow ridge, muzzle, nostrils, mouth, white eyes
  with pupils, ears, cheek and top fur tufts; rounded torso with lighter chest
  patch; two long arms with hands, fingers and thumbs.
- [x] Monkey proportions (1.24 m tall, arm reach 0.54 m, shoulders ±0.275 m).
- [x] Remove legs (no leg geometry at all).
- [x] First-person hand/arm visuals: fur hands with fingers, thumb, wrist and
  forearm replace the old sphere; they follow the controller pose (XR) or the
  desktop rig. Seen in the in-match screenshot. [ ] Not tested on Quest.
- [/] Third-person player models: `RemotePlayers` now spawns a tinted
  `MonkeyModel` per player (3 renderers each, no legs) with gentle arm swing
  by speed; human hand positions from snapshots drive the arms. The model is
  verified in the lobby and in first person; bots in the world were not
  captured close-up in a screenshot.
- [/] Gorilla locomotion rebuilt (`GorillaPlayer.cs`): ground push (fast
  downward push = jump), wall push, GRIP climb hold (reduced gravity), momentum
  kept in air, strong ground friction (no sliding), overlap push-out,
  sub-stepped sphere-cast collision with wall sliding. Tested on desktop only;
  arm feel in VR is not tested.
- [/] Climbing (code + compile; not tested in VR).
- [/] Jumping (code + compile; not tested in VR).
- [x] Ground collision: `[FortgilaTest] SPAWN ... groundHit=True ... blocked=False`
  in 4 runs; terrain and props both have MeshColliders on layer World.
- [x] Map collision + safe respawn: `Island.SafeSpawn` keeps spawns inside the
  island, moves water points toward land until the terrain is solid, and lifts
  the player out of buildings/trees/rocks. `GorillaPlayer.SafeRespawnCheck`
  puts the body back on solid ground if it goes below the terrain or outside
  the map. E2E test: body moved 12 m under the terrain ->
  `[Fortgila] safe respawn` -> `RESPAWN OK count=1 y=7.23 groundY=6.98`.
- [x] Weapon models rebuilt (`WeaponCatalog.cs`): pistol, SMG, AR, shotgun and
  sniper made from 20-40 parts — receiver, trigger group, textured grip panels,
  curved magazines with base plates, barrels with slotted muzzle brakes, gas
  blocks, handguards with vent slots and rails, stocks with butt pads, flip-up
  sights, bolt handles and a full scope with glass lenses. Gunmetal, polymer,
  wood and glass materials (`TexGen`). Seen in the in-match screenshot.
- [/] Weapon interactions: trigger fire verified in E2E (`FIRE OK 36→35`);
  two-handed handling added (left hand near the foregrip steadies the weapon:
  it aims from grip to left hand and spread drops 60%); manual magazine reload
  and bolt rack logic unchanged, still not exercised on a headset.
- [/] Weapon animations: recoil, slide kick, muzzle flash, tracer and impact
  effects; not reviewed in motion.
- [/] Graphics overhaul: new PBR materials fur, skin, dark, eyeWhite, eye,
  gunmetal, polymer (albedo + normal + metallic/smoothness, 128 px, generated
  on device); lobby lighting/platform; lighthouse landmark; existing PBR world
  kept. Not added: reflection probes, SSAO, bloom, LODs.
- [/] Physics overhaul: player body only (sphere, push-out, safe respawn).
  Loot/build pieces are static colliders; no rigidbody props.
- [/] Map improvements: lighthouse + keeper hut on the south-east coast; towns,
  roads, forests, towers, dock from session 4 kept.
- [ ] Quest 3S performance testing (no headset attached).

### Session 5 checks (Windows build, standalone in-app server)
- Unity compile + Windows build: OK (0 errors).
- Standalone E2E: `SPAWN ... groundHit=True blocked=False`; `FIRE OK 36→35`;
  `LOOT OK`; `BUILD OK`; `EDIT OK edit=door hp=188`; `BUILD_DESTROY OK hits=4`;
  `WEAPON_PICKUP OK ar`; `HEAL_PICKUP OK`; `USE OK`; `DROP OK`;
  `RESPAWN OK count=1 y=7.23 groundY=6.98`; `AUTOPILOT_DONE`; no exceptions.
- Screenshots reviewed: lobby (character on glowing platform, top tabs, player
  panel, game mode panel, yellow PLAY), in-match (monkey hands/forearms, pistol
  model, HUD).
- Not tested on the Quest 3S: everything VR input / comfort / FPS related.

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
- Bots walk in 2D on the island and do not climb; they use the gorilla avatar
  with a default arm swing and do not show their weapon.
- Two-handed weapon aiming, recoil and slide kick are implemented but have not
  been reviewed in motion or tested with controllers.
- Lobby tabs and controls other than PLAY are visual placeholders.
- Lobby and in-match UI were reviewed in Windows screenshots only.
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

1. Install the new APK (GitHub release v1.2.0 or `adb install -r`), start
   **Fortgila** from Unknown Sources. The lobby opens with the monkey character
   in the center, player panel on the left, game mode panel on the right and
   the yellow **PLAY** button. Point with the right controller and press TRIGGER
   on **PLAY**: after 3 s the match starts with you standing on the island.
   Check lobby clicks, hand tracking, arm-swing movement, climbing, jumping,
   reloading, two-handed aiming and frame rate.
2. If the in-app server is slow on device: reduce bot tick cost, snapshot rate or
   loot count for standalone.
3. Test online mode from the headset against the PC server (SERVER → CHANGE →
   `ws://<PC-IP>:7777`), including voice.
4. Next polish ideas: reflection probes, SSAO/bloom, LODs, remote weapon models,
   backpack/build panel screenshots, manual reload and build rotation in AutoPilot.
5. Update this document after each step.
