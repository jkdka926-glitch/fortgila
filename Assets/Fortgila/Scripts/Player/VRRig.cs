// VR rig: floor-level tracking, head camera, left/right hand tracking via
// UnityEngine.XR.InputDevices (OpenXR), plus a desktop fallback (mouse look +
// mouse-drag arm swinging) used in the Editor and Windows test builds.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace Fortgila
{
    public class Hand
    {
        public Transform anchor, visual;
        public string label;
        public Vector3 worldPos, prevWorldPos, velocity, localPos;
        public Quaternion worldRot = Quaternion.identity;
        public bool touching, tracked;
        public bool trigger, triggerDown, grip, gripDown, primaryDown, secondaryDown, menuDown, menuHeld;
        public bool primaryDownRaw, secondaryDownRaw;
        public Vector2 axis;
    }

    public class VRRig : MonoBehaviour
    {
        public static VRRig I;
        public Camera cam;
        public Hand left = new Hand(), right = new Hand();
        public bool desktop;
        public Transform LeftHand => left.anchor;
        public Transform RightHand => right.anchor;

        InputDevice ldev, rdev, hdev;
        Transform head;
        float devCheckAt;
        // desktop fallback state
        float yaw, pitch;
        Vector3 rOffset, lOffset;
        Vector3 lastMouse;
        Material handMat, handMatL;

        public static VRRig Create(Transform parent)
        {
            var go = new GameObject("VRRig");
            go.transform.SetParent(parent, false);
            I = go.AddComponent<VRRig>();
            I.Build();
            return I;
        }

        void Build()
        {
            // Camera
            var cgo = new GameObject("Head");
            cgo.tag = "MainCamera";
            cgo.transform.SetParent(transform, false);
            head = cgo.transform;
            cam = cgo.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 900f;
            cam.fieldOfView = 78f;
            cam.clearFlags = CameraClearFlags.Skybox;
            cgo.AddComponent<AudioListener>();

            handMat = Island.MakeMat("HandMatR", new Color(0.86f, 0.84f, 0.80f), 0f, 0.35f);
            handMatL = Island.MakeMat("HandMatL", new Color(0.82f, 0.80f, 0.76f), 0f, 0.35f);
            left.anchor = MakeHand("Hand_L", left, handMatL);
            right.anchor = MakeHand("Hand_R", right, handMat);
            left.label = "L"; right.label = "R";

            // Floor tracking origin.
            var subsystems = new List<XRInputSubsystem>();
            SubsystemManager.GetInstances(subsystems);
            foreach (var s in subsystems)
            {
                s.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor);
                s.TryRecenter();
            }
        }

        Transform MakeHand(string name, Hand hand, Material mat)
        {
            var anchor = new GameObject(name).transform;
            anchor.SetParent(transform, false);
            var vis = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.Destroy(vis.GetComponent<Collider>());
            vis.name = "HandVisual";
            vis.transform.SetParent(anchor, false);
            vis.transform.localScale = new Vector3(0.085f, 0.075f, 0.115f);
            vis.GetComponent<MeshRenderer>().sharedMaterial = mat;
            vis.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var cuff = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.Destroy(cuff.GetComponent<Collider>());
            cuff.name = "Cuff";
            cuff.transform.SetParent(anchor, false);
            cuff.transform.localPosition = new Vector3(0, -0.02f, -0.075f);
            cuff.transform.localScale = new Vector3(0.075f, 0.022f, 0.075f);
            cuff.GetComponent<MeshRenderer>().sharedMaterial = mat;
            cuff.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            hand.anchor = anchor;
            hand.visual = vis.transform;
            return anchor;
        }

        public void Tick(float dt)
        {
            if (Time.unscaledTime > devCheckAt)
            {
                devCheckAt = Time.unscaledTime + 1f;
                desktop = !XRSettings.isDeviceActive && !XRSettings.enabled;
                if (!desktop)
                {
                    ldev = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
                    rdev = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
                    hdev = InputDevices.GetDeviceAtXRNode(XRNode.Head);
                    if (!ldev.isValid && !rdev.isValid) desktop = true;
                }
            }
            if (desktop) TickDesktop(dt);
            else TickXR(dt);
            UpdateVelocity(dt, left);
            UpdateVelocity(dt, right);
        }

        void ClearEdges(Hand h)
        {
            h.triggerDown = h.gripDown = h.primaryDown = h.secondaryDown = h.menuDown = false;
        }

        void TickXR(float dt)
        {
            ClearEdges(left); ClearEdges(right);
            Vector3 lpPos = Vector3.zero, rpPos = Vector3.zero;
            Quaternion lpRot = Quaternion.identity, rpRot = Quaternion.identity;
            bool lp = false, rp = false;
            if (ldev.isValid)
            {
                bool a = ldev.TryGetFeatureValue(CommonUsages.devicePosition, out lpPos);
                bool b = ldev.TryGetFeatureValue(CommonUsages.deviceRotation, out lpRot);
                lp = a && b;
            }
            if (rdev.isValid)
            {
                bool a = rdev.TryGetFeatureValue(CommonUsages.devicePosition, out rpPos);
                bool b = rdev.TryGetFeatureValue(CommonUsages.deviceRotation, out rpRot);
                rp = a && b;
            }
            left.tracked = lp; right.tracked = rp;
            if (lp) { left.anchor.localPosition = lpPos; left.anchor.localRotation = lpRot; }
            if (rp) { right.anchor.localPosition = rpPos; right.anchor.localRotation = rpRot; }
            ReadButtons(ldev, left, lp);
            ReadButtons(rdev, right, rp);
            left.axis = Vector2.zero; right.axis = Vector2.zero;
            if (lp) ldev.TryGetFeatureValue(CommonUsages.primary2DAxis, out left.axis);
            if (rp) rdev.TryGetFeatureValue(CommonUsages.primary2DAxis, out right.axis);
        }

        void ReadButtons(InputDevice dev, Hand h, bool valid)
        {
            if (!valid) { h.trigger = h.grip = h.menuHeld = false; return; }
            dev.TryGetFeatureValue(CommonUsages.triggerButton, out bool t);
            dev.TryGetFeatureValue(CommonUsages.gripButton, out bool g);
            dev.TryGetFeatureValue(CommonUsages.primaryButton, out bool pb);
            dev.TryGetFeatureValue(CommonUsages.secondaryButton, out bool sb);
            dev.TryGetFeatureValue(CommonUsages.menuButton, out bool mb);
            if (t && !h.trigger) h.triggerDown = true;
            if (g && !h.grip) h.gripDown = true;
            if (pb && !h.primaryDownRaw) h.primaryDown = true;
            if (sb && !h.secondaryDownRaw) h.secondaryDown = true;
            if (mb && !h.menuHeld) h.menuDown = true;
            h.primaryDownRaw = pb; h.secondaryDownRaw = sb;
            h.trigger = t; h.grip = g; h.menuHeld = mb;
        }

        void TickDesktop(float dt)
        {
            ClearEdges(left); ClearEdges(right);
            float mx = Input.GetAxisRaw("Mouse X"), my = Input.GetAxisRaw("Mouse Y");
            bool anyUI = UIManager.I != null && UIManager.I.PointerOverUI;
            // Mouse look (yaw on the rig, pitch on the camera).
            if (Cursor.lockState == CursorLockMode.Locked || Application.isFocused)
            {
                yaw += mx * 2.2f;
                pitch = Mathf.Clamp(pitch - my * 2.2f, -80f, 80f);
            }
            transform.localRotation = Quaternion.Euler(0, yaw, 0);
            head.localPosition = new Vector3(0, 1.6f, 0);
            head.localRotation = Quaternion.Euler(pitch, 0, 0);

            // Hand drag with mouse buttons: LMB (R trigger) / RMB (R grip) move the right hand,
            // Shift (L trigger) / Ctrl (L grip) move the left hand.
            bool rHeld = Input.GetMouseButton(0) || Input.GetMouseButton(1);
            bool lHeld = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.LeftControl);
            Vector3 delta = (cam.transform.right * mx + cam.transform.up * my) * 0.035f;
            if (rHeld) rOffset = Vector3.ClampMagnitude(rOffset + delta, 0.85f); else rOffset = Vector3.Lerp(rOffset, Vector3.zero, 1f - Mathf.Exp(-10f * dt));
            if (lHeld) lOffset = Vector3.ClampMagnitude(lOffset + delta, 0.85f); else lOffset = Vector3.Lerp(lOffset, Vector3.zero, 1f - Mathf.Exp(-10f * dt));

            Vector3 cp = cam.transform.position, cf = cam.transform.forward, cr = cam.transform.right, cu = cam.transform.up;
            Vector3 rTarget = cp + cf * 0.62f + cr * 0.22f - cu * 0.2f + rOffset;
            Vector3 lTarget = cp + cf * 0.55f - cr * 0.24f - cu * 0.24f + lOffset;
            right.anchor.SetPositionAndRotation(rTarget, cam.transform.rotation * Quaternion.Euler(-6f, 2f, 0f));
            left.anchor.SetPositionAndRotation(lTarget, cam.transform.rotation * Quaternion.Euler(-6f, -2f, 0f));
            left.tracked = right.tracked = true;

            right.trigger = Input.GetMouseButton(0) || Input.GetKey(KeyCode.J);
            right.grip = Input.GetMouseButton(1) || Input.GetKey(KeyCode.K);
            right.triggerDown = Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.J);
            right.gripDown = Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.K);
            right.primaryDown = Input.GetKeyDown(KeyCode.E);
            right.secondaryDown = Input.GetKeyDown(KeyCode.F);
            left.trigger = Input.GetKey(KeyCode.LeftShift);
            left.grip = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.L);
            left.triggerDown = Input.GetKeyDown(KeyCode.LeftShift);
            left.gripDown = Input.GetKeyDown(KeyCode.LeftControl) || Input.GetKeyDown(KeyCode.L);
            left.primaryDown = Input.GetKeyDown(KeyCode.Q);
            left.secondaryDown = Input.GetKeyDown(KeyCode.R);
            left.menuDown = Input.GetKeyDown(KeyCode.T);
            left.menuHeld = Input.GetKey(KeyCode.T);
            if (Input.GetKeyDown(KeyCode.Escape)) Cursor.lockState = Cursor.lockState == CursorLockMode.Locked ? CursorLockMode.None : CursorLockMode.Locked;
        }

        bool primaryDownRawFlag, secondaryDownRawFlag;

        void UpdateVelocity(float dt, Hand h)
        {
            h.worldPos = h.anchor.position;
            h.worldRot = h.anchor.rotation;
            if (dt > 1e-5f)
            {
                Vector3 raw = (h.worldPos - h.prevWorldPos) / dt;
                if (raw.sqrMagnitude > 400f) raw = Vector3.zero; // teleport frame
                h.velocity = Vector3.Lerp(h.velocity, raw, 0.55f);
            }
            h.prevWorldPos = h.worldPos;
        }

        public void SetDesktopLook(float yawDeg, float pitchDeg)
        {
            yaw = yawDeg; pitch = pitchDeg;
        }

        public Vector3 AimDir(Hand h)
        {
            return h.worldRot * Vector3.forward;
        }

        public Ray HandRay(Hand h)
        {
            return new Ray(h.worldPos, AimDir(h));
        }
    }
}
