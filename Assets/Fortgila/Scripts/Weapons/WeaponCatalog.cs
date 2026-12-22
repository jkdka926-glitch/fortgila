// Weapon models: imported third-party 3D assets ONLY (session 9).
//
// The old procedural models (boxes, cylinders, tubes built in code) are gone.
// Every weapon is now a professionally modelled .glb file in
// Assets/Fortgila/Resources/Weapons, imported by the glTFast package, with its
// own PBR textures and materials, real size in metres, +Y up, +Z forward and the
// grip near the origin (lowest point at y = 0). Source: vinish.dev, CC BY 4.0
// (see Resources/Weapons/CREDITS_WEAPONS.txt).
//
// This class does NOT build any weapon geometry. It only instantiates the
// imported model and creates empty anchor transforms (muzzle, magazine, bolt,
// foregrip) for firing and reloading logic.
using System.Collections.Generic;
using UnityEngine;

namespace Fortgila
{
    public class WeaponModel
    {
        public GameObject root;
        public Transform muzzle, mag, magWell, bolt, slide, foregrip;
    }

    public static class WeaponCatalog
    {
        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        public const string CreditsLine = "Weapon models by vinish.dev (https://vinish.dev/free-3d-models/), CC BY 4.0";

        public static Material Mat(string name, Color c, float metallic, float smoothness)
        {
            if (!mats.TryGetValue(name, out var m) || m == null)
            {
                m = Island.MakeMat(name, c, metallic, smoothness);
                mats[name] = m;
            }
            return m;
        }

        // Resource file for a weapon key (Resources/Weapons/<name>.glb).
        public static string ResourceName(string key)
        {
            switch (key)
            {
                case "ar": return "ar";
                case "smg": return "smg";
                case "shotgun": return "shotgun";
                case "sniper": return "sniper";
                case "pistol": return "pistol";
                case "lmg": return "lmg";
                case "knife": return "knife";
                default: return key;
            }
        }

        // Real-world model length (metres) from the asset pages. Used only as a
        // scale sanity check so a bad import cannot produce a giant or tiny gun.
        public static float ExpectedLength(string key)
        {
            switch (key)
            {
                case "pistol": return 0.20f;
                case "smg": return 0.70f;
                case "shotgun": return 1.03f;
                case "sniper": return 1.33f;
                case "lmg": return 1.18f;
                case "knife": return 0.33f;
                default: return 0.88f;
            }
        }

        static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            for (int i = 0; i < t.childCount; i++)
            {
                var r = FindDeep(t.GetChild(i), name);
                if (r != null) return r;
            }
            return null;
        }

        static Transform FirstOf(Transform t, params string[] names)
        {
            for (int i = 0; i < names.Length; i++)
            {
                var r = FindDeep(t, names[i]);
                if (r != null) return r;
            }
            return null;
        }

        static Transform Anchor(Transform root, string name, Vector3 rootLocalPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.localPosition = rootLocalPos;
            return go.transform;
        }

        static Bounds Measure(Transform root)
        {
            var rends = root.GetComponentsInChildren<Renderer>(true);
            if (rends.Length == 0) return new Bounds(Vector3.zero, Vector3.zero);
            Bounds b = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
            return b;
        }

        // Build one weapon from its imported GLB. The returned model is cached and
        // cloned by the caller as before (each call makes a fresh GameObject).
        public static WeaponModel Build(string key)
        {
            var root = new GameObject("Weapon_" + key);
            root.layer = Layers.Pickup;
            var m = new WeaponModel { root = root };
            string res = ResourceName(key);
            var prefab = Resources.Load<GameObject>("Weapons/" + res);
            if (prefab == null)
            {
                // No custom / primitive replacement is made. Report the missing asset.
                Debug.LogError("[Fortgila] WEAPON_MODEL_MISSING resource=Weapons/" + res + " key=" + key);
                return m;
            }

            var inst = Object.Instantiate(prefab, root.transform, false);
            inst.name = "Model_" + res;
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;

            // root is at the world origin with identity rotation during Build, so
            // world bounds == root local bounds.
            Bounds b = Measure(root.transform);
            float exp = ExpectedLength(key);
            float len = Mathf.Max(b.size.z, 0.01f);
            float scale = 1f;
            if (len < exp * 0.6f || len > exp * 1.6f)
            {
                // Wrong unit scale in the file: scale to the real length and put the
                // grip back at the origin (center x, bottom y, rear quarter z).
                scale = exp / len;
                inst.transform.localScale = Vector3.one * scale;
                b = Measure(root.transform);
                inst.transform.position += new Vector3(-b.center.x, -b.min.y, -(b.min.z + b.size.z * 0.28f));
                b = Measure(root.transform);
            }
            Vector3 size = b.size;
            float length = Mathf.Max(size.z, 0.01f);
            float centerX = b.center.x, centerY = b.center.y, centerZ = b.center.z;
            float minY = b.min.y, minZ = b.min.z, maxZ = b.max.z;

            // Moving part nodes that exist in the imported model.
            Transform slideNode = FirstOf(inst.transform, "Slide", "Pump");
            Transform magNode = FirstOf(inst.transform, "Magazine", "Ammo_Box", "Pump");
            Transform boltNode = FirstOf(inst.transform, "Bolt", "Charging_Handle", "Pump", "Magazine");

            // Gameplay anchors (empty transforms, no visible geometry).
            Vector3 muzzleP = new Vector3(centerX, centerY + size.y * 0.14f, maxZ);
            m.muzzle = Anchor(root.transform, "muzzleNode", muzzleP);
            m.foregrip = Anchor(root.transform, "foregripNode", new Vector3(centerX, minY + size.y * 0.42f, minZ + length * 0.44f));
            Vector3 magP = magNode != null ? root.transform.InverseTransformPoint(magNode.position)
                                           : new Vector3(centerX, minY + size.y * 0.2f, minZ + length * 0.32f);
            m.mag = Anchor(root.transform, "magAnchor", magP);
            m.magWell = Anchor(root.transform, "magWellAnchor", magP);
            Vector3 boltP = boltNode != null ? root.transform.InverseTransformPoint(boltNode.position)
                                             : new Vector3(centerX + 0.03f, centerY, centerZ - length * 0.1f);
            m.bolt = Anchor(root.transform, "boltAnchor", boltP);
            // Slide/Pump keeps its own model node so the recoil animation moves the real part.
            m.slide = slideNode;

            Debug.Log("[Fortgila] WEAPON_MODEL key=" + key + " res=" + res + " size=" + size.ToString("0.000") +
                      " expectedLen=" + exp.ToString("0.00") + " scale=" + scale.ToString("0.00") +
                      " parts=slide:" + (slideNode != null ? slideNode.name : "none") +
                      ",mag:" + (magNode != null ? magNode.name : "anchor") +
                      ",bolt:" + (boltNode != null ? boltNode.name : "anchor") +
                      " rends=" + root.GetComponentsInChildren<Renderer>(true).Length);
            return m;
        }
    }
}
