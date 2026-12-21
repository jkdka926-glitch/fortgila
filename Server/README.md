# Fortgila Dedicated Server

Authoritative WebSocket game server for the Fortgila VR battle royale.
Node.js 20+ (tested on Node 24), single dependency: `ws`.

## Run

```bash
cd Fortgila/Server
npm install
npm start                  # listens on 0.0.0.0:7777
# or: node server.js
```

Health check: `curl http://127.0.0.1:7777/health`

### Environment variables

| Variable | Default | Meaning |
|----------|---------|---------|
| `PORT` | `7777` | WebSocket + HTTP port |
| `HOST` | `0.0.0.0` | Listen address |
| `MAX_PLAYERS` | `30` | Players per match |
| `BOT_FILL` | `30` | Bots added per match, capped so total players <= 30 |
| `LOBBY_COUNTDOWN_MS` | `8000` | Countdown after the first player queues |

The Quest headset connects over Wi-Fi to `ws://<PC-LAN-IP>:7777/` (enter the
address in the game's main menu). Allow port 7777 through the Windows firewall
when Windows asks.

## Tests

```bash
npm test
```

12 tests (node:test, real WebSocket clients on an ephemeral port) cover:
hello/welcome/errors/health, queue + lobby countdown, 30-player match start
(deterministic spawns and loot), 30 real players starting immediately, input
sanitizing, loot/inventory/drop/heal, building cost/edit/hit/destroy/salvage,
storm damage and phases, shots/damage/kill/death/victory, disconnect and leave
cleanup, voice relay, and bots moving and being eliminated.

## Files

| File | Purpose |
|------|---------|
| `server.js` | Entry point: HTTP `/health`, WebSocket server, hub, `createServer()` export |
| `src/protocol.js` | Shared constants (weapons, storm phases, build costs, item values) |
| `src/match.js` | Match simulation: inventory, loot, shots, building, snapshots, eliminations |
| `src/storm.js` | Shrinking storm circle state machine |
| `src/queue.js` | Matchmaking queue and lobby countdown |
| `src/bots.js` | Server-driven bot players |
| `src/util.js` | Deterministic RNG, rounding, ray/capsule hit math |
| `PROTOCOL.md` | Full wire protocol (must match the Unity client) |
| `test/` | Automated tests |

## Programmatic use

```js
import { createServer } from "./server.js";
const s = await createServer({ port: 0, host: "127.0.0.1", botFill: 3,
  lobbyCountdownMs: 500, stormPhases: myPhases, seed: 42 });
console.log(s.port, s.state.online);
await s.close();
```

Options: `port`, `host`, `maxPlayers`, `botFill`, `lobbyCountdownMs`,
`stormPhases`, `seed`, `log`. Returned object: `{ httpServer, wss, hub, state,
config, port, host, close() }`.
