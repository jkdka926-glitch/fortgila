// Remote players (humans + bots): gorilla-style capsule avatars interpolated
// between the 10 Hz server snapshots.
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
        Transform body, headT, lhT, rhT;
        MeshRenderer bodyR, headR;
        Material mat;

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
            float hue = Mathf.Abs(Mathf.Sin(id * 12.9898f) * 43758.5453f) % 1f;
            Color c = Color.HSVToRGB(hue, 0.45f, 0.55f);
            mat = WeaponCatalog.Mat("Fur_" + id, c, 0f, 0.2f);
            var skin = WeaponCatalog.Mat("Skin_" + id, new Color(0.17f, 0.15f, 0.14f), 0f, 0.15f);

            var b = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Destroy(b.GetComponent<Collider>());
            b.name = "Body";
            b.transform.SetParent(transform, false);
            b.transform.localPosition = new Vector3(0, 0.62f, 0);
            b.transform.localScale = new Vector3(0.52f, 0.55f, 0.5f);
            body = b.transform;
            bodyR = b.GetComponent<MeshRenderer>();
            bodyR.sharedMaterial = mat;
            bodyR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;

            var h = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(h.GetComponent<Collider>());
            h.name = "Head";
            h.transform.SetParent(transform, false);
            h.transform.localPosition = new Vector3(0, 1.36f, 0);
            h.transform.localScale = Vector3.one * 0.36f;
            headT = h.transform;
            headR = h.GetComponent<MeshRenderer>();
            headR.sharedMaterial = skin;
            headR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            lhT = MakeHand("L", skin);
            rhT = MakeHand("R", skin);
        }

        Transform MakeHand(string n, Material m)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(g.GetComponent<Collider>());
            g.name = "Hand" + n;
            g.transform.SetParent(transform, false);
            g.transform.localScale = Vector3.one * 0.15f;
            var r = g.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g.transform;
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
            if (s.lh != null && s.lh.Length == 3) lhT.position = new Vector3(s.lh[0], s.lh[1], s.lh[2]);
            if (s.rh != null && s.rh.Length == 3) rhT.position = new Vector3(s.rh[0], s.rh[1], s.rh[2]);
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
