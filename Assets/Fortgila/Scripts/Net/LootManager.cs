// Server-spawned loot visualised as small world pickups with beacons.
using System.Collections.Generic;
using UnityEngine;

namespace Fortgila
{
    public class LootPickup
    {
        public string id, kind;
        public string k { get { return kind; } }
        public Vector3 pos;
        public int n;
        public GameObject go;
    }

    public class LootManager : MonoBehaviour
    {
        public static LootManager I;
        readonly Dictionary<string, LootPickup> items = new Dictionary<string, LootPickup>();
        readonly Dictionary<string, Material> beaconMats = new Dictionary<string, Material>();
        readonly Dictionary<string, Material> boxMats = new Dictionary<string, Material>();
        Transform visualRoot;

        public static LootManager Create(Transform parent)
        {
            var go = new GameObject("LootManager");
            go.transform.SetParent(parent, false);
            I = go.AddComponent<LootManager>();
            I.visualRoot = new GameObject("LootVisuals").transform;
            I.visualRoot.SetParent(go.transform, false);
            I.InitMats();
            return I;
        }

        void InitMats()
        {
            beaconMats["weapon"] = Island.MakeUnlit("BeaconWeapon", new Color(1f, 0.55f, 0.1f), true, 0.5f);
            beaconMats["ammo"] = Island.MakeUnlit("BeaconAmmo", new Color(1f, 0.9f, 0.2f), true, 0.45f);
            beaconMats["heal"] = Island.MakeUnlit("BeaconHeal", new Color(0.3f, 1f, 0.45f), true, 0.45f);
            beaconMats["mat"] = Island.MakeUnlit("BeaconMat", new Color(0.45f, 0.7f, 1f), true, 0.45f);
            boxMats["weapon"] = WeaponCatalog.Mat("LootWeaponBox", new Color(0.25f, 0.22f, 0.2f), 0.4f, 0.3f);
            boxMats["ammo"] = WeaponCatalog.Mat("LootAmmoBox", new Color(0.55f, 0.5f, 0.16f), 0.3f, 0.3f);
            boxMats["heal"] = WeaponCatalog.Mat("LootHealBox", new Color(0.85f, 0.85f, 0.82f), 0f, 0.3f);
            boxMats["mat"] = WeaponCatalog.Mat("LootMatBox", new Color(0.45f, 0.32f, 0.18f), 0f, 0.2f);
        }

        static string Category(string kind)
        {
            if (Proto.IsWeapon(kind)) return "weapon";
            if (kind.StartsWith("ammo_")) return "ammo";
            if (kind == "wood" || kind == "brick" || kind == "metal") return "mat";
            return "heal";
        }

        public static Vector3 GroundPos(float x, float z)
        {
            return new Vector3(x, Mathf.Max(Island.HeightAt(x, z), Island.WaterLevel + 0.15f), z);
        }

        public void SpawnAll(LootInfo[] loot)
        {
            Clear();
            if (loot == null) return;
            for (int i = 0; i < loot.Length; i++) AddInternal(loot[i]);
        }

        public void Add(LootInfo l)
        {
            if (l == null || items.ContainsKey(l.id)) return;
            AddInternal(l);
        }

        void AddInternal(LootInfo l)
        {
            Vector3 pos = GroundPos(l.x, l.z);
            var cat = Category(l.k);
            var root = new GameObject("Loot_" + l.k + "_" + l.id);
            root.transform.SetParent(visualRoot, false);
            root.transform.position = pos;

            if (Proto.IsWeapon(l.k))
            {
                var wm = WeaponCatalog.Build(l.k);
                wm.root.transform.SetParent(root.transform, false);
                wm.root.transform.localPosition = new Vector3(0, 0.16f, 0);
                wm.root.transform.localRotation = Quaternion.Euler(0, 0, 90f);
                wm.root.transform.localScale = Vector3.one * 1.35f;
                root.AddComponent<LootSpin>().Init(0.4f);
            }
            else
            {
                var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(box.GetComponent<Collider>());
                box.transform.SetParent(root.transform, false);
                string kind = l.k;
                if (kind == "shield")
                {
                    var sp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Destroy(sp.GetComponent<Collider>());
                    sp.transform.SetParent(root.transform, false);
                    sp.transform.localPosition = new Vector3(0, 0.3f, 0);
                    sp.transform.localScale = Vector3.one * 0.34f;
                    sp.GetComponent<MeshRenderer>().sharedMaterial = WeaponCatalog.Mat("LootShield", new Color(0.2f, 0.45f, 0.95f), 0.2f, 0.8f);
                    Destroy(box);
                }
                else if (kind == "medkit")
                {
                    box.transform.localPosition = new Vector3(0, 0.22f, 0);
                    box.transform.localScale = new Vector3(0.42f, 0.3f, 0.3f);
                    box.GetComponent<MeshRenderer>().sharedMaterial = WeaponCatalog.Mat("LootMedkit", new Color(0.8f, 0.15f, 0.15f), 0f, 0.35f);
                }
                else if (kind == "bandage")
                {
                    box.transform.localPosition = new Vector3(0, 0.18f, 0);
                    box.transform.localScale = new Vector3(0.28f, 0.2f, 0.22f);
                    box.GetComponent<MeshRenderer>().sharedMaterial = boxMats["heal"];
                }
                else if (kind == "wood" || kind == "brick" || kind == "metal")
                {
                    box.transform.localPosition = new Vector3(0, 0.24f, 0);
                    box.transform.localScale = new Vector3(0.55f, 0.3f, 0.4f);
                    Color c = kind == "wood" ? new Color(0.5f, 0.34f, 0.17f) : kind == "brick" ? new Color(0.65f, 0.27f, 0.18f) : new Color(0.55f, 0.6f, 0.65f);
                    box.GetComponent<MeshRenderer>().sharedMaterial = WeaponCatalog.Mat("LootMat_" + kind, c, kind == "metal" ? 0.6f : 0f, kind == "metal" ? 0.5f : 0.2f);
                }
                else
                {
                    box.transform.localPosition = new Vector3(0, 0.17f, 0);
                    box.transform.localScale = new Vector3(0.3f, 0.22f, 0.24f);
                    box.GetComponent<MeshRenderer>().sharedMaterial = boxMats["ammo"];
                }
            }

            // Thin glow beacon so loot can be spotted from a distance.
            var beacon = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(beacon.GetComponent<Collider>());
            beacon.transform.SetParent(root.transform, false);
            beacon.transform.localPosition = new Vector3(0, 1.3f, 0);
            beacon.transform.localScale = new Vector3(0.035f, 1.1f, 0.035f);
            var br = beacon.GetComponent<MeshRenderer>();
            br.sharedMaterial = beaconMats[cat];
            br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            items[l.id] = new LootPickup { id = l.id, kind = l.k, pos = pos, n = l.n, go = root };
        }

        public IEnumerable<LootPickup> All { get { return items.Values; } }

        public LootPickup Find(string id)
        {
            return items.TryGetValue(id, out var it) ? it : null;
        }

        public LootPickup FindNear(Vector3 p, float radius)
        {
            LootPickup best = null;
            float bestD = radius * radius;
            foreach (var it in items.Values)
            {
                if (it.go == null) continue;
                float d = (it.go.transform.position + Vector3.up * 0.3f - p).sqrMagnitude;
                if (d < bestD) { bestD = d; best = it; }
            }
            return best;
        }

        public void Remove(string id)
        {
            if (items.TryGetValue(id, out var it))
            {
                if (it.go != null) Destroy(it.go);
                items.Remove(id);
            }
        }

        public void Clear()
        {
            foreach (var it in items.Values) if (it.go != null) Destroy(it.go);
            items.Clear();
        }

        public int Count { get { return items.Count; } }
    }

    public class LootSpin : MonoBehaviour
    {
        float speed = 40f;
        public void Init(float s) { speed = s * 100f; }
        void Update()
        {
            transform.Rotate(0f, speed * Time.deltaTime, 0f, Space.World);
        }
    }
}
