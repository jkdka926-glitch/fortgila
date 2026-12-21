// In-process authoritative game server for standalone play on the headset.
// It speaks the same JSON protocol as Fortgila/Server (protocol.js / match.js
// / storm.js / bots.js) and is wired into NetClient as the "local" server, so
// the rest of the client (GameManager, weapons, building, UI) does not know or
// care whether the match runs here or on a remote PC server.
// One human player + bots fill the match to 30 players. No internet needed.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Fortgila
{
    public class LocalServer
    {
        public const int CountdownMs = 3000;
        const int SpawnCount = 30, LootCount = 260;
        const float WorldLimit = 520f, MinY = -20f, MaxY = 320f, MaxInputStep = 25f;
        const float HitRadius = 0.32f, HitHeight = 1.75f, HeadHeight = 1.35f, HeadMult = 1.5f;
        const float ShotgunFullDist = 8f, ShotgunFalloffEnd = 25f, ShotgunMinMult = 0.35f;
        const int MaxWeapons = 5, BuildMaxPerPlayer = 300;
        const float BotSpeed = 3.5f, BotSight = 70f, BotHitChance = 0.45f, BotDmgMult = 0.55f;
        const int SnapIntervalMs = 100;
        const int MaxPhaseHp = 100, MaxPhaseSh = 50;

        static readonly string[] BotNames =
        {
            "Gorilla", "Bananaman", "Knuckle", "Rampage", "Tower", "Brick", "Swing", "Climber",
            "Vine", "Peanut", "Jungle", "Mossy", "ApeX", "Barrel", "Rafter", "Stormy",
            "Pickaxe", "Loot", "Slingshot", "Rooftop", "Canopy", "Wild", "Echo", "Nova",
            "Fang", "Ridge", "Dune", "Tango", "Bolt", "Havoc",
        };
        static readonly string[] BotWeapons = { "pistol", "smg", "ar", "shotgun" };

        // Storm: wait/shrink seconds, from/to radius, dps outside the circle.
        static readonly float[][] StormPhases =
        {
            new[] { 50f, 40f, 520f, 330f, 1f },
            new[] { 35f, 30f, 330f, 200f, 2f },
            new[] { 30f, 25f, 200f, 110f, 4f },
            new[] { 25f, 20f, 110f, 55f, 7f },
            new[] { 18f, 18f, 55f, 8f, 12f },
        };
        const float StormInitialRadius = 520f, StormCenterJitter = 0.7f;

        // ------------------------------------------------------------ data

        class Loot { public string id, k; public float x, y, z; public int n; }
        class Build { public string id, k, m, edit = ""; public float[] p; public float yaw, hp; public int o; }

        class Player
        {
            public int id;
            public string name;
            public bool bot;
            public float[] p = new float[3], v = new float[3], lh = new float[3], rh = new float[3];
            public float[] lrot, rrot;                       // hand rotations (xyzw), humans only
            public float lc = 0.24f, li = 0.22f, rc = 0.24f, ri = 0.22f;   // finger curls
            public float yaw, pitch;
            public int st = Proto.StGrounded, hp = 100, sh = 0, kills = 0, placement = 0;
            public bool alive = true;
            public string held = "pistol";
            public List<string> weapons = new List<string>();
            public int[] ammo = new int[4], mats = new int[3], items = new int[3];
            public int buildCount;
            public long lastShotAt = -1000000000, nextMoveAt = 0, nextShotAt = 0;
            public float[] target;
            public string brainWeapon;
        }

        class Storm
        {
            public int ph, stage; // 0 wait, 1 shrink, 2 hold
            public long stageStart, stageEnd;
            public float cx, cz, r, fromCx, fromCz, fromR, tx, tz, tr;
            readonly Rng rng;
            readonly float[][] phases;

            public Storm(Rng rng, float[][] phases, long now)
            {
                this.rng = rng;
                this.phases = phases;
                cx = 0f; cz = 0f; r = StormInitialRadius;
                stage = 0; stageStart = now; stageEnd = now + (long)(phases[0][0] * 1000f);
                ChooseTarget();
            }

            void ChooseTarget()
            {
                var p = phases[Math.Min(ph, phases.Length - 1)];
                float maxOff = (p[2] - p[3]) * StormCenterJitter;
                float ang = (float)rng.Next() * Mathf.PI * 2f;
                float off = maxOff * Mathf.Sqrt((float)rng.Next());
                tx = cx + Mathf.Cos(ang) * off;
                tz = cz + Mathf.Sin(ang) * off;
                tr = p[3];
            }

            public void Update(long now)
            {
                int guard = 0;
                while (stage != 2 && now >= stageEnd && guard++ < 100)
                {
                    var p = phases[Math.Min(ph, phases.Length - 1)];
                    if (stage == 0)
                    {
                        stage = 1;
                        stageStart = stageEnd;
                        stageEnd = stageStart + (long)(p[1] * 1000f);
                        fromCx = cx; fromCz = cz; fromR = r;
                    }
                    else
                    {
                        cx = tx; cz = tz; r = tr;
                        if (ph + 1 < phases.Length)
                        {
                            ph++;
                            stage = 0;
                            stageStart = stageEnd;
                            stageEnd = stageStart + (long)(phases[ph][0] * 1000f);
                            ChooseTarget();
                        }
                        else
                        {
                            stage = 2;
                            stageStart = stageEnd;
                            stageEnd = long.MaxValue;
                        }
                    }
                }
            }

            public float[] Current(long now)
            {
                Update(now);
                if (stage != 1) return new[] { cx, cz, r };
                float span = Math.Max(1f, stageEnd - stageStart);
                float k = Mathf.Clamp01((now - stageStart) / span);
                return new[]
                {
                    fromCx + (tx - fromCx) * k,
                    fromCz + (tz - fromCz) * k,
                    fromR + (tr - fromR) * k,
                };
            }

            public StormState Summary(long now)
            {
                Update(now);
                var cur = Current(now);
                float t = stage == 2 ? 0f : Mathf.Max(0f, stageEnd - now);
                return new StormState
                {
                    cx = R2(cur[0]), cz = R2(cur[1]), r = R2(cur[2]),
                    tx = R2(tx), tz = R2(tz), tr = R2(tr),
                    ph = ph, t = Mathf.Round(t), dps = phases[Math.Min(ph, phases.Length - 1)][4],
                };
            }
        }

        // mulberry32 PRNG, same sequence as Server/src/util.js makeRng.
        class Rng
        {
            uint a;
            public Rng(uint seed) { a = seed; }
            public double Next()
            {
                unchecked
                {
                    a += 0x6d2b79f5u;
                    uint t = a;
                    t = (t ^ (t >> 15)) * (t | 1u);
                    t = (t + (t ^ (t >> 7)) * 61u) ^ t;
                    return (t ^ (t >> 14)) / 4294967296.0;
                }
            }
            public float Range(float lo, float hi) { return lo + (hi - lo) * (float)Next(); }
            public int Int(int lo, int hi) { return (int)Math.Floor(lo + (hi + 1 - lo) * Next()); }
        }

        static uint HashSeed(string s)
        {
            unchecked
            {
                uint h = 2166136261u;
                for (int i = 0; i < s.Length; i++) { h ^= s[i]; h *= 16777619u; }
                return h;
            }
        }

        // ------------------------------------------------------------ state

        readonly NetClient net;
        public long now;
        bool hello;
        int clientId = 1;
        string clientName = "Player";
        bool queued;
        long queueEndsAt, lastQueueBroadcast;

        bool inMatch, finished;
        List<Player> players;
        Player me;
        Dictionary<string, Loot> loot;
        Dictionary<string, Build> builds;
        int nextLootId, nextBuildId;
        Rng rng;
        Storm storm;
        long startedAt, lastSnapAt, lastStormTickAt, lastBotTickAt;
        int matchCounter, bots;
        uint seed;
        readonly float stormSpeed = 1f;

        public LocalServer(NetClient netClient)
        {
            net = netClient;
            // Test flag: -fortgilaFastStorm runs every storm phase 8x faster.
            if (HasArg("-fortgilaFastStorm")) stormSpeed = 8f;
        }

        static bool HasArg(string a)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++) if (args[i] == a) return true;
            return false;
        }

        static long NowMs() { return DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(); }

        // ------------------------------------------------------------ transport

        // Fills the protocol type field "t" from the message class name
        // (WelcomeMsg -> welcome, LootAddMsg -> lootAdd, LootEvt -> loot, ...).
        static readonly Dictionary<Type, System.Reflection.FieldInfo> typeFields = new Dictionary<Type, System.Reflection.FieldInfo>();
        void Send(object msg)
        {
            var ty = msg.GetType();
            System.Reflection.FieldInfo f;
            if (!typeFields.TryGetValue(ty, out f))
            {
                f = ty.GetField("t");
                typeFields[ty] = f;
            }
            if (f != null)
            {
                string n = ty.Name;
                if (n == "LootEvt") n = "loot";
                else if (n.EndsWith("Msg")) n = n.Substring(0, n.Length - 3);
                n = char.ToLowerInvariant(n[0]) + n.Substring(1);
                f.SetValue(msg, n);
            }
            net.DeliverLocal(JsonUtility.ToJson(msg));
        }
        void Err(string msg) { Send(new ErrMsg { msg = msg }); }
        void SendInv()
        {
            if (me == null) return;
            Send(new InvMsg
            {
                weapons = me.weapons.ToArray(),
                ammo = new AmmoObj { light = me.ammo[0], medium = me.ammo[1], heavy = me.ammo[2], shell = me.ammo[3] },
                mats = new MatsObj { wood = me.mats[0], brick = me.mats[1], metal = me.mats[2] },
                items = new ItemsObj { bandage = me.items[0], medkit = me.items[1], shield = me.items[2] },
            });
        }

        // ------------------------------------------------------------ tick / queue

        public void Tick()
        {
            now = NowMs();
            if (queued)
            {
                if (now >= queueEndsAt) { queued = false; StartMatch(); }
                else if (now - lastQueueBroadcast >= 500)
                {
                    lastQueueBroadcast = now;
                    Send(new QueuedMsg { count = 1, startsInMs = (int)Math.Max(0, queueEndsAt - now) });
                }
            }
            if (inMatch) MatchTick();
        }

        void StartMatch()
        {
            matchCounter++;
            seed = unchecked((uint)(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() * 2654435761L) ^ (uint)(matchCounter * 7919));
            rng = new Rng(seed);
            finished = false; inMatch = true;
            players = new List<Player>();
            loot = new Dictionary<string, Loot>();
            builds = new Dictionary<string, Build>();
            nextLootId = 1; nextBuildId = 1;
            startedAt = now; lastSnapAt = 0; lastStormTickAt = now; lastBotTickAt = now;

            // Spawn ring: 30 points on a ring (r 260..380) with jitter, shuffled.
            var spawns = new List<float[]>();
            for (int i = 0; i < SpawnCount; i++)
            {
                float ang = (i / (float)SpawnCount) * Mathf.PI * 2f + rng.Range(-0.08f, 0.08f);
                float rad = rng.Range(260f, 380f);
                spawns.Add(new[] { R2(Mathf.Cos(ang) * rad), 0f, R2(Mathf.Sin(ang) * rad) });
            }
            for (int i = spawns.Count - 1; i > 0; i--)
            {
                int j = (int)Math.Floor(rng.Next() * (i + 1));
                var tmp = spawns[i]; spawns[i] = spawns[j]; spawns[j] = tmp;
            }
            int si = 0;
            int humanCount = hello ? 1 : 0;
            if (hello)
            {
                me = NewPlayer(clientId, clientName, false, spawns[si++]);
                players.Add(me);
            }
            int botCount = Mathf.Clamp(30, 0, SpawnCount - humanCount);
            for (int b = 0; b < botCount; b++)
            {
                int id = 2 + b;
                string name = BotNames[(b + (int)(seed % (uint)BotNames.Length)) % BotNames.Length];
                players.Add(NewPlayer(id, name, true, spawns[si++]));
            }
            bots = botCount;
            var phases = new float[StormPhases.Length][];
            for (int i = 0; i < phases.Length; i++)
            {
                var p = StormPhases[i];
                phases[i] = new[] { p[0] / stormSpeed, p[1] / stormSpeed, p[2], p[3], p[4] };
            }
            storm = new Storm(rng, phases, now);
            SpawnLoot();
            SendStart();
            SendInv();
        }

        Player NewPlayer(int id, string name, bool bot, float[] spawn)
        {
            var pl = new Player { id = id, name = name, bot = bot };
            pl.p[0] = spawn[0]; pl.p[1] = spawn[1]; pl.p[2] = spawn[2];
            pl.lh[0] = spawn[0] - 0.25f; pl.lh[1] = spawn[1] + 1f; pl.lh[2] = spawn[2] + 0.35f;
            pl.rh[0] = spawn[0] + 0.25f; pl.rh[1] = spawn[1] + 1f; pl.rh[2] = spawn[2] + 0.35f;
            pl.weapons.Add("pistol");
            pl.ammo[0] = 36;
            pl.held = "pistol";
            if (bot) pl.brainWeapon = BotWeapons[rng.Int(0, BotWeapons.Length - 1)];
            return pl;
        }

        void SpawnLoot()
        {
            var lr = new Rng(unchecked(seed + HashSeed(":loot")));
            for (int i = 0; i < LootCount; i++)
            {
                double r = lr.Next();
                string k;
                if (r < 0.30) k = new[] { "ar", "shotgun", "smg", "sniper", "pistol" }[lr.Int(0, 4)];
                else if (r < 0.55) k = new[] { "ammo_light", "ammo_medium", "ammo_heavy", "ammo_shell" }[lr.Int(0, 3)];
                else if (r < 0.75) k = new[] { "bandage", "medkit", "shield" }[lr.Int(0, 2)];
                else k = new[] { "wood", "brick", "metal" }[lr.Int(0, 2)];
                float ang = (float)lr.Next() * Mathf.PI * 2f;
                float rad = lr.Range(30f, 420f);
                var l = new Loot
                {
                    id = "l" + nextLootId++, k = k,
                    x = R2(Mathf.Cos(ang) * rad), y = 0f, z = R2(Mathf.Sin(ang) * rad),
                    n = LootAmount(lr, k),
                };
                loot[l.id] = l;
            }
        }

        static int LootAmount(Rng r, string k)
        {
            if (Proto.IsWeapon(k)) return 1;
            if (k.StartsWith("ammo_")) return r.Int(12, 30);
            if (Array.IndexOf(Proto.HealItems, k) >= 0) return r.Int(1, 2);
            return r.Int(30, 60);
        }

        void SendStart()
        {
            var infos = new List<PlayerInfo>();
            foreach (var pl in players) if (!pl.bot) infos.Add(new PlayerInfo { id = pl.id, name = pl.name, bot = false, spawn = R3(pl.p) });
            foreach (var pl in players) if (pl.bot) infos.Add(new PlayerInfo { id = pl.id, name = pl.name, bot = true, spawn = R3(pl.p) });
            var lootArr = new List<LootInfo>();
            foreach (var l in loot.Values) lootArr.Add(new LootInfo { id = l.id, k = l.k, x = l.x, y = l.y, z = l.z, n = l.n });
            Send(new StartMsg
            {
                matchId = "m" + matchCounter,
                you = clientId,
                seed = unchecked((int)seed),
                bots = bots,
                players = infos.ToArray(),
                loot = lootArr.ToArray(),
                storm = storm.Summary(startedAt),
            });
        }

        // ------------------------------------------------------------ messages

        public void Handle(string json)
        {
            try { HandleInner(json); }
            catch (Exception e) { Debug.LogError("[Local] exception: " + e); }
        }

        void HandleInner(string json)
        {
            now = NowMs();
            var head = JsonUtility.FromJson<TMsg>(json);
            if (head == null || string.IsNullOrEmpty(head.t)) { Debug.LogError("[Local] bad json: " + json); return; }
            if (!hello && head.t != "hello") { Err("say hello first"); return; }
            switch (head.t)
            {
                case "hello":
                {
                    if (hello) return;
                    hello = true;
                    var m = JsonUtility.FromJson<HelloOut>(json);
                    clientName = SanitizeName(m != null ? m.name : null);
                    Send(new WelcomeMsg { id = clientId, name = clientName, serverTime = now, online = 1 });
                    return;
                }
                case "ping":
                {
                    var m = JsonUtility.FromJson<PingOut>(json);
                    Send(new PongMsg { ts = m != null ? m.ts : 0, time = now });
                    return;
                }
                case "queue":
                {
                    if (inMatch) { Err("already in a match"); return; }
                    if (queued) return;
                    queued = true;
                    queueEndsAt = now + CountdownMs;
                    lastQueueBroadcast = now;
                    Send(new QueuedMsg { count = 1, startsInMs = CountdownMs });
                    return;
                }
                case "leaveQueue":
                {
                    queued = false; queueEndsAt = 0;
                    return;
                }
                case "leave":
                {
                    if (inMatch) { inMatch = false; finished = true; me = null; }
                    queued = false; queueEndsAt = 0;
                    return;
                }
            }
            if (inMatch && !finished && me != null)
            {
                switch (head.t)
                {
                    case "in": OnInput(JsonUtility.FromJson<InOut>(json)); break;
                    case "shot": OnShot(JsonUtility.FromJson<ShotOut>(json)); break;
                    case "take": OnTake(JsonUtility.FromJson<TakeOut>(json)); break;
                    case "drop": OnDrop(JsonUtility.FromJson<DropOut>(json)); break;
                    case "use": OnUse(JsonUtility.FromJson<UseOut>(json)); break;
                    case "build": OnBuild(JsonUtility.FromJson<BuildOut>(json)); break;
                    case "edit": OnEdit(JsonUtility.FromJson<EditOut>(json)); break;
                    case "buildHit": OnBuildHit(JsonUtility.FromJson<BuildHitOut>(json)); break;
                    default: Err("unknown message " + head.t); break;
                }
            }
            else if (head.t != "in") Err("unknown message " + head.t);
        }

        void OnInput(InOut m)
        {
            if (m == null || !IsVec3(m.p) || me.bot || !me.alive) return;
            float nx = Mathf.Clamp(m.p[0], -WorldLimit, WorldLimit);
            float ny = Mathf.Clamp(m.p[1], MinY, MaxY);
            float nz = Mathf.Clamp(m.p[2], -WorldLimit, WorldLimit);
            float jump = Mathf.Sqrt(Sq(nx - me.p[0]) + Sq(ny - me.p[1]) + Sq(nz - me.p[2]));
            if (jump > MaxInputStep) return; // reject teleport-like jumps
            me.p[0] = nx; me.p[1] = ny; me.p[2] = nz;
            if (!float.IsNaN(m.yaw) && !float.IsInfinity(m.yaw)) me.yaw = m.yaw;
            if (!float.IsNaN(m.pitch) && !float.IsInfinity(m.pitch)) me.pitch = m.pitch;
            if (IsVec3(m.v)) { me.v[0] = Mathf.Clamp(m.v[0], -60f, 60f); me.v[1] = Mathf.Clamp(m.v[1], -60f, 60f); me.v[2] = Mathf.Clamp(m.v[2], -60f, 60f); }
            if (IsVec3(m.lh)) { me.lh[0] = m.lh[0]; me.lh[1] = m.lh[1]; me.lh[2] = m.lh[2]; }
            if (IsVec3(m.rh)) { me.rh[0] = m.rh[0]; me.rh[1] = m.rh[1]; me.rh[2] = m.rh[2]; }
            if (IsVec4(m.lrot)) me.lrot = new[] { m.lrot[0], m.lrot[1], m.lrot[2], m.lrot[3] };
            if (IsVec4(m.rrot)) me.rrot = new[] { m.rrot[0], m.rrot[1], m.rrot[2], m.rrot[3] };
            if (Finite(m.lc)) me.lc = Mathf.Clamp01(m.lc);
            if (Finite(m.li)) me.li = Mathf.Clamp01(m.li);
            if (Finite(m.rc)) me.rc = Mathf.Clamp01(m.rc);
            if (Finite(m.ri)) me.ri = Mathf.Clamp01(m.ri);
            me.st = m.st & ~Proto.StSpectating;
            if (!string.IsNullOrEmpty(m.held) && Proto.IsWeapon(m.held)) me.held = m.held;
        }

        void OnShot(ShotOut m)
        {
            if (m == null || !me.alive) return;
            if (!Proto.IsWeapon(m.w) || !me.weapons.Contains(m.w)) { Err("weapon not owned"); return; }
            var def = Proto.Weapons[m.w];
            if (now - me.lastShotAt < (long)(def.interval * 1000f) - 15) { Err("fire rate"); return; }
            int ai = AmmoIndex(def.ammo);
            if (ai < 0 || me.ammo[ai] <= 0) { Err("no ammo"); return; }
            if (!IsVec3(m.o) || !IsVec3(m.d)) { Err("bad shot"); return; }
            float[] head = { me.p[0], me.p[1] + 1.5f, me.p[2] };
            float hd = Mathf.Sqrt(Sq(m.o[0] - head[0]) + Sq(m.o[1] - head[1]) + Sq(m.o[2] - head[2]));
            if (hd > 5f) { Err("shot origin too far"); return; }
            float dl = Mathf.Sqrt(Sq(m.d[0]) + Sq(m.d[1]) + Sq(m.d[2]));
            if (dl < 1e-6f) { Err("bad direction"); return; }
            float[] d = { m.d[0] / dl, m.d[1] / dl, m.d[2] / dl };
            float[] o = { m.o[0], m.o[1], m.o[2] };

            me.lastShotAt = now;
            me.ammo[ai] -= 1;
            me.held = m.w;
            SendInv();

            Player best = null; float bestT = 0f; bool bestHead = false;
            foreach (var pl in players)
            {
                if (pl.id == me.id || !pl.alive) continue;
                float t = RayCapsule(o, d, pl.p, def.range, HitRadius, HitHeight);
                if (t < 0f) continue;
                if (best == null || t < bestT)
                {
                    float hitY = o[1] + d[1] * t;
                    best = pl; bestT = t; bestHead = hitY > pl.p[1] + HeadHeight;
                }
            }
            float endT = best != null ? bestT : def.range;
            float[] end = { o[0] + d[0] * endT, o[1] + d[1] * endT, o[2] + d[2] * endT };
            Send(new FxMsg { k = "shot", by = me.id, w = m.w, o = o, e = end, hit = best != null ? best.id : 0 });

            if (best != null)
            {
                float dmg = def.dmg;
                if (m.w == "shotgun")
                {
                    float dist = Mathf.Sqrt(Sq(end[0] - o[0]) + Sq(end[1] - o[1]) + Sq(end[2] - o[2]));
                    float mult = dist <= ShotgunFullDist
                        ? 1f
                        : Mathf.Max(ShotgunMinMult, 1f - (1f - ShotgunMinMult) * ((dist - ShotgunFullDist) / (ShotgunFalloffEnd - ShotgunFullDist)));
                    dmg = Mathf.Round(dmg * mult);
                }
                ApplyDamage(best, dmg, me, bestHead, null);
            }
        }

        void OnTake(TakeOut m)
        {
            if (m == null || !me.alive) return;
            Loot l;
            if (m.id == null || !loot.TryGetValue(m.id, out l)) { Err("no such loot"); return; }
            if (Mathf.Sqrt(Sq(me.p[0] - l.x) + Sq(me.p[2] - l.z)) > 5f) { Err("too far"); return; }
            if (Proto.IsWeapon(l.k))
            {
                if (me.weapons.Count >= MaxWeapons) { Err("weapon slots full"); return; }
                me.weapons.Add(l.k);
            }
            else if (l.k.StartsWith("ammo_"))
            {
                int ai = AmmoIndex(l.k.Substring(5));
                if (ai < 0) { Err("bad ammo"); return; }
                me.ammo[ai] += l.n;
            }
            else if (MatIndex(l.k) >= 0) me.mats[MatIndex(l.k)] += l.n;
            else if (ItemIndex(l.k) >= 0) me.items[ItemIndex(l.k)] += l.n;
            else { Err("bad loot kind"); return; }
            loot.Remove(l.id);
            Send(new LootEvt { id = l.id, by = me.id });
            SendInv();
        }

        void OnDrop(DropOut m)
        {
            if (m == null || !me.alive) return;
            string k = m.k ?? "";
            int n = Mathf.Clamp(m.n != 0 ? m.n : 1, 1, 999);
            if (!IsVec3(m.p)) { Err("bad drop position"); return; }
            float px = Mathf.Clamp(m.p[0], -WorldLimit, WorldLimit), py = Mathf.Clamp(m.p[1], MinY, MaxY), pz = Mathf.Clamp(m.p[2], -WorldLimit, WorldLimit);
            int amount = n;
            if (Proto.IsWeapon(k))
            {
                int idx = me.weapons.IndexOf(k);
                if (idx < 0) { Err("not owned"); return; }
                if (me.weapons.Count <= 1) { Err("cannot drop last weapon"); return; }
                me.weapons.RemoveAt(idx);
                if (me.held == k) me.held = me.weapons[0];
                amount = 1;
            }
            else if (k.StartsWith("ammo_"))
            {
                int ai = AmmoIndex(k.Substring(5));
                if (ai < 0 || me.ammo[ai] <= 0) { Err("not owned"); return; }
                amount = Math.Min(n, me.ammo[ai]);
                me.ammo[ai] -= amount;
            }
            else if (MatIndex(k) >= 0)
            {
                int mi = MatIndex(k);
                if (me.mats[mi] <= 0) { Err("not owned"); return; }
                amount = Math.Min(n, me.mats[mi]);
                me.mats[mi] -= amount;
            }
            else if (ItemIndex(k) >= 0)
            {
                int ii = ItemIndex(k);
                if (me.items[ii] <= 0) { Err("not owned"); return; }
                amount = Math.Min(n, me.items[ii]);
                me.items[ii] -= amount;
            }
            else { Err("bad item kind"); return; }
            var l = new Loot { id = "l" + nextLootId++, k = k, x = R2(px), y = R2(py), z = R2(pz), n = amount };
            loot[l.id] = l;
            Send(new LootAddMsg { l = new LootInfo { id = l.id, k = l.k, x = l.x, y = l.y, z = l.z, n = l.n } });
            SendInv();
        }

        void OnUse(UseOut m)
        {
            if (m == null || !me.alive) return;
            int ii = m.item != null ? ItemIndex(m.item) : -1;
            if (ii < 0) { Err("bad item"); return; }
            if (me.items[ii] <= 0) { Err("no item"); return; }
            me.items[ii] -= 1;
            if (ii == 0) me.hp = Math.Min(MaxPhaseHp, me.hp + 20);
            else if (ii == 1) me.hp = Math.Min(MaxPhaseHp, me.hp + 60);
            else me.sh = Math.Min(MaxPhaseSh, me.sh + 25);
            Send(new HealMsg { by = me.id, item = m.item, hp = me.hp, sh = me.sh });
            SendInv();
        }

        void OnBuild(BuildOut m)
        {
            if (m == null || !me.alive) return;
            if (Array.IndexOf(Proto.BuildKinds, m.k) < 0) { Err("bad build kind"); return; }
            int mi = m.m != null ? MatIndex(m.m) : -1;
            if (mi < 0) { Err("bad material"); return; }
            if (!IsVec3(m.p)) { Err("bad position"); return; }
            if (me.buildCount >= BuildMaxPerPlayer) { Err("build limit reached"); return; }
            if (me.mats[mi] < (int)Proto.BuildCost) { Err("not enough materials"); return; }
            float px = Mathf.Clamp(m.p[0], -WorldLimit, WorldLimit), py = Mathf.Clamp(m.p[1], MinY, MaxY), pz = Mathf.Clamp(m.p[2], -WorldLimit, WorldLimit);
            float dist = Mathf.Sqrt(Sq(px - me.p[0]) + Sq(py - me.p[1]) + Sq(pz - me.p[2]));
            if (dist > Proto.BuildRange) { Err("too far to build"); return; }
            float yaw = (float.IsNaN(m.yaw) || float.IsInfinity(m.yaw)) ? 0f : R2(m.yaw);
            me.mats[mi] -= (int)Proto.BuildCost;
            me.buildCount++;
            var b = new Build
            {
                id = "b" + nextBuildId++, k = m.k, m = m.m,
                p = new[] { R2(px), R2(py), R2(pz) }, yaw = yaw,
                hp = Proto.BuildHp(m.m), o = me.id, edit = "",
            };
            builds[b.id] = b;
            Send(new BuildMsg { b = ToBuildInfo(b) });
            SendInv();
        }

        void OnEdit(EditOut m)
        {
            if (m == null || !me.alive) return;
            Build b;
            if (m.id == null || !builds.TryGetValue(m.id, out b)) { Err("no such build"); return; }
            if (b.o != me.id) { Err("not owner"); return; }
            if (!string.IsNullOrEmpty(b.edit)) { Err("already edited"); return; }
            string e = m.e ?? "";
            if (e != "door" && e != "window" && e != "") { Err("bad edit"); return; }
            if (e == "") return;
            b.edit = e;
            b.hp = Mathf.Max(1f, b.hp - Mathf.Round(b.hp * Proto.BuildEditFactor));
            Send(new BuildEditMsg { id = b.id, e = b.edit, hp = b.hp });
        }

        void OnBuildHit(BuildHitOut m)
        {
            if (m == null || !me.alive) return;
            Build b;
            if (m.id == null || !builds.TryGetValue(m.id, out b)) { Err("no such build"); return; }
            float dmg = Mathf.Clamp(Mathf.Round(m.dmg), 0f, Proto.BuildMaxHitDmg);
            if (dmg <= 0f) return;
            float dist = Mathf.Sqrt(Sq(me.p[0] - b.p[0]) + Sq(me.p[1] - b.p[1]) + Sq(me.p[2] - b.p[2]));
            if (dist > Proto.BuildHitRange) { Err("too far"); return; }
            b.hp -= dmg;
            if (b.hp > 0f)
            {
                Send(new BuildHpMsg { id = b.id, hp = b.hp });
            }
            else
            {
                builds.Remove(b.id);
                Send(new BuildDelMsg { id = b.id, by = me.id });
                int mi = MatIndex(b.m);
                if (mi >= 0 && me.mats[mi] < 999) me.mats[mi] += (int)Proto.BuildSalvage;
                SendInv();
            }
        }

        static BuildInfo ToBuildInfo(Build b)
        {
            return new BuildInfo { id = b.id, k = b.k, m = b.m, p = b.p, yaw = b.yaw, hp = b.hp, o = b.o, edit = b.edit };
        }

        // ------------------------------------------------------------ damage / elimination

        void ApplyDamage(Player target, float amount, Player attacker, bool head, string byName)
        {
            if (target == null || !target.alive) return;
            int dmg = Mathf.Max(0, Mathf.RoundToInt(amount));
            if (head) dmg = Mathf.RoundToInt(dmg * HeadMult);
            int before = dmg;
            if (dmg > 0 && target.sh > 0)
            {
                int absorbed = Math.Min(target.sh, dmg);
                target.sh -= absorbed;
                dmg -= absorbed;
            }
            if (dmg > 0) target.hp = Mathf.Max(0, target.hp - dmg);
            if (attacker != null && attacker.id != target.id && before > 0 && !attacker.bot)
                Send(new HitmarkMsg { head = head, killed = target.hp <= 0, dmg = before });
            if (!target.bot)
            {
                float[] dir = { 0f, 0f, 0f };
                if (attacker != null && attacker.id != target.id)
                {
                    dir = Norm3(target.p[0] - attacker.p[0], 0f, target.p[2] - attacker.p[2]);
                }
                Send(new DmgMsg
                {
                    by = attacker != null ? attacker.id : 0,
                    name = attacker != null ? attacker.name : (byName ?? "Storm"),
                    amount = before, hp = target.hp, sh = target.sh, dir = dir,
                });
            }
            if (target.hp > 0) return;
            Eliminate(target, attacker, byName);
        }

        void Eliminate(Player target, Player attacker, string byNameOverride)
        {
            int placement = AliveCount();
            target.alive = false;
            target.hp = 0;
            target.placement = placement;
            int by = attacker != null ? attacker.id : 0;
            string byName = byNameOverride ?? (attacker != null ? attacker.name : "Storm");
            if (attacker != null && attacker.id != target.id) attacker.kills++;
            Send(new ElimMsg { id = target.id, by = by, byName = byName, alive = AliveCount() });
            if (!target.bot)
            {
                Send(new DeathMsg { by = by, byName = byName, placement = placement, spectate = PickSpectate(target.id) });
            }
            if (AliveCount() <= 1) Finish();
        }

        int PickSpectate(int excludeId)
        {
            foreach (var pl in players) if (pl.alive && pl.id != excludeId && !pl.bot) return pl.id;
            foreach (var pl in players) if (pl.alive && pl.id != excludeId) return pl.id;
            return 0;
        }

        void Finish()
        {
            if (finished) return;
            finished = true;
            inMatch = false;
            var alive = new List<Player>();
            foreach (var pl in players) if (pl.alive) alive.Add(pl);
            Player winner = alive.Count == 1 ? alive[0] : null;
            if (winner != null) winner.placement = 1;
            var places = new List<PlacementInfo>();
            foreach (var pl in players) places.Add(new PlacementInfo { id = pl.id, name = pl.name, bot = pl.bot, placement = pl.placement });
            places.Sort((a, b) => a.placement.CompareTo(b.placement));
            Send(new EndMsg
            {
                winner = winner != null ? new WinnerInfo { id = winner.id, name = winner.name, bot = winner.bot } : null,
                youWon = winner != null && me != null && winner.id == me.id,
                placements = places.ToArray(),
            });
        }

        int AliveCount()
        {
            int n = 0;
            foreach (var pl in players) if (pl.alive) n++;
            return n;
        }

        // ------------------------------------------------------------ match tick

        void MatchTick()
        {
            if (!inMatch) return;
            float dt = Mathf.Clamp((now - lastBotTickAt) / 1000f, 0f, 0.25f);
            lastBotTickAt = now;

            if (now - lastStormTickAt >= 1000)
            {
                lastStormTickAt += 1000;
                if (now - lastStormTickAt > 2000) lastStormTickAt = now;
                var cur = storm.Current(now);
                float dps = storm.Summary(now).dps;
                var snapshotAlive = new List<Player>(players);
                foreach (var pl in snapshotAlive)
                {
                    if (!pl.alive || finished) continue;
                    float dx = pl.p[0] - cur[0], dz = pl.p[2] - cur[1];
                    if (Mathf.Sqrt(dx * dx + dz * dz) > cur[2])
                    {
                        ApplyDamage(pl, dps, null, false, "Storm");
                        if (finished) return;
                    }
                }
            }

            UpdateBots(now, dt);
            if (!inMatch) return;

            if (now - lastSnapAt >= SnapIntervalMs - 2)
            {
                lastSnapAt = now;
                SendSnapshot(now);
            }
        }

        void SendSnapshot(long t)
        {
            var arr = new List<SnapPlayer>();
            foreach (var pl in players)
            {
                if (!pl.alive) continue;
                arr.Add(new SnapPlayer
                {
                    id = pl.id, p = R3(pl.p), yaw = R2(pl.yaw), pitch = R2(pl.pitch),
                    v = R3(pl.v), lh = R3(pl.lh), rh = R3(pl.rh),
                    lrot = pl.lrot, rrot = pl.rrot, lc = pl.lc, li = pl.li, rc = pl.rc, ri = pl.ri,
                    st = pl.st, hp = pl.hp, sh = pl.sh, held = pl.held,
                });
            }
            var s = storm.Summary(t);
            Send(new SnapMsg { time = R2((t - startedAt) / 1000f), alive = AliveCount(), ph = s.ph, storm = s, players = arr.ToArray() });
        }

        void UpdateBots(long t, float dt)
        {
            var cur = storm.Current(t);
            var alive = new List<Player>();
            foreach (var pl in players) if (pl.alive) alive.Add(pl);

            foreach (var bot in alive)
            {
                if (!bot.bot) continue;
                if (bot.target == null || t >= bot.nextMoveAt)
                {
                    bot.nextMoveAt = t + 400;
                    float offR = cur[2] * 0.5f * Mathf.Sqrt((float)rng.Next());
                    float ang = (float)rng.Next() * Mathf.PI * 2f;
                    bot.target = new[] { cur[0] + Mathf.Cos(ang) * offR, 0f, cur[1] + Mathf.Sin(ang) * offR };
                    if (Mathf.Sqrt(Sq(bot.p[0] - cur[0]) + Sq(bot.p[2] - cur[1])) > cur[2] * 0.85f)
                        bot.target = new[] { cur[0], 0f, cur[1] };
                }
                float tx = bot.target[0] - bot.p[0];
                float tz = bot.target[2] - bot.p[2];
                float len = Mathf.Sqrt(tx * tx + tz * tz);
                if (len > 0.6f)
                {
                    float ux = tx / len, uz = tz / len;
                    bot.v[0] = ux * BotSpeed;
                    bot.v[2] = uz * BotSpeed;
                    bot.p[0] += bot.v[0] * dt;
                    bot.p[2] += bot.v[2] * dt;
                    bot.yaw = Mathf.Atan2(ux, uz) * Mathf.Rad2Deg;
                    bot.st |= Proto.StGrounded;
                }
                else { bot.v[0] = 0f; bot.v[2] = 0f; }
                bot.lh[0] = bot.p[0] - 0.25f; bot.lh[1] = bot.p[1] + 1f; bot.lh[2] = bot.p[2] + 0.35f;
                bot.rh[0] = bot.p[0] + 0.25f; bot.rh[1] = bot.p[1] + 1f; bot.rh[2] = bot.p[2] + 0.35f;
                bot.st |= Proto.StGrounded;

                if (t >= bot.nextShotAt)
                {
                    bot.nextShotAt = t + (long)rng.Range(1500f, 4000f);
                    Player target = null;
                    if (alive.Count > 1)
                    {
                        // Random alive target in sight range.
                        int start = rng.Int(0, alive.Count - 1);
                        for (int k = 0; k < alive.Count; k++)
                        {
                            var p = alive[(start + k) % alive.Count];
                            if (p.id == bot.id || !p.alive) continue;
                            if (Dist3(bot.p, p.p) <= BotSight) { target = p; break; }
                        }
                    }
                    if (target != null)
                    {
                        string w = bot.brainWeapon;
                        var def = Proto.Weapons[w];
                        float[] b0 = { bot.p[0], bot.p[1] + 1.4f, bot.p[2] };
                        float[] aim = { target.p[0], target.p[1] + HitHeight * 0.62f, target.p[2] };
                        float[] dir = Norm3(aim[0] - b0[0], aim[1] - b0[1], aim[2] - b0[2]);
                        bool hit = rng.Next() < BotHitChance;
                        if (!hit)
                        {
                            dir = Norm3(dir[0] + ((float)rng.Next() - 0.5f) * 0.35f, dir[1] + ((float)rng.Next() - 0.5f) * 0.1f, dir[2] + ((float)rng.Next() - 0.5f) * 0.35f);
                        }
                        float range = Mathf.Min(def.range, 90f);
                        float[] endPoint = hit ? aim : new[] { b0[0] + dir[0] * range, b0[1] + dir[1] * range, b0[2] + dir[2] * range };
                        float dmg = 0f;
                        if (hit) dmg = Mathf.Max(1f, Mathf.Round(def.dmg * BotDmgMult));
                        Send(new FxMsg { k = "shot", by = bot.id, w = w, o = b0, e = endPoint, hit = hit ? target.id : 0 });
                        if (hit && target.alive) ApplyDamage(target, dmg, bot, false, null);
                        if (!inMatch) return;
                    }
                }
            }
        }

        // ------------------------------------------------------------ helpers

        static float R2(float n) { return Mathf.Round(n * 100f) / 100f; }
        static float[] R3(float[] a) { return new[] { R2(a[0]), R2(a[1]), R2(a[2]) }; }
        static float Sq(float n) { return n * n; }
        static bool Finite(float n) { return !float.IsNaN(n) && !float.IsInfinity(n); }
        static bool IsVec3(float[] v) { return v != null && v.Length >= 3 && Finite(v[0]) && Finite(v[1]) && Finite(v[2]); }
        static bool IsVec4(float[] v) { return v != null && v.Length >= 4 && Finite(v[0]) && Finite(v[1]) && Finite(v[2]) && Finite(v[3]); }

        static int AmmoIndex(string t)
        {
            for (int i = 0; i < Proto.AmmoTypes.Length; i++) if (Proto.AmmoTypes[i] == t) return i;
            return -1;
        }
        static int MatIndex(string k)
        {
            for (int i = 0; i < Proto.BuildMats.Length; i++) if (Proto.BuildMats[i] == k) return i;
            return -1;
        }
        static int ItemIndex(string k)
        {
            for (int i = 0; i < Proto.HealItems.Length; i++) if (Proto.HealItems[i] == k) return i;
            return -1;
        }

        static float[] Norm3(float x, float y, float z)
        {
            float l = Mathf.Sqrt(x * x + y * y + z * z);
            if (l < 1e-9f) l = 1f;
            return new[] { x / l, y / l, z / l };
        }

        static float Dist3(float[] a, float[] b)
        {
            return Mathf.Sqrt(Sq(a[0] - b[0]) + Sq(a[1] - b[1]) + Sq(a[2] - b[2]));
        }

        static float Clamp01(float n) { return n < 0f ? 0f : n > 1f ? 1f : n; }

        static string SanitizeName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "Player";
            var sb = new System.Text.StringBuilder();
            bool lastSpace = false;
            foreach (char c in name)
            {
                if (c < 0x20 || c > 0x7e) continue;
                if (char.IsWhiteSpace(c)) { if (lastSpace || sb.Length == 0) continue; lastSpace = true; sb.Append(' '); }
                else { lastSpace = false; sb.Append(c); }
                if (sb.Length >= 16) break;
            }
            string s = sb.ToString().Trim();
            return s.Length > 0 ? s : "Player";
        }

        // Ray (origin o, direction d normalized, max length range) vs vertical
        // capsule from base to base + height with radius rad. Distance along the
        // ray to the hit, or -1.
        static float RayCapsule(float[] o, float[] d, float[] b, float range, float rad, float height)
        {
            float[] top = { b[0], b[1] + height, b[2] };
            float[] end = { o[0] + d[0] * range, o[1] + d[1] * range, o[2] + d[2] * range };
            float s, t;
            float dist = ClosestSegments(o, end, b, top, out s, out t);
            if (dist > rad) return -1f;
            return s * range;
        }

        static float ClosestSegments(float[] p1, float[] q1, float[] p2, float[] q2, out float sOut, out float tOut)
        {
            float d1x = q1[0] - p1[0], d1y = q1[1] - p1[1], d1z = q1[2] - p1[2];
            float d2x = q2[0] - p2[0], d2y = q2[1] - p2[1], d2z = q2[2] - p2[2];
            float rx = p1[0] - p2[0], ry = p1[1] - p2[1], rz = p1[2] - p2[2];
            float a = d1x * d1x + d1y * d1y + d1z * d1z;
            float e = d2x * d2x + d2y * d2y + d2z * d2z;
            float f = d2x * rx + d2y * ry + d2z * rz;
            float s, t;
            const float EPS = 1e-9f;
            if (a <= EPS && e <= EPS) { s = 0f; t = 0f; }
            else if (a <= EPS) { s = 0f; t = Clamp01(f / e); }
            else
            {
                float c = d1x * rx + d1y * ry + d1z * rz;
                if (e <= EPS) { t = 0f; s = Clamp01(-c / a); }
                else
                {
                    float bb = d1x * d2x + d1y * d2y + d1z * d2z;
                    float denom = a * e - bb * bb;
                    s = denom > EPS ? Clamp01((bb * f - c * e) / denom) : 0f;
                    t = (bb * s + f) / e;
                    if (t < 0f) { t = 0f; s = Clamp01(-c / a); }
                    else if (t > 1f) { t = 1f; s = Clamp01((bb - c) / a); }
                }
            }
            sOut = s; tOut = t;
            float c1x = p1[0] + d1x * s, c1y = p1[1] + d1y * s, c1z = p1[2] + d1z * s;
            float c2x = p2[0] + d2x * t, c2y = p2[1] + d2y * t, c2z = p2[2] + d2z * t;
            return Mathf.Sqrt(Sq(c1x - c2x) + Sq(c1y - c2y) + Sq(c1z - c2z));
        }
    }
}
