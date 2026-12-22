// Automatic VR controller calibration during loading (session 9).
//
// Goal: the virtual hands always match the real Quest 3S controllers in
// position, rotation and direction.
//
// How it works:
//  1. The loading screen asks the player to hold both controllers in a natural
//     pose: in front of the body, pointing forward, palms facing down.
//  2. When both controllers are tracked and held still, the code captures the
//     grip rotation of each controller separately.
//  3. For each hand the rotation offset between the mapped grip pose
//     (grip * HandFromGrip) and the expected natural hand orientation
//     (fingers forward, palm down) is calculated. Offsets are clamped to 45
//     degrees so a bad capture can never turn a hand upside down.
//  4. The offsets are applied to the virtual hands (VRRig.calL / calR) and
//     saved in PlayerPrefs for future sessions.
//  5. The game does not show the menu / enter play until calibration is done
//     or skipped. If controllers are not detected the panel shows a clear
//     message and RETRY / SKIP buttons.
//  6. A RECALIBRATE CONTROLLERS button in Settings starts the same flow again.
//     If tracking is lost later, VRRig keeps the last valid pose and the saved
//     offsets apply again the moment tracking returns.
using UnityEngine;

namespace Fortgila
{
    public class ControllerCalibration : MonoBehaviour
    {
        public static ControllerCalibration I;
        public enum State { Init, WaitingHands, Capturing, Done, NoControllers }
        public State state = State.Init;
        public string message = "";
        public float captureProgress;       // 0..1 while Capturing
        public bool leftDetected, rightDetected;

        const float DetectHold = 0.7f;      // both controllers tracked this long before capture
        const float CaptureTime = 1.2f;     // steady capture window
        const float SteadyAngle = 14f;      // max rotation change per frame to count as "still"
        const float WaitTimeout = 10f;      // show "not detected" message after this
        const float MaxOffsetAngle = 45f;   // never rotate a hand more than this

        float stateT, detectT, waitT, nextMsgAt;
        Quaternion accL = Quaternion.identity, accR = Quaternion.identity;
        Quaternion prevL = Quaternion.identity, prevR = Quaternion.identity;
        bool hasPrev;
        bool recal;                          // true = re-running from settings (menu stays built)
        float doneT;

        public static ControllerCalibration Create(Transform parent, VRRig rig)
        {
            var go = new GameObject("ControllerCalibration");
            go.transform.SetParent(parent, false);
            I = go.AddComponent<ControllerCalibration>();
            I.rig = rig;
            return I;
        }

        VRRig rig;

        void Awake()
        {
            rig = rig != null ? rig : VRRig.I;
        }

        void Start()
        {
            if (rig == null) rig = VRRig.I;
            Load();
            if (rig == null || rig.desktop)
            {
                // Desktop / Editor: no Quest controllers to calibrate. Go straight to the menu.
                state = State.Done;
                Debug.Log("[FortgilaCal] skipped: desktop mode");
                if (UIManager.I != null) UIManager.I.ShowMenu();
                return;
            }
            Begin(false);
        }

        public void BeginRecalibration()
        {
            if (UIManager.I != null) UIManager.I.ShowCalibration();
            Begin(true);
        }

        void Begin(bool fromSettings)
        {
            recal = fromSettings;
            state = State.WaitingHands;
            stateT = 0f; detectT = 0f; waitT = 0f; nextMsgAt = 0f; doneT = 0f;
            captureProgress = 0f; hasPrev = false;
            message = "Hold both controllers in front of you. Point them forward. Palms face down.";
            if (UIManager.I != null) UIManager.I.ShowCalibration();
            Debug.Log("[FortgilaCal] start: waiting for controllers (recal=" + fromSettings + ")");
        }

        public void Retry()
        {
            Begin(recal);
        }

        public void Skip()
        {
            // Safe skip: keep the calibration already loaded from the last session (or the
            // built-in grip -> hand mapping when none was saved). Enter the game.
            state = State.Done;
            doneT = 10f;
            Debug.Log("[FortgilaCal] skipped by user; offsets L=" + rig.calL.eulerAngles.ToString("0.0") + " R=" + rig.calR.eulerAngles.ToString("0.0"));
            if (UIManager.I != null)
            {
                UIManager.I.UpdateCalibration();
                UIManager.I.ShowMenu();
            }
        }

        void Update()
        {
            if (rig == null) rig = VRRig.I;
            if (rig == null || state == State.Done || state == State.Init) return;
            float dt = Time.unscaledDeltaTime;
            leftDetected = rig.leftTracked && rig.left.tracked;
            rightDetected = rig.rightTracked && rig.right.tracked;

            if (state == State.WaitingHands)
            {
                if (leftDetected && rightDetected)
                {
                    detectT += dt;
                    message = "Controllers found. Hold them still, pointing forward, palms down.";
                    if (detectT >= DetectHold)
                    {
                        state = State.Capturing;
                        stateT = 0f; captureProgress = 0f; hasPrev = false;
                        accL = rig.left.anchor.rotation; accR = rig.right.anchor.rotation;
                        message = "Capturing your natural controller pose... hold still.";
                    }
                }
                else
                {
                    detectT = 0f;
                    waitT += dt;
                    if (waitT > WaitTimeout)
                    {
                        state = State.NoControllers;
                        stateT = 0f;
                        message = "CONTROLLERS NOT DETECTED. Check that both controllers are on and paired. Move them in front of the headset. Then press RETRY.";
                        Debug.Log("[FortgilaCal] no controllers detected after " + WaitTimeout + "s (left=" + leftDetected + " right=" + rightDetected + ")");
                    }
                }
                if (UIManager.I != null) UIManager.I.UpdateCalibration();
                return;
            }

            if (state == State.NoControllers)
            {
                // Keep watching: if both controllers appear again, resume automatically.
                if (leftDetected && rightDetected)
                {
                    waitT = 0f; detectT = 0f;
                    state = State.WaitingHands;
                    message = "Controllers found. Hold them still, pointing forward, palms down.";
                    Debug.Log("[FortgilaCal] controllers detected again");
                }
                if (UIManager.I != null) UIManager.I.UpdateCalibration();
                return;
            }

            if (state == State.Capturing)
            {
                if (!leftDetected || !rightDetected)
                {
                    // Tracking lost during capture: go back and wait safely.
                    state = State.WaitingHands; detectT = 0f; waitT = 0f;
                    message = "Controller tracking lost. Move both controllers in front of the headset.";
                    Debug.Log("[FortgilaCal] tracking lost during capture");
                    if (UIManager.I != null) UIManager.I.UpdateCalibration();
                    return;
                }
                Quaternion lr = rig.left.anchor.rotation, rr = rig.right.anchor.rotation;
                if (!hasPrev) { prevL = lr; prevR = rr; hasPrev = true; }
                bool steady = Quaternion.Angle(prevL, lr) < SteadyAngle && Quaternion.Angle(prevR, rr) < SteadyAngle;
                prevL = lr; prevR = rr;
                if (steady)
                {
                    float w = 1f - Mathf.Exp(-10f * dt);
                    accL = Quaternion.Slerp(accL, lr, w);
                    accR = Quaternion.Slerp(accR, rr, w);
                    stateT += dt;
                }
                captureProgress = Mathf.Clamp01(stateT / CaptureTime);
                if (stateT >= CaptureTime)
                {
                    Apply(accL, accR);
                    state = State.Done;
                    doneT = 0f;
                    message = "Both hands aligned. Loading...";
                    Debug.Log("[FortgilaCal] aligned: offL=" + rig.calL.eulerAngles.ToString("0.0") + " offR=" + rig.calR.eulerAngles.ToString("0.0"));
                }
                if (UIManager.I != null) UIManager.I.UpdateCalibration();
                return;
            }
        }

        // Called every frame after state == Done by Update below (handled in LateUpdate so
        // Done state still gets the short confirmation delay).
        void LateUpdate()
        {
            if (state != State.Done) return;
            doneT += Time.unscaledDeltaTime;
            if (doneT >= 0.9f && doneT < 5f)
            {
                doneT = 10f;
                if (UIManager.I != null) UIManager.I.ShowMenu();
            }
        }

        void Apply(Quaternion gripL, Quaternion gripR)
        {
            // Expected natural hand orientation: fingers forward, palm down, seen from
            // the player's facing direction (camera yaw).
            Quaternion yaw = Quaternion.Euler(0f, rig.cam.transform.eulerAngles.y, 0f);
            Quaternion target = yaw;   // bone +Z = forward, bone +Y = up (palm -Y = down)
            Quaternion baseL = gripL * VRRig.HandFromGrip(false);
            Quaternion baseR = gripR * VRRig.HandFromGrip(true);
            Quaternion offL = Quaternion.Inverse(baseL) * target;
            Quaternion offR = Quaternion.Inverse(baseR) * target;
            offL = ClampOffset(offL);
            offR = ClampOffset(offR);
            rig.calL = offL;
            rig.calR = offR;
            rig.hasCalibration = true;
            Save(offL, offR);
            Debug.Log("[FortgilaCal] saved calibration: gripL=" + gripL.eulerAngles.ToString("0.0") + " gripR=" + gripR.eulerAngles.ToString("0.0") +
                      " offL=" + offL.eulerAngles.ToString("0.0") + " offR=" + offR.eulerAngles.ToString("0.0"));
        }

        static Quaternion ClampOffset(Quaternion q)
        {
            float a = Quaternion.Angle(Quaternion.identity, q);
            if (a <= MaxOffsetAngle) return q;
            return Quaternion.Slerp(Quaternion.identity, q, MaxOffsetAngle / a);
        }

        // ---- save / load (PlayerPrefs) ----
        const string KeyL = "fg_calL", KeyR = "fg_calR";

        void Save(Quaternion l, Quaternion r)
        {
            PlayerPrefs.SetFloat(KeyL + "_x", l.x); PlayerPrefs.SetFloat(KeyL + "_y", l.y);
            PlayerPrefs.SetFloat(KeyL + "_z", l.z); PlayerPrefs.SetFloat(KeyL + "_w", l.w);
            PlayerPrefs.SetFloat(KeyR + "_x", r.x); PlayerPrefs.SetFloat(KeyR + "_y", r.y);
            PlayerPrefs.SetFloat(KeyR + "_z", r.z); PlayerPrefs.SetFloat(KeyR + "_w", r.w);
            PlayerPrefs.SetInt("fg_calSet", 1);
            PlayerPrefs.Save();
        }

        void Load()
        {
            if (PlayerPrefs.GetInt("fg_calSet", 0) == 0)
            {
                rig.calL = rig.calR = Quaternion.identity;
                rig.hasCalibration = false;
                Debug.Log("[FortgilaCal] no saved calibration yet; using built-in grip -> hand mapping");
                return;
            }
            rig.calL = new Quaternion(PlayerPrefs.GetFloat(KeyL + "_x", 0f), PlayerPrefs.GetFloat(KeyL + "_y", 0f), PlayerPrefs.GetFloat(KeyL + "_z", 0f), PlayerPrefs.GetFloat(KeyL + "_w", 1f));
            rig.calR = new Quaternion(PlayerPrefs.GetFloat(KeyR + "_x", 0f), PlayerPrefs.GetFloat(KeyR + "_y", 0f), PlayerPrefs.GetFloat(KeyR + "_z", 0f), PlayerPrefs.GetFloat(KeyR + "_w", 1f));
            rig.calL = ClampOffset(rig.calL);
            rig.calR = ClampOffset(rig.calR);
            rig.hasCalibration = true;
            Debug.Log("[FortgilaCal] loaded saved calibration: offL=" + rig.calL.eulerAngles.ToString("0.0") + " offR=" + rig.calR.eulerAngles.ToString("0.0"));
        }
    }
}
