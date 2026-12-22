// VR rig: floor-level tracking, head camera, left/right hand tracking via
// UnityEngine.XR.InputDevices (OpenXR), plus a desktop fallback (mouse look +
// mouse-drag arm swinging) used in the Editor and Windows test builds.
//
// Session 6 fixes:
//  - ONE tracking-space offset (originYOffset) is applied to the head AND both
//    hands. Before, only the head got +1.5 m in device-origin mode while the
//    hands stayed at raw device height (in the ground), which made hand contacts
//    fire every frame and kept the body hovering / glitching.
//  - Floor tracking origin is retried after the XR subsystem starts.
//  - Analog trigger / grip + buttons drive an articulated first-person monkey
//    (two IK arms with individual fingers). Old floating hand meshes are gone.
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
        public bool primary, secondary;          // held state (finger animation)
        public float triggerAxis, gripAxis;      // analog values 0..1 (trigger / grip)
        public float[] curl = new float[5];      // smoothed finger curl: index, middle, ring, little, thumb
        public Vector2 axis;
    }

    public class VRRig : MonoBehaviour
    {
        public static VRRig I;
        public Camera cam;
        public Hand left = new Hand(), right = new Hand();
        public bool desktop;
        // XR diagnostics (shown in the menu and written to the log).
        public bool xrActive, headTracked, leftTracked, rightTracked, floorOrigin;
        public int xrSubsystemCount;
        public string xrModeText = "XR: starting";
        public TrackingOriginModeFlags originMode = TrackingOriginModeFlags.Unknown;
        public float originYOffset;
        public bool testHands;   // automated physics test drives the hand anchors
        // Saved controller calibration offsets (identity = built-in grip -> hand mapping).
        // Set by ControllerCalibration; left and right hand are independent.
        public Quaternion calL = Quaternion.identity, calR = Quaternion.identity;
        public bool hasCalibration;
        // Final hand bone world rotation: tracked grip pose -> hand bone axes -> user calibration.
        public Quaternion HandRot(Hand h, bool rightHand)
        {
            return h.anchor.rotation * HandFromGrip(rightHand) * (rightHand ? calR : calL);
        }
        public Transform LeftHand => left.anchor;
        public Transform RightHand => right.anchor;

        // ---- Controller (OpenXR grip pose) -> hand bone rotation mapping ----
        // Unity XR reads deviceRotation from the OpenXR grip pose. In that pose:
        //   +X = palm normal (into the palm for the right hand, out of it for the left)
        //   -Z = little finger -> thumb axis
        //   +Y = orthogonal (completes the frame)
        // So the fingers point along grip -Y, NOT along grip +Z. The old code used
        // the grip rotation directly as the hand rotation, which turned the virtual
        // hands backward/rolled 90 degrees. Our hand bone has +Z = fingers,
        // -Y = palm normal, thumb on -X (right) / +X (left). These constants map
        // hand bone axes to grip axes exactly (fingers -> -Y, palm -> +X right /
        // -X left, thumb -> -Z).
        public static readonly Quaternion GripToHandR = Quaternion.LookRotation(new Vector3(0f, -1f, 0f), new Vector3(-1f, 0f, 0f));
        public static readonly Quaternion GripToHandL = Quaternion.LookRotation(new Vector3(0f, -1f, 0f), new Vector3(1f, 0f, 0f));
        public static Quaternion HandFromGrip(bool rightHand) { return rightHand ? GripToHandR : GripToHandL; }

        InputDevice ldev, rdev, hdev;
        Transform head;
        MonkeyModel fpModel;
        float devCheckAt, nextDiagAt, nextOriginCheckAt;
        bool loggedFirstHead;
        // desktop fallback state
        float yaw, pitch;
        Vector3 rOffset, lOffset;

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
            cam.nearClipPlane = 0.03f;
            cam.farClipPlane = 900f;
            cam.fieldOfView = 78f;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.allowHDR = false;
            cam.allowMSAA = true;
            cgo.AddComponent<AudioListener>();
            // Keep the camera at the rig origin until a real head pose arrives.
            head.localPosition = new Vector3(0f, 1.6f, 0f);

            // Hand anchors only. The visible hands are part of the first-person monkey model.
            left.anchor = MakeAnchor("Hand_L", left);
            right.anchor = MakeAnchor("Hand_R", right);
            left.label = "L"; right.label = "R";
            for (int i = 0; i < 5; i++) { left.curl[i] = 0.22f; right.curl[i] = 0.22f; }

            // First-person monkey body (no head) + two IK arms with fingers.
            fpModel = MonkeyModel.Create(transform, "FirstPersonMonkey", new Color(0.72f, 0.60f, 0.48f), true, 1f, false, true);
            fpModel.gameObject.SetActive(false);

            desktop = Application.platform != RuntimePlatform.Android && !XRSettings.isDeviceActive;
            TryFloorOrigin();
            Debug.Log("[FortgilaXR] build: platform=" + Application.platform + " xrEnabled=" + XRSettings.enabled + " xrActive=" + XRSettings.isDeviceActive + " subsystems=" + xrSubsystemCount + " desktop=" + desktop + " origin=" + originMode + " offset=" + originYOffset);
            Debug.Log("[FortgilaXR] hand map: R fingers=" + (GripToHandR * Vector3.forward).ToString("0.00") + " palm=" + (GripToHandR * Vector3.down).ToString("0.00") +
                      " | L fingers=" + (GripToHandL * Vector3.forward).ToString("0.00") + " palm=" + (GripToHandL * Vector3.down).ToString("0.00"));
        }

        // Read / set the XR tracking origin. Floor mode gives true eye height above the rig
        // (the rig stands on the floor). If Floor is not available we fall back to Device
        // mode and lift BOTH head and hands by the same offset so they stay in one space.
        void TryFloorOrigin()
        {
            var subsystems = new List<XRInputSubsystem>();
            SubsystemManager.GetInstances(subsystems);
            xrSubsystemCount = subsystems.Count;
            if (xrSubsystemCount == 0) return;
            bool anyFloor = false;
            TrackingOriginModeFlags mode = TrackingOriginModeFlags.Unknown;
            foreach (var s in subsystems)
            {
                mode = s.GetTrackingOriginMode();
                if (mode != TrackingOriginModeFlags.Floor && s.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor))
                {
                    s.TryRecenter();
                    mode = s.GetTrackingOriginMode();
                }
                if (mode == TrackingOriginModeFlags.Floor) anyFloor = true;
            }
            bool changed = floorOrigin != anyFloor || originMode != mode;
            floorOrigin = anyFloor;
            originMode = mode;
            originYOffset = floorOrigin ? 0f : 1.55f;
            if (changed)
                Debug.Log("[FortgilaXR] tracking origin: mode=" + mode + " floor=" + floorOrigin + " yOffset=" + originYOffset + " subsystems=" + xrSubsystemCount);
        }

        Transform MakeAnchor(string name, Hand hand)
        {
            var anchor = new GameObject(name).transform;
            anchor.SetParent(transform, false);
            hand.anchor = anchor;
            hand.visual = null;
            return anchor;
        }

        InputDevice FindHand(bool rightSide)
        {
            var list = new List<InputDevice>();
            var want = rightSide
                ? InputDeviceCharacteristics.Controller | InputDeviceCharacteristics.Right | InputDeviceCharacteristics.HeldInHand
                : InputDeviceCharacteristics.Controller | InputDeviceCharacteristics.Left | InputDeviceCharacteristics.HeldInHand;
            InputDevices.GetDevicesWithCharacteristics(want, list);
            for (int i = 0; i < list.Count; i++)
                if (list[i].TryGetFeatureValue(CommonUsages.devicePosition, out _)) return list[i];
            return InputDevices.GetDeviceAtXRNode(rightSide ? XRNode.RightHand : XRNode.LeftHand);
        }

        void RefreshDevices()
        {
            xrActive = XRSettings.isDeviceActive;
            if (Application.platform == RuntimePlatform.Android)
            {
                // On the headset never drop to the desktop (mouse) rig just because a
                // controller is missing: the head must stay tracked.
                desktop = !xrActive && xrSubsystemCount == 0 && Time.unscaledTime > 6f;
            }
            else
            {
                desktop = !xrActive;
            }
            if (!desktop)
            {
                hdev = InputDevices.GetDeviceAtXRNode(XRNode.CenterEye);
                if (!hdev.isValid) hdev = InputDevices.GetDeviceAtXRNode(XRNode.Head);
                ldev = FindHand(false);
                rdev = FindHand(true);
                if (!floorOrigin && Time.unscaledTime > nextOriginCheckAt)
                {
                    nextOriginCheckAt = Time.unscaledTime + 1f;
                    TryFloorOrigin();
                }
                if (hdev.isValid && !loggedFirstHead)
                {
                    loggedFirstHead = true;
                    string headName = hdev.name;
                    Vector3 hp = Vector3.zero; Quaternion hr = Quaternion.identity;
                    bool got = hdev.TryGetFeatureValue(CommonUsages.centerEyePosition, out hp) && hdev.TryGetFeatureValue(CommonUsages.centerEyeRotation, out hr);
                    Debug.Log("[FortgilaXR] head device='" + headName + "' valid=" + hdev.isValid + " pose=" + got + " pos=" + hp + " rot=" + hr.eulerAngles +
                              " left=" + ldev.isValid + " right=" + rdev.isValid + " xrActive=" + xrActive);
                }
            }
            headTracked = hdev.isValid;
            leftTracked = ldev.isValid;
            rightTracked = rdev.isValid;
            xrModeText = desktop
                ? "XR: OFF (desktop test mode)"
                : "XR: " + (xrActive ? "ACTIVE" : "starting") + "   HEAD: " + (headTracked ? "OK" : "no") + "   LEFT: " + (leftTracked ? "OK" : "no") + "   RIGHT: " + (rightTracked ? "OK" : "no")
                  + (floorOrigin ? "   FLOOR" : "   DEVICE+" + originYOffset.ToString("0.0") + "m");
        }

        public void Tick(float dt)
        {
            if (Time.unscaledTime > devCheckAt)
            {
                devCheckAt = Time.unscaledTime + 0.5f;
                RefreshDevices();
                if (Time.unscaledTime > nextDiagAt && !desktop)
                {
                    nextDiagAt = Time.unscaledTime + 3f;
                    Debug.Log("[FortgilaXR] " + xrModeText + " floorOrigin=" + floorOrigin + " originMode=" + originMode + " yOffset=" + originYOffset +
                              " fps=" + (1f / Mathf.Max(0.0001f, Time.smoothDeltaTime)).ToString("0") +
                              " rig=" + transform.position.ToString("0.0") + " headLocal=" + head.localPosition.ToString("0.00") +
                              " handLY=" + left.anchor.localPosition.y.ToString("0.00") + " handRY=" + right.anchor.localPosition.y.ToString("0.00") +
                              " rigCamY=" + cam.transform.position.y.ToString("0.00"));
                }
            }
            if (desktop) { if (!testHands) TickDesktop(dt); }
            else TickXR(dt);
            UpdateVelocity(dt, left, false);
            UpdateVelocity(dt, right, true);
            UpdateFingers(left, dt);
            UpdateFingers(right, dt);
            UpdateFirstPerson(dt);
        }

        void ClearEdges(Hand h)
        {
            h.triggerDown = h.gripDown = h.primaryDown = h.secondaryDown = h.menuDown = false;
        }

        void TickXR(float dt)
        {
            ClearEdges(left); ClearEdges(right);
            Vector3 off = new Vector3(0f, originYOffset, 0f);   // same offset for head AND hands

            // Head pose: this is what makes the camera follow the headset.
            if (hdev.isValid)
            {
                Vector3 hp; Quaternion hr;
                bool a = hdev.TryGetFeatureValue(CommonUsages.centerEyePosition, out hp);
                bool b = hdev.TryGetFeatureValue(CommonUsages.centerEyeRotation, out hr);
                if (!a || !b)
                {
                    a = hdev.TryGetFeatureValue(CommonUsages.devicePosition, out hp);
                    b = hdev.TryGetFeatureValue(CommonUsages.deviceRotation, out hr);
                }
                if (a && b)
                {
                    head.localPosition = hp + off;
                    head.localRotation = hr;
                    headTracked = true;
                }
            }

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
            leftTracked = ldev.isValid; rightTracked = rdev.isValid;
            if (lp) { left.anchor.localPosition = lpPos + off; left.anchor.localRotation = lpRot; }
            if (rp) { right.anchor.localPosition = rpPos + off; right.anchor.localRotation = rpRot; }
            ReadButtons(ldev, left, lp);
            ReadButtons(rdev, right, rp);
            left.axis = Vector2.zero; right.axis = Vector2.zero;
            if (lp) ldev.TryGetFeatureValue(CommonUsages.primary2DAxis, out left.axis);
            if (rp) rdev.TryGetFeatureValue(CommonUsages.primary2DAxis, out right.axis);
        }

        void ReadButtons(InputDevice dev, Hand h, bool valid)
        {
            if (!dev.isValid || !valid)
            {
                h.trigger = h.grip = h.menuHeld = h.primary = h.secondary = false;
                h.triggerAxis = h.gripAxis = 0f;
                return;
            }
            dev.TryGetFeatureValue(CommonUsages.triggerButton, out bool t);
            dev.TryGetFeatureValue(CommonUsages.gripButton, out bool g);
            dev.TryGetFeatureValue(CommonUsages.primaryButton, out bool pb);
            dev.TryGetFeatureValue(CommonUsages.secondaryButton, out bool sb);
            dev.TryGetFeatureValue(CommonUsages.menuButton, out bool mb);
            bool hasT = dev.TryGetFeatureValue(CommonUsages.trigger, out float ta);
            bool hasG = dev.TryGetFeatureValue(CommonUsages.grip, out float ga);
            if (t && !h.trigger) h.triggerDown = true;
            if (g && !h.grip) h.gripDown = true;
            if (pb && !h.primaryDownRaw) h.primaryDown = true;
            if (sb && !h.secondaryDownRaw) h.secondaryDown = true;
            if (mb && !h.menuHeld) h.menuDown = true;
            h.primaryDownRaw = pb; h.secondaryDownRaw = sb;
            h.trigger = t; h.grip = g; h.menuHeld = mb;
            h.primary = pb; h.secondary = sb;
            h.triggerAxis = t ? (hasT && ta > 0.05f ? Mathf.Clamp01(ta) : 1f) : 0f;
            h.gripAxis = g ? (hasG && ga > 0.05f ? Mathf.Clamp01(ga) : 1f) : 0f;
        }

        void TickDesktop(float dt)
        {
            ClearEdges(left); ClearEdges(right);
            float mx = Input.GetAxisRaw("Mouse X"), my = Input.GetAxisRaw("Mouse Y");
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
            right.primary = Input.GetKey(KeyCode.E);
            right.secondary = Input.GetKey(KeyCode.F);
            right.triggerAxis = right.trigger ? 1f : 0f;
            right.gripAxis = right.grip ? 1f : 0f;
            left.trigger = Input.GetKey(KeyCode.LeftShift);
            left.grip = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.L);
            left.triggerDown = Input.GetKeyDown(KeyCode.LeftShift);
            left.gripDown = Input.GetKeyDown(KeyCode.LeftControl) || Input.GetKeyDown(KeyCode.L);
            left.primaryDown = Input.GetKeyDown(KeyCode.Q);
            left.secondaryDown = Input.GetKeyDown(KeyCode.R);
            left.primary = Input.GetKey(KeyCode.Q);
            left.secondary = Input.GetKey(KeyCode.R);
            left.menuDown = Input.GetKeyDown(KeyCode.T);
            left.menuHeld = Input.GetKey(KeyCode.T);
            left.triggerAxis = left.trigger ? 1f : 0f;
            left.gripAxis = left.grip ? 1f : 0f;
            if (Input.GetKeyDown(KeyCode.Escape)) Cursor.lockState = Cursor.lockState == CursorLockMode.Locked ? CursorLockMode.None : CursorLockMode.Locked;
        }

        // Controller input -> smooth finger curls:
        //   trigger -> index finger, grip -> middle/ring/little, secondary button -> curl,
        //   primary button (and grip) -> thumb.  Smooth so fingers never snap.
        void UpdateFingers(Hand h, float dt)
        {
            float t = Mathf.Clamp01(h.triggerAxis);
            float g = Mathf.Clamp01(h.gripAxis);
            float idx = Mathf.Clamp01(0.15f + Mathf.Max(t * 0.85f, g * 0.50f));
            float mid = Mathf.Clamp01(0.22f + g * 0.66f + (h.secondary ? 0.22f : 0f));
            float rng = Mathf.Clamp01(0.24f + g * 0.64f + (h.secondary ? 0.22f : 0f));
            float lit = Mathf.Clamp01(0.26f + g * 0.62f + (h.secondary ? 0.18f : 0f));
            float thb = Mathf.Clamp01(0.16f + g * 0.42f + (h.primary ? 0.52f : 0f));
            float[] want = { idx, mid, rng, lit, thb };
            float k = 1f - Mathf.Exp(-12f * Mathf.Max(0f, dt));
            for (int i = 0; i < 5; i++) h.curl[i] = Mathf.Lerp(h.curl[i], want[i], k);
        }

        void UpdateFirstPerson(float dt)
        {
            if (fpModel == null) return;
            var gm = GameManager.I;
            bool show;
            if (gm == null) show = false;
            else
            {
                bool playing = gm.state == GameState.Playing;
                bool alive = gm.player == null || gm.player.alive;
                if (desktop) show = playing && alive;
                else show = gm.state == GameState.Menu || gm.state == GameState.Queued || (playing && alive);
            }
            if (fpModel.gameObject.activeSelf != show) fpModel.gameObject.SetActive(show);
            if (!show) return;
            // Session 9: the visible first-person hands now use the MAPPED hand rotation
            // (grip -> hand bone axes -> calibration), not the raw grip rotation, so the
            // monkey hands match the real controllers like the aim / network rotation.
            fpModel.UpdateFirstPerson(cam.transform.position, cam.transform.rotation,
                left.anchor.position, left.worldRot, right.anchor.position, right.worldRot,
                left.curl, right.curl, dt);
        }

        void UpdateVelocity(float dt, Hand h, bool rightHand)
        {
            h.worldPos = h.anchor.position;
            // Hand bone rotation = controller grip rotation * grip->hand mapping * calibration.
            h.worldRot = HandRot(h, rightHand);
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

        // Aim direction of a hand. On XR the grip pose forward points along the
        // controller; tilting it slightly down matches where the user points.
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
