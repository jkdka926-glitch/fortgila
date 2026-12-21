// Small math / RNG helpers shared by the server modules.

export const round2 = (n) => Math.round(n * 100) / 100;
export const r3 = (a) => [round2(a[0]), round2(a[1]), round2(a[2])];
export const clamp = (n, lo, hi) => (n < lo ? lo : n > hi ? hi : n);

export function hashSeed(value) {
  const s = String(value);
  let h = 2166136261 >>> 0;
  for (let i = 0; i < s.length; i++) {
    h ^= s.charCodeAt(i);
    h = Math.imul(h, 16777619);
  }
  return h >>> 0;
}

// Deterministic 32-bit PRNG (mulberry32). Returns a function giving [0, 1).
export function makeRng(seed) {
  let a = (typeof seed === "number" ? seed : hashSeed(seed)) >>> 0;
  return function rng() {
    a = (a + 0x6d2b79f5) | 0;
    let t = Math.imul(a ^ (a >>> 15), 1 | a);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

export function randRange(rng, lo, hi) {
  return lo + (hi - lo) * rng();
}

export function randInt(rng, lo, hi) {
  return Math.floor(randRange(rng, lo, hi + 1));
}

export function shuffle(arr, rng) {
  for (let i = arr.length - 1; i > 0; i--) {
    const j = Math.floor(rng() * (i + 1));
    [arr[i], arr[j]] = [arr[j], arr[i]];
  }
  return arr;
}

export const isFiniteNum = (n) => typeof n === "number" && Number.isFinite(n);

export function isVec3(v) {
  return Array.isArray(v) && v.length >= 3 && isFiniteNum(v[0]) && isFiniteNum(v[1]) && isFiniteNum(v[2]);
}

export function isVec4(v) {
  return Array.isArray(v) && v.length >= 4 && isFiniteNum(v[0]) && isFiniteNum(v[1]) && isFiniteNum(v[2]) && isFiniteNum(v[3]);
}

export function sanitizeName(name) {
  if (typeof name !== "string") return "Player";
  // printable characters only, collapse whitespace, max 16 chars
  let s = name.replace(/[^\x20-\x7e]/g, "").replace(/\s+/g, " ").trim();
  s = s.slice(0, 16).trim();
  return s.length ? s : "Player";
}

export function dist2D(a, b) {
  const dx = a[0] - b[0];
  const dz = a[2] - b[2];
  return Math.hypot(dx, dz);
}

// Closest points between segment p1->q1 and segment p2->q2.
// Returns { s, t, c1, c2, dist } where c1 = p1 + s*(q1-p1), c2 = p2 + t*(q2-p2).
export function closestSegments(p1, q1, p2, q2, sMax = 1, tMax = 1) {
  const d1 = [q1[0] - p1[0], q1[1] - p1[1], q1[2] - p1[2]];
  const d2 = [q2[0] - p2[0], q2[1] - p2[1], q2[2] - p2[2]];
  const r = [p1[0] - p2[0], p1[1] - p2[1], p1[2] - p2[2]];
  const a = d1[0] * d1[0] + d1[1] * d1[1] + d1[2] * d1[2];
  const e = d2[0] * d2[0] + d2[1] * d2[1] + d2[2] * d2[2];
  const f = d2[0] * r[0] + d2[1] * r[1] + d2[2] * r[2];
  let s;
  let t;
  const EPS = 1e-9;
  if (a <= EPS && e <= EPS) {
    s = 0;
    t = 0;
  } else if (a <= EPS) {
    s = 0;
    t = clamp(f / e, 0, tMax);
  } else {
    const c = d1[0] * r[0] + d1[1] * r[1] + d1[2] * r[2];
    if (e <= EPS) {
      t = 0;
      s = clamp(-c / a, 0, sMax);
    } else {
      const b = d1[0] * d2[0] + d1[1] * d2[1] + d1[2] * d2[2];
      const denom = a * e - b * b;
      if (denom > EPS) s = clamp((b * f - c * e) / denom, 0, sMax);
      else s = 0;
      t = (b * s + f) / e;
      if (t < 0) {
        t = 0;
        s = clamp(-c / a, 0, sMax);
      } else if (t > tMax) {
        t = tMax;
        s = clamp((b * tMax - c) / a, 0, sMax);
      }
    }
  }
  const c1 = [p1[0] + d1[0] * s, p1[1] + d1[1] * s, p1[2] + d1[2] * s];
  const c2 = [p2[0] + d2[0] * t, p2[1] + d2[1] * t, p2[2] + d2[2] * t];
  const dist = Math.hypot(c1[0] - c2[0], c1[1] - c2[1], c1[2] - c2[2]);
  return { s, t, c1, c2, dist };
}

// Ray (origin o, direction d normalized, max length range) vs vertical capsule
// from base to base + [0, height, 0] with radius rad. Returns distance along the
// ray to the hit, or -1.
export function rayCapsule(o, d, base, range, rad, height) {
  const top = [base[0], base[1] + height, base[2]];
  const end = [o[0] + d[0] * range, o[1] + d[1] * range, o[2] + d[2] * range];
  const res = closestSegments(o, end, base, top, 1, 1);
  if (res.dist > rad) return -1;
  return res.s * range;
}
