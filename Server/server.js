// Fortgila dedicated server: HTTP /health + WebSocket game endpoint.
//
// Run standalone:   node server.js            (listens on 0.0.0.0:7777)
// Import in tests:  const s = await createServer({ port: 0, botFill: 3 });

import http from "node:http";
import { fileURLToPath } from "node:url";
import { WebSocketServer } from "ws";
import {
  PROTOCOL_VERSION, MAX_PLAYERS, STORM_PHASES, SNAP_HZ, ST_SPECTATING, ST_GROUNDED,
} from "./src/protocol.js";
import { Match } from "./src/match.js";
import { Queue } from "./src/queue.js";
import { sanitizeName } from "./src/util.js";

const SNAP_MS = 1000 / SNAP_HZ;

class Hub {
  constructor(opts) {
    this.opts = opts;
    this.clients = new Set(); // helloed clients
    this.byWs = new Map(); // ws -> client
    this.matches = new Map();
    this.queue = new Queue(this, { maxPlayers: opts.maxPlayers, countdownMs: opts.lobbyCountdownMs });
    this.nextId = 1;
    this.nextMatch = 1;
    this.startedAt = Date.now();
  }

  nextPlayerId() {
    return this.nextId++;
  }

  send(client, msg) {
    if (client && client.ws && client.ws.readyState === 1) client.ws.send(JSON.stringify(msg));
  }

  sendErr(client, msg) {
    this.send(client, { t: "err", msg });
  }

  onConnection(ws) {
    const client = { id: 0, name: "Player", ws, hello: false, queued: false, player: null };
    this.byWs.set(ws, client);

    ws.on("message", (data, isBinary) => this.onMessage(client, data, isBinary));
    ws.on("close", () => this.onClose(client));
    ws.on("error", () => {});
  }

  onMessage(client, data, isBinary) {
    const now = Date.now();
    if (isBinary) {
      if (client.player) {
        const match = this.matches.get(client.player.matchId);
        if (match) match.relayVoice(client.player, Buffer.isBuffer(data) ? data : Buffer.from(data));
      }
      return;
    }
    let msg;
    try {
      msg = JSON.parse(data.toString());
    } catch {
      return this.sendErr(client, "bad json");
    }
    if (!msg || typeof msg !== "object" || typeof msg.t !== "string") return this.sendErr(client, "bad message");

    if (!client.hello && msg.t !== "hello") return this.sendErr(client, "say hello first");

    switch (msg.t) {
      case "hello": {
        if (client.hello) return;
        client.hello = true;
        client.id = this.nextPlayerId();
        client.name = sanitizeName(msg.name);
        this.clients.add(client);
        this.send(client, {
          t: "welcome",
          id: client.id,
          name: client.name,
          serverTime: now,
          online: this.clients.size,
        });
        return;
      }
      case "ping":
        return this.send(client, { t: "pong", ts: msg.ts, time: now });
      case "queue": {
        if (client.player) return this.sendErr(client, "already in a match");
        this.queue.join(client, now);
        return;
      }
      case "leaveQueue":
        this.queue.leave(client, now);
        return;
      case "leave": {
        if (client.player) {
          const match = this.matches.get(client.player.matchId);
          if (match) match.removePlayer(client.player, now);
        } else {
          this.queue.leave(client, now);
        }
        return;
      }
      default: {
        if (client.player) {
          const match = this.matches.get(client.player.matchId);
          if (match && !match.finished) return match.handleMessage(client.player, msg, now);
        }
        return this.sendErr(client, "unknown message " + msg.t);
      }
    }
  }

  onClose(client) {
    const now = Date.now();
    this.byWs.delete(client.ws);
    this.clients.delete(client);
    if (client.queued) this.queue.leave(client, now);
    if (client.player) {
      const match = this.matches.get(client.player.matchId);
      if (match) match.removePlayer(client.player, now);
      client.player = null;
    }
  }

  startMatch(clients, now) {
    const id = "m" + this.nextMatch++;
    const seed = (this.opts.seed + this.nextMatch * 7919) >>> 0;
    const match = new Match(this, {
      id,
      seed,
      realPlayers: clients,
      botFill: this.opts.botFill,
      stormPhases: this.opts.stormPhases,
      now,
    });
    match.id = id;
    this.matches.set(id, match);
    for (const c of clients) {
      c.player.matchId = id;
      this.send(c, match.startPayloadFor(c.player));
      match.sendInv(c.player); // starting inventory: pistol + 36 light ammo
    }
    if (this.opts.log) console.log(`[match] ${id} started: ${clients.length} players, ${match.bots} bots, seed ${seed}`);
    return match;
  }

  endMatch(match) {
    this.matches.delete(match.id);
    for (const pl of match.players.values()) {
      if (pl.client && pl.client.player === pl) pl.client.player = null;
    }
  }

  tick(now) {
    this.queue.tick(now);
    for (const match of this.matches.values()) match.tick(now);
  }

  health() {
    return {
      ok: true,
      online: this.clients.size,
      queued: this.queue.length,
      matches: this.matches.size,
      uptime: Math.round((Date.now() - this.startedAt) / 100) / 10,
    };
  }

  close() {
    for (const ws of this.byWs.keys()) {
      try { ws.terminate(); } catch { /* ignore */ }
    }
    this.byWs.clear();
    this.clients.clear();
    this.matches.clear();
  }
}

export async function createServer(opts = {}) {
  const config = {
    host: opts.host ?? "127.0.0.1",
    port: opts.port ?? 7777,
    maxPlayers: opts.maxPlayers ?? MAX_PLAYERS,
    botFill: opts.botFill ?? 30,
    lobbyCountdownMs: opts.lobbyCountdownMs ?? 8000,
    // STORM_SPEED > 1 shortens every storm wait/shrink phase (used for fast tests).
    stormPhases: (() => {
      const base = opts.stormPhases ?? STORM_PHASES;
      const speed = Math.max(0.1, Number(opts.stormSpeed ?? 1));
      return speed === 1 ? base : base.map((p) => ({ ...p, wait: p.wait / speed, shrink: p.shrink / speed }));
    })(),
    seed: opts.seed ?? ((Date.now() ^ (Math.random() * 0xffffffff)) >>> 0),
    log: opts.log ?? false,
  };
  const hub = new Hub(config);

  const httpServer = http.createServer((req, res) => {
    if (req.method === "GET" && (req.url === "/health" || req.url === "/")) {
      const body = JSON.stringify(hub.health());
      res.writeHead(200, { "Content-Type": "application/json", "Access-Control-Allow-Origin": "*" });
      res.end(body);
      return;
    }
    res.writeHead(404, { "Content-Type": "application/json" });
    res.end(JSON.stringify({ ok: false, error: "not found" }));
  });

  const wss = new WebSocketServer({ server: httpServer });
  wss.on("connection", (ws) => hub.onConnection(ws));

  const timer = setInterval(() => hub.tick(Date.now()), Math.max(10, Math.floor(SNAP_MS)));
  if (timer.unref) timer.unref();

  await new Promise((resolve, reject) => {
    httpServer.once("error", reject);
    httpServer.listen(config.port, config.host, resolve);
  });
  const address = httpServer.address();
  const port = typeof address === "object" && address ? address.port : config.port;

  const state = {
    hub,
    clients: hub.clients,
    matches: hub.matches,
    queue: hub.queue,
    get online() { return hub.clients.size; },
  };

  async function close() {
    clearInterval(timer);
    hub.close();
    await new Promise((resolve) => wss.close(() => resolve()));
    await new Promise((resolve) => httpServer.close(() => resolve()));
  }

  return { httpServer, wss, hub, state, config, port, host: config.host, close };
}

const isMain = process.argv[1] && fileURLToPath(import.meta.url) === process.argv[1];
if (isMain) {
  const env = process.env;
  const s = await createServer({
    host: env.HOST ?? "0.0.0.0",
    port: Number(env.PORT ?? 7777),
    maxPlayers: Number(env.MAX_PLAYERS ?? MAX_PLAYERS),
    botFill: Number(env.BOT_FILL ?? 30),
    lobbyCountdownMs: Number(env.LOBBY_COUNTDOWN_MS ?? 8000),
    stormSpeed: Number(env.STORM_SPEED ?? 1),
    log: true,
  });
  console.log(`Fortgila server v${PROTOCOL_VERSION} listening on ws://${s.host}:${s.port}  (health: http://${s.host}:${s.port}/health)`);
  console.log(`  maxPlayers=${s.config.maxPlayers} botFill=${s.config.botFill} lobbyCountdownMs=${s.config.lobbyCountdownMs}`);
  const shutdown = async () => { await s.close(); process.exit(0); };
  process.on("SIGINT", shutdown);
  process.on("SIGTERM", shutdown);
}

// Re-export constants used by tests / tooling.
export { ST_SPECTATING, ST_GROUNDED };
