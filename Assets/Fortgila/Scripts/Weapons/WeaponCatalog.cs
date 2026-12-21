// Procedural VR weapon models: multi-part builds with receivers, rails, barrels
// with muzzle devices, handguards, magazines, stocks, grips, trigger guards,
// sights and optics. Weapon forward is +Z, up is +Y, origin at the grip.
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

        public static Material Mat(string name, Color c, float metallic, float smoothness)
        {
            if (!mats.TryGetValue(name, out var m) || m == null)
            {
                m = Island.MakeMat(name, c, metallic, smoothness);
                mats[name] = m;
            }
            return m;
        }

        static Material M(string kind)
        {
            switch (kind)
            {
                case "steel": return TexGen.Get("gunmetal");
                case "poly": return TexGen.Get("polymer");
                case "wood": return TexGen.Get("trim");
                case "iron": return TexGen.Get("metal");
                case "glass": return TexGen.Get("glass");
                default: return TexGen.Get("gunmetal");
            }
        }

        static Transform Box(Transform parent, string name, Vector3 pos, Vector3 size, Vector3 euler, string mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(go.GetComponent<Collider>());
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localEulerAngles = euler;
            go.transform.localScale = size;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = M(mat);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }

        // Cylinder tube: radius in meters, length along the local Y axis, then rotated by euler.
        static Transform Tube(Transform parent, string name, Vector3 pos, float radius, float length, Vector3 euler, string mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.Destroy(go.GetComponent<Collider>());
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localEulerAngles = euler;
            go.transform.localScale = new Vector3(radius * 2f, length * 0.5f, radius * 2f);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = M(mat);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }

        static Transform TubeZ(Transform parent, string name, Vector3 pos, float radius, float length, string mat)
        {
            return Tube(parent, name, pos, radius, length, new Vector3(90f, 0f, 0f), mat);
        }

        static Transform Node(Transform parent, string name, Vector3 pos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            return go.transform;
        }

        static void TriggerGroup(Transform t, float z, float width = 0.024f)
        {
            Box(t, "triggerGuardBottom", new Vector3(0f, -0.043f, z + 0.028f), new Vector3(width, 0.006f, 0.062f), Vector3.zero, "poly");
            Box(t, "triggerGuardFront", new Vector3(0f, -0.024f, z + 0.058f), new Vector3(width, 0.040f, 0.006f), Vector3.zero, "poly");
            Box(t, "trigger", new Vector3(0f, -0.018f, z + 0.022f), new Vector3(0.008f, 0.030f, 0.009f), new Vector3(-16f, 0f, 0f), "steel");
        }

        // Curved rifle / SMG magazine made of three angled segments.
        static Transform CurvedMag(Transform t, Vector3 top, float bend)
        {
            var mag = Node(t, "MagGroup", top);
            Box(mag, "magTop", new Vector3(0f, -0.030f, 0.002f), new Vector3(0.030f, 0.062f, 0.048f), new Vector3(bend * 0.4f, 0f, 0f), "steel");
            Box(mag, "magMid", new Vector3(0f, -0.085f, 0.010f), new Vector3(0.029f, 0.058f, 0.046f), new Vector3(bend, 0f, 0f), "steel");
            Box(mag, "magLow", new Vector3(0f, -0.138f, 0.026f), new Vector3(0.028f, 0.052f, 0.044f), new Vector3(bend * 1.7f, 0f, 0f), "steel");
            Box(mag, "magBase", new Vector3(0f, -0.166f, 0.040f), new Vector3(0.034f, 0.010f, 0.050f), new Vector3(bend * 1.9f, 0f, 0f), "poly");
            return mag;
        }

        public static WeaponModel Build(string key)
        {
            var root = new GameObject("Weapon_" + key);
            var t = root.transform;
            var m = new WeaponModel { root = root };
            switch (key)
            {
                case "pistol": BuildPistol(t, m); break;
                case "smg": BuildSmg(t, m); break;
                case "shotgun": BuildShotgun(t, m); break;
                case "sniper": BuildSniper(t, m); break;
                default: BuildAr(t, m); break;
            }
            m.root.layer = Layers.Pickup;
            return m;
        }

        // ------------------------------------------------------------ pistol

        static void BuildPistol(Transform t, WeaponModel m)
        {
            Box(t, "grip", new Vector3(0f, -0.050f, -0.022f), new Vector3(0.032f, 0.115f, 0.050f), new Vector3(-12f, 0f, 0f), "poly");
            Box(t, "gripPanelL", new Vector3(-0.017f, -0.050f, -0.026f), new Vector3(0.004f, 0.085f, 0.036f), new Vector3(-12f, 0f, 0f), "poly");
            Box(t, "gripPanelR", new Vector3(0.017f, -0.050f, -0.026f), new Vector3(0.004f, 0.085f, 0.036f), new Vector3(-12f, 0f, 0f), "poly");
            Box(t, "frame", new Vector3(0f, 0.016f, 0.050f), new Vector3(0.034f, 0.030f, 0.190f), Vector3.zero, "poly");
            Box(t, "dustCover", new Vector3(0f, 0.026f, 0.120f), new Vector3(0.024f, 0.008f, 0.070f), Vector3.zero, "steel");
            // Accessory rail under the barrel.
            for (int i = 0; i < 3; i++)
                Box(t, "rail" + i, new Vector3(0f, 0.004f, 0.100f + i * 0.022f), new Vector3(0.020f, 0.006f, 0.012f), Vector3.zero, "steel");
            TriggerGroup(t, 0.022f, 0.028f);

            var slide = Box(t, "slide", new Vector3(0f, 0.052f, 0.055f), new Vector3(0.036f, 0.042f, 0.195f), Vector3.zero, "steel");
            m.slide = slide;
            // Slide serrations at the rear.
            for (int i = 0; i < 5; i++)
                Box(slide.parent == null ? t : t, "serr" + i, new Vector3(0f, 0.052f, -0.028f + i * 0.008f), new Vector3(0.0385f, 0.036f, 0.003f), Vector3.zero, "steel");
            // Sights: rear notch (two posts) and front post.
            Box(t, "rearSightL", new Vector3(-0.009f, 0.079f, -0.026f), new Vector3(0.008f, 0.010f, 0.014f), Vector3.zero, "steel");
            Box(t, "rearSightR", new Vector3(0.009f, 0.079f, -0.026f), new Vector3(0.008f, 0.010f, 0.014f), Vector3.zero, "steel");
            Box(t, "frontSight", new Vector3(0f, 0.079f, 0.136f), new Vector3(0.005f, 0.010f, 0.012f), Vector3.zero, "steel");
            // Barrel and muzzle.
            TubeZ(t, "barrel", new Vector3(0f, 0.052f, 0.160f), 0.010f, 0.040f, "steel");
            TubeZ(t, "muzzle", new Vector3(0f, 0.052f, 0.181f), 0.013f, 0.014f, "steel");
            // Magazine (drops out of the bottom of the grip).
            var mag = Node(t, "MagGroup", new Vector3(0f, -0.130f, -0.028f));
            Box(mag, "magBody", new Vector3(0f, 0.040f, 0.001f), new Vector3(0.026f, 0.080f, 0.038f), new Vector3(-12f, 0f, 0f), "steel");
            Box(mag, "magBase", new Vector3(0f, -0.001f, -0.008f), new Vector3(0.032f, 0.010f, 0.046f), new Vector3(-12f, 0f, 0f), "poly");

            m.muzzle = Node(t, "muzzleNode", new Vector3(0f, 0.052f, 0.190f));
            m.mag = mag;
            m.magWell = Node(t, "magWellNode", new Vector3(0f, -0.118f, -0.030f));
            m.bolt = slide;
            m.foregrip = Node(t, "foregripNode", new Vector3(0f, 0.018f, 0.06f));
        }

        // ------------------------------------------------------------ SMG (MP5 style)

        static void BuildSmg(Transform t, WeaponModel m)
        {
            Box(t, "upperReceiver", new Vector3(0f, 0.058f, 0.060f), new Vector3(0.046f, 0.058f, 0.34f), Vector3.zero, "steel");
            Box(t, "lowerReceiver", new Vector3(0f, 0.018f, 0.020f), new Vector3(0.040f, 0.038f, 0.20f), Vector3.zero, "poly");
            // Handguard with vent slots.
            Box(t, "handguard", new Vector3(0f, 0.048f, 0.285f), new Vector3(0.050f, 0.052f, 0.150f), Vector3.zero, "poly");
            for (int i = 0; i < 3; i++)
            {
                Box(t, "ventL" + i, new Vector3(-0.0265f, 0.050f, 0.240f + i * 0.036f), new Vector3(0.004f, 0.016f, 0.022f), Vector3.zero, "poly");
                Box(t, "ventR" + i, new Vector3(0.0265f, 0.050f, 0.240f + i * 0.036f), new Vector3(0.004f, 0.016f, 0.022f), Vector3.zero, "poly");
            }
            Box(t, "topRail", new Vector3(0f, 0.091f, 0.110f), new Vector3(0.018f, 0.010f, 0.280f), Vector3.zero, "steel");
            // Barrel, shroud and muzzle brake.
            TubeZ(t, "shroud", new Vector3(0f, 0.058f, 0.375f), 0.020f, 0.060f, "poly");
            TubeZ(t, "barrel", new Vector3(0f, 0.058f, 0.425f), 0.011f, 0.070f, "steel");
            TubeZ(t, "muzzle", new Vector3(0f, 0.058f, 0.468f), 0.016f, 0.036f, "steel");
            Box(t, "muzzleSlot1", new Vector3(0f, 0.058f, 0.462f), new Vector3(0.034f, 0.005f, 0.007f), Vector3.zero, "steel");
            Box(t, "muzzleSlot2", new Vector3(0f, 0.058f, 0.476f), new Vector3(0.034f, 0.005f, 0.007f), Vector3.zero, "steel");
            // Sights.
            Box(t, "frontSightBase", new Vector3(0f, 0.100f, 0.345f), new Vector3(0.016f, 0.020f, 0.026f), Vector3.zero, "steel");
            Box(t, "frontSightPost", new Vector3(0f, 0.114f, 0.345f), new Vector3(0.005f, 0.014f, 0.006f), Vector3.zero, "steel");
            Tube(t, "rearSightDrum", new Vector3(0f, 0.100f, 0.010f), 0.018f, 0.026f, new Vector3(0f, 0f, 90f), "steel");
            Box(t, "rearSightBase", new Vector3(0f, 0.088f, 0.010f), new Vector3(0.026f, 0.012f, 0.030f), Vector3.zero, "steel");
            // Cocking handle (left side) and ejection port (right side).
            Box(t, "cockingHandle", new Vector3(-0.036f, 0.082f, 0.165f), new Vector3(0.024f, 0.016f, 0.030f), Vector3.zero, "steel");
            Box(t, "ejectionPort", new Vector3(0.0245f, 0.064f, 0.100f), new Vector3(0.004f, 0.024f, 0.052f), Vector3.zero, "poly");
            // Grip and trigger.
            Box(t, "grip", new Vector3(0f, -0.062f, -0.035f), new Vector3(0.034f, 0.115f, 0.048f), new Vector3(-14f, 0f, 0f), "poly");
            Box(t, "gripPanelL", new Vector3(-0.018f, -0.062f, -0.040f), new Vector3(0.004f, 0.082f, 0.034f), new Vector3(-14f, 0f, 0f), "poly");
            Box(t, "gripPanelR", new Vector3(0.018f, -0.062f, -0.040f), new Vector3(0.004f, 0.082f, 0.034f), new Vector3(-14f, 0f, 0f), "poly");
            TriggerGroup(t, 0.022f);
            // Curved magazine.
            m.mag = CurvedMag(t, new Vector3(0f, -0.006f, 0.115f), 10f);
            // Stock: tube, frame and butt pad.
            TubeZ(t, "stockTube", new Vector3(0f, 0.050f, -0.205f), 0.015f, 0.170f, "steel");
            Box(t, "stockFrame", new Vector3(0f, 0.014f, -0.262f), new Vector3(0.022f, 0.060f, 0.070f), new Vector3(14f, 0f, 0f), "poly");
            Box(t, "buttPad", new Vector3(0f, 0.010f, -0.298f), new Vector3(0.040f, 0.118f, 0.026f), Vector3.zero, "poly");

            m.muzzle = Node(t, "muzzleNode", new Vector3(0f, 0.058f, 0.490f));
            m.magWell = Node(t, "magWellNode", new Vector3(0f, -0.004f, 0.115f));
            m.bolt = Node(t, "boltNode", new Vector3(-0.045f, 0.082f, 0.150f));
            m.foregrip = Node(t, "foregripNode", new Vector3(0f, 0.022f, 0.285f));
        }

        // ------------------------------------------------------------ AR (M4 style)

        static void BuildAr(Transform t, WeaponModel m)
        {
            Box(t, "upperReceiver", new Vector3(0f, 0.060f, 0.050f), new Vector3(0.050f, 0.058f, 0.260f), Vector3.zero, "steel");
            Box(t, "lowerReceiver", new Vector3(0f, 0.014f, 0.010f), new Vector3(0.044f, 0.050f, 0.190f), Vector3.zero, "poly");
            Box(t, "magWell", new Vector3(0f, 0.000f, 0.075f), new Vector3(0.042f, 0.060f, 0.070f), new Vector3(4f, 0f, 0f), "steel");
            Box(t, "forwardAssist", new Vector3(0.028f, 0.072f, -0.020f), new Vector3(0.012f, 0.022f, 0.030f), Vector3.zero, "steel");
            Box(t, "ejectionPort", new Vector3(0.026f, 0.060f, 0.070f), new Vector3(0.005f, 0.028f, 0.070f), Vector3.zero, "poly");
            // Handguard: tube with top and side rails.
            TubeZ(t, "handguard", new Vector3(0f, 0.052f, 0.305f), 0.030f, 0.250f, "poly");
            Box(t, "topRail", new Vector3(0f, 0.086f, 0.240f), new Vector3(0.020f, 0.012f, 0.400f), Vector3.zero, "steel");
            for (int i = 0; i < 6; i++)
                Box(t, "railSlot" + i, new Vector3(0f, 0.093f, 0.080f + i * 0.062f), new Vector3(0.022f, 0.004f, 0.020f), Vector3.zero, "steel");
            Box(t, "sideRailL", new Vector3(-0.032f, 0.052f, 0.305f), new Vector3(0.008f, 0.014f, 0.220f), Vector3.zero, "steel");
            Box(t, "sideRailR", new Vector3(0.032f, 0.052f, 0.305f), new Vector3(0.008f, 0.014f, 0.220f), Vector3.zero, "steel");
            // Barrel, gas block and muzzle brake.
            TubeZ(t, "barrel", new Vector3(0f, 0.055f, 0.450f), 0.011f, 0.340f, "steel");
            Box(t, "gasBlock", new Vector3(0f, 0.072f, 0.420f), new Vector3(0.026f, 0.036f, 0.030f), Vector3.zero, "steel");
            TubeZ(t, "muzzle", new Vector3(0f, 0.055f, 0.640f), 0.016f, 0.055f, "steel");
            Box(t, "muzzleSlot1", new Vector3(0f, 0.055f, 0.630f), new Vector3(0.034f, 0.006f, 0.008f), Vector3.zero, "steel");
            Box(t, "muzzleSlot2", new Vector3(0f, 0.055f, 0.645f), new Vector3(0.034f, 0.006f, 0.008f), Vector3.zero, "steel");
            Box(t, "muzzleSlot3", new Vector3(0f, 0.055f, 0.660f), new Vector3(0.034f, 0.006f, 0.008f), Vector3.zero, "steel");
            // Flip-up sights.
            Box(t, "frontSightBase", new Vector3(0f, 0.100f, 0.400f), new Vector3(0.022f, 0.016f, 0.030f), Vector3.zero, "steel");
            Box(t, "frontSightPost", new Vector3(0f, 0.116f, 0.400f), new Vector3(0.005f, 0.022f, 0.008f), Vector3.zero, "steel");
            Box(t, "rearSightBase", new Vector3(0f, 0.100f, -0.040f), new Vector3(0.028f, 0.022f, 0.036f), Vector3.zero, "steel");
            Box(t, "rearSightAperture", new Vector3(0f, 0.112f, -0.040f), new Vector3(0.014f, 0.010f, 0.006f), Vector3.zero, "steel");
            // Charging handle and dust cover.
            Box(t, "chargingHandle", new Vector3(0f, 0.094f, -0.082f), new Vector3(0.048f, 0.012f, 0.026f), Vector3.zero, "steel");
            Box(t, "dustCover", new Vector3(0.028f, 0.052f, 0.070f), new Vector3(0.004f, 0.034f, 0.075f), Vector3.zero, "steel");
            // Grip and trigger.
            Box(t, "grip", new Vector3(0f, -0.062f, -0.042f), new Vector3(0.034f, 0.115f, 0.050f), new Vector3(-18f, 0f, 0f), "poly");
            Box(t, "gripPanelL", new Vector3(-0.018f, -0.062f, -0.048f), new Vector3(0.004f, 0.085f, 0.034f), new Vector3(-18f, 0f, 0f), "poly");
            Box(t, "gripPanelR", new Vector3(0.018f, -0.062f, -0.048f), new Vector3(0.004f, 0.085f, 0.034f), new Vector3(-18f, 0f, 0f), "poly");
            TriggerGroup(t, 0.020f);
            // Curved magazine.
            m.mag = CurvedMag(t, new Vector3(0f, -0.026f, 0.075f), 11f);
            // Adjustable stock on the buffer tube.
            TubeZ(t, "bufferTube", new Vector3(0f, 0.050f, -0.185f), 0.017f, 0.170f, "steel");
            Box(t, "stockBody", new Vector3(0f, 0.036f, -0.262f), new Vector3(0.040f, 0.085f, 0.150f), Vector3.zero, "poly");
            Box(t, "stockComb", new Vector3(0f, 0.080f, -0.250f), new Vector3(0.036f, 0.022f, 0.130f), Vector3.zero, "poly");
            Box(t, "buttPad", new Vector3(0f, 0.018f, -0.344f), new Vector3(0.044f, 0.120f, 0.022f), Vector3.zero, "poly");
            Box(t, "stockLever", new Vector3(0f, -0.006f, -0.200f), new Vector3(0.018f, 0.036f, 0.024f), new Vector3(16f, 0f, 0f), "steel");
            // Sling mount.
            Box(t, "slingMount", new Vector3(0f, -0.006f, 0.230f), new Vector3(0.012f, 0.018f, 0.020f), Vector3.zero, "steel");

            m.slide = Node(t, "slideNode", new Vector3(0f, 0.060f, 0.060f));
            m.muzzle = Node(t, "muzzleNode", new Vector3(0f, 0.055f, 0.672f));
            m.magWell = Node(t, "magWellNode", new Vector3(0f, 0.000f, 0.075f));
            m.bolt = Node(t, "boltNode", new Vector3(0.040f, 0.070f, 0.160f));
            m.foregrip = Node(t, "foregripNode", new Vector3(0f, 0.022f, 0.305f));
        }

        // ------------------------------------------------------------ shotgun (pump)

        static void BuildShotgun(Transform t, WeaponModel m)
        {
            Box(t, "receiver", new Vector3(0f, 0.052f, 0.000f), new Vector3(0.056f, 0.078f, 0.260f), Vector3.zero, "steel");
            Box(t, "receiverSideL", new Vector3(-0.029f, 0.052f, 0.000f), new Vector3(0.004f, 0.050f, 0.150f), Vector3.zero, "steel");
            Box(t, "ejectionPort", new Vector3(0.029f, 0.060f, 0.040f), new Vector3(0.004f, 0.030f, 0.070f), Vector3.zero, "poly");
            Box(t, "loadingPort", new Vector3(0f, 0.010f, 0.010f), new Vector3(0.036f, 0.006f, 0.090f), Vector3.zero, "steel");
            // Barrel and magazine tube.
            TubeZ(t, "barrel", new Vector3(0f, 0.080f, 0.360f), 0.016f, 0.560f, "steel");
            TubeZ(t, "magTube", new Vector3(0f, 0.044f, 0.330f), 0.014f, 0.450f, "steel");
            TubeZ(t, "barrelClamp", new Vector3(0f, 0.062f, 0.520f), 0.026f, 0.024f, "steel");
            Box(t, "beadSight", new Vector3(0f, 0.099f, 0.620f), new Vector3(0.012f, 0.012f, 0.012f), new Vector3(0f, 45f, 45f), "steel");
            // Pump grip with ribs.
            var pump = Node(t, "PumpGroup", new Vector3(0f, 0.044f, 0.290f));
            TubeZ(pump, "pumpBody", Vector3.zero, 0.028f, 0.170f, "wood");
            for (int i = 0; i < 5; i++)
                TubeZ(pump, "pumpRib" + i, new Vector3(0f, 0f, -0.064f + i * 0.032f), 0.031f, 0.010f, "wood");
            // Stock and wrist.
            Box(t, "wrist", new Vector3(0f, 0.034f, -0.130f), new Vector3(0.044f, 0.072f, 0.090f), new Vector3(-8f, 0f, 0f), "wood");
            Box(t, "buttStock", new Vector3(0f, 0.018f, -0.270f), new Vector3(0.048f, 0.100f, 0.220f), new Vector3(-5f, 0f, 0f), "wood");
            Box(t, "comb", new Vector3(0f, 0.066f, -0.255f), new Vector3(0.042f, 0.026f, 0.180f), new Vector3(-5f, 0f, 0f), "wood");
            Box(t, "buttPad", new Vector3(0f, 0.000f, -0.388f), new Vector3(0.052f, 0.130f, 0.022f), new Vector3(-5f, 0f, 0f), "poly");
            TriggerGroup(t, 0.010f, 0.026f);

            m.mag = pump;
            m.magWell = Node(t, "magWellNode", new Vector3(0f, 0.030f, 0.330f));
            m.muzzle = Node(t, "muzzleNode", new Vector3(0f, 0.080f, 0.646f));
            m.bolt = pump;
            m.foregrip = pump;
        }

        // ------------------------------------------------------------ sniper (bolt action)

        static void BuildSniper(Transform t, WeaponModel m)
        {
            TubeZ(t, "recTop", new Vector3(0f, 0.062f, 0.020f), 0.024f, 0.270f, "steel");
            Box(t, "recBottom", new Vector3(0f, 0.036f, 0.020f), new Vector3(0.042f, 0.040f, 0.250f), Vector3.zero, "steel");
            Box(t, "ejectionPort", new Vector3(0.022f, 0.070f, 0.030f), new Vector3(0.006f, 0.022f, 0.070f), Vector3.zero, "poly");
            // Barrel and muzzle brake.
            TubeZ(t, "barrel", new Vector3(0f, 0.058f, 0.500f), 0.014f, 0.680f, "steel");
            TubeZ(t, "muzzle", new Vector3(0f, 0.058f, 0.870f), 0.020f, 0.070f, "steel");
            Box(t, "muzzleSlot1", new Vector3(0f, 0.058f, 0.858f), new Vector3(0.042f, 0.007f, 0.010f), Vector3.zero, "steel");
            Box(t, "muzzleSlot2", new Vector3(0f, 0.058f, 0.876f), new Vector3(0.042f, 0.007f, 0.010f), Vector3.zero, "steel");
            // Bolt handle with knob.
            Tube(t, "boltHandle", new Vector3(0.044f, 0.074f, -0.020f), 0.008f, 0.060f, new Vector3(0f, 0f, 90f), "steel");
            Box(t, "boltKnob", new Vector3(0.076f, 0.074f, -0.020f), new Vector3(0.024f, 0.024f, 0.024f), new Vector3(0f, 45f, 45f), "steel");
            // Scope: tube, objective bell with glass, eyepiece, turret and rings.
            TubeZ(t, "scopeTube", new Vector3(0f, 0.140f, 0.030f), 0.020f, 0.290f, "steel");
            TubeZ(t, "scopeObjective", new Vector3(0f, 0.140f, 0.205f), 0.032f, 0.080f, "steel");
            TubeZ(t, "scopeLensFront", new Vector3(0f, 0.140f, 0.247f), 0.027f, 0.004f, "glass");
            TubeZ(t, "scopeEyepiece", new Vector3(0f, 0.140f, -0.140f), 0.027f, 0.060f, "steel");
            TubeZ(t, "scopeLensBack", new Vector3(0f, 0.140f, -0.172f), 0.023f, 0.004f, "glass");
            Tube(t, "scopeTurretTop", new Vector3(0f, 0.176f, 0.060f), 0.012f, 0.030f, Vector3.zero, "steel");
            Tube(t, "scopeTurretSide", new Vector3(0.032f, 0.140f, 0.060f), 0.011f, 0.026f, new Vector3(0f, 0f, 90f), "steel");
            Box(t, "scopeRingF", new Vector3(0f, 0.105f, 0.120f), new Vector3(0.030f, 0.054f, 0.022f), Vector3.zero, "steel");
            Box(t, "scopeRingR", new Vector3(0f, 0.105f, -0.050f), new Vector3(0.030f, 0.054f, 0.022f), Vector3.zero, "steel");
            // Detachable box magazine.
            var mag = Node(t, "MagGroup", new Vector3(0f, -0.030f, 0.075f));
            Box(mag, "magBody", new Vector3(0f, 0.030f, 0f), new Vector3(0.036f, 0.085f, 0.078f), Vector3.zero, "steel");
            Box(mag, "magBase", new Vector3(0f, -0.016f, 0f), new Vector3(0.040f, 0.010f, 0.084f), Vector3.zero, "poly");
            // Stock: body, cheek rest and butt pad; pistol grip and trigger.
            Box(t, "stockBody", new Vector3(0f, 0.022f, -0.270f), new Vector3(0.050f, 0.088f, 0.320f), new Vector3(-4f, 0f, 0f), "wood");
            Box(t, "cheekRest", new Vector3(0f, 0.078f, -0.290f), new Vector3(0.048f, 0.040f, 0.180f), new Vector3(-4f, 0f, 0f), "wood");
            Box(t, "buttPad", new Vector3(0f, 0.000f, -0.448f), new Vector3(0.054f, 0.140f, 0.026f), new Vector3(-4f, 0f, 0f), "poly");
            Box(t, "grip", new Vector3(0f, -0.052f, -0.085f), new Vector3(0.036f, 0.105f, 0.050f), new Vector3(-16f, 0f, 0f), "poly");
            Box(t, "gripPanelL", new Vector3(-0.019f, -0.052f, -0.090f), new Vector3(0.004f, 0.078f, 0.034f), new Vector3(-16f, 0f, 0f), "poly");
            Box(t, "gripPanelR", new Vector3(0.019f, -0.052f, -0.090f), new Vector3(0.004f, 0.078f, 0.034f), new Vector3(-16f, 0f, 0f), "poly");
            TriggerGroup(t, 0.012f);
            Box(t, "slingSwivel", new Vector3(0f, -0.030f, -0.260f), new Vector3(0.014f, 0.020f, 0.020f), Vector3.zero, "steel");

            m.mag = mag;
            m.magWell = Node(t, "magWellNode", new Vector3(0f, -0.004f, 0.075f));
            m.muzzle = Node(t, "muzzleNode", new Vector3(0f, 0.058f, 0.912f));
            m.bolt = Node(t, "boltNode", new Vector3(0.056f, 0.074f, -0.020f));
            m.foregrip = Node(t, "foregripNode", new Vector3(0f, 0.020f, 0.200f));
        }
    }
}
