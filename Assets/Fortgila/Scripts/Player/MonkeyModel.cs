// Gorilla (Gorilla Tag style) avatar: monkey head with face, rounded torso,
// two long arms with hands, NO legs. Built as combined procedurally generated
// meshes (body+head, one arm mesh shared by both arms) so every remote player
// costs only 3 renderers on Quest. Also builds the first-person hand model.
using System.Collections.Generic;
using UnityEngine;

namespace Fortgila
{
    public class MonkeyModel : MonoBehaviour
    {
        public const int SubFur = 0, SubSkin = 1, SubDark = 2, SubWhite = 3, SubEye = 4, SubCount = 5;
        public Transform armL, armR;
        public float armLength = 0.54f;
        public Vector3 shoulderL = new Vector3(-0.275f, 0.78f, 0f);
        public Vector3 shoulderR = new Vector3(0.275f, 0.78f, 0f);
        public bool idle;
        public bool hasArmTargets;

        Vector3 targetL, targetR, smL, smR;
        bool smInitL, smInitR;
        float idleT, bodyBaseY;
        Transform bodyMesh;
        Vector3 bodyRestPos;

        // ------------------------------------------------------------ public

        public static MonkeyModel Create(Transform parent, string name, Color furTint, bool detailed, float scale = 1f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localScale = Vector3.one * scale;
            var m = go.AddComponent<MonkeyModel>();

            var fur = new Material(TexGen.Get("fur")) { name = "Fur_" + name };
            fur.SetColor("_BaseColor", furTint);
            var skin = new Material(TexGen.Get("skin")) { name = "Skin_" + name };
            skin.SetColor("_BaseColor", Color.Lerp(new Color(0.82f, 0.70f, 0.58f), furTint, 0.35f));
            var mats = new[]
            {
                fur,
                skin,
                TexGen.Get("dark"),
                TexGen.Get("eyeWhite"),
                TexGen.Get("eye"),
            };

            int q = detailed ? 2 : 1; // resolution multiplier
            var body = new MeshLists();
            AddBody(body, q);
            var bodyGo = Attach(go.transform, "Body", body, mats);
            bodyGo.localPosition = Vector3.zero;
            m.bodyMesh = bodyGo;
            m.bodyRestPos = bodyGo.localPosition;

            var arm = new MeshLists();
            AddArm(arm, q);
            var armGoL = Attach(go.transform, "ArmL", arm, mats);
            var armGoR = Attach(go.transform, "ArmR", arm, mats);
            m.armL = armGoL; m.armR = armGoR;
            armGoL.localPosition = m.shoulderL; armGoR.localPosition = m.shoulderR;
            armGoL.localRotation = Quaternion.Euler(-4f, 0f, -14f);
            armGoR.localRotation = Quaternion.Euler(-4f, 0f, 14f);
            return m;
        }

        // First-person hand + forearm, parented to the controller anchor. The
        // hand points along +Z (controller forward); the forearm runs back (-Z).
        public static GameObject BuildHand(Transform anchor, bool left, Color furTint)
        {
            var fur = new Material(TexGen.Get("fur")) { name = left ? "FurHandL" : "FurHandR" };
            fur.SetColor("_BaseColor", furTint);
            var mats = new[] { fur, TexGen.Get("skin"), TexGen.Get("dark"), TexGen.Get("eyeWhite"), TexGen.Get("eye") };
            var ml = new MeshLists();
            float sx = left ? -1f : 1f; // thumb side mirror
            Ellip(ml, SubFur, new Vector3(0f, -0.008f, 0.045f), new Vector3(0.046f, 0.034f, 0.055f), null, 8, 10);
            Ellip(ml, SubSkin, new Vector3(0f, -0.026f, 0.052f), new Vector3(0.036f, 0.018f, 0.040f), null, 7, 9);
            for (int i = 0; i < 4; i++)
            {
                float fx = (-0.034f + i * 0.0225f);
                float len = i == 0 || i == 3 ? 0.034f : 0.039f;
                Ellip(ml, SubSkin, new Vector3(fx, -0.018f, 0.098f + len * 0.3f), new Vector3(0.0125f, 0.015f, len), Quaternion.Euler(14f, 0f, 0f), 6, 8);
            }
            Ellip(ml, SubSkin, new Vector3(sx * 0.052f, -0.022f, 0.050f), new Vector3(0.016f, 0.016f, 0.034f), Quaternion.Euler(8f, sx * -32f, 0f), 6, 8);
            // Wrist and forearm (fur).
            Ellip(ml, SubFur, new Vector3(0f, -0.012f, -0.035f), new Vector3(0.036f, 0.034f, 0.075f), null, 7, 9);
            Ellip(ml, SubFur, new Vector3(0f, -0.026f, -0.155f), new Vector3(0.046f, 0.042f, 0.125f), Quaternion.Euler(4f, 0f, 0f), 7, 9);
            return Attach(anchor, left ? "MonkeyHandL" : "MonkeyHandR", ml, mats).gameObject;
        }

        // Give the arms world-space hand targets (remote players from snapshots).
        public void SetArmTargets(Vector3 leftWorld, Vector3 rightWorld)
        {
            targetL = leftWorld; targetR = rightWorld;
            hasArmTargets = true;
            if (!smInitL) { smL = leftWorld; smInitL = true; }
            if (!smInitR) { smR = rightWorld; smInitR = true; }
        }

        public void ClearArmTargets() { hasArmTargets = false; }

        // Default hanging / walking arm pose (used for bots and the lobby).
        public void DefaultArms(float swing, float lean)
        {
            if (armL == null || armR == null) return;
            hasArmTargets = false;
            armL.localRotation = Quaternion.Euler(-4f - swing, 0f, -14f + lean);
            armR.localRotation = Quaternion.Euler(-4f + swing, 0f, 14f - lean);
            armL.localScale = Vector3.one; armR.localScale = Vector3.one;
            if (bodyMesh != null) bodyMesh.localPosition = bodyRestPos + new Vector3(0f, Mathf.Abs(swing) * 0.004f, 0f);
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (idle)
            {
                idleT += dt;
                if (armL != null)
                {
                    armL.localRotation = Quaternion.Euler(-5f + Mathf.Sin(idleT * 1.3f) * 4f, 0f, -15f + Mathf.Sin(idleT * 0.9f) * 2.5f);
                    armR.localRotation = Quaternion.Euler(-5f - Mathf.Sin(idleT * 1.3f) * 4f, 0f, 15f - Mathf.Sin(idleT * 0.9f) * 2.5f);
                }
                if (bodyMesh != null)
                {
                    bodyMesh.localPosition = bodyRestPos + new Vector3(0f, Mathf.Sin(idleT * 1.7f) * 0.010f, 0f);
                    bodyMesh.localRotation = Quaternion.Euler(Mathf.Sin(idleT * 0.8f) * 1.4f, Mathf.Sin(idleT * 0.55f) * 5f, 0f);
                }
                transform.localRotation = Quaternion.Euler(0f, Mathf.Sin(idleT * 0.4f) * 2.5f, 0f);
                return;
            }
            if (!hasArmTargets || armL == null || armR == null) return;
            float k = 1f - Mathf.Exp(-16f * dt);
            smL = Vector3.Lerp(smL, targetL, k);
            smR = Vector3.Lerp(smR, targetR, k);
            AimArm(armL, shoulderL, smL, k);
            AimArm(armR, shoulderR, smR, k);
        }

        void AimArm(Transform arm, Vector3 shoulderLocal, Vector3 worldTarget, float k)
        {
            Vector3 local = transform.InverseTransformPoint(worldTarget);
            Vector3 d = local - shoulderLocal;
            float dist = d.magnitude;
            if (dist < 0.04f) return;
            Quaternion want = Quaternion.FromToRotation(Vector3.down, d / dist);
            arm.localRotation = Quaternion.Slerp(arm.localRotation, want, k);
            float stretch = Mathf.Clamp(dist / armLength, 0.72f, 1.30f);
            arm.localScale = Vector3.Lerp(arm.localScale, new Vector3(1f, stretch, 1f), k);
        }

        // ------------------------------------------------------------ mesh parts

        static void AddBody(MeshLists m, int q)
        {
            int R = 8 * q, S = 10 * q;
            // Torso: hips, belly, chest, shoulders (rounded, no legs).
            Ellip(m, SubFur, new Vector3(0f, 0.30f, 0f), new Vector3(0.185f, 0.16f, 0.165f), null, R, S);
            Ellip(m, SubFur, new Vector3(0f, 0.49f, 0.005f), new Vector3(0.235f, 0.27f, 0.205f), null, R, S);
            Ellip(m, SubFur, new Vector3(0f, 0.68f, -0.005f), new Vector3(0.25f, 0.20f, 0.20f), null, R, S);
            Ellip(m, SubFur, new Vector3(0f, 0.78f, 0f), new Vector3(0.29f, 0.125f, 0.175f), null, R, S);
            // Lighter chest / belly patch.
            Ellip(m, SubSkin, new Vector3(0f, 0.50f, 0.165f), new Vector3(0.155f, 0.205f, 0.06f), null, R, S);
            // Neck.
            Ellip(m, SubFur, new Vector3(0f, 0.86f, 0.01f), new Vector3(0.105f, 0.085f, 0.10f), null, 6 * q, 8 * q);

            // Head.
            Ellip(m, SubFur, new Vector3(0f, 1.00f, 0.00f), new Vector3(0.205f, 0.19f, 0.195f), null, R + 2 * q, S + 2 * q);
            Ellip(m, SubFur, new Vector3(0f, 1.065f, 0.13f), new Vector3(0.165f, 0.048f, 0.075f), null, 6 * q, 9 * q);       // brow ridge
            Ellip(m, SubFur, new Vector3(-0.16f, 0.94f, 0.055f), new Vector3(0.075f, 0.075f, 0.07f), null, 6 * q, 8 * q);  // cheek tufts
            Ellip(m, SubFur, new Vector3(0.16f, 0.94f, 0.055f), new Vector3(0.075f, 0.075f, 0.07f), null, 6 * q, 8 * q);
            Ellip(m, SubFur, new Vector3(0f, 1.165f, 0.0f), new Vector3(0.095f, 0.07f, 0.085f), null, 6 * q, 8 * q);        // top tuft
            Ellip(m, SubFur, new Vector3(-0.055f, 1.15f, 0.02f), new Vector3(0.055f, 0.05f, 0.055f), null, 5 * q, 7 * q);
            Ellip(m, SubFur, new Vector3(0.055f, 1.15f, 0.02f), new Vector3(0.055f, 0.05f, 0.055f), null, 5 * q, 7 * q);
            // Face mask and muzzle.
            Ellip(m, SubSkin, new Vector3(0f, 0.955f, 0.13f), new Vector3(0.135f, 0.118f, 0.085f), null, R, S);
            Ellip(m, SubSkin, new Vector3(0f, 0.922f, 0.185f), new Vector3(0.098f, 0.072f, 0.068f), null, R, S);
            // Nostrils and mouth, on the front of the muzzle.
            Ellip(m, SubDark, new Vector3(-0.028f, 0.945f, 0.256f), new Vector3(0.013f, 0.011f, 0.010f), null, 5, 6);
            Ellip(m, SubDark, new Vector3(0.028f, 0.945f, 0.256f), new Vector3(0.013f, 0.011f, 0.010f), null, 5, 6);
            Ellip(m, SubDark, new Vector3(0f, 0.886f, 0.246f), new Vector3(0.062f, 0.010f, 0.014f), null, 5, 8);
            // Eyes: white with dark pupils, in front of the face mask.
            Ellip(m, SubWhite, new Vector3(-0.062f, 1.015f, 0.192f), new Vector3(0.036f, 0.038f, 0.030f), null, 6 * q, 8 * q);
            Ellip(m, SubWhite, new Vector3(0.062f, 1.015f, 0.192f), new Vector3(0.036f, 0.038f, 0.030f), null, 6 * q, 8 * q);
            Ellip(m, SubEye, new Vector3(-0.062f, 1.012f, 0.216f), new Vector3(0.019f, 0.021f, 0.013f), null, 5 * q, 7 * q);
            Ellip(m, SubEye, new Vector3(0.062f, 1.012f, 0.216f), new Vector3(0.019f, 0.021f, 0.013f), null, 5 * q, 7 * q);
            // Ears.
            Ellip(m, SubSkin, new Vector3(-0.207f, 1.00f, 0.0f), new Vector3(0.036f, 0.078f, 0.062f), null, 6 * q, 8 * q);
            Ellip(m, SubSkin, new Vector3(0.207f, 1.00f, 0.0f), new Vector3(0.036f, 0.078f, 0.062f), null, 6 * q, 8 * q);
        }

        static void AddArm(MeshLists m, int q)
        {
            int R = 7 * q, S = 9 * q;
            // Arm hangs down -Y from the shoulder pivot; length about 0.54 m.
            Ellip(m, SubFur, new Vector3(0f, 0.0f, 0f), new Vector3(0.105f, 0.10f, 0.10f), null, R, S);
            Ellip(m, SubFur, new Vector3(0f, -0.12f, 0f), new Vector3(0.086f, 0.15f, 0.086f), null, R, S);
            Ellip(m, SubFur, new Vector3(0f, -0.26f, 0f), new Vector3(0.078f, 0.085f, 0.078f), null, R, S);
            Ellip(m, SubFur, new Vector3(0f, -0.365f, 0f), new Vector3(0.075f, 0.125f, 0.075f), null, R, S);
            Ellip(m, SubFur, new Vector3(0f, -0.475f, 0f), new Vector3(0.062f, 0.045f, 0.062f), null, 6 * q, 8 * q);
            // Hand: palm, pad, four fingers and a thumb.
            Ellip(m, SubFur, new Vector3(0f, -0.515f, 0.005f), new Vector3(0.066f, 0.062f, 0.048f), null, R, S);
            Ellip(m, SubSkin, new Vector3(0f, -0.518f, 0.032f), new Vector3(0.045f, 0.045f, 0.025f), null, 6 * q, 8 * q);
            for (int i = 0; i < 4; i++)
            {
                float fx = -0.045f + i * 0.030f;
                float len = i == 0 || i == 3 ? 0.040f : 0.046f;
                Ellip(m, SubSkin, new Vector3(fx, -0.575f - (len - 0.04f) * 0.4f, 0.012f), new Vector3(0.0165f, len, 0.018f), Quaternion.Euler(-12f, 0f, 0f), 5 * q, 7 * q);
            }
            Ellip(m, SubSkin, new Vector3(0.065f, -0.505f, 0.030f), new Vector3(0.018f, 0.036f, 0.018f), Quaternion.Euler(-10f, 0f, -34f), 5 * q, 7 * q);
        }

        // ------------------------------------------------------------ mesh utils

        class MeshLists
        {
            public readonly List<Vector3>[] v = new List<Vector3>[SubCount];
            public readonly List<Vector3>[] n = new List<Vector3>[SubCount];
            public readonly List<Vector2>[] uv = new List<Vector2>[SubCount];
            public readonly List<int>[] tri = new List<int>[SubCount];
            public MeshLists()
            {
                for (int i = 0; i < SubCount; i++)
                {
                    v[i] = new List<Vector3>(); n[i] = new List<Vector3>();
                    uv[i] = new List<Vector2>(); tri[i] = new List<int>();
                }
            }
        }

        static void Ellip(MeshLists m, int sub, Vector3 c, Vector3 r, Quaternion? rot, int rings, int segs)
        {
            Quaternion q = rot ?? Quaternion.identity;
            var v = m.v[sub]; var n = m.n[sub]; var uv = m.uv[sub]; var t = m.tri[sub];
            int baseIdx = v.Count;
            for (int i = 0; i <= rings; i++)
            {
                float phi = Mathf.PI * i / rings;
                float y = Mathf.Cos(phi), rad = Mathf.Sin(phi);
                for (int j = 0; j <= segs; j++)
                {
                    float th = Mathf.PI * 2f * j / segs;
                    Vector3 d = new Vector3(Mathf.Cos(th) * rad, y, Mathf.Sin(th) * rad);
                    v.Add(c + q * Vector3.Scale(d, r));
                    n.Add(q * new Vector3(d.x / r.x, d.y / r.y, d.z / r.z).normalized);
                    uv.Add(new Vector2(j / (float)segs * 2f, i / (float)rings * 2f));
                }
            }
            for (int i = 0; i < rings; i++)
            {
                for (int j = 0; j < segs; j++)
                {
                    int a = baseIdx + i * (segs + 1) + j, b = a + segs + 1, c2 = b + 1, d2 = a + 1;
                    t.Add(a); t.Add(d2); t.Add(c2);
                    t.Add(a); t.Add(c2); t.Add(b);
                }
            }
        }

        static Transform Attach(Transform parent, string name, MeshLists m, Material[] mats)
        {
            int total = 0;
            for (int s = 0; s < SubCount; s++) total += m.v[s].Count;
            var verts = new List<Vector3>(total);
            var normals = new List<Vector3>(total);
            var uvs = new List<Vector2>(total);
            var tris = new int[SubCount][];
            for (int s = 0; s < SubCount; s++)
            {
                int off = verts.Count;
                verts.AddRange(m.v[s]); normals.AddRange(m.n[s]); uvs.AddRange(m.uv[s]);
                var src = m.tri[s];
                var dst = new int[src.Count];
                for (int i = 0; i < dst.Length; i++) dst[i] = src[i] + off;
                tris[s] = dst;
            }
            var mesh = new Mesh { name = name };
            if (total > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = SubCount;
            for (int s = 0; s < SubCount; s++) mesh.SetTriangles(tris[s], s);
            mesh.RecalculateBounds();

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = mats;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            mr.receiveShadows = true;
            return go.transform;
        }
    }
}
