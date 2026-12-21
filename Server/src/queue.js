// Matchmaking queue with a lobby countdown.

export class Queue {
  constructor(hub, { maxPlayers, countdownMs, broadcastMs = 500 }) {
    this.hub = hub;
    this.maxPlayers = maxPlayers;
    this.countdownMs = countdownMs;
    this.broadcastMs = broadcastMs;
    this.clients = [];
    this.endsAt = null;
    this.lastBroadcastAt = 0;
  }

  get length() {
    return this.clients.length;
  }

  startsInMs(now = Date.now()) {
    return this.endsAt === null ? 0 : Math.max(0, this.endsAt - now);
  }

  join(client, now) {
    if (client.queued || client.player) return false;
    client.queued = true;
    this.clients.push(client);
    if (this.clients.length === 1) this.endsAt = now + this.countdownMs;
    this.hub.send(client, { t: "queued", count: this.clients.length, startsInMs: this.startsInMs(now) });
    this.broadcast(now);
    if (this.clients.length >= this.maxPlayers) this.startMatch(now);
    return true;
  }

  leave(client, now = Date.now()) {
    const i = this.clients.indexOf(client);
    if (i < 0) return false;
    this.clients.splice(i, 1);
    client.queued = false;
    if (this.clients.length === 0) this.endsAt = null;
    else this.broadcast(now);
    return true;
  }

  broadcast(now, force = false) {
    if (!this.clients.length) return;
    if (!force && now - this.lastBroadcastAt < this.broadcastMs) return;
    this.lastBroadcastAt = now;
    const msg = { t: "queueCount", count: this.clients.length, startsInMs: this.startsInMs(now) };
    for (const c of this.clients) this.hub.send(c, msg);
  }

  tick(now) {
    if (!this.clients.length) return;
    if (now >= this.endsAt || this.clients.length >= this.maxPlayers) {
      this.startMatch(now);
      return;
    }
    this.broadcast(now);
  }

  startMatch(now) {
    const players = this.clients.splice(0, this.maxPlayers);
    for (const c of players) c.queued = false;
    if (this.clients.length === 0) this.endsAt = null;
    else {
      // Players left over after a full lobby start a new countdown.
      this.endsAt = now + this.countdownMs;
      this.broadcast(now, true);
    }
    this.hub.startMatch(players, now);
  }
}
