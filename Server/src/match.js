// Authoritative match simulation: players, inventory, loot, shots, building,
// storm, bots, snapshots and match end.

import {
  WEAPONS, AMMO_TYPES, LOOT_KINDS, START_INVENTORY, MAX_WEAPONS, HEAL_ITEMS, BUILD,
  SNAP_HZ, WORLD_LIMIT, MIN_Y, MAX_Y, MAX_INPUT_STEP, ST_SPECTATING, ST_GROUNDED,
  SPAWN_COUNT, LOOT_COUNT, HIT_RADIUS, HIT_HEIGHT, HEAD_HEIGHT, HEAD_MULT,
  SHOTGUN_FULL_DIST, SHOTGUN_FALLOFF_END, SHOTGUN_MIN_MULT,
} from "./protocol.js";
import { Storm } from "./storm.js";
import { BOT_NAMES, makeBotBrain, updateBots } from "./bots.js";
import {
  round2, r3, clamp, makeRng, shuffle, randRange, randInt, isVec3, isVec4, isFiniteNum,
  rayCapsule,
} from "./util.js";

export class Match {
  constructor(hub, opts) {
    this.hub = hub;
    this.id = opts.id;
    this.seed = opts.seed;
    this.rng = makeRng(opts.seed);
    this.realCount = opts.realPlayers.length;
    this.botCount = opts.botFill;
    this.finished = false;
    this.players = new Map();
    this.loot = new Map();
    this.builds = new Map();
    this.nextLootId = 1;
    this.nextBuildId = 1;
    this.placements = new Map();
    this.startedAt = opts.now;
    this.lastSnapAt = 0;
    this.lastStormTickAt = opts.now;
    this.lastBotTickAt = opts.now;
    this._spawnAll(opts.realPlayers, opts.now);
    this.storm = new Storm(this.rng, opts.stormPhases, opts.now);
    this._spawnLoot();
  }

  // ---------------------------------------------------------------- setup

  _spawnAll(realPlayers, now) {
    // Deterministic spawn ring: 30 points on a ring (r 260..380) with jitter.
    const spawns = [];
    for (let i = 0; i < SPAWN_COUNT; i++) {
      const ang = (i / SPAWN_COUNT) * Math.PI * 2 + randRange(this.rng, -0.08, 0.08);
      const rad = randRange(this.rng, 260, 380);
      spawns.push([round2(Math.cos(ang) * rad), 0, round2(Math.sin(ang) * rad)]);
    }
    shuffle(spawns, this.rng);

    const humans = realPlayers.slice(0, SPAWN_COUNT);
    let si = 0;
    for (const client of humans) {
      const pl = this._newPlayer(client, false, spawns[si++] ?? [0, 0, 0], now);
      client.player = pl;
      this.players.set(pl.id, pl);
    }
    // Bots fill the rest of the match.
    const botCount = clamp(this.botCount, 0, SPAWN_COUNT - humans.length);
    for (let b = 0; b < botCount; b++) {
      const id = this.hub.nextPlayerId();
      const name = BOT_NAMES[(b + this.seed) % BOT_NAMES.length];
      const pl = this._newPlayer({ id, name, ws: null }, true, spawns[si++] ?? [0, 0, 0], now);
      this.players.set(pl.id, pl);
    }
    this.bots = botCount;
  }

  _newPlayer(client, bot, spawn, now) {
    const inv = START_INVENTORY();
    return {
      id: client.id,
      name: client.name,
      bot,
      ws: bot ? null : client.ws,
      client: bot ? null : client,
      p: [spawn[0], spawn[1], spawn[2]],
      yaw: 0,
      pitch: 0,
      v: [0, 0, 0],
      lh: [spawn[0] - 0.25, spawn[1] + 1.0, spawn[2] + 0.35],
      rh: [spawn[0] + 0.25, spawn[1] + 1.0, spawn[2] + 0.35],
      st: ST_GROUNDED,
      hp: 100,
      sh: 0,
      alive: true,
      kills: 0,
      held: "pistol",
      weapons: inv.weapons,
      ammo: inv.ammo,
      mats: inv.mats,
      items: inv.items,
      lastShotAt: -1e9,
      buildCount: 0,
      placement: 0,
      brain: bot ? makeBotBrain(this.rng) : null,
      joinedAt: now,
    };
  }

  _spawnLoot() {
    const rng = makeRng(this.seed + ":loot");
    const pickKind = () => {
      const r = rng();
      if (r < 0.30) return ["ar", "shotgun", "smg", "sniper", "pistol"][randInt(rng, 0, 4)];
      if (r < 0.55) return ["ammo_light", "ammo_medium", "ammo_heavy", "ammo_shell"][randInt(rng, 0, 3)];
      if (r < 0.75) return ["bandage", "medkit", "shield"][randInt(rng, 0, 2)];
      return ["wood", "brick", "metal"][randInt(rng, 0, 2)];
    };
    for (let i = 0; i < LOOT_COUNT; i++) {
      const k = pickKind();
      const ang = rng() * Math.PI * 2;
      const rad = randRange(rng, 30, 420);
      const l = {
        id: "l" + this.nextLootId++,
        k,
        x: round2(Math.cos(ang) * rad),
        y: 0,
        z: round2(Math.sin(ang) * rad),
        n: lootAmount(rng, k),
      };
      this.loot.set(l.id, l);
    }
  }

  startPayloadFor(player) {
    const players = [];
    // Real players first, then bots (stable order).
    for (const pl of this.players.values()) {
      if (!pl.bot) players.push({ id: pl.id, name: pl.name, bot: false, spawn: r3(pl.p) });
    }
    for (const pl of this.players.values()) {
      if (pl.bot) players.push({ id: pl.id, name: pl.name, bot: true, spawn: r3(pl.p) });
    }
    return {
      t: "start",
      matchId: this.id,
      you: player.id,
      seed: this.seed,
      bots: this.bots,
      players,
      storm: this.storm.summary(this.startedAt),
      loot: [...this.loot.values()].map((l) => ({ id: l.id, k: l.k, x: l.x, y: l.y, z: l.z, n: l.n })),
    };
  }

  // --------------------------------------------------------------- helpers

  send(player, msg) {
    const ws = player && player.ws;
    if (ws && ws.readyState === 1) ws.send(JSON.stringify(msg));
  }

  broadcast(msg, exceptId = null) {
    const data = JSON.stringify(msg);
    for (const pl of this.players.values()) {
      if (pl.bot || pl.id === exceptId) continue;
      if (pl.ws && pl.ws.readyState === 1) pl.ws.send(data);
    }
  }

  err(player, msg) {
    this.send(player, { t: "err", msg });
  }

  sendInv(player) {
    this.send(player, {
      t: "inv",
      weapons: player.weapons,
      ammo: player.ammo,
      mats: player.mats,
      items: player.items,
    });
  }

  aliveCount() {
    let n = 0;
    for (const pl of this.players.values()) if (pl.alive) n++;
    return n;
  }

  alivePlayers() {
    const out = [];
    for (const pl of this.players.values()) if (pl.alive) out.push(pl);
    return out;
  }

  // ---------------------------------------------------------------- damage

  // Returns { died, dmg, head } or null when the target is already dead.
  applyDamage(target, amount, attacker, opts = {}) {
    if (!target.alive) return null;
    let dmg = Math.max(0, Math.round(amount));
    let head = !!opts.head;
    if (head) dmg = Math.round(dmg * HEAD_MULT);
    const before = dmg;
    if (dmg > 0 && target.sh > 0) {
      const absorbed = Math.min(target.sh, dmg);
      target.sh -= absorbed;
      dmg -= absorbed;
    }
    if (dmg > 0) target.hp = Math.max(0, target.hp - dmg);
    if (attacker && attacker.id !== target.id && before > 0) {
      // hit feedback to a human shooter
      if (!opts.silent && !attacker.bot) {
        this.send(attacker, { t: "hitmark", head, killed: target.hp <= 0, dmg: before });
      }
    }
    if (!opts.silent && !target.bot) {
      const dir = attacker && attacker.id !== target.id
        ? norm3([target.p[0] - attacker.p[0], 0, target.p[2] - attacker.p[2]])
        : [0, 0, 0];
      this.send(target, {
        t: "dmg",
        by: attacker ? attacker.id : null,
        name: attacker ? attacker.name : (opts.byName || "Storm"),
        amount: before,
        hp: target.hp,
        sh: target.sh,
        dir,
      });
    }
    if (target.hp > 0) return { died: false, dmg: before, head };
    this._eliminate(target, attacker, opts.byName || null);
    return { died: true, dmg: before, head };
  }

  _eliminate(target, attacker, byNameOverride) {
    const placement = this.aliveCount();
    target.alive = false;
    target.hp = 0;
    target.placement = placement;
    this.placements.set(target.id, placement);
    const by = attacker ? attacker.id : null;
    const byName = byNameOverride || (attacker ? attacker.name : "Storm");
    if (attacker && attacker.id !== target.id) attacker.kills++;
    this.broadcast({ t: "elim", id: target.id, by, byName, alive: this.aliveCount() });
    if (!target.bot) {
      const spectate = this._pickSpectate(target.id);
      this.send(target, { t: "death", by, byName, placement, spectate });
    }
    if (this.aliveCount() <= 1) this.finish();
  }

  _pickSpectate(excludeId) {
    let fallback = null;
    for (const pl of this.players.values()) {
      if (!pl.alive || pl.id === excludeId) continue;
      if (!pl.bot) return pl.id;
      if (fallback === null) fallback = pl.id;
    }
    return fallback;
  }

  finish() {
    if (this.finished) return;
    this.finished = true;
    const alive = this.alivePlayers();
    const winner = alive.length === 1 ? alive[0] : null;
    if (winner) {
      winner.placement = 1;
      this.placements.set(winner.id, 1);
    }
    const placements = [...this.players.values()].map((pl) => ({
      id: pl.id,
      name: pl.name,
      bot: pl.bot,
      placement: pl.placement || 0,
    }));
    placements.sort((a, b) => a.placement - b.placement);
    const winnerInfo = winner ? { id: winner.id, name: winner.name, bot: winner.bot } : null;
    for (const pl of this.players.values()) {
      if (pl.bot) continue;
      this.send(pl, {
        t: "end",
        winner: winnerInfo,
        youWon: !!winner && winner.id === pl.id,
        placements,
      });
    }
    this.hub.endMatch(this);
  }

  // Called by the hub when a real player leaves or disconnects.
  removePlayer(player, now) {
    if (this.finished || !this.players.has(player.id)) return;
    const pl = this.players.get(player.id);
    if (pl.alive) {
      this._eliminate(pl, null, "Left");
    }
    // If no real players remain, stop the match quietly.
    let realLeft = 0;
    for (const p of this.players.values()) if (!p.bot && p.alive) realLeft++;
    if (realLeft === 0 && !this.finished) {
      this.finished = true;
      this.hub.endMatch(this);
    }
  }

  // ---------------------------------------------------------------- tick

  tick(now) {
    if (this.finished) return;
    const dt = Math.min(0.25, Math.max(0, (now - this.lastBotTickAt) / 1000));
    this.lastBotTickAt = now;

    // Storm damage once per second.
    if (now - this.lastStormTickAt >= 1000) {
      this.lastStormTickAt += 1000;
      if (now - this.lastStormTickAt > 2000) this.lastStormTickAt = now;
      const cur = this.storm.current(now);
      const dps = this.storm.summary(now).dps;
      for (const pl of this.alivePlayers()) {
        if (Math.hypot(pl.p[0] - cur.cx, pl.p[2] - cur.cz) > cur.r) {
          this.applyDamage(pl, dps, null, { byName: "Storm" });
          if (this.finished) return;
        }
      }
    }

    updateBots(this, now, dt);
    if (this.finished) return;

    if (now - this.lastSnapAt >= (1000 / SNAP_HZ) - 2) {
      this.lastSnapAt = now;
      this.sendSnapshot(now);
    }
  }

  sendSnapshot(now) {
    const players = [];
    for (const pl of this.players.values()) {
      if (!pl.alive) continue;
      players.push({
        id: pl.id,
        p: r3(pl.p),
        yaw: round2(pl.yaw),
        pitch: round2(pl.pitch),
        v: r3(pl.v),
        lh: r3(pl.lh),
        rh: r3(pl.rh),
        lrot: pl.lrot || null,
        rrot: pl.rrot || null,
        lc: pl.lc ?? 0.24, li: pl.li ?? 0.22, rc: pl.rc ?? 0.24, ri: pl.ri ?? 0.22,
        st: pl.st,
        hp: pl.hp,
        sh: pl.sh,
        held: pl.held,
      });
    }
    const storm = this.storm.summary(now);
    this.broadcast({
      t: "snap",
      time: round2((now - this.startedAt) / 1000),
      alive: this.aliveCount(),
      ph: storm.ph,
      storm,
      players,
    });
  }

  // -------------------------------------------------------------- messages

  handleMessage(player, msg, now) {
    switch (msg.t) {
      case "in": return this._onInput(player, msg, now);
      case "shot": return this._onShot(player, msg, now);
      case "take": return this._onTake(player, msg);
      case "drop": return this._onDrop(player, msg);
      case "use": return this._onUse(player, msg);
      case "build": return this._onBuild(player, msg, now);
      case "edit": return this._onEdit(player, msg);
      case "buildHit": return this._onBuildHit(player, msg);
      case "leave": return this.hub.leaveMatch(player, now);
      default: return this.err(player, "unknown message " + msg.t);
    }
  }

  _onInput(player, msg, now) {
    if (!isVec3(msg.p)) return;
    if (player.bot) return;
    const nx = clamp(msg.p[0], -WORLD_LIMIT, WORLD_LIMIT);
    const ny = clamp(msg.p[1], MIN_Y, MAX_Y);
    const nz = clamp(msg.p[2], -WORLD_LIMIT, WORLD_LIMIT);
    const jump = Math.hypot(nx - player.p[0], ny - player.p[1], nz - player.p[2]);
    if (jump > MAX_INPUT_STEP) return; // reject teleport-like jumps
    player.p = [nx, ny, nz];
    if (isFiniteNum(msg.yaw)) player.yaw = msg.yaw;
    if (isFiniteNum(msg.pitch)) player.pitch = msg.pitch;
    if (isVec3(msg.v)) player.v = [clamp(msg.v[0], -60, 60), clamp(msg.v[1], -60, 60), clamp(msg.v[2], -60, 60)];
    if (isVec3(msg.lh)) player.lh = msg.lh.slice(0, 3);
    if (isVec3(msg.rh)) player.rh = msg.rh.slice(0, 3);
    if (isVec4(msg.lrot)) player.lrot = msg.lrot.slice(0, 4);
    if (isVec4(msg.rrot)) player.rrot = msg.rrot.slice(0, 4);
    if (isFiniteNum(msg.lc)) player.lc = clamp(msg.lc, 0, 1);
    if (isFiniteNum(msg.li)) player.li = clamp(msg.li, 0, 1);
    if (isFiniteNum(msg.rc)) player.rc = clamp(msg.rc, 0, 1);
    if (isFiniteNum(msg.ri)) player.ri = clamp(msg.ri, 0, 1);
    if (Number.isFinite(msg.st)) player.st = (msg.st | 0) & ~ST_SPECTATING;
    if (typeof msg.held === "string" && WEAPONS[msg.held]) player.held = msg.held;
    player.lastInputAt = now;
  }

  _onShot(player, msg, now) {
    if (!player.alive) return;
    const def = WEAPONS[msg.w];
    if (!def || !player.weapons.includes(msg.w)) return this.err(player, "weapon not owned");
    if (now - player.lastShotAt < def.interval * 1000 - 15) return this.err(player, "fire rate");
    if (!(player.ammo[def.ammo] > 0)) return this.err(player, "no ammo");
    if (!isVec3(msg.o) || !isVec3(msg.d)) return this.err(player, "bad shot");
    const head = [player.p[0], player.p[1] + 1.5, player.p[2]];
    if (Math.hypot(msg.o[0] - head[0], msg.o[1] - head[1], msg.o[2] - head[2]) > 5) {
      return this.err(player, "shot origin too far");
    }
    const dl = Math.hypot(msg.d[0], msg.d[1], msg.d[2]);
    if (dl < 1e-6) return this.err(player, "bad direction");
    const d = [msg.d[0] / dl, msg.d[1] / dl, msg.d[2] / dl];
    const o = msg.o.slice(0, 3);

    player.lastShotAt = now;
    player.ammo[def.ammo] -= 1;
    player.held = msg.w;
    this.sendInv(player);

    // Find nearest player hit along the ray.
    let best = null;
    for (const pl of this.players.values()) {
      if (pl.id === player.id || !pl.alive) continue;
      const t = rayCapsule(o, d, pl.p, def.range, HIT_RADIUS, HIT_HEIGHT);
      if (t < 0) continue;
      if (!best || t < best.t) {
        const hitY = o[1] + d[1] * t;
        best = { pl, t, head: hitY > pl.p[1] + HEAD_HEIGHT };
      }
    }

    const endT = best ? best.t : def.range;
    const end = [o[0] + d[0] * endT, o[1] + d[1] * endT, o[2] + d[2] * endT];
    this.broadcast({ t: "fx", k: "shot", by: player.id, w: msg.w, o, e: end, hit: best ? best.pl.id : null });

    if (best) {
      let dmg = def.dmg;
      if (msg.w === "shotgun") {
        const dist = Math.hypot(end[0] - o[0], end[1] - o[1], end[2] - o[2]);
        const mult = dist <= SHOTGUN_FULL_DIST
          ? 1
          : Math.max(SHOTGUN_MIN_MULT, 1 - (1 - SHOTGUN_MIN_MULT) * ((dist - SHOTGUN_FULL_DIST) / (SHOTGUN_FALLOFF_END - SHOTGUN_FULL_DIST)));
        dmg = Math.round(dmg * mult);
      }
      this.applyDamage(best.pl, dmg, player, { head: best.head, weapon: msg.w });
    }
  }

  _onTake(player, msg) {
    if (!player.alive) return;
    const l = this.loot.get(msg.id);
    if (!l) return this.err(player, "no such loot");
    if (Math.hypot(player.p[0] - l.x, player.p[2] - l.z) > 5) {
      return this.err(player, "too far");
    }
    if (WEAPONS[l.k]) {
      if (player.weapons.length >= MAX_WEAPONS) return this.err(player, "weapon slots full");
      player.weapons.push(l.k);
    } else if (l.k.startsWith("ammo_")) {
      const type = l.k.slice(5);
      if (!AMMO_TYPES.includes(type)) return this.err(player, "bad ammo");
      player.ammo[type] += l.n;
    } else if (BUILD.mats.includes(l.k)) {
      player.mats[l.k] += l.n;
    } else if (HEAL_ITEMS[l.k]) {
      player.items[l.k] += l.n;
    } else {
      return this.err(player, "bad loot kind");
    }
    this.loot.delete(l.id);
    this.broadcast({ t: "loot", id: l.id, by: player.id });
    this.sendInv(player);
  }

  _onDrop(player, msg) {
    if (!player.alive) return;
    const k = msg.k;
    const n = clamp(Math.floor(Number(msg.n) || 1), 1, 999);
    if (!isVec3(msg.p)) return this.err(player, "bad drop position");
    const p = [clamp(msg.p[0], -WORLD_LIMIT, WORLD_LIMIT), clamp(msg.p[1], MIN_Y, MAX_Y), clamp(msg.p[2], -WORLD_LIMIT, WORLD_LIMIT)];
    let amount = n;
    if (WEAPONS[k]) {
      const idx = player.weapons.indexOf(k);
      if (idx < 0) return this.err(player, "not owned");
      if (player.weapons.length <= 1) return this.err(player, "cannot drop last weapon");
      player.weapons.splice(idx, 1);
      amount = 1;
    } else if (k.startsWith("ammo_")) {
      const type = k.slice(5);
      if (!AMMO_TYPES.includes(type) || player.ammo[type] <= 0) return this.err(player, "not owned");
      amount = Math.min(n, player.ammo[type]);
      player.ammo[type] -= amount;
    } else if (BUILD.mats.includes(k)) {
      if (player.mats[k] <= 0) return this.err(player, "not owned");
      amount = Math.min(n, player.mats[k]);
      player.mats[k] -= amount;
    } else if (HEAL_ITEMS[k]) {
      if (player.items[k] <= 0) return this.err(player, "not owned");
      amount = Math.min(n, player.items[k]);
      player.items[k] -= amount;
    } else {
      return this.err(player, "bad item kind");
    }
    const l = { id: "l" + this.nextLootId++, k, x: round2(p[0]), y: round2(p[1]), z: round2(p[2]), n: amount };
    this.loot.set(l.id, l);
    this.broadcast({ t: "lootAdd", l });
    this.sendInv(player);
  }

  _onUse(player, msg) {
    if (!player.alive) return;
    const def = HEAL_ITEMS[msg.item];
    if (!def) return this.err(player, "bad item");
    if (!(player.items[msg.item] > 0)) return this.err(player, "no item");
    player.items[msg.item] -= 1;
    if (def.hp) player.hp = Math.min(def.cap, player.hp + def.hp);
    if (def.sh) player.sh = Math.min(def.cap, player.sh + def.sh);
    this.broadcast({ t: "heal", by: player.id, item: msg.item, hp: player.hp, sh: player.sh });
    this.sendInv(player);
  }

  _onBuild(player, msg, now) {
    if (!player.alive) return;
    if (!BUILD.kinds.includes(msg.k)) return this.err(player, "bad build kind");
    if (!BUILD.mats.includes(msg.m)) return this.err(player, "bad material");
    if (!isVec3(msg.p)) return this.err(player, "bad position");
    if (player.buildCount >= BUILD.maxPerPlayer) return this.err(player, "build limit reached");
    if (player.mats[msg.m] < BUILD.cost) return this.err(player, "not enough materials");
    const p = [clamp(msg.p[0], -WORLD_LIMIT, WORLD_LIMIT), clamp(msg.p[1], MIN_Y, MAX_Y), clamp(msg.p[2], -WORLD_LIMIT, WORLD_LIMIT)];
    if (Math.hypot(p[0] - player.p[0], p[1] - player.p[1], p[2] - player.p[2]) > BUILD.placeRange) {
      return this.err(player, "too far to build");
    }
    const yaw = Number.isFinite(msg.yaw) ? round2(msg.yaw) : 0;
    player.mats[msg.m] -= BUILD.cost;
    player.buildCount++;
    const b = {
      id: "b" + this.nextBuildId++,
      k: msg.k,
      m: msg.m,
      p: [round2(p[0]), round2(p[1]), round2(p[2])],
      yaw,
      hp: BUILD.hp[msg.m],
      o: player.id,
      edit: "",
    };
    this.builds.set(b.id, b);
    this.broadcast({ t: "build", b });
    this.sendInv(player);
    b.builtAt = now;
  }

  _onEdit(player, msg) {
    if (!player.alive) return;
    const b = this.builds.get(msg.id);
    if (!b) return this.err(player, "no such build");
    if (b.o !== player.id) return this.err(player, "not owner");
    if (b.edit) return this.err(player, "already edited");
    if (!["door", "window", ""].includes(msg.e)) return this.err(player, "bad edit");
    if (msg.e === "") return;
    b.edit = msg.e;
    b.hp = Math.max(1, b.hp - Math.round(b.hp * BUILD.editHpFactor));
    this.broadcast({ t: "buildEdit", id: b.id, e: b.edit, hp: b.hp });
  }

  _onBuildHit(player, msg) {
    if (!player.alive) return;
    const b = this.builds.get(msg.id);
    if (!b) return this.err(player, "no such build");
    const dmg = clamp(Math.round(Number(msg.dmg) || 0), 0, BUILD.maxHitDmg);
    if (dmg <= 0) return;
    if (Math.hypot(player.p[0] - b.p[0], player.p[1] - b.p[1], player.p[2] - b.p[2]) > BUILD.hitRange) {
      return this.err(player, "too far");
    }
    b.hp -= dmg;
    if (b.hp > 0) {
      this.broadcast({ t: "buildHp", id: b.id, hp: b.hp });
    } else {
      this.builds.delete(b.id);
      this.broadcast({ t: "buildDel", id: b.id, by: player.id });
      player.mats[b.m] += BUILD.salvage;
      this.sendInv(player);
    }
  }

  // Voice relay: binary frame [0x01, ...pcm] -> [0x01, idHi, idLo, ...pcm].
  relayVoice(player, buf) {
    if (buf.length < 2 || buf.length > 8192 || buf[0] !== 0x01) return;
    const id = player.id & 0xffff;
    const out = Buffer.allocUnsafe(buf.length + 2);
    out[0] = 0x01;
    out[1] = (id >> 8) & 0xff;
    out[2] = id & 0xff;
    buf.copy(out, 3, 1);
    for (const pl of this.players.values()) {
      if (pl.bot || pl.id === player.id) continue;
      if (pl.ws && pl.ws.readyState === 1) pl.ws.send(out, { binary: true });
    }
  }
}

function lootAmount(rng, k) {
  if (WEAPONS[k]) return 1;
  if (k.startsWith("ammo_")) return randInt(rng, 12, 30);
  if (HEAL_ITEMS[k]) return randInt(rng, 1, 2);
  return randInt(rng, 30, 60);
}

function norm3(v) {
  const l = Math.hypot(v[0], v[1], v[2]) || 1;
  return [v[0] / l, v[1] / l, v[2] / l];
}
