// Shared helpers for Fortgila server tests.
import { createServer } from "../server.js";
import { STORM_PHASES } from "../src/protocol.js";

export const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

export class TestClient {
  constructor(port, name) {
    this.url = `ws://127.0.0.1:${port}/`;
    this.name = name;
    this.msgs = [];
    this.bin = [];
    this.waiters = [];
    this.closed = false;
    this.helloed = false;
    this.id = 0;
    this.ws = null;
  }

  static async connect(port, name, { hello = true } = {}) {
    const c = new TestClient(port, name);
    await c.open();
    if (hello) await c.hello();
    return c;
  }

  open() {
    return new Promise((resolve, reject) => {
      const ws = new WebSocket(this.url);
      this.ws = ws;
      ws.binaryType = "arraybuffer";
      ws.addEventListener("open", () => resolve());
      ws.addEventListener("error", (e) => reject(new Error("ws error " + (e.message || ""))));
      ws.addEventListener("close", () => {
        this.closed = true;
        this._notify();
      });
      ws.addEventListener("message", (ev) => {
        if (typeof ev.data === "string") {
          let m;
          try { m = JSON.parse(ev.data); } catch { return; }
          this.msgs.push(m);
        } else {
          this.bin.push(Buffer.from(ev.data));
        }
        this._notify();
      });
    });
  }

  async hello() {
    this.send({ t: "hello", name: this.name, ver: 1 });
    const w = await this.waitFor((m) => m.t === "welcome");
    this.helloed = true;
    this.id = w.id;
    return w;
  }

  _notify() {
    const ws = this.waiters;
    this.waiters = [];
    for (const w of ws) w();
  }

  send(obj) {
    this.ws.send(JSON.stringify(obj));
  }

  sendBinary(buf) {
    this.ws.send(buf);
  }

  async waitFor(pred, timeout = 3000, label = "") {
    const start = Date.now();
    for (;;) {
      const found = this.msgs.find(pred);
      if (found) return found;
      if (Date.now() - start > timeout) {
        throw new Error(`timeout waiting for message ${label} on ${this.name}; got: ${JSON.stringify(this.msgs.map((m) => m.t))}`);
      }
      await new Promise((resolve) => {
        this.waiters.push(resolve);
        setTimeout(resolve, 25);
      });
    }
  }

  async waitForBinary(count = 1, timeout = 3000) {
    const start = Date.now();
    while (this.bin.length < count) {
      if (Date.now() - start > timeout) throw new Error(`timeout waiting for binary frame on ${this.name}`);
      await sleep(20);
    }
    return this.bin[count - 1];
  }

  count(pred) {
    return this.msgs.filter(pred).length;
  }

  clear() {
    this.msgs.length = 0;
    this.bin.length = 0;
  }

  close() {
    if (!this.closed) {
      try { this.ws.close(); } catch { /* ignore */ }
    }
  }
}

// Start a server with small defaults for tests.
export async function startTestServer(overrides = {}) {
  const s = await createServer({
    port: 0,
    host: "127.0.0.1",
    lobbyCountdownMs: 150,
    botFill: 0,
    seed: 12345,
    ...overrides,
  });
  return s;
}

export async function closeAll(s, ...clients) {
  for (const c of clients) c.close();
  await s.close();
}

// Queue one or more clients and return their `start` messages once received.
export async function startMatch(s, ...clients) {
  for (const c of clients) c.send({ t: "queue" });
  const starts = [];
  for (const c of clients) starts.push(await c.waitFor((m) => m.t === "start", 4000, "start"));
  return starts;
}

// Teleport a player to `target` with legal-sized input steps (<= 18 m each).
// `fallbackStart` is used until the first teleport sets client.pos.
export async function teleport(client, fallbackStart, target) {
  const cur = (client.pos || fallbackStart).slice();
  for (let i = 0; i < 80; i++) {
    const dx = target[0] - cur[0];
    const dy = target[1] - cur[1];
    const dz = target[2] - cur[2];
    const len = Math.hypot(dx, dy, dz);
    if (len <= 15) break;
    cur[0] += (dx / len) * 18;
    cur[1] += (dy / len) * 18;
    cur[2] += (dz / len) * 18;
    client.send({ t: "in", seq: i, p: cur.slice(), yaw: 0, pitch: 0, v: [0, 0, 0], lh: cur, rh: cur, st: 1 });
  }
  client.send({ t: "in", seq: 999, p: target.slice(), yaw: 0, pitch: 0, v: [0, 0, 0], lh: target, rh: target, st: 1 });
  client.pos = target.slice();
  return target;
}

// Fast storm used by the storm test.
// t=1.0s: 20 dmg (wait), t=2.0s and 3.0s: 20 dmg (shrink to radius 2),
// then phase 1 (50 dps) kills at t=4.0s.
export const FAST_STORM = [
  { wait: 1.2, shrink: 2.0, from: 400, to: 2, dps: 20 },
  { wait: 60, shrink: 1, from: 2, to: 0.1, dps: 50 },
];

export { STORM_PHASES };
