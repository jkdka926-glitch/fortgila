// Voice relay and bot behavior.
import test from "node:test";
import assert from "node:assert/strict";
import { startTestServer, startMatch, TestClient, sleep, teleport } from "./helpers.mjs";

test("voice frames are relayed to other players with the speaker id prefixed", async () => {
  const s = await startTestServer({ botFill: 0, lobbyCountdownMs: 100, stormPhases: [{ wait: 600, shrink: 10, from: 520, to: 520, dps: 1 }] });
  try {
    const a = await TestClient.connect(s.port, "Talker");
    const b = await TestClient.connect(s.port, "Listener");
    const c = await TestClient.connect(s.port, "Outsider");
    await startMatch(s, a, b);
    a.clear(); b.clear(); c.clear();

    const pcm = Buffer.from([0x01, 0x10, 0x20, 0x30, 0x40, 0x50]);
    a.sendBinary(pcm);
    const frame = await b.waitForBinary(1);
    assert.equal(frame.length, 8);
    assert.equal(frame[0], 0x01);
    assert.equal(frame.readUInt16BE(1), a.id);
    assert.deepEqual([...frame.subarray(3)], [0x10, 0x20, 0x30, 0x40, 0x50]);

    // Sender does not get its own voice; a queued but unmatched client gets nothing.
    // Oversized frames (> 8 KB) and non-voice frames are ignored.
    a.sendBinary(Buffer.alloc(9000, 1));
    a.sendBinary(Buffer.from([0x02, 1, 2, 3]));
    await sleep(150);
    assert.equal(a.bin.length, 0);
    assert.equal(b.bin.length, 1);
    assert.equal(c.bin.length, 0);

    a.close(); b.close(); c.close();
  } finally {
    await s.close();
  }
});

test("bots move, fight, take damage and can be killed by a player", async () => {
  const s = await startTestServer({ botFill: 29, lobbyCountdownMs: 100, stormPhases: [{ wait: 600, shrink: 10, from: 520, to: 520, dps: 1 }] });
  try {
    const a = await TestClient.connect(s.port, "Hunter");
    const [st] = await startMatch(s, a);
    const bots = st.players.filter((p) => p.bot);
    assert.equal(bots.length, 29);
    assert.equal(st.players.length, 30);

    // Snapshot tracks bot positions changing over time.
    const snap1 = await a.waitFor((m) => m.t === "snap");
    const botSnap1 = snap1.players.find((p) => p.id === bots[0].id);
    assert.ok(botSnap1);
    await sleep(700);
    const snaps = a.msgs.filter((m) => m.t === "snap");
    const botSnap2 = snaps[snaps.length - 1].players.find((p) => p.id === bots[0].id);
    const moved = Math.hypot(botSnap2.p[0] - botSnap1.p[0], botSnap2.p[2] - botSnap1.p[2]);
    assert.ok(moved > 1, "bot should move, moved " + moved);

    // Walk to a bot and shoot it until it dies (pistol: 5 body shots = 120).
    const meSpawn = st.players.find((p) => p.id === a.id).spawn;
    const targetId = bots[0].id;
    let target = null;
    for (let i = 0; i < 20; i++) {
      const latest = a.msgs.filter((m) => m.t === "snap").pop();
      target = latest.players.find((p) => p.id === targetId);
      if (!target) break;
      const stand = [target.p[0] + 8, 0, target.p[2]];
      await teleport(a, meSpawn, stand);
      await sleep(120);
      const cur = a.msgs.filter((m) => m.t === "snap").pop().players.find((p) => p.id === a.id);
      if (Math.hypot(cur.p[0] - stand[0], cur.p[2] - stand[2]) < 0.5) break;
    }
    const cur = a.msgs.filter((m) => m.t === "snap").pop();
    const me = cur.players.find((p) => p.id === a.id);
    const bot = cur.players.find((p) => p.id === targetId);
    token: {
      if (!bot) break token;
      const eye = [me.p[0], me.p[1] + 1.5, me.p[2]];
      const aimAt = (bp) => {
        const chest = [bp[0], bp[1] + 0.9, bp[2]];
        return [chest[0] - eye[0], chest[1] - eye[1], chest[2] - eye[2]];
      };
      for (let shot = 0; shot < 10; shot++) {
        const latestSnap = a.msgs.filter((m) => m.t === "snap").pop();
        const b = latestSnap.players.find((p) => p.id === targetId);
        if (!b) break;
        const hmBefore = a.count((m) => m.t === "hitmark");
        a.send({ t: "shot", seq: shot, w: "pistol", o: eye, d: aimAt(b.p) });
        await sleep(260);
        if (a.count((m) => m.t === "hitmark") > hmBefore) {
          const hm = a.msgs.filter((m) => m.t === "hitmark").pop();
          if (hm.killed) break;
        }
      }
    }
    await sleep(300);
    const finalSnap = a.msgs.filter((m) => m.t === "snap").pop();
    if (finalSnap) assert.ok(!finalSnap.players.some((p) => p.id === targetId), "bot should be eliminated");
    a.close();
  } finally {
    await s.close();
  }
});
