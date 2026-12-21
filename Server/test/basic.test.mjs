// Basic connection tests: hello/welcome, error handling, ping, /health.
import test from "node:test";
import assert from "node:assert/strict";
import { startTestServer, TestClient, sleep } from "./helpers.mjs";

test("hello/welcome, ping/pong and /health", async () => {
  const s = await startTestServer({ lobbyCountdownMs: 5000 });
  try {
    const anon = await TestClient.connect(s.port, "Anon", { hello: false });
    anon.send({ t: "queue" });
    const err = await anon.waitFor((m) => m.t === "err");
    assert.match(err.msg, /hello/);

    const w = await anon.hello();
    assert.equal(typeof w.id, "number");
    assert.equal(w.name, "Anon");
    assert.equal(typeof w.serverTime, "number");
    assert.equal(w.online, 1);

    anon.send({ t: "ping", ts: 777 });
    const pong = await anon.waitFor((m) => m.t === "pong");
    assert.equal(pong.ts, 777);
    assert.equal(typeof pong.time, "number");

    // Name sanitizing: non-printables stripped, default fallback, 16 char limit.
    const b = await TestClient.connect(s.port, "  \u0001  ");
    assert.equal(b.msgs.find((m) => m.t === "welcome").name, "Player");
    const c = await TestClient.connect(s.port, "Abcdefghijklmnopqrstuvwxyz");
    assert.equal(c.msgs.find((m) => m.t === "welcome").name.length, 16);

    // Invalid JSON gets an error, not a crash.
    b.ws.send("{not json");
    await sleep(50);
    assert.ok(b.msgs.some((m) => m.t === "err" && /json/.test(m.msg)));

    const health = await (await fetch(`http://127.0.0.1:${s.port}/health`)).json();
    assert.equal(health.ok, true);
    assert.equal(health.online, 3);
    assert.equal(health.queued, 0);
    assert.equal(health.matches, 0);
    assert.equal(typeof health.uptime, "number");

    const nf = await fetch(`http://127.0.0.1:${s.port}/nope`);
    assert.equal(nf.status, 404);
    anon.close(); b.close(); c.close();
  } finally {
    await s.close();
  }
});

test("leaveQueue removes a client and stops the countdown when empty", async () => {
  const s = await startTestServer({ lobbyCountdownMs: 600 });
  try {
    const a = await TestClient.connect(s.port, "A");
    a.send({ t: "queue" });
    const q = await a.waitFor((m) => m.t === "queued");
    assert.equal(q.count, 1);
    assert.ok(q.startsInMs <= 600 && q.startsInMs > 0);
    const qc = await a.waitFor((m) => m.t === "queueCount");
    assert.equal(qc.count, 1);
    a.send({ t: "leaveQueue" });
    await sleep(900);
    assert.equal(a.count((m) => m.t === "start"), 0);
    assert.equal(s.state.queue.length, 0);
    a.close();
  } finally {
    await s.close();
  }
});
