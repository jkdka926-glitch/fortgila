// Server-driven bot players. Bots are ordinary players (bot: true, ws: null)
// so they share snapshots, damage, elimination and storm logic with humans.

import { WEAPONS, HIT_HEIGHT, ST_GROUNDED } from "./protocol.js";
import { randInt, randRange } from "./util.js";

export const BOT_NAMES = [
  "Gorilla", "Bananaman", "Knuckle", "Rampage", "Tower", "Brick", "Swing", "Climber",
  "Vine", "Peanut", "Jungle", "Mossy", "ApeX", "Barrel", "Rafter", "Stormy",
  "Pickaxe", "Loot", "Slingshot", "Rooftop", "Canopy", "Wild", "Echo", "Nova",
  "Fang", "Ridge", "Dune", "Tango", "Bolt", "Havoc",
];

const BOT_SPEED = 3.5;
const BOT_SIGHT = 70;
const BOT_HIT_CHANCE = 0.45;
const BOT_DMG_MULT = 0.55;
const BOT_WEAPONS = ["pistol", "smg", "ar", "shotgun"];

export function makeBotBrain(rng) {
  return {
    nextMoveAt: 0,
    target: null,
    nextShotAt: 0,
    weapon: BOT_WEAPONS[randInt(rng, 0, BOT_WEAPONS.length - 1)],
  };
}

// Called once per match tick. dt is seconds since the previous tick.
export function updateBots(match, now, dt) {
  const storm = match.storm.current(now);
  const alive = match.alivePlayers();
  for (const bot of alive) {
    if (!bot.bot) continue;
    const brain = bot.brain;

    // Pick a roaming target inside the safe area every ~0.4 s.
    if (!brain.target || now >= brain.nextMoveAt) {
      brain.nextMoveAt = now + 400;
      const offR = storm.r * 0.5 * Math.sqrt(match.rng());
      const ang = match.rng() * Math.PI * 2;
      brain.target = [storm.cx + Math.cos(ang) * offR, 0, storm.cz + Math.sin(ang) * offR];
      // If outside the circle, run toward the center instead.
      if (Math.hypot(bot.p[0] - storm.cx, bot.p[2] - storm.cz) > storm.r * 0.85) {
        brain.target = [storm.cx, 0, storm.cz];
      }
    }

    const tx = brain.target[0] - bot.p[0];
    const tz = brain.target[2] - bot.p[2];
    const len = Math.hypot(tx, tz);
    if (len > 0.6) {
      const ux = tx / len;
      const uz = tz / len;
      bot.v[0] = ux * BOT_SPEED;
      bot.v[2] = uz * BOT_SPEED;
      bot.p[0] += bot.v[0] * dt;
      bot.p[2] += bot.v[2] * dt;
      bot.yaw = Math.atan2(ux, uz);
      bot.st |= ST_GROUNDED;
    } else {
      bot.v[0] = 0;
      bot.v[2] = 0;
    }
    bot.lh = [bot.p[0] - 0.25, bot.p[1] + 1.0, bot.p[2] + 0.35];
    bot.rh = [bot.p[0] + 0.25, bot.p[1] + 1.0, bot.p[2] + 0.35];

    // Shooting.
    if (now >= brain.nextShotAt) {
      brain.nextShotAt = now + randRange(match.rng, 1500, 4000);
      const targets = alive.filter((p) => p.id !== bot.id);
      const inRange = targets.filter((p) => dist3(bot.p, p.p) <= BOT_SIGHT);
      if (inRange.length) {
        const target = inRange[randInt(match.rng, 0, inRange.length - 1)];
        const w = brain.weapon;
        const def = WEAPONS[w];
        const base = [bot.p[0], bot.p[1] + 1.4, bot.p[2]];
        const aim = [target.p[0], target.p[1] + HIT_HEIGHT * 0.62, target.p[2]];
        let dir = norm3([aim[0] - base[0], aim[1] - base[1], aim[2] - base[2]]);
        const hit = match.rng() < BOT_HIT_CHANCE;
        if (!hit) {
          // Miss: aim off to a side so the tracer goes wide.
          dir = norm3([dir[0] + (match.rng() - 0.5) * 0.35, dir[1] + (match.rng() - 0.5) * 0.1, dir[2] + (match.rng() - 0.5) * 0.35]);
        }
        const range = Math.min(def.range, 90);
        const endPoint = hit ? aim : [base[0] + dir[0] * range, base[1] + dir[1] * range, base[2] + dir[2] * range];
        let dmg = 0;
        let head = false;
        if (hit) {
          const falloff = w === "shotgun" ? shotgunFalloff(dist3(bot.p, target.p)) : 1;
          dmg = Math.max(1, Math.round(def.dmg * BOT_DMG_MULT * falloff));
        }
        match.broadcast({ t: "fx", k: "shot", by: bot.id, w, o: base, e: endPoint, hit: hit ? target.id : null });
        if (hit && target.alive) {
          match.applyDamage(target, dmg, bot, { head, weapon: w });
        }
      }
    }
  }
}

function dist3(a, b) {
  return Math.hypot(a[0] - b[0], a[1] - b[1], a[2] - b[2]);
}

function norm3(v) {
  const l = Math.hypot(v[0], v[1], v[2]) || 1;
  return [v[0] / l, v[1] / l, v[2] / l];
}

function shotgunFalloff(dist) {
  return 1;
}
