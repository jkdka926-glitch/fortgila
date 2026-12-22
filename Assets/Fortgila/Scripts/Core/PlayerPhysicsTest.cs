// Scripted desktop physics checks for the rebuilt Gorilla locomotion and the
// controller -> hand rotation mapping. Runs after AutoPilot (test builds only).
// Markers: HAND_MAP, GROUND_PUSH, JUMP, WALL_PUSH, CLIMB, AUTOPILOT_DONE.
using UnityEngine;

namespace Fortgila
{
    public class PlayerPhysicsTest : MonoBehaviour
    {
        enum Phase { Wait, Map, GroundPush, Jump, WallPush, Climb, Done }
        Phase phase = Phase.Wait;
        int sub;
        float t, strokeT;
        Vector3 startPos, anchorFrom, anchorTo;
        Vector3 padCenter;
        float padTop;
        float maxY;
        int wallPushesBefore;
        GameObject pad, wall;

        static string F(Vector3 v) { return v.ToString("0.00"); }

        void Set(Phase p, int s = 0) { phase = p; sub = s; t = 0f; strokeT = 0f; }

        void Update()
        {
            var gm = GameManager.I;
            if (gm == null || phase == Phase.Done) return;
            if (gm.state != GameState.Playing || gm.player == null) return;
            var rig = gm.rig;
            var move = gm.player.move;
            t += Time.deltaTime;
            float dt = Time.deltaTime;

            switch (phase)
            {
                case Phase.Wait:
                    if (t > 0.2f)
                    {
                        rig.testHands = true;
                        rig.left.grip = rig.right.grip = false;
                        Vector3 pos = rig.transform.position;
                        BuildTestGeometry(pos);
                        Set(Phase.Map);
                    }
                    break;

                case Phase.Map:
                    if (t > 0.05f)
                    {
                        var qr = VRRig.GripToHandR;
                        var ql = VRRig.GripToHandL;
                        Vector3 rf = qr * Vector3.forward, rp = qr * Vector3.down, rt = qr * Vector3.right;
                        Vector3 lf = ql * Vector3.forward, lp = ql * Vector3.down, lt = ql * Vector3.right;
                        bool ok = Vector3.Dot(rf, Vector3.down) > 0.999f && Vector3.Dot(rp, Vector3.right) > 0.999f && Vector3.Dot(rt, Vector3.forward) > 0.999f
                               && Vector3.Dot(lf, Vector3.down) > 0.999f && Vector3.Dot(lp, Vector3.left) > 0.999f && Vector3.Dot(lt, Vector3.back) > 0.999f;
                        // Full chain: grip rotation -> hand bone world rotation -> fingers direction.
                        rig.right.anchor.rotation = Quaternion.Euler(10f, 20f, 30f);
                        Vector3 gripFingers = rig.right.anchor.rotation * Vector3.down; // OpenXR grip -Y = fingers
                        Vector3 worldFingers = rig.right.anchor.rotation * VRRig.HandFromGrip(true) * Vector3.forward;
                        ok = ok && Vector3.Dot(gripFingers.normalized, worldFingers.normalized) > 0.999f;
                        Debug.Log("[FortgilaScript] HAND_MAP " + (ok ? "OK" : "FAIL") + " R fingers(grip)=" + F(rf) + " palm=" + F(rp) + " L fingers=" + F(lf) + " palm=" + F(lp) + " worldFingersMatch=" + (Vector3.Dot(gripFingers.normalized, worldFingers.normalized) > 0.999f));
                        // Controller calibration check: left and right offsets are applied independently
                        // to the final hand rotation (anchor * grip->hand mapping * calibration).
                        rig.calR = Quaternion.Euler(10f, 0f, 0f);
                        rig.calL = Quaternion.Euler(0f, 15f, 5f);
                        rig.right.anchor.rotation = Quaternion.Euler(20f, 30f, 40f);
                        rig.left.anchor.rotation = Quaternion.Euler(5f, 10f, 15f);
                        Quaternion er = rig.right.anchor.rotation * VRRig.HandFromGrip(true) * rig.calR;
                        Quaternion el = rig.left.anchor.rotation * VRRig.HandFromGrip(false) * rig.calL;
                        bool rApplied = Quaternion.Angle(rig.HandRot(rig.right, true), er) < 0.01f;
                        bool lApplied = Quaternion.Angle(rig.HandRot(rig.left, false), el) < 0.01f;
                        bool changed = Quaternion.Angle(rig.HandRot(rig.right, true), rig.right.anchor.rotation * VRRig.HandFromGrip(true)) > 5f;
                        bool cok = rApplied && lApplied && changed;
                        rig.calR = rig.calL = Quaternion.identity;
                        Debug.Log("[FortgilaScript] CALIBRATION " + (cok ? "OK" : "FAIL") + " R offset applied=" + rApplied + " L offset applied=" + lApplied);
                        rig.left.anchor.rotation = Quaternion.identity;
                        BeginPush(gm);
                    }
                    break;

                case Phase.GroundPush:
                    if (sub == 0)
                    {
                        if (t > 0.5f)
                        {
                            // Left hand rests on the test pad and slides back toward the body.
                            anchorFrom = new Vector3(padCenter.x - 0.30f, padTop + 0.08f, padCenter.z + 0.44f);
                            anchorTo = new Vector3(padCenter.x - 0.30f, padTop + 0.08f, padCenter.z + 0.14f);
                            startPos = rig.transform.position;
                            strokeT = 0f;
                            sub = 1;
                        }
                    }
                    else if (sub == 1)
                    {
                        strokeT += dt;
                        float k = Mathf.Clamp01(strokeT / 0.24f);
                        rig.left.anchor.position = Vector3.Lerp(anchorFrom, anchorTo, k);
                        if (k >= 1f) { sub = 2; t = 0f; }
                    }
                    else
                    {
                        if (t > 0.05f)
                        {
                            rig.left.anchor.position = new Vector3(padCenter.x - 0.35f, padTop + 1.40f, padCenter.z + 0.20f);
                        }
                        if (t > 0.45f)
                        {
                            Vector3 d = rig.transform.position - startPos;
                            bool ok = d.z > 0.12f && Mathf.Abs(d.y) < 0.12f && Mathf.Abs(d.x) < 0.10f;
                            Debug.Log("[FortgilaScript] GROUND_PUSH " + (ok ? "OK" : "FAIL") + " moved=" + F(d) + " grounded=" + move.grounded + " groundPushes=" + move.groundPushes + " vy=" + move.velocity.y.ToString("0.00"));
                            BeginJump(gm);
                        }
                    }
                    break;

                case Phase.Jump:
                    if (sub == 0)
                    {
                        if (t > 0.4f)
                        {
                            // Standing floor assist: normal downward arm stroke at waist height
                            // (real standing hand height, no crouching to the floor needed).
                            anchorFrom = new Vector3(padCenter.x - 0.28f, padTop + 1.05f, padCenter.z + 0.30f);
                            anchorTo = new Vector3(padCenter.x - 0.28f, padTop + 0.72f, padCenter.z + 0.30f);
                            maxY = rig.transform.position.y;
                            strokeT = 0f;
                            sub = 1;
                        }
                    }
                    else if (sub == 1)
                    {
                        strokeT += dt;
                        float k = Mathf.Clamp01(strokeT / 0.16f);
                        rig.left.anchor.position = Vector3.Lerp(anchorFrom, anchorTo, k);
                        if (k >= 1f) { sub = 2; strokeT = 0f; }
                    }
                    else if (sub == 2)
                    {
                        strokeT += dt;
                        if (strokeT > 0.10f) rig.left.anchor.position = new Vector3(padCenter.x - 0.35f, padTop + 1.45f, padCenter.z + 0.20f);
                        maxY = Mathf.Max(maxY, rig.transform.position.y);
                        if (strokeT > 1.4f)
                        {
                            float rise = maxY - padTop;
                            bool landed = move.grounded && Mathf.Abs(rig.transform.position.y - padTop) < 0.12f;
                            bool ok = rise > 0.20f && landed;
                            Debug.Log("[FortgilaScript] JUMP " + (ok ? "OK" : "FAIL") + " rise=" + rise.ToString("0.00") + " landed=" + landed + " y=" + rig.transform.position.y.ToString("0.00") + " padTop=" + padTop.ToString("0.00"));
                            BeginWallPush(gm);
                        }
                    }
                    break;

                case Phase.WallPush:
                    if (sub == 0)
                    {
                        if (t > 0.35f)
                        {
                            // Left hand touches the front face of the wall and moves down (no grip).
                            float faceZ = padCenter.z + 0.80f;
                            anchorFrom = new Vector3(padCenter.x - 0.28f, padTop + 1.05f, faceZ - 0.06f);
                            anchorTo = new Vector3(padCenter.x - 0.28f, padTop + 0.70f, faceZ - 0.06f);
                            rig.left.grip = false;
                            wallPushesBefore = move.wallPushes;
                            startPos = rig.transform.position;
                            maxY = startPos.y;
                            strokeT = 0f;
                            sub = 1;
                        }
                    }
                    else if (sub == 1)
                    {
                        strokeT += dt;
                        float k = Mathf.Clamp01(strokeT / 0.26f);
                        rig.left.anchor.position = Vector3.Lerp(anchorFrom, anchorTo, k);
                        maxY = Mathf.Max(maxY, rig.transform.position.y);
                        if (strokeT > 0.32f)
                        {
                            rig.left.anchor.position = new Vector3(padCenter.x - 0.35f, padTop + 1.45f, padCenter.z + 0.20f);
                        }
                        if (strokeT > 0.70f)
                        {
                            float rise = maxY - padTop;
                            bool pushed = move.wallPushes > wallPushesBefore;
                            bool ok = pushed && rise > 0.06f;
                            Debug.Log("[FortgilaScript] WALL_PUSH " + (ok ? "OK" : "FAIL") + " rise=" + rise.ToString("0.00") + " wallPushes=" + move.wallPushes + " (before " + wallPushesBefore + ")");
                            BeginClimb(gm);
                        }
                    }
                    break;

                case Phase.Climb:
                    if (sub == 0)
                    {
                        if (t > 0.40f)
                        {
                            // Right hand with GRIP on the wall, hanging still: must hold the body.
                            float faceZ = padCenter.z + 0.80f;
                            anchorFrom = new Vector3(padCenter.x + 0.28f, padTop + 0.95f, faceZ - 0.06f);
                            rig.right.anchor.position = anchorFrom;
                            rig.right.grip = true;
                            startPos = rig.transform.position;
                            sub = 1; t = 0f;
                        }
                    }
                    else if (sub == 1)
                    {
                        if (t > 0.45f)
                        {
                            bool hanging = move.gripping && Mathf.Abs(rig.transform.position.y - startPos.y) < 0.14f;
                            Debug.Log("[FortgilaScript] CLIMB_HOLD " + (hanging ? "OK" : "FAIL") + " gripping=" + move.gripping + " dy=" + (rig.transform.position.y - startPos.y).ToString("0.00"));
                            anchorTo = anchorFrom + new Vector3(0f, -0.32f, 0f);
                            wallPushesBefore = move.wallPushes;
                            startPos = rig.transform.position;
                            sub = 2; strokeT = 0f;
                        }
                    }
                    else if (sub == 2)
                    {
                        strokeT += dt;
                        float k = Mathf.Clamp01(strokeT / 0.38f);
                        rig.right.anchor.position = Vector3.Lerp(anchorFrom, anchorTo, k);
                        if (k >= 1f)
                        {
                            float rise = rig.transform.position.y - startPos.y;
                            bool ok = rise > 0.10f && move.wallPushes > wallPushesBefore;
                            Debug.Log("[FortgilaScript] CLIMB " + (ok ? "OK" : "FAIL") + " rise=" + rise.ToString("0.00") + " gripping=" + move.gripping + " wallPushes=" + move.wallPushes);
                            Cleanup(gm);
                        }
                    }
                    break;
            }
        }

        void BuildTestGeometry(Vector3 pos)
        {
            padTop = pos.y;
            padCenter = new Vector3(pos.x, padTop - 0.5f, pos.z);
            pad = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pad.name = "PhysicsTestPad";
            pad.layer = Layers.World;
            pad.transform.position = padCenter;
            pad.transform.localScale = new Vector3(5f, 1f, 5f);
            wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "PhysicsTestWall";
            wall.layer = Layers.World;
            wall.transform.position = new Vector3(pos.x, padTop + 0.75f, pos.z + 0.85f);
            wall.transform.localScale = new Vector3(2f, 1.5f, 0.10f);
            Physics.SyncTransforms();
        }

        void PlaceBodyAndHands(GameManager gm)
        {
            var rig = gm.rig;
            var move = gm.player.move;
            Vector3 pos = new Vector3(padCenter.x, padTop, padCenter.z);
            rig.transform.position = pos;
            move.ResetAt(pos);
            rig.left.anchor.position = new Vector3(padCenter.x - 0.35f, padTop + 1.40f, padCenter.z + 0.20f);
            rig.right.anchor.position = new Vector3(padCenter.x + 0.35f, padTop + 1.40f, padCenter.z + 0.20f);
            rig.left.grip = rig.right.grip = false;
        }

        void BeginPush(GameManager gm)
        {
            PlaceBodyAndHands(gm);
            Set(Phase.GroundPush, 0);
        }

        void BeginJump(GameManager gm)
        {
            PlaceBodyAndHands(gm);
            Set(Phase.Jump, 0);
        }

        void BeginWallPush(GameManager gm)
        {
            PlaceBodyAndHands(gm);
            Set(Phase.WallPush, 0);
        }

        void BeginClimb(GameManager gm)
        {
            PlaceBodyAndHands(gm);
            Set(Phase.Climb, 0);
        }

        void Cleanup(GameManager gm)
        {
            var rig = gm.rig;
            rig.left.grip = rig.right.grip = false;
            rig.testHands = false;
            if (pad != null) Destroy(pad);
            if (wall != null) Destroy(wall);
            Debug.Log("[FortgilaScript] AUTOPILOT_DONE");
            Set(Phase.Done);
        }
    }
}
