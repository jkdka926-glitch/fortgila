// Remote players (humans + bots): gorilla avatars (monkey head, torso, long
// arms, no legs) built with MonkeyModel, interpolated between the 10 Hz server
// snapshots. Hand positions from snapshots drive the arms so other players see
// your arms swing, climb and interact.
using System.Collections.Generic;
using UnityEngine;

namespace Fortgila
{
    public class RemotePlayer : MonoBehaviour
    {
        public int id;
        public string playerName = "";
        public bool bot;
        public Vector3 velocity;
        public int hp = 100, sh;
        Vector3 prevPos, targetPos, curPos;
        float prevYaw, targetYaw, curYaw;
        float snapAt;
        MonkeyModel model;
        bool hasHands;
        Vector3 lhWorld, rhWorld;
        Quaternion lRot = Quaternion.identity, rRot = Quaternion.identity;
        bool rotOk;
        float lc = 0.24f, li = 0.22f, rc = 0.24f, ri = 0.22f, botCurl = 0.24f;
        float walkPhase;

        public static RemotePlayer Create(Transform parent, int id, string name, bool bot)
        {
            var go = new GameObject("Remote_" + id);
            go.transform.SetParent(parent, false);
            var rp = go.AddComponent<RemotePlayer>();
            rp.id = id; rp.playerName = name; rp.bot = bot;
            rp.Build();
            return rp;
        }

        void Build()
        {
            // Gorilla Tag style color variety: tinted fur, same body shape.
            float hue = Mathf.Abs(Mathf.Sin(id * 12.9898f) * 43758.5453f) % 1f;
            Color tint = Color.Lerp(Color.white, Color.HSVToRGB(hue, 0.55f, 1f), 0.55f);
            model = MonkeyModel.Create(transform, "Monkey", tint, false, 1f);
            walkPhase = (id * 1.7f) % 6.28f;
        }

        public void Apply(SnapPlayer s, float time)
        {
            prevPos = curPos;
            prevYaw = curYaw;
            // Server positions use height above terrain: lift them back onto the island.
            targetPos = Island.FromFlat(s.p);
            targetYaw = s.yaw;
            snapAt = Time.time;
            velocity = s.v != null && s.v.Length == 3 ? new Vector3(s.v[0], s.v[1], s.v[2]) : Vector3.zero;
            hp = s.hp; sh = s.sh;
            // Human players send their real hand positions (world space). Bots use
            // the default arm swing animation instead.
            if (!bot && s.lh != null && s.lh.Length == 3 && s.rh != null && s.rh.Length == 3)
            {
                Vector3 l = new Vector3(s.lh[0], s.lh[1], s.lh[2]);
                Vector3 r = new Vector3(s.rh[0], s.rh[1], s.rh[2]);
                if (l.sqrMagnitude > 0.01f && r.sqrMagnitude > 0.01f && l.y > -10f && r.y > -10f)
                {
                    lhWorld = l; rhWorld = r; hasHands = true;
                }
                else hasHands = false;
            }
            else hasHands = false;
            // Hand rotations and finger curls (optional new fields, humans only).
            rotOk = false;
            if (!bot && s.lrot != null && s.lrot.Length >= 4 && s.rrot != null && s.rrot.Length >= 4)
            {
                var ql = new Quaternion(s.lrot[0], s.lrot[1], s.lrot[2], s.lrot[3]);
                var qr = new Quaternion(s.rrot[0], s.rrot[1], s.rrot[2], s.rrot[3]);
                if (IsFinite(ql) && IsFinite(qr) && ql.x * ql.x + ql.y * ql.y + ql.z * ql.z + ql.w * ql.w > 0.25f && qr.x * qr.x + qr.y * qr.y + qr.z * qr.z + qr.w * qr.w > 0.25f)
                {
                    lRot = ql; rRot = qr; rotOk = true;
                }
            }
            if (!bot)
            {
                lc = Mathf.Clamp01(s.lc); li = Mathf.Clamp01(s.li);
                rc = Mathf.Clamp01(s.rc); ri = Mathf.Clamp01(s.ri);
            }
            else botCurl = Proto.IsWeapon(s.held) ? 0.55f : 0.24f;
        }

        static bool IsFinite(Quaternion q)
        {
            return !float.IsNaN(q.x) && !float.IsNaN(q.y) && !float.IsNaN(q.z) && !float.IsNaN(q.w)
                && !float.IsInfinity(q.x) && !float.IsInfinity(q.y) && !float.IsInfinity(q.z) && !float.IsInfinity(q.w);
        }

        public void InitAt(Vector3 pos)
        {
            curPos = targetPos = prevPos = pos;
            transform.position = pos;
            snapAt = Time.time - 10f;
        }

        public void Tick()
        {
            float k = Mathf.Clamp01((Time.time - snapAt) / 0.1f);
            curPos = Vector3.Lerp(prevPos, targetPos, k) + velocity * Mathf.Min(0.1f, Time.time - snapAt);
            curYaw = Mathf.LerpAngle(prevYaw, targetYaw, k);
            transform.position = curPos;
            transform.rotation = Quaternion.Euler(0, curYaw, 0);

            float speed = new Vector2(velocity.x, velocity.z).magnitude;
            if (model == null) return;
            if (hasHands)
            {
                model.SetArmTargets(lhWorld, rhWorld, lRot, rRot, rotOk, lc, li, rc, ri);
            }
            else
            {
                // Bots and idle players: gentle arm swing by speed, never human walking.
                walkPhase += Time.deltaTime * (2f + speed * 1.4f);
                float swing = Mathf.Sin(walkPhase) * Mathf.Min(speed * 5f, 22f);
                model.DefaultArms(swing, 0f);
                model.SetFingerCurls(botCurl, botCurl);
            }
        }
    }

    public class RemotePlayers : MonoBehaviour
    {
        public static RemotePlayers I;
        readonly Dictionary<int, RemotePlayer> players = new Dictionary<int, RemotePlayer>();

        public static RemotePlayers Create(Transform parent)
        {
            var go = new GameObject("RemotePlayers");
            go.transform.SetParent(parent, false);
            I = go.AddComponent<RemotePlayers>();
            return I;
        }

        public void Clear()
        {
            foreach (var p in players.Values) if (p != null) Destroy(p.gameObject);
            players.Clear();
        }

        public void Spawn(PlayerInfo info, Vector3 pos)
        {
            if (players.ContainsKey(info.id)) return;
            var rp = RemotePlayer.Create(transform, info.id, info.name, info.bot);
            rp.InitAt(pos);
            players[info.id] = rp;
        }

        public void ApplySnapshot(SnapMsg snap)
        {
            if (snap.players == null) return;
            for (int i = 0; i < snap.players.Length; i++)
            {
                var s = snap.players[i];
                if (players.TryGetValue(s.id, out var rp)) rp.Apply(s, snap.time);
            }
        }

        public void Remove(int id)
        {
            if (players.TryGetValue(id, out var rp))
            {
                if (rp != null) Destroy(rp.gameObject);
                players.Remove(id);
            }
        }

        public RemotePlayer Get(int id)
        {
            return players.TryGetValue(id, out var rp) ? rp : null;
        }

        public IEnumerable<RemotePlayer> All { get { return players.Values; } }

        void Update()
        {
            foreach (var p in players.Values) if (p != null) p.Tick();
        }
    }
}
