// Shrinking storm circle state machine.

import { STORM_INITIAL_RADIUS, STORM_CENTER_JITTER } from "./protocol.js";

export class Storm {
  constructor(rng, phases, now) {
    this.rng = rng;
    this.phases = phases;
    this.ph = 0;
    this.stage = "wait"; // wait | shrink | hold
    this.stageStart = now;
    this.stageEnd = now + phases[0].wait * 1000;
    this.cx = 0;
    this.cz = 0;
    this.r = STORM_INITIAL_RADIUS;
    this.fromCx = 0;
    this.fromCz = 0;
    this.fromR = STORM_INITIAL_RADIUS;
    this._chooseTarget();
  }

  _phase() {
    return this.phases[Math.min(this.ph, this.phases.length - 1)];
  }

  _chooseTarget() {
    const p = this._phase();
    const maxOff = (p.from - p.to) * STORM_CENTER_JITTER;
    const ang = this.rng() * Math.PI * 2;
    const off = maxOff * Math.sqrt(this.rng());
    this.tx = this.cx + Math.cos(ang) * off;
    this.tz = this.cz + Math.sin(ang) * off;
    this.tr = p.to;
  }

  // Advance stages until the current stage covers `now`.
  update(now) {
    let guard = 0;
    while (this.stage !== "hold" && now >= this.stageEnd && guard++ < 100) {
      const p = this._phase();
      if (this.stage === "wait") {
        this.stage = "shrink";
        this.stageStart = this.stageEnd;
        this.stageEnd = this.stageStart + p.shrink * 1000;
        this.fromCx = this.cx;
        this.fromCz = this.cz;
        this.fromR = this.r;
      } else if (this.stage === "shrink") {
        this.cx = this.tx;
        this.cz = this.tz;
        this.r = this.tr;
        if (this.ph + 1 < this.phases.length) {
          this.ph++;
          this.stage = "wait";
          this.stageStart = this.stageEnd;
          this.stageEnd = this.stageStart + this._phase().wait * 1000;
          this._chooseTarget();
        } else {
          this.stage = "hold";
          this.stageStart = this.stageEnd;
          this.stageEnd = Infinity;
        }
      }
    }
  }

  current(now) {
    this.update(now);
    if (this.stage !== "shrink") return { cx: this.cx, cz: this.cz, r: this.r };
    const p = this._phase();
    const span = Math.max(1, this.stageEnd - this.stageStart);
    const k = Math.min(1, Math.max(0, (now - this.stageStart) / span));
    return {
      cx: this.fromCx + (this.tx - this.fromCx) * k,
      cz: this.fromCz + (this.tz - this.fromCz) * k,
      r: this.fromR + (this.tr - this.fromR) * k,
    };
  }

  summary(now) {
    this.update(now);
    const cur = this.current(now);
    const t = this.stage === "hold" ? 0 : Math.max(0, this.stageEnd - now);
    return {
      cx: round(cur.cx),
      cz: round(cur.cz),
      r: round(cur.r),
      tx: round(this.tx),
      tz: round(this.tz),
      tr: round(this.tr),
      ph: this.ph,
      t: Math.round(t),
      dps: this._phase().dps,
    };
  }
}

function round(n) {
  return Math.round(n * 100) / 100;
}
