// Procedural weapon models built from primitives, plus static material helpers.
using System.Collections.Generic;
using UnityEngine;

namespace Fortgila
{
    public class WeaponModel
    {
        public GameObject root;
        public Transform muzzle, mag, magWell, bolt;
    }

    public static class WeaponCatalog
    {
        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();

        public static Material Mat(string name, Color c, float metallic, float smoothness)
        {
            if (!mats.TryGetValue(name, out var m) || m == null)
            {
                m = Island.MakeMat(name, c, metallic, smoothness);
                mats[name] = m;
            }
            return m;
        }

        static Transform Part(Transform parent, string name, Vector3 pos, Vector3 size, Vector3 euler, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(go.GetComponent<Collider>());
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localEulerAngles = euler;
            go.transform.localScale = size;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }

        static Transform Node(Transform parent, string name, Vector3 pos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            return go.transform;
        }

        // Weapon forward is +Z, up is +Y. Origin at the grip.
        public static WeaponModel Build(string key)
        {
            var root = new GameObject("Weapon_" + key);
            var t = root.transform;
            var metal = Mat("GunMetal", new Color(0.10f, 0.10f, 0.11f), 0.75f, 0.5f);
            var dark = Mat("GunPolymer", new Color(0.055f, 0.055f, 0.06f), 0.1f, 0.3f);
            var wood = Mat("GunWood", new Color(0.30f, 0.19f, 0.10f), 0f, 0.2f);
            var accent = Mat("GunAccent", new Color(0.32f, 0.33f, 0.35f), 0.6f, 0.45f);
            var m = new WeaponModel { root = root };
            switch (key)
            {
                case "pistol":
                    Part(t, "slide", new Vector3(0, 0.055f, 0.06f), new Vector3(0.035f, 0.045f, 0.2f), Vector3.zero, metal);
                    Part(t, "grip", new Vector3(0, -0.04f, -0.02f), new Vector3(0.034f, 0.13f, 0.055f), new Vector3(-14f, 0, 0), dark);
                    Part(t, "trigger", new Vector3(0, 0.005f, 0.025f), new Vector3(0.012f, 0.035f, 0.012f), new Vector3(20f, 0, 0), accent);
                    Part(t, "sight", new Vector3(0, 0.083f, 0.14f), new Vector3(0.012f, 0.012f, 0.02f), Vector3.zero, accent);
                    m.muzzle = Node(t, "muzzle", new Vector3(0, 0.055f, 0.17f));
                    m.mag = Node(t, "mag", new Vector3(0, -0.09f, -0.03f));
                    m.magWell = Node(t, "magWell", new Vector3(0, -0.08f, -0.03f));
                    m.bolt = Node(t, "bolt", new Vector3(0, 0.08f, 0.11f));
                    break;
                case "smg":
                    Part(t, "body", new Vector3(0, 0.045f, 0.08f), new Vector3(0.05f, 0.075f, 0.34f), Vector3.zero, dark);
                    Part(t, "barrel", new Vector3(0, 0.05f, 0.3f), new Vector3(0.028f, 0.028f, 0.14f), new Vector3(90f, 0, 0), metal);
                    Part(t, "grip", new Vector3(0, -0.05f, -0.02f), new Vector3(0.036f, 0.13f, 0.05f), new Vector3(-10f, 0, 0), dark);
                    Part(t, "mag", new Vector3(0, -0.09f, 0.13f), new Vector3(0.032f, 0.2f, 0.045f), new Vector3(4f, 0, 0), metal);
                    Part(t, "stock", new Vector3(0, 0.04f, -0.13f), new Vector3(0.03f, 0.05f, 0.12f), Vector3.zero, metal);
                    Part(t, "rail", new Vector3(0, 0.09f, 0.1f), new Vector3(0.02f, 0.02f, 0.26f), Vector3.zero, accent);
                    m.muzzle = Node(t, "muzzle", new Vector3(0, 0.05f, 0.38f));
                    m.mag = Node(t, "mag", new Vector3(0, -0.15f, 0.13f));
                    m.magWell = Node(t, "magWell", new Vector3(0, -0.01f, 0.13f));
                    m.bolt = Node(t, "bolt", new Vector3(-0.035f, 0.075f, 0.06f));
                    break;
                case "ar":
                    Part(t, "body", new Vector3(0, 0.045f, 0.1f), new Vector3(0.055f, 0.085f, 0.44f), Vector3.zero, dark);
                    Part(t, "barrel", new Vector3(0, 0.05f, 0.42f), new Vector3(0.026f, 0.026f, 0.24f), new Vector3(90f, 0, 0), metal);
                    Part(t, "handguard", new Vector3(0, 0.045f, 0.34f), new Vector3(0.05f, 0.06f, 0.22f), Vector3.zero, accent);
                    Part(t, "grip", new Vector3(0, -0.055f, -0.02f), new Vector3(0.036f, 0.13f, 0.05f), new Vector3(-18f, 0, 0), dark);
                    Part(t, "mag", new Vector3(0, -0.095f, 0.1f), new Vector3(0.034f, 0.19f, 0.065f), new Vector3(10f, 0, 0), metal);
                    Part(t, "stock", new Vector3(0, 0.03f, -0.22f), new Vector3(0.04f, 0.11f, 0.22f), Vector3.zero, dark);
                    Part(t, "sight", new Vector3(0, 0.105f, 0.1f), new Vector3(0.03f, 0.045f, 0.09f), Vector3.zero, metal);
                    Part(t, "carry", new Vector3(0, 0.1f, 0.28f), new Vector3(0.02f, 0.03f, 0.12f), Vector3.zero, metal);
                    m.muzzle = Node(t, "muzzle", new Vector3(0, 0.05f, 0.55f));
                    m.mag = Node(t, "mag", new Vector3(0, -0.17f, 0.1f));
                    m.magWell = Node(t, "magWell", new Vector3(0, -0.005f, 0.1f));
                    m.bolt = Node(t, "bolt", new Vector3(0.035f, 0.07f, 0.2f));
                    break;
                case "shotgun":
                    Part(t, "body", new Vector3(0, 0.045f, 0.06f), new Vector3(0.055f, 0.075f, 0.3f), Vector3.zero, metal);
                    Part(t, "barrel", new Vector3(0, 0.07f, 0.38f), new Vector3(0.034f, 0.034f, 0.36f), new Vector3(90f, 0, 0), metal);
                    Part(t, "tube", new Vector3(0, 0.03f, 0.34f), new Vector3(0.028f, 0.028f, 0.3f), new Vector3(90f, 0, 0), accent);
                    Part(t, "pump", new Vector3(0, 0.03f, 0.3f), new Vector3(0.05f, 0.05f, 0.14f), Vector3.zero, wood);
                    Part(t, "stock", new Vector3(0, 0.015f, -0.24f), new Vector3(0.05f, 0.13f, 0.28f), new Vector3(-8f, 0, 0), wood);
                    m.muzzle = Node(t, "muzzle", new Vector3(0, 0.07f, 0.57f));
                    m.mag = Node(t, "mag", new Vector3(0, -0.02f, 0.06f));
                    m.magWell = Node(t, "magWell", new Vector3(0, 0.02f, 0.06f));
                    m.bolt = Node(t, "bolt", new Vector3(0, 0.03f, 0.3f));
                    break;
                default: // sniper
                    Part(t, "body", new Vector3(0, 0.04f, 0.02f), new Vector3(0.055f, 0.08f, 0.4f), Vector3.zero, dark);
                    Part(t, "barrel", new Vector3(0, 0.05f, 0.55f), new Vector3(0.026f, 0.026f, 0.7f), new Vector3(90f, 0, 0), metal);
                    Part(t, "scope", new Vector3(0, 0.12f, 0.08f), new Vector3(0.045f, 0.045f, 0.3f), Vector3.zero, metal);
                    Part(t, "scopeFront", new Vector3(0, 0.12f, 0.24f), new Vector3(0.06f, 0.06f, 0.05f), Vector3.zero, dark);
                    Part(t, "grip", new Vector3(0, -0.06f, -0.06f), new Vector3(0.036f, 0.13f, 0.05f), new Vector3(-16f, 0, 0), dark);
                    Part(t, "mag", new Vector3(0, -0.06f, 0.08f), new Vector3(0.036f, 0.11f, 0.07f), Vector3.zero, metal);
                    Part(t, "stock", new Vector3(0, 0.02f, -0.3f), new Vector3(0.05f, 0.14f, 0.3f), Vector3.zero, wood);
                    m.muzzle = Node(t, "muzzle", new Vector3(0, 0.05f, 0.92f));
                    m.mag = Node(t, "mag", new Vector3(0, -0.12f, 0.08f));
                    m.magWell = Node(t, "magWell", new Vector3(0, -0.01f, 0.08f));
                    m.bolt = Node(t, "bolt", new Vector3(0.04f, 0.06f, -0.02f));
                    break;
            }
            m.root.layer = Layers.Pickup;
            return m;
        }
    }
}
