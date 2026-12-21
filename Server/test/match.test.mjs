// Match start, snapshots, movement validation, inventory, healing, building,
// storm, shots, eliminations, disconnect cleanup and full 30-player lobby.
import test from "node:test";
import assert from "node:assert/strict";
import {
  startTestServer, startMatch, teleport, sleep, TestClient, FAST_STORM, STORM_PHASES,
} from "./helpers.mjs";
import { WEAPONS, STORM_INITIAL_RADIUS, BUILD } from "../src/protocol.js";

test("queue starts a 30-player match with deterministic spawns, loot and the given shape", async () => {
  const s = await startTestServer({ botFill: 28, lobbyCountdownMs: 150 });
  try {
    const a = await TestClient.connect(s.port, "Alpha");
    const b = await TestClient.connect(s.port, "Bravo");
    a.send({ t: "queue" });
    const q = await a.waitFor((m) => m.t === "queued");
    assert.equal(q.count, 1);
    const [sa, sb] = await startMatch(s, a, b);
    // startMatch queues both again; a was queued twice which must be a no-op.
    for (const st of [sa, sb]) {
      assert.equal(st.t, "start");
      assert.match(st.matchId, /^m\d+$/);
      assert.equal(st.players.length, 30);
      assert.equal(st.bots, 28);
      assert.equal(typeof st.seed, "number");
      assert.ok(Array.isArray(st.loot));
      assert.equal(st.loot.length, 260);
      assert.equal(st.players.filter((p) => p.bot).length, 28);
      // Spawns on the ring 260..380, unique ids.
      const ids = new Set();
      for (const p of st.players) {
        ids.add(p.id);
        const r = Math.hypot(p.spawn[0], p.spawn[2]);
        assert.ok(r >= 259 && r <= 381, "spawn radius " + r);
        assert.equal(p.spawn.length, 3);
        assert.equal(typeof p.name, "string");
        assert.equal(typeof p.bot, "boolean");
      }
      assert.equal(ids.size, 30);
      const st0 = st.storm;
      assert.equal(st0.cx, 0);
      assert.equal(st0.r, STORM_INITIAL_RADIUS);
      assert.equal(st0.tr, STORM_PHASES[0].to);
      assert.equal(st0.ph, 0);
      assert.equal(st0.dps, STORM_PHASES[0].dps);
      assert.ok(st0.t > 0 && st0.t <= 50000);
      for (const l of st.loot) {
        assert.match(l.id, /^l\d+$/);
        assert.equal(typeof l.k, "string");
        assert.ok(Number.isFinite(l.x) && Number.isFinite(l.y) && Number.isFinite(l.z));
        assert.ok(l.n >= 1);
        const r = Math.hypot(l.x, l.z);
        assert.ok(r >= 29.9 && r <= 420.1, "loot radius " + r);
      }
    }
    assert.equal(sa.you, a.id);
    assert.equal(sb.you, b.id);
    assert.equal(sa.matchId, sb.matchId);
    assert.deepEqual(sa.loot, sb.loot); // deterministic and identical
    assert.equal(s.state.matches.size, 1);
    assert.equal(s.state.queue.length, 0);

    // Server sends the starting inventory right after the match starts.
    const inv = await a.waitFor((m) => m.t === "inv");
    assert.deepEqual(inv.weapons, ["pistol"]);
    assert.equal(inv.ammo.light, 36);
    assert.deepEqual(inv.mats, { wood: 0, brick: 0, metal: 0 });
    assert.deepEqual(inv.items, { bandage: 0, medkit: 0, shield: 0 });

    // Snapshots arrive at ~10 Hz with rounded numbers.
    a.clear();
    await sleep(550);
    const snaps = a.msgs.filter((m) => m.t === "snap");
    assert.ok(snaps.length >= 3 && snaps.length <= 8, "snaps " + snaps.length);
    const snap = snaps[snaps.length - 1];
    assert.equal(snap.players.length, 30);
    const me = snap.players.find((p) => p.id === a.id);
    assert.ok(me);
    assert.equal(me.p.length, 3);
    assert.ok(me.hp > 0 && me.hp <= 100); // bots may already be shooting
    assert.equal(me.sh, 0);
    assert.equal(me.held, "pistol");
    assert.equal(me.st & 1, 1);
    for (const v of me.p) assert.equal(Math.round(v * 100) / 100, v);

    // Same seed -> same loot on a second server.
    const s2 = await startTestServer({ botFill: 28 });
    const c = await TestClient.connect(s2.port, "Charlie");
    const [sc] = await startMatch(s2, c);
    assert.deepEqual(sc.loot, sa.loot);
    c.close();
    a.close(); b.close();
    await s2.close();
  } finally {
    await s.close();
  }
});

test("30 real players in the queue start immediately with no bots", async () => {
  const s = await startTestServer({ botFill: 30, lobbyCountdownMs: 60000 });
  try {
    const clients = [];
    for (let i = 0; i < 30; i++) clients.push(await TestClient.connect(s.port, "P" + i));
    for (const c of clients) c.send({ t: "queue" });
    const starts = [];
    for (const c of clients) starts.push(await c.waitFor((m) => m.t === "start", 5000, "start"));
    assert.equal(starts[0].players.length, 30);
    assert.equal(starts[0].bots, 0);
    assert.equal(new Set(starts.map((x) => x.you)).size, 30);
    assert.equal(s.state.queue.length, 0);
    for (const c of clients) c.close();
  } finally {
    await s.close();
  }
});

test("movement inputs are sanitized and teleport-sized jumps are rejected", async () => {
  const s = await startTestServer({ botFill: 0, lobbyCountdownMs: 100 });
  try {
    const a = await TestClient.connect(s.port, "Mover");
    const [st] = await startMatch(s, a);
    const spawn = st.players.find((p) => p.id === a.id).spawn;
    const base = [spawn[0], 0, spawn[2]];
    a.clear();
    a.send({ t: "in", seq: 1, p: [base[0] + 5, 12, base[2] - 3], yaw: 1.25, pitch: -0.5, v: [1, 2, 3], lh: [0, 0, 0], rh: [1, 1, 1], st: 3 });
    await sleep(250);
    let snap = (await a.waitFor((m) => m.t === "snap" && m.players.length > 0));
    let me = snap.players.find((p) => p.id === a.id);
    assert.ok(Math.abs(me.p[0] - (base[0] + 5)) < 0.01);
    assert.ok(Math.abs(me.p[1] - 12) < 0.01);
    assert.equal(me.yaw, 1.25);
    assert.equal(me.pitch, -0.5);
    assert.deepEqual(me.v, [1, 2, 3]);
    assert.equal(me.st & 3, 3);

    // Teleport attempt: must be rejected (position stays).
    a.clear();
    a.send({ t: "in", seq: 2, p: [base[0] + 300, 0, base[2]], yaw: 0, pitch: 0, v: [0, 0, 0], lh: [0, 0, 0], rh: [0, 0, 0], st: 1 });
    await sleep(250);
    snap = await a.waitFor((m) => m.t === "snap");
    me = snap.players.find((p) => p.id === a.id);
    assert.ok(Math.abs(me.p[0] - (base[0] + 5)) < 0.01, "teleport must be rejected");

    // A legal step is accepted and snapshot numbers are rounded to 2 decimals.
    a.clear();
    a.send({ t: "in", seq: 3, p: [base[0] + 7.123456, 12.5, base[2] - 3.987654], yaw: 0, pitch: 0, v: [0, 0, 0], lh: [0, 0, 0], rh: [0, 0, 0], st: 1 });
    await sleep(250);
    snap = await a.waitFor((m) => m.t === "snap");
    me = snap.players.find((p) => p.id === a.id);
    assert.equal(me.p[0], Math.round((base[0] + 7.123456) * 100) / 100);
    assert.equal(me.p[1], 12.5);
    assert.equal(me.p[2], Math.round((base[2] - 3.987654) * 100) / 100);
    a.close();
  } finally {
    await s.close();
  }
});

test("loot: take, inventory update, drop, heal items", async () => {
  const s = await startTestServer({ botFill: 0, lobbyCountdownMs: 100, stormPhases: [{ wait: 600, shrink: 10, from: 520, to: 520, dps: 1 }] });
  try {
    const a = await TestClient.connect(s.port, "Looter");
    const [st] = await startMatch(s, a);
    const spawn = st.players.find((p) => p.id === a.id).spawn;
    a.clear();

    const wood = st.loot.find((l) => l.k === "wood");
    const bandage = st.loot.find((l) => l.k === "bandage");
    const medkit = st.loot.find((l) => l.k === "medkit");
    const shield = st.loot.find((l) => l.k === "shield");
    const ar = st.loot.find((l) => l.k === "ar");
    const ammo = st.loot.find((l) => l.k === "ammo_medium");

    // Too far: rejected.
    await teleport(a, spawn, [spawn[0], 0, spawn[2]]);
    a.send({ t: "take", id: wood.id });
    let err = await a.waitFor((m) => m.t === "err");
    assert.match(err.msg, /too far/);

    let inv;
    const take = async (l, expected) => {
      await teleport(a, spawn, [l.x + 1, 0, l.z]);
      a.send({ t: "take", id: l.id });
      await a.waitFor((m) => m.t === "loot" && m.id === l.id && m.by === a.id);
      inv = await a.waitFor((m) => m.t === "inv" && expected(m));
      assert.ok(inv);
    };
    await take(wood, (m) => m.mats.wood === wood.n);
    await take(bandage, (m) => m.items.bandage === bandage.n);
    await take(medkit, (m) => m.items.medkit === medkit.n);
    await take(shield, (m) => m.items.shield === shield.n);
    await take(ar, (m) => m.weapons.includes("ar"));
    await take(ammo, (m) => m.ammo.medium === ammo.n);

    // Drop wood: lootAdd appears, inventory decreases.
    const lastPos = [wood.x + 1, 0, wood.z];
    await teleport(a, spawn, lastPos);
    a.send({ t: "drop", k: "wood", n: 7, p: [lastPos[0], 0, lastPos[2]] });
    const add = await a.waitFor((m) => m.t === "lootAdd");
    assert.equal(add.l.k, "wood");
    assert.equal(add.l.n, 7);
    assert.match(add.l.id, /^l\d+$/);
    inv = await a.waitFor((m) => m.t === "inv" && m.mats.wood === wood.n - 7);
    assert.ok(inv);

    // Dropping the last weapon is rejected; dropping the AR works.
    a.send({ t: "drop", k: "ar", n: 1, p: [0, 0, 0] });
    await a.waitFor((m) => m.t === "inv" && !m.weapons.includes("ar"));
    a.send({ t: "drop", k: "pistol", n: 1, p: [0, 0, 0] });
    err = await a.waitFor((m) => m.t === "err" && /last weapon/.test(m.msg));
    assert.ok(err);

    // Heal: damage is needed first for hp items; shield works at full health.
    a.clear();
    a.send({ t: "use", item: "shield" });
    const heal = await a.waitFor((m) => m.t === "heal");
    assert.equal(heal.by, a.id);
    assert.equal(heal.item, "shield");
    assert.equal(heal.sh, 25);
    await a.waitFor((m) => m.t === "inv" && m.items.shield === shield.n - 1);

    // Unknown loot id -> error.
    a.send({ t: "take", id: "l999999" });
    err = await a.waitFor((m) => m.t === "err" && /no such loot/.test(m.msg));
    assert.ok(err);
    a.close();
  } finally {
    await s.close();
  }
});

test("building: material cost, edit, damage, destroy and salvage", async () => {
  const s = await startTestServer({ botFill: 0, lobbyCountdownMs: 100, stormPhases: [{ wait: 600, shrink: 10, from: 520, to: 520, dps: 1 }] });
  try {
    const a = await TestClient.connect(s.port, "Builder");
    const [st] = await startMatch(s, a);
    const spawn = st.players.find((p) => p.id === a.id).spawn;

    // No materials yet: rejected.
    a.send({ t: "build", k: "wall", m: "wood", p: [spawn[0] + 2, 0, spawn[2]], yaw: 0 });
    let err = await a.waitFor((m) => m.t === "err" && /materials/.test(m.msg));
    assert.ok(err);

    // Gather wood from loot.
    const wood = st.loot.find((l) => l.k === "wood");
    await teleport(a, spawn, [wood.x + 1, 0, wood.z]);
    a.send({ t: "take", id: wood.id });
    const inv1 = await a.waitFor((m) => m.t === "inv" && m.mats.wood === wood.n);
    const startWood = inv1.mats.wood;

    // Too far to build.
    a.send({ t: "build", k: "wall", m: "wood", p: [wood.x + 30, 0, wood.z], yaw: 0 });
    err = await a.waitFor((m) => m.t === "err" && /too far/.test(m.msg));
    assert.ok(err);

    // Place a wall.
    const bp = [wood.x + 2, 0, wood.z];
    a.send({ t: "build", k: "wall", m: "wood", p: bp, yaw: 90 });
    const built = await a.waitFor((m) => m.t === "build");
    const b = built.b;
    assert.match(b.id, /^b\d+$/);
    assert.equal(b.k, "wall");
    assert.equal(b.m, "wood");
    assert.equal(b.hp, BUILD.hp.wood);
    assert.equal(b.o, a.id);
    assert.equal(b.edit, "");
    assert.deepEqual(b.p, bp);
    assert.equal(b.yaw, 90);
    await a.waitFor((m) => m.t === "inv" && m.mats.wood === startWood - BUILD.cost);

    // Edit (door): hp -25%, only once, only by the owner.
    a.send({ t: "edit", id: b.id, e: "door" });
    const ed = await a.waitFor((m) => m.t === "buildEdit");
    assert.equal(ed.e, "door");
    assert.equal(ed.hp, BUILD.hp.wood - Math.round(BUILD.hp.wood * BUILD.editHpFactor));
    const hpAfterEdit = ed.hp;
    a.send({ t: "edit", id: b.id, e: "window" });
    err = await a.waitFor((m) => m.t === "err" && /already edited/.test(m.msg));
    assert.ok(err);

    // Hit: damage clamped, hp updates, no destruction yet.
    a.send({ t: "buildHit", id: b.id, dmg: 9999 });
    let hpMsg = await a.waitFor((m) => m.t === "buildHp");
    assert.equal(hpMsg.id, b.id);
    assert.equal(hpMsg.hp, hpAfterEdit - BUILD.maxHitDmg);

    // Destroy: the build has 52 hp left, one 60 damage hit removes it and
    // salvages 5 materials.
    a.clear();
    a.send({ t: "buildHit", id: b.id, dmg: 60 });
    const del = await a.waitFor((m) => m.t === "buildDel");
    assert.equal(del.id, b.id);
    assert.equal(del.by, a.id);
    await a.waitFor((m) => m.t === "inv" && m.mats.wood === startWood - BUILD.cost + BUILD.salvage);

    // Hit on a removed build -> error.
    a.send({ t: "buildHit", id: b.id, dmg: 10 });
    err = await a.waitFor((m) => m.t === "err" && /no such build/.test(m.msg));
    assert.ok(err);
    a.close();
  } finally {
    await s.close();
  }
});

test("storm shrinks and damages players outside the circle once per second", async () => {
  const s = await startTestServer({ botFill: 0, lobbyCountdownMs: 100, stormPhases: FAST_STORM });
  try {
    const a = await TestClient.connect(s.port, "Stormy");
    const [st] = await startMatch(s, a);
    assert.equal(st.storm.ph, 0);
    assert.equal(st.storm.dps, 20);
    // Spawn is at radius 260..380, far outside radius 400 -> wait, 400 covers
    // most spawns; damage starts when the radius shrinks below the spawn radius
    // or immediately for spawns beyond 400 (none). Walk to radius 500 instead.
    const spawn = st.players.find((p) => p.id === a.id).spawn;
    const out = [(spawn[0] / Math.hypot(spawn[0], spawn[2])) * 500, 0, (spawn[2] / Math.hypot(spawn[0], spawn[2])) * 500];
    a.clear();
    await teleport(a, spawn, out);
    const dmg = await a.waitFor((m) => m.t === "dmg", 3000, "storm dmg");
    assert.equal(dmg.by, null);
    assert.equal(dmg.name, "Storm");
    assert.equal(dmg.amount, 20);
    assert.equal(dmg.hp, 80);
    assert.equal(dmg.sh, 0);
    // Storm state in snapshots advances to phase 1 after the first shrink.
    const adv = await a.waitFor((m) => m.t === "snap" && m.ph === 1, 3500, "phase 1 snap");
    assert.equal(adv.storm.tr, 0.1);
    assert.equal(adv.storm.dps, 50);
    // Wait for storm to kill (5 hits of 20 at 1 per second -> death, match ends).
    const death = await a.waitFor((m) => m.t === "death", 7000, "storm death");
    assert.equal(death.by, null);
    assert.equal(death.byName, "Storm");
    assert.equal(death.placement, 1); // last player alive; match ends with no winner
    const end = await a.waitFor((m) => m.t === "end", 1000, "end");
    assert.equal(end.winner, null);
    assert.equal(end.youWon, false);
    assert.equal(s.state.matches.size, 0);
    a.close();
  } finally {
    await s.close();
  }
});

test("shots: hit, damage, shield absorption, kill, death and victory end", async () => {
  const s = await startTestServer({ botFill: 0, lobbyCountdownMs: 100, stormPhases: [{ wait: 600, shrink: 10, from: 520, to: 520, dps: 1 }] });
  try {
    const a = await TestClient.connect(s.port, "Shooter");
    const b = await TestClient.connect(s.port, "Target");
    const [sa, sb] = await startMatch(s, a, b);
    const pa = sa.players.find((p) => p.id === a.id).spawn;
    const pb = sa.players.find((p) => p.id === b.id).spawn;
    a.clear(); b.clear();

    // Move A near B (legal 18 m steps).
    const stand = [pb[0] + 10, 0, pb[2]];
    await teleport(a, pa, stand);
    await sleep(200);
    let snap = await a.waitFor((m) => m.t === "snap" && m.players.some((p) => p.id === a.id && Math.abs(p.p[0] - stand[0]) < 0.01));
    assert.ok(snap.players.some((p) => p.id === b.id));

    // Sneaky shot: origin far from the shooter is rejected.
    a.send({ t: "shot", seq: 1, w: "pistol", o: [pb[0], 1.5, pb[2]], d: [0, 0, 1] });
    let err = await a.waitFor((m) => m.t === "err");
    assert.match(err.msg, /origin too far/);

    // Shot with a weapon not owned.
    a.send({ t: "shot", seq: 2, w: "sniper", o: [stand[0], 1.5, stand[2]], d: [1, 0, 0] });
    err = await a.waitFor((m) => m.t === "err" && /not owned/.test(m.msg));
    assert.ok(err);

    // Aim at B's chest from A's eye position.
    const eye = [stand[0], 1.6, stand[2]];
    const chest = [pb[0], 1.0, pb[2]];
    const dir = [chest[0] - eye[0], chest[1] - eye[1], chest[2] - eye[2]];
    const sendShot = (seq) => a.send({ t: "shot", seq, w: "pistol", o: eye, d: dir });
    const hitCount = () => a.count((m) => m.t === "hitmark");

    // First shot hits; an immediate second shot is rejected by the fire rate check.
    const h0 = hitCount();
    sendShot(1);
    await a.waitFor((m) => m.t === "hitmark" && hitCount() > h0, 1500, "hitmark 1");
    sendShot(50);
    await a.waitFor((m) => m.t === "err" && /fire rate/.test(m.msg), 800, "fire rate err");
    await sleep(WEAPONS.pistol.interval * 1000 + 30);

    const hm = a.msgs.filter((m) => m.t === "hitmark")[0];
    assert.equal(hm.head, false);
    assert.equal(hm.killed, false);
    assert.equal(hm.dmg, 24);
    let dmg = await b.waitFor((m) => m.t === "dmg");
    assert.equal(dmg.by, a.id);
    assert.equal(dmg.name, "Shooter");
    assert.equal(dmg.amount, 24);
    assert.equal(dmg.hp, 76);
    assert.equal(dmg.dir.length, 3);
    assert.equal(Math.round(Math.hypot(...dmg.dir)), 1);

    // Shots 2..4 hit; the 5th kills (4*24 = 96, then 24 -> 0 hp).
    for (let i = 2; i <= 4; i++) {
      const before = hitCount();
      sendShot(i);
      await a.waitFor((m) => m.t === "hitmark" && hitCount() > before, 1500, "hitmark " + i);
      await sleep(WEAPONS.pistol.interval * 1000 + 30);
    }
    const beforeKill = hitCount();
    sendShot(5);
    await sleep(60);
    const killHm = await a.waitFor((m) => m.t === "hitmark" && m.killed === true, 1500, "killing hitmark");
    assert.equal(killHm.dmg, 24);
    assert.ok(a.count((m) => m.t === "hitmark") > beforeKill);
    const elim = await a.waitFor((m) => m.t === "elim" && m.id === b.id);
    assert.equal(elim.by, a.id);
    assert.equal(elim.byName, "Shooter");
    assert.equal(elim.alive, 1);
    // Shots broadcast as fx to both players (o, e, hit id).
    const fx = a.msgs.filter((m) => m.t === "fx" && m.k === "shot");
    assert.ok(fx.length >= 5);
    assert.equal(fx[0].by, a.id);
    assert.equal(fx[0].w, "pistol");
    assert.equal(fx[0].hit, b.id);
    assert.equal(fx[0].o.length, 3);
    assert.equal(fx[0].e.length, 3);
    assert.ok(b.msgs.some((m) => m.t === "fx" && m.k === "shot"));

    // Victim: death with placement 2, then end; winner gets end with youWon.
    const death = await b.waitFor((m) => m.t === "death");
    assert.equal(death.by, a.id);
    assert.equal(death.placement, 2);
    assert.equal(death.spectate, a.id);
    const endB = await b.waitFor((m) => m.t === "end");
    assert.equal(endB.youWon, false);
    assert.equal(endB.winner.id, a.id);
    assert.equal(endB.winner.name, "Shooter");
    assert.equal(endB.winner.bot, false);
    assert.equal(endB.placements.length, 2);
    assert.equal(endB.placements[0].placement, 1);
    assert.equal(endB.placements[0].id, a.id);
    assert.equal(endB.placements[1].placement, 2);
    const endA = await a.waitFor((m) => m.t === "end");
    assert.equal(endA.youWon, true);
    // Dead players are no longer in snapshots; match is cleaned up; can queue again.
    assert.equal(s.state.matches.size, 0);
    a.clear(); b.clear();
    await sleep(250);
    assert.equal(a.msgs.filter((m) => m.t === "snap").length, 0);

    // A can queue for a new match after the end.
    a.send({ t: "queue" });
    await a.waitFor((m) => m.t === "start", 2000, "requeue start");
    a.close(); b.close();
  } finally {
    await s.close();
  }
});

test("disconnect and leave are treated as eliminations and clean up the match", async () => {
      const s = await startTestServer({ botFill: 27, lobbyCountdownMs: 100 });
  try {
    const a = await TestClient.connect(s.port, "Stay");
    const b = await TestClient.connect(s.port, "Go");
    const c = await TestClient.connect(s.port, "Leave");
    const [sa] = await startMatch(s, a, b, c);
    assert.equal(sa.players.length, 30);
    assert.equal(sa.bots, 27);
    a.clear(); b.clear(); c.clear();

    // B disconnects.
    b.close();
    const elimB = await a.waitFor((m) => m.t === "elim" && m.byName === "Left");
    assert.equal(elimB.by, null);
    assert.equal(elimB.alive, 29);

    // C sends leave -> eliminated, gets no further messages, match continues.
    c.send({ t: "leave" });
    const elimC = await a.waitFor((m) => m.t === "elim" && m.id !== elimB.id);
    assert.equal(elimC.byName, "Left");
    assert.equal(elimC.alive, 28);

    // A leaves too: no real players left, match closes quietly.
    a.send({ t: "leave" });
    await sleep(300);
    assert.equal(s.state.matches.size, 0);
    // A is idle again and can queue.
    a.clear();
    a.send({ t: "queue" });
    await a.waitFor((m) => m.t === "start", 2000, "start after leave");
    a.close(); c.close();
  } finally {
    await s.close();
  }
});
