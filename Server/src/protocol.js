// Shared game constants. The Unity client mirrors these values in
// Assets/Fortgila/Scripts/Net/Protocol.cs — keep both files in sync.

export const PROTOCOL_VERSION = 1;

export const SNAP_HZ = 10;
export const INPUT_MAX_HZ = 15;

export const MAX_PLAYERS = 30;
export const WORLD_LIMIT = 520;
export const MIN_Y = -20;
export const MAX_Y = 320;
export const MAX_INPUT_STEP = 25; // metres per accepted input packet

// st bit flags
export const ST_GROUNDED = 1;
export const ST_CLIMBING = 2;
export const ST_SPECTATING = 4;
export const ST_CROUCH = 8;

export const SPAWN_COUNT = 30;
export const LOOT_COUNT = 260;

export const WEAPONS = {
  pistol:  { dmg: 24, interval: 0.18,  range: 80,  ammo: "light",  mag: 12 },
  smg:     { dmg: 17, interval: 0.085, range: 90,  ammo: "light",  mag: 30 },
  ar:      { dmg: 30, interval: 0.12,  range: 180, ammo: "medium", mag: 30 },
  shotgun: { dmg: 88, interval: 0.85,  range: 25,  ammo: "shell",  mag: 5  },
  sniper:  { dmg: 95, interval: 1.2,   range: 500, ammo: "heavy",  mag: 5  },
};

export const AMMO_TYPES = ["light", "medium", "heavy", "shell"];

export const LOOT_KINDS = [
  "ar", "shotgun", "smg", "sniper", "pistol",
  "ammo_light", "ammo_medium", "ammo_heavy", "ammo_shell",
  "bandage", "medkit", "shield",
  "wood", "brick", "metal",
];

export const START_INVENTORY = () => ({
  weapons: ["pistol"],
  ammo: { light: 36, medium: 0, heavy: 0, shell: 0 },
  mats: { wood: 0, brick: 0, metal: 0 },
  items: { bandage: 0, medkit: 0, shield: 0 },
});

export const MAX_WEAPONS = 5;

export const HEAL_ITEMS = {
  bandage: { hp: 20, cap: 100 },
  medkit:  { hp: 60, cap: 100 },
  shield:  { sh: 25, cap: 50 },
};

export const BUILD = {
  cost: 10,
  salvage: 5,
  mats: ["wood", "brick", "metal"],
  kinds: ["wall", "floor", "ramp", "roof"],
  hp: { wood: 150, brick: 250, metal: 350 },
  maxPerPlayer: 300,
  placeRange: 14,
  hitRange: 6,
  maxHitDmg: 60,
  editHpFactor: 0.25,
};

// Storm: wait = seconds static at current circle, shrink = seconds interpolating
// to the target circle, from/to = radius before/after, dps = damage per second
// outside the circle during that phase.
export const STORM_PHASES = [
  { wait: 50, shrink: 40, from: 520, to: 330, dps: 1 },
  { wait: 35, shrink: 30, from: 330, to: 200, dps: 2 },
  { wait: 30, shrink: 25, from: 200, to: 110, dps: 4 },
  { wait: 25, shrink: 20, from: 110, to: 55,  dps: 7 },
  { wait: 18, shrink: 18, from: 55,  to: 8,   dps: 12 },
];

export const STORM_INITIAL_RADIUS = 520;
export const STORM_CENTER_JITTER = 0.7;

// Player capsule used for hit detection.
export const HIT_RADIUS = 0.32;
export const HIT_HEIGHT = 1.75;
export const HEAD_HEIGHT = 1.35;
export const HEAD_MULT = 1.5;

export const SHOTGUN_FULL_DIST = 8;
export const SHOTGUN_FALLOFF_END = 25;
export const SHOTGUN_MIN_MULT = 0.35;
