# Fortgila Network Protocol (v1)

Transport: WebSocket at `ws://<host>:<port>/` (default port 7777).
All game messages are JSON text frames; only voice uses binary frames.
The Unity client (`Assets/Fortgila/Scripts/Net/Protocol.cs`) mirrors these rules
and the constants in `src/protocol.js`.

IDs: player ids are server-assigned integers, loot ids are `"l<n>"`, build ids
are `"b<n>"`, match ids are `"m<n>"`. Snapshot numbers are rounded to 2 decimals.

## Connection

1. C→S `{t:"hello", name, ver:1}` — must be the first message. Names are
   sanitized (printable characters, max 16 chars, default `"Player"`).
   S→C `{t:"welcome", id, name, serverTime, online}`.
   Any other message before `hello` gets `{t:"err", msg}`.
2. C→S `{t:"ping", ts}` → S→C `{t:"pong", ts, time}`.

## Matchmaking

- C→S `{t:"queue"}` joins the queue. S→C `{t:"queued", count, startsInMs}`.
- While queued, every queued client gets `{t:"queueCount", count, startsInMs}`
  every 500 ms.
- The countdown (`LOBBY_COUNTDOWN_MS`, default 8000) starts when the first
  player queues. The match starts when the countdown reaches 0 or when 30 real
  players are queued (whichever comes first).
- C→S `{t:"leaveQueue"}` cancels.
- Bots are added to bring the total toward 30: `bots = min(BOT_FILL, 30 - realPlayers)`.
  With the default `BOT_FILL=30`, every match has 30 players.

## Match start

S→C, immediately followed by `{t:"inv", ...}` with the starting inventory:

```json
{"t":"start","matchId":"m1","you":7,"seed":12345,"bots":28,
 "players":[{"id":7,"name":"Alpha","bot":false,"spawn":[x,y,z]}],
 "storm":{"cx":0,"cz":0,"r":520,"tx":..,"tz":..,"tr":330,"ph":0,"t":50000,"dps":1},
 "loot":[{"id":"l1","k":"ar","x":..,"y":0,"z":..,"n":1}]}
```

- 30 players total (real first, then bots). Spawn points are on a ring of radius
  260..380, ±0.08 rad jitter, shuffled by the seed. `y` is 0; the client places
  players on the terrain.
- 260 loot items are spawned deterministically from the seed at radius 30..420,
  `y = 0`. Kinds: `ar, shotgun, smg, sniper, pistol, ammo_light, ammo_medium,
  ammo_heavy, ammo_shell, bandage, medkit, shield, wood, brick, metal`.

## Player state

C→S at up to 15 Hz:

```json
{"t":"in","seq":12,"p":[x,y,z],"yaw":0,"pitch":0,"v":[vx,vy,vz],
 "lh":[x,y,z],"rh":[x,y,z],"st":1,"held":"pistol"}
```

`st` bit flags: 1 grounded, 2 climbing, 4 spectating, 8 crouch.
Server sanitizes: `p` clamped to x/z ∈ [-520, 520], y ∈ [-20, 320]; a packet
that moves the player more than 25 m from the last accepted position is rejected.

S→C snapshot at 10 Hz:

```json
{"t":"snap","time":12.3,"alive":27,"ph":0,
 "storm":{"cx":..,"cz":..,"r":..,"tx":..,"tz":..,"tr":..,"ph":0,"t":..,"dps":1},
 "players":[{"id":7,"p":[..],"yaw":..,"pitch":..,"v":[..],"lh":[..],"rh":[..],
             "st":1,"hp":100,"sh":0,"held":"pistol"}]}
```

Dead players are omitted from `players`; their elimination is sent as events.

## Combat

Weapon table (shared constants):

| weapon | dmg | interval (s) | range (m) | ammo | mag |
|--------|-----|--------------|-----------|------|-----|
| pistol | 24 | 0.18 | 80 | light | 12 |
| smg | 17 | 0.085 | 90 | light | 30 |
| ar | 30 | 0.12 | 180 | medium | 30 |
| shotgun | 88 | 0.85 | 25 | shell | 5 |
| sniper | 95 | 1.2 | 500 | heavy | 5 |

C→S `{t:"shot", seq, w, o:[x,y,z], d:[x,y,z]}`. The server checks: alive, weapon
owned, fire cooldown, ammo reserve > 0, origin within 5 m of the player's head,
then casts a ray against all other alive players (capsule from `p` to
`p+[0,1.75,0]`, radius 0.32). A hit above `p.y+1.35` is a headshot (×1.5).
Shotgun damage is full within 8 m and falls linearly to 0.35 at 25 m.
One ammo unit is consumed per shot and `inv` is sent to the shooter.

- S→C to the whole match: `{t:"fx", k:"shot", by, w, o:[..], e:[..ray end..], hit:id|null}`
- To the victim: `{t:"dmg", by:id|null, name, amount, hp, sh, dir:[x,y,z]}`
  (`dir` = normalized horizontal direction from attacker to victim; for storm
  `by:null`, `name:"Storm"`, `dir:[0,0,0]`).
- To the shooter: `{t:"hitmark", head, killed, dmg}`.
- On death, broadcast `{t:"elim", id, by, byName, alive}` (`alive` = alive count
  after the death). The dead client gets
  `{t:"death", by, byName, placement, spectate}` where `placement` is the number
  of players alive before the death (30 = first death) and `spectate` is a
  suggested alive player id.
- When 1 player is left: `{t:"end", winner:{id,name,bot}|null, youWon, placements:[{id,name,bot,placement}]}`.
  `winner` is `null` when the last players die at the same time (storm tie).
  After `end` the match is closed and players may `queue` again.
- C→S `{t:"leave"}` or a lost connection eliminates the player (`by:null`,
  `byName:"Left"`). A match with no real players left is closed quietly.

## Inventory

Starting inventory: `weapons:["pistol"]`, `ammo:{light:36,medium:0,heavy:0,shell:0}`,
`mats:{wood:0,brick:0,metal:0}`, `items:{bandage:0,medkit:0,shield:0}`.
Every change is followed by `{t:"inv", weapons, ammo, mats, items}` to the owner.
Max 5 weapons.

- C→S `{t:"take", id}` — loot must be within 5 m horizontally of the player.
  Loot `y` is 0 on the wire (the client places it on the terrain), so vertical
  distance is not checked.
  Weapon → adds to `weapons`; `ammo_<type>` → adds to `ammo[type]`; mats and heal
  items → add to `mats` / `items`. Broadcast `{t:"loot", id, by}`.
- C→S `{t:"drop", k, n, p:[x,y,z]}` — removes `n` of an owned kind (weapons: 1;
  the last weapon cannot be dropped) and creates a new loot item
  `"l<n>"`. Broadcast `{t:"lootAdd", l:{id,k,x,y,z,n}}`.
- C→S `{t:"use", item}` — `bandage` +20 hp (cap 100), `medkit` +60 hp (cap 100),
  `shield` +25 shield (cap 50). Broadcast `{t:"heal", by, item, hp, sh}`.

Failed actions return `{t:"err", msg}` to the sender only.

## Building

Cost 10 materials per piece. HP: wood 150, brick 250, metal 350. Max 300 builds
per player. Kinds: `wall, floor, ramp, roof`. Materials: `wood, brick, metal`.

- C→S `{t:"build", k, m, p:[x,y,z], yaw}` — requires alive, materials >= 10 and
  distance from the player <= 14 m. Broadcast
  `{t:"build", b:{id,k,m,p,yaw,hp,o:ownerId,edit:""}}`.
- C→S `{t:"edit", id, e}` — `e` in `door|window|""`, owner only, once per build;
  hp is reduced by 25%. Broadcast `{t:"buildEdit", id, e, hp}`.
- C→S `{t:"buildHit", id, dmg}` — alive and within 6 m of the build; damage is
  clamped to 0..60. Broadcast `{t:"buildHp", id, hp}` while hp > 0. At 0:
  broadcast `{t:"buildDel", id, by}` and the attacker salvages 5 materials of the
  build's material (`inv` sent to the attacker).

## Storm

```js
STORM_PHASES = [
  {wait:50, shrink:40, from:520, to:330, dps:1},
  {wait:35, shrink:30, from:330, to:200, dps:2},
  {wait:30, shrink:25, from:200, to:110, dps:4},
  {wait:25, shrink:20, from:110, to:55,  dps:7},
  {wait:18, shrink:18, from:55,  to:8,   dps:12},
]
```

The circle starts at `(0,0)` with radius 520. Each phase waits `wait` seconds
(`t` in storm summaries = ms left in the current sub-phase, dps = the phase's
dps), then shrinks during `shrink` seconds: center and radius interpolate to the
target. The next center is chosen uniformly within `(from - to) * 0.7` of the
current center. After the last shrink the circle holds at the final target
(`ph` = last index, `t` = 0). Every second, each alive player whose horizontal
distance from the current center is greater than the current radius takes `dps`
damage (shield first, then hp; same damage/elimination handling as weapons with
`by:null`, `byName:"Storm"`).

## Voice

Binary C→S frame `[0x01, ...pcm]` (max 8 KB, PCM16 little-endian mono 16 kHz,
40 ms = 640 samples = 1280 bytes) is relayed to every other player in the same
match as `[0x01, speakerId>>8, speakerId&255, ...pcm]`. Frames longer than
8 KB, frames not starting with 0x01, and voice from clients not in a match are
ignored. The sender never receives its own voice.

## Server health

`GET http://host:port/health` → `{ok:true, online, queued, matches, uptime}`.
