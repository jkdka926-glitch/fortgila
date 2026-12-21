// Articulated gorilla player model (Gorilla Tag style):
//  - static body + head mesh (monkey face, rounded torso, no legs)
//  - two skinned, articulated arms with shoulder, upper arm, elbow, forearm,
//    wrist, hand and 4 fingers (3 joints each) plus a 2-joint thumb
//  - 2-bone IK gives natural elbow bends (remote players and first person)
//  - finger bones are driven by controller input (trigger, grip, buttons)
//  - first-person mode builds the body without the head; the arms follow the
//    tracked head and controller poses every frame
using System.Collections.Generic;
using UnityEngine;

namespace Fortgila
{
    // One arm: bones + skinned mesh + finger joints + IK.
    public class MonkeyArm
    {
        public const float L1 = 0.26f, L2 = 0.24f;
        public const float ArmLength = L1 + L2;
        public const int BoneCount = 17;
        public Transform root, upper, fore, hand;
        public Transform[] fingerJ = new Transform[12];   // 4 fingers x 3 joints
        public Transform[] thumbJ = new Transform[2];
        public SkinnedMeshRenderer smr;
        public bool left;
        public float side;                                 // thumb side: +1 left hand, -1 right hand
        public float[] target = new float[5];              // index, middle, ring, little, thumb
        public float[] cur = new float[5];

        static readonly float[] FingerLen = { 0.034f, 0.038f, 0.035f, 0.028f };   // proximal
        static readonly float[] FingerLen2 = { 0.028f, 0.031f, 0.029f, 0.023f };  // middle
        static readonly float[] FingerLen3 = { 0.023f, 0.024f, 0.022f, 0.020f };  // distal
        static readonly float[] FingerRad = { 0.0115f, 0.0122f, 0.0114f, 0.0102f };
        static readonly float[] CurlAngle = { 72f, 88f, 58f };
        static readonly float[] CurlThumb = { 42f, 55f };
        static readonly float[] RestCurl = { 10f, 14f, 8f };
        public static readonly Quaternion QHandRest = Quaternion.Euler(90f, 0f, 0f);

        public void SetCurl(float index, float middle, float ring, float little, float thumb)
        {
            target[0] = Mathf.Clamp01(index); target[1] = Mathf.Clamp01(middle);
            target[2] = Mathf.Clamp01(ring); target[3] = Mathf.Clamp01(little);
            target[4] = Mathf.Clamp01(thumb);
        }

        public void UpdateFingers(float dt, float smooth = 14f)
        {
            float k = 1f - Mathf.Exp(-smooth * Mathf.Max(0f, dt));
            for (int f = 0; f < 4; f++)
            {
                cur[f] = Mathf.Lerp(cur[f], target[f], k);
                float c = cur[f];
                for (int j = 0; j < 3; j++)
                {
                    var t = fingerJ[f * 3 + j];
                    if (t == null) continue;
                    t.localRotation = restRot[f * 3 + j] * Quaternion.Euler(c * CurlAngle[j], 0f, 0f);
                }
            }
            cur[4] = Mathf.Lerp(cur[4], target[4], k);
            float tc = cur[4];
            if (thumbJ[0] != null) thumbJ[0].localRotation = restRot[12] * Quaternion.Euler(tc * CurlThumb[0], side * tc * 14f, 0f);
            if (thumbJ[1] != null) thumbJ[1].localRotation = restRot[13] * Quaternion.Euler(tc * CurlThumb[1], 0f, 0f);
        }

        // Analytic two-bone IK: shoulder -> elbow -> wrist. A null hand rotation
        // keeps the wrist aligned with the forearm.
        public void Solve(Vector3 shoulderWorld, Vector3 wristTarget, Quaternion? handWorldRot, Vector3 poleWorld)
        {
            root.position = shoulderWorld;
            root.rotation = Quaternion.identity;
            Vector3 d = wristTarget - shoulderWorld;
            float raw = d.magnitude;
            if (raw < 0.02f) d = Vector3.down * 0.02f;
            float dist = Mathf.Min(d.magnitude, L1 + L2 - 0.006f);
            Vector3 dir = d.normalized;
            float cosA = Mathf.Clamp((L1 * L1 + dist * dist - L2 * L2) / (2f * L1 * dist), -1f, 1f);
            float sinA = Mathf.Sqrt(Mathf.Max(0f, 1f - cosA * cosA));
            Vector3 pole = poleWorld - dir * Vector3.Dot(poleWorld, dir);
            if (pole.sqrMagnitude < 1e-5f)
            {
                pole = Vector3.Cross(dir, Vector3.right);
                if (pole.sqrMagnitude < 1e-5f) pole = Vector3.Cross(dir, Vector3.up);
            }
            pole.Normalize();
            Vector3 elbow = shoulderWorld + dir * (L1 * cosA) + pole * (L1 * sinA);
            Vector3 wrist = shoulderWorld + dir * dist;
            upper.rotation = Quaternion.FromToRotation(Vector3.down, (elbow - shoulderWorld).normalized);
            fore.rotation = Quaternion.FromToRotation(Vector3.down, (wrist - elbow).normalized);
            hand.rotation = handWorldRot ?? (fore.rotation * QHandRest);
        }

        // Default hanging / walking pose (local bone rotations, no IK).
        public void DefaultPose(float swingDeg, float leanDeg)
        {
            root.localRotation = Quaternion.identity;
            float z = (left ? -1f : 1f) * 14f + leanDeg;
            upper.localRotation = Quaternion.Euler(-swingDeg, 0f, z);
            fore.localRotation = Quaternion.Euler(-10f, 0f, 0f);
            hand.localRotation = QHandRest;
            SetCurl(0.22f, 0.24f, 0.24f, 0.24f, 0.2f);
        }

        // ------------------------------------------------------------ build

        struct BoneDef
        {
            public int parent;
            public Vector3 localPos;
            public Quaternion localRot;
        }

        public static MonkeyArm Build(Transform anchorParent, bool left, bool detailed, Material fur, Material skin)
        {
            int q = detailed ? 2 : 1;
            float side = left ? 1f : -1f;
            var arm = new MonkeyArm { left = left, side = side };
            for (int i = 0; i < 5; i++) arm.cur[i] = arm.target[i] = 0.22f;

            // ---- bone rest definition (arm-root space) ----
            var defs = new BoneDef[BoneCount];
            defs[0] = new BoneDef { parent = -1, localPos = Vector3.zero, localRot = Quaternion.identity };              // upper arm
            defs[1] = new BoneDef { parent = 0, localPos = new Vector3(0f, -L1, 0f), localRot = Quaternion.identity };    // forearm
            defs[2] = new BoneDef { parent = 1, localPos = new Vector3(0f, -L2, 0f), localRot = QHandRest };             // hand
            float[] kx = { side * 0.032f, side * 0.011f, side * -0.011f, side * -0.032f };
            float[] kz = { 0.091f, 0.097f, 0.093f, 0.085f };
            float[] yaw = { side * -4f, side * -1.5f, side * 1.5f, side * 4f };
            for (int f = 0; f < 4; f++)
            {
                int b = 3 + f * 3;
                defs[b] = new BoneDef { parent = 2, localPos = new Vector3(kx[f], 0f, kz[f]), localRot = Quaternion.Euler(RestCurl[0], yaw[f], 0f) };
                defs[b + 1] = new BoneDef { parent = b, localPos = new Vector3(0f, 0f, FingerLen[f]), localRot = Quaternion.Euler(RestCurl[1], 0f, 0f) };
                defs[b + 2] = new BoneDef { parent = b + 1, localPos = new Vector3(0f, 0f, FingerLen2[f]), localRot = Quaternion.Euler(RestCurl[2], 0f, 0f) };
                arm.restRot[f * 3] = defs[b].localRot;
                arm.restRot[f * 3 + 1] = defs[b + 1].localRot;
                arm.restRot[f * 3 + 2] = defs[b + 2].localRot;
            }
            defs[15] = new BoneDef { parent = 2, localPos = new Vector3(side * 0.047f, -0.010f, 0.032f), localRot = Quaternion.Euler(18f, side * 52f, side * -28f) };
            defs[16] = new BoneDef { parent = 15, localPos = new Vector3(0f, 0f, 0.034f), localRot = Quaternion.Euler(12f, 0f, 0f) };
            arm.restRot[12] = defs[15].localRot;
            arm.restRot[13] = defs[16].localRot;

            var restPos = new Vector3[BoneCount];
            var restRot = new Quaternion[BoneCount];
            for (int i = 0; i < BoneCount; i++)
            {
                if (defs[i].parent < 0) { restPos[i] = defs[i].localPos; restRot[i] = defs[i].localRot; }
                else
                {
                    int p = defs[i].parent;
                    restPos[i] = restPos[p] + restRot[p] * defs[i].localPos;
                    restRot[i] = restRot[p] * defs[i].localRot;
                }
            }

            // ---- skinned mesh geometry (arm-root rest space) ----
            const int SubFur = 0, SubSkin = 1, SubCount = 2;
            var verts = new List<Vector3>(); var norms = new List<Vector3>(); var uvs = new List<Vector2>();
            var boneOf = new List<int>();
            var tris = new List<int>[SubCount];
            for (int i = 0; i < SubCount; i++) tris[i] = new List<int>();

            System.Action<int, int, Vector3, Vector3, Quaternion?, int, int> part = (bone, sub, lc, radii, lrot, rings, segs) =>
            {
                Quaternion qr = lrot ?? Quaternion.identity;
                int baseIdx = verts.Count;
                for (int i = 0; i <= rings; i++)
                {
                    float phi = Mathf.PI * i / rings;
                    float y = Mathf.Cos(phi), rad = Mathf.Sin(phi);
                    for (int j = 0; j <= segs; j++)
                    {
                        float th = Mathf.PI * 2f * j / segs;
                        Vector3 d = new Vector3(Mathf.Cos(th) * rad, y, Mathf.Sin(th) * rad);
                        Vector3 lp = lc + qr * Vector3.Scale(d, radii);
                        verts.Add(restPos[bone] + restRot[bone] * lp);
                        Vector3 ln = new Vector3(d.x / radii.x, d.y / radii.y, d.z / radii.z).normalized;
                        norms.Add(restRot[bone] * (qr * ln));
                        uvs.Add(new Vector2(j / (float)segs * 2f, i / (float)rings * 2f));
                        boneOf.Add(bone);
                    }
                }
                for (int i = 0; i < rings; i++)
                    for (int j = 0; j < segs; j++)
                    {
                        int a = baseIdx + i * (segs + 1) + j, b = a + segs + 1, c = b + 1, d2 = a + 1;
                        tris[sub].Add(a); tris[sub].Add(d2); tris[sub].Add(c);
                        tris[sub].Add(a); tris[sub].Add(c); tris[sub].Add(b);
                    }
            };

            int R = 7 * q, S = 9 * q;
            // Upper arm (bone 0) and shoulder ball.
            part(0, SubFur, new Vector3(0f, 0f, 0f), new Vector3(0.098f, 0.094f, 0.094f), null, R, S);
            part(0, SubFur, new Vector3(0f, -0.13f, 0f), new Vector3(0.08f, 0.152f, 0.08f), null, R, S);
            // Elbow ball + forearm (bone 1).
            part(1, SubFur, new Vector3(0f, 0f, 0f), new Vector3(0.076f, 0.076f, 0.076f), null, R, S);
            part(1, SubFur, new Vector3(0f, -0.115f, 0f), new Vector3(0.073f, 0.122f, 0.073f), null, R, S);
            // Wrist, palm, back of hand, palm pad (bone 2, fingers point +Z, palm -Y).
            part(2, SubFur, new Vector3(0f, 0f, 0.004f), new Vector3(0.045f, 0.04f, 0.046f), null, 6 * q, 8 * q);
            part(2, SubFur, new Vector3(0f, -0.002f, 0.052f), new Vector3(0.053f, 0.026f, 0.056f), null, R, S);
            part(2, SubFur, new Vector3(0f, 0.008f, 0.05f), new Vector3(0.05f, 0.022f, 0.05f), null, 6 * q, 8 * q);
            part(2, SubSkin, new Vector3(0f, -0.02f, 0.052f), new Vector3(0.041f, 0.012f, 0.045f), null, 6 * q, 8 * q);
            // Four fingers, 3 phalanges each with rounded joints.
            for (int f = 0; f < 4; f++)
            {
                int b = 3 + f * 3;
                float r = FingerRad[f];
                part(b, SubSkin, Vector3.zero, new Vector3(r * 1.22f, r * 1.1f, r * 1.22f), null, 5 * q, 6 * q);
                part(b, SubSkin, new Vector3(0f, 0f, FingerLen[f] * 0.5f), new Vector3(r, r * 0.94f, FingerLen[f] * 0.58f), null, 5 * q, 6 * q);
                part(b + 1, SubSkin, Vector3.zero, new Vector3(r * 1.06f, r * 0.98f, r * 1.06f), null, 5 * q, 6 * q);
                part(b + 1, SubSkin, new Vector3(0f, 0f, FingerLen2[f] * 0.48f), new Vector3(r * 0.92f, r * 0.86f, FingerLen2[f] * 0.56f), null, 5 * q, 6 * q);
                part(b + 2, SubSkin, Vector3.zero, new Vector3(r * 0.95f, r * 0.88f, r * 0.95f), null, 5 * q, 6 * q);
                part(b + 2, SubSkin, new Vector3(0f, 0f, FingerLen3[f] * 0.44f), new Vector3(r * 0.82f, r * 0.78f, FingerLen3[f] * 0.60f), null, 5 * q, 6 * q);
            }
            // Thumb (2 segments).
            part(15, SubSkin, Vector3.zero, new Vector3(0.0155f, 0.0135f, 0.0155f), null, 5 * q, 6 * q);
            part(15, SubSkin, new Vector3(0f, 0f, 0.017f), new Vector3(0.013f, 0.0115f, 0.021f), null, 5 * q, 6 * q);
            part(16, SubSkin, Vector3.zero, new Vector3(0.0125f, 0.011f, 0.0125f), null, 5 * q, 6 * q);
            part(16, SubSkin, new Vector3(0f, 0f, 0.013f), new Vector3(0.0115f, 0.010f, 0.017f), null, 5 * q, 6 * q);

            var mesh = new Mesh { name = (left ? "MonkeyArmL_" : "MonkeyArmR_") + (detailed ? "hi" : "lo") };
            if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            var weights = new BoneWeight[verts.Count];
            for (int i = 0; i < weights.Length; i++) weights[i] = new BoneWeight { boneIndex0 = boneOf[i], weight0 = 1f };
            mesh.boneWeights = weights;
            var bindposes = new Matrix4x4[BoneCount];
            for (int i = 0; i < BoneCount; i++) bindposes[i] = Matrix4x4.TRS(restPos[i], restRot[i], Vector3.one).inverse;
            mesh.bindposes = bindposes;
            mesh.subMeshCount = SubCount;
            mesh.SetTriangles(tris[0], SubFur);
            mesh.SetTriangles(tris[1], SubSkin);
            mesh.RecalculateBounds();

            // ---- transforms ----
            var rootGo = new GameObject(left ? "ArmL" : "ArmR");
            arm.root = rootGo.transform;
            arm.root.SetParent(anchorParent, false);
            var boneT = new Transform[BoneCount];
            for (int i = 0; i < BoneCount; i++)
            {
                var g = new GameObject("B" + i);
                boneT[i] = g.transform;
                if (defs[i].parent < 0)
                {
                    g.transform.SetParent(arm.root, false);
                    g.transform.localPosition = defs[i].localPos;
                    g.transform.localRotation = defs[i].localRot;
                }
                else
                {
                    g.transform.SetParent(boneT[defs[i].parent], false);
                    g.transform.localPosition = defs[i].localPos;
                    g.transform.localRotation = defs[i].localRot;
                }
            }
            arm.upper = boneT[0]; arm.fore = boneT[1]; arm.hand = boneT[2];
            for (int f = 0; f < 4; f++)
                for (int j = 0; j < 3; j++) arm.fingerJ[f * 3 + j] = boneT[3 + f * 3 + j];
            arm.thumbJ[0] = boneT[15]; arm.thumbJ[1] = boneT[16];

            var smr = rootGo.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = mesh;
            smr.bones = boneT;
            smr.rootBone = boneT[0];
            smr.sharedMaterials = new[] { fur, skin };
            smr.quality = SkinQuality.Bone1;
            smr.updateWhenOffscreen = true;
            smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            smr.receiveShadows = true;
            arm.smr = smr;
            arm.upper.localRotation = Quaternion.Euler(-4f, 0f, (left ? -1f : 1f) * 14f);
            return arm;
        }

        Quaternion[] restRot = new Quaternion[14];
    }

    public class MonkeyModel : MonoBehaviour
    {
        public const int SubFur = 0, SubSkin = 1, SubDark = 2, SubWhite = 3, SubEye = 4, SubCount = 5;
        public MonkeyArm armL, armR;
        public Transform bodyT;
        public bool idle, firstPerson, hasArmTargets;
        public Vector3 shoulderL = new Vector3(-0.275f, 0.78f, 0f);
        public Vector3 shoulderR = new Vector3(0.275f, 0.78f, 0f);

        Vector3 tgtL, tgtR, smL, smR;
        Quaternion tgtRotL = Quaternion.identity, tgtRotR = Quaternion.identity, smRotL = Quaternion.identity, smRotR = Quaternion.identity;
        bool hasRotL, hasRotR, smInit;
        float idleT;
        Vector3 bodyRestPos;

        // ------------------------------------------------------------ create

        public static MonkeyModel Create(Transform parent, string name, Color furTint, bool detailed, float scale = 1f, bool includeHead = true, bool firstPerson = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localScale = Vector3.one * scale;
            var m = go.AddComponent<MonkeyModel>();
            m.firstPerson = firstPerson;

            var fur = new Material(TexGen.Get("fur")) { name = "Fur_" + name };
            fur.SetColor("_BaseColor", furTint);
            var skin = new Material(TexGen.Get("skin")) { name = "Skin_" + name };
            skin.SetColor("_BaseColor", Color.Lerp(new Color(0.82f, 0.70f, 0.58f), furTint, 0.35f));
            var mats = new[] { fur, skin, TexGen.Get("dark"), TexGen.Get("eyeWhite"), TexGen.Get("eye") };

            int q = detailed ? 2 : 1;
            var body = new MeshLists();
            AddBody(body, q, includeHead);
            var bodyGo = Attach(go.transform, "Body", body, mats);
            bodyGo.localPosition = Vector3.zero;
            m.bodyT = bodyGo;
            m.bodyRestPos = bodyGo.localPosition;

            m.armL = MonkeyArm.Build(go.transform, true, detailed, fur, skin);
            m.armR = MonkeyArm.Build(go.transform, false, detailed, fur, skin);
            m.armL.root.localPosition = m.shoulderL;
            m.armR.root.localPosition = m.shoulderR;
            m.armL.DefaultPose(-4f, 0f);
            m.armR.DefaultPose(-4f, 0f);
            return m;
        }

        // ------------------------------------------------------------ public API

        // World-space hand targets for remote players (IK arms).
        public void SetArmTargets(Vector3 leftWorld, Vector3 rightWorld, Quaternion leftRot, Quaternion rightRot, bool rotValid, float lc, float li, float rc, float ri)
        {
            tgtL = leftWorld; tgtR = rightWorld;
            tgtRotL = leftRot; tgtRotR = rightRot;
            hasRotL = hasRotR = rotValid;
            hasArmTargets = true;
            float lt = Mathf.Clamp01(lc * 0.75f + 0.15f);
            float rt = Mathf.Clamp01(rc * 0.75f + 0.15f);
            armL.SetCurl(li, lc, lc, lc, lt);
            armR.SetCurl(ri, rc, rc, rc, rt);
        }

        public void SetArmTargets(Vector3 leftWorld, Vector3 rightWorld)
        {
            SetArmTargets(leftWorld, rightWorld, Quaternion.identity, Quaternion.identity, false, 0.24f, 0.22f, 0.24f, 0.22f);
        }

        public void SetFingerCurls(float leftCurl, float rightCurl)
        {
            float lt = Mathf.Clamp01(leftCurl * 0.75f + 0.15f);
            float rt = Mathf.Clamp01(rightCurl * 0.75f + 0.15f);
            armL.SetCurl(leftCurl * 0.85f, leftCurl, leftCurl, leftCurl, lt);
            armR.SetCurl(rightCurl * 0.85f, rightCurl, rightCurl, rightCurl, rt);
        }

        public void ClearArmTargets() { hasArmTargets = false; smInit = false; }

        // Default hanging / walking arm pose (bots and the lobby character).
        public void DefaultArms(float swing, float lean)
        {
            hasArmTargets = false; smInit = false;
            if (armL != null)
            {
                armL.root.localPosition = shoulderL;
                armL.DefaultPose(-4f - swing, -lean);
                armR.root.localPosition = shoulderR;
                armR.DefaultPose(-4f + swing, lean);
            }
            if (bodyT != null && !firstPerson)
                bodyT.localPosition = bodyRestPos + new Vector3(0f, Mathf.Abs(swing) * 0.003f, 0f);
        }

        // First person: drive body + both arms from tracked head and hands.
        public void UpdateFirstPerson(Vector3 headPos, Quaternion headRot, Vector3 lPos, Quaternion lRot, Vector3 rPos, Quaternion rRot, float[] lCurl, float[] rCurl, float dt)
        {
            Quaternion yawRot = Quaternion.Euler(0f, headRot.eulerAngles.y, 0f);
            Vector3 right = yawRot * Vector3.right;
            Vector3 shoulderCenter = headPos + yawRot * new Vector3(0f, -0.21f, -0.02f);
            if (bodyT != null)
            {
                bodyT.position = shoulderCenter - yawRot * new Vector3(0f, 0.85f, 0f);
                bodyT.rotation = yawRot;
            }
            Vector3 sL = shoulderCenter - right * 0.19f;
            Vector3 sR = shoulderCenter + right * 0.19f;
            Vector3 wristL = lPos - lRot * new Vector3(0f, 0f, 0.055f);
            Vector3 wristR = rPos - rRot * new Vector3(0f, 0f, 0.055f);
            armL.Solve(sL, wristL, lRot, yawRot * new Vector3(-0.45f, -1f, -0.10f));
            armR.Solve(sR, wristR, rRot, yawRot * new Vector3(0.45f, -1f, -0.10f));
            armL.SetCurl(lCurl[0], lCurl[1], lCurl[2], lCurl[3], lCurl[4]);
            armR.SetCurl(rCurl[0], rCurl[1], rCurl[2], rCurl[3], rCurl[4]);
            armL.UpdateFingers(dt);
            armR.UpdateFingers(dt);
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (firstPerson) return;
            if (idle)
            {
                idleT += dt;
                DefaultArms(Mathf.Sin(idleT * 1.3f) * 4f, Mathf.Sin(idleT * 0.9f) * 2.5f);
                if (bodyT != null)
                {
                    bodyT.localPosition = bodyRestPos + new Vector3(0f, Mathf.Sin(idleT * 1.7f) * 0.010f, 0f);
                    bodyT.localRotation = Quaternion.Euler(Mathf.Sin(idleT * 0.8f) * 1.4f, Mathf.Sin(idleT * 0.55f) * 5f, 0f);
                }
                transform.localRotation = Quaternion.Euler(0f, Mathf.Sin(idleT * 0.4f) * 2.5f, 0f);
                armL.UpdateFingers(dt); armR.UpdateFingers(dt);
                return;
            }
            if (!hasArmTargets || armL == null || armR == null) return;
            float k = 1f - Mathf.Exp(-16f * dt);
            if (!smInit) { smL = tgtL; smR = tgtR; smRotL = tgtRotL; smRotR = tgtRotR; smInit = true; }
            smL = Vector3.Lerp(smL, tgtL, k); smR = Vector3.Lerp(smR, tgtR, k);
            smRotL = Quaternion.Slerp(smRotL, tgtRotL, k); smRotR = Quaternion.Slerp(smRotR, tgtRotR, k);

            armL.root.localPosition = shoulderL; armL.root.localRotation = Quaternion.identity;
            armR.root.localPosition = shoulderR; armR.root.localRotation = Quaternion.identity;
            Vector3 poleL = transform.TransformDirection(new Vector3(-0.75f, -0.35f, -0.55f));
            Vector3 poleR = transform.TransformDirection(new Vector3(0.75f, -0.35f, -0.55f));
            armL.Solve(transform.TransformPoint(shoulderL), smL, hasRotL ? (Quaternion?)smRotL : null, poleL);
            armR.Solve(transform.TransformPoint(shoulderR), smR, hasRotR ? (Quaternion?)smRotR : null, poleR);
            armL.UpdateFingers(dt);
            armR.UpdateFingers(dt);
        }

        // ------------------------------------------------------------ body mesh

        static void AddBody(MeshLists m, int q, bool includeHead)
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
            if (!includeHead) return;

            // Head.
            Ellip(m, SubFur, new Vector3(0f, 1.00f, 0.00f), new Vector3(0.205f, 0.19f, 0.195f), null, R + 2 * q, S + 2 * q);
            Ellip(m, SubFur, new Vector3(0f, 1.065f, 0.13f), new Vector3(0.165f, 0.048f, 0.075f), null, 6 * q, 9 * q);
            Ellip(m, SubFur, new Vector3(-0.16f, 0.94f, 0.055f), new Vector3(0.075f, 0.075f, 0.07f), null, 6 * q, 8 * q);
            Ellip(m, SubFur, new Vector3(0.16f, 0.94f, 0.055f), new Vector3(0.075f, 0.075f, 0.07f), null, 6 * q, 8 * q);
            Ellip(m, SubFur, new Vector3(0f, 1.165f, 0.0f), new Vector3(0.095f, 0.07f, 0.085f), null, 6 * q, 8 * q);
            Ellip(m, SubFur, new Vector3(-0.055f, 1.15f, 0.02f), new Vector3(0.055f, 0.05f, 0.055f), null, 5 * q, 7 * q);
            Ellip(m, SubFur, new Vector3(0.055f, 1.15f, 0.02f), new Vector3(0.055f, 0.05f, 0.055f), null, 5 * q, 7 * q);
            // Face mask, muzzle, nose, mouth.
            Ellip(m, SubSkin, new Vector3(0f, 0.955f, 0.13f), new Vector3(0.135f, 0.118f, 0.085f), null, R, S);
            Ellip(m, SubSkin, new Vector3(0f, 0.922f, 0.185f), new Vector3(0.098f, 0.072f, 0.068f), null, R, S);
            Ellip(m, SubDark, new Vector3(-0.028f, 0.945f, 0.256f), new Vector3(0.013f, 0.011f, 0.010f), null, 5, 6);
            Ellip(m, SubDark, new Vector3(0.028f, 0.945f, 0.256f), new Vector3(0.013f, 0.011f, 0.010f), null, 5, 6);
            Ellip(m, SubDark, new Vector3(0f, 0.886f, 0.246f), new Vector3(0.062f, 0.010f, 0.014f), null, 5, 8);
            // Eyes.
            Ellip(m, SubWhite, new Vector3(-0.062f, 1.015f, 0.192f), new Vector3(0.036f, 0.038f, 0.030f), null, 6 * q, 8 * q);
            Ellip(m, SubWhite, new Vector3(0.062f, 1.015f, 0.192f), new Vector3(0.036f, 0.038f, 0.030f), null, 6 * q, 8 * q);
            Ellip(m, SubEye, new Vector3(-0.062f, 1.012f, 0.216f), new Vector3(0.019f, 0.021f, 0.013f), null, 5 * q, 7 * q);
            Ellip(m, SubEye, new Vector3(0.062f, 1.012f, 0.216f), new Vector3(0.019f, 0.021f, 0.013f), null, 5 * q, 7 * q);
            // Ears.
            Ellip(m, SubSkin, new Vector3(-0.207f, 1.00f, 0.0f), new Vector3(0.036f, 0.078f, 0.062f), null, 6 * q, 8 * q);
            Ellip(m, SubSkin, new Vector3(0.207f, 1.00f, 0.0f), new Vector3(0.036f, 0.078f, 0.062f), null, 6 * q, 8 * q);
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
