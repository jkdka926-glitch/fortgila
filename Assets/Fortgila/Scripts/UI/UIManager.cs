// All in-game UI: main menu, lobby, settings, HUD, backpack, build palette,
// spectate bar and results. Panels are world-space canvases parented to the
// VR rig, driven by the right-hand VR pointer.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Fortgila
{
    public class UIManager : MonoBehaviour
    {
        public static UIManager I;
        public bool PointerOverUI { get; private set; }
        public bool BuildPanelOpen { get { return buildPanel != null && buildPanel.gameObject.activeSelf; } }
        public bool InventoryOpen { get { return invPanel != null && invPanel.gameObject.activeSelf; } }

        VRRig rig;
        Camera cam;
        VRPointer pointer;
        Transform uiRoot;

        // Panels
        VRPanel menuPanel, lobbyPanel, settingsPanel, hudPanel, invPanel, buildPanel, resultsPanel, specPanel, calPanel;
        Text calLeft, calRight, calMsg;
        // Menu texts
        Text statusText, nameText, urlText, diagText;
        float fpsSmoothed = 72f;
        // Lobby (Fortnite-style main menu)
        Text lobbyName, lobbyStatus;
        Image xpFill, bpFill;
        MonkeyModel lobbyChar;
        Transform lobbyStage;
        Material lobbyGlowMat, lobbyBeamMat, lobbyPlatformMat;
        Light lobbyLight;
        float lobbyGlowPulse;
        // Lobby
        Text lobbyInfo, lobbyCount, lobbyTimer;
        // Settings
        Text settingsText;
        float volume = 1f, armPower = 1.18f;
        // HUD
        Image hpFill, shFill;
        Text hpText, ammoText, weaponText, aliveText, stormText, matsText, buildText, hintText, nearText, specHudText;
        Text[] feed = new Text[3];
        readonly List<string> feedLines = new List<string>();
        float feedUntil;
        GameObject hitmark;
        Transform hitmarkT;
        float hitmarkUntil;
        MeshRenderer damageQuad;
        Material damageMat;
        float damageAlpha;
        // Results
        Text resultsTitle, resultsInfo, resultsStats, resultsPlaces;
        // Spectate
        Text specName, specInfo;
        // Toast
        Text toastText;
        float toastUntil;
        // Inventory buttons
        readonly VRButton[] weaponBtns = new VRButton[5];
        readonly VRButton[] itemBtns = new VRButton[3];
        readonly Text[] itemLabels = new Text[3];
        Text invAmmo, invMats;
        readonly VRButton[] matBtns = new VRButton[3];
        readonly VRButton[] pieceBtns = new VRButton[4];
        // Input
        TouchScreenKeyboard keyboard;
        int keyboardMode; // 1 = name, 2 = server

        public static UIManager Create(VRRig rig)
        {
            var go = new GameObject("UIManager");
            I = go.AddComponent<UIManager>();
            I.rig = rig;
            I.cam = rig.cam;
            I.uiRoot = rig.transform;
            I.Build();
            return I;
        }

        void Build()
        {
            UIFactory.EnsureAssets();
            BuildMenu();
            BuildLobby();
            BuildSettings();
            BuildCalibration();
            BuildHud();
            BuildInventory();
            BuildBuildPanel();
            BuildResults();
            BuildSpec();
            BuildOverlays();

            pointer = new VRPointer();
            pointer.Init(rig.right.anchor);
            // Loading starts with controller calibration (automatic in XR, skipped on desktop).
            ShowCalibration();
        }

        // Controller calibration shown during loading, and again from Settings.
        void BuildCalibration()
        {
            calPanel = UIFactory.Panel("Calibration", uiRoot, 760, 620, UIFactory.PanelBg);
            var t = calPanel.transform;
            UIFactory.Img(t, 24, 22, 712, 5, UIFactory.Accent);
            UIFactory.Label(t, 24, 34, 712, 48, "CONTROLLER CALIBRATION", 34, TextAnchor.MiddleCenter, UIFactory.TextCol, FontStyle.Bold);
            UIFactory.Label(t, 50, 92, 660, 96,
                "1. Hold both Quest controllers in front of you.\n" +
                "2. Point them forward, palms facing down.\n" +
                "3. Keep them still for one second.\n" +
                "Your virtual hands will be matched to your real controllers.",
                19, TextAnchor.UpperLeft, UIFactory.TextCol);
            calLeft = UIFactory.Label(t, 50, 206, 660, 40, "LEFT CONTROLLER:  WAITING", 22, TextAnchor.MiddleLeft, UIFactory.Dim, FontStyle.Bold);
            calRight = UIFactory.Label(t, 50, 250, 660, 40, "RIGHT CONTROLLER:  WAITING", 22, TextAnchor.MiddleLeft, UIFactory.Dim, FontStyle.Bold);
            calMsg = UIFactory.Label(t, 50, 306, 660, 84, "", 20, TextAnchor.MiddleCenter, new Color(1f, 0.9f, 0.45f));
            UIFactory.Button(calPanel, 50, 410, 320, 60, "RETRY", 22, () => { if (ControllerCalibration.I != null) ControllerCalibration.I.Retry(); }, UIFactory.RowBg, UIFactory.AccentHover);
            UIFactory.Button(calPanel, 390, 410, 320, 60, "SKIP FOR NOW", 22, () => { if (ControllerCalibration.I != null) ControllerCalibration.I.Skip(); }, UIFactory.RowBg, UIFactory.AccentHover);
            UIFactory.Label(t, 50, 492, 660, 70,
                "The calibration is saved for future sessions.\nIf the hands look wrong later, press RECALIBRATE CONTROLLERS in SETTINGS.",
                16, TextAnchor.MiddleCenter, UIFactory.Dim);
        }

        public void ShowCalibration()
        {
            HideAllPanels();
            Place(calPanel, 1.0f);
            calPanel.gameObject.SetActive(true);
            UpdateCalibration();
        }

        public void UpdateCalibration()
        {
            if (calPanel == null || !calPanel.gameObject.activeSelf) return;
            var c = ControllerCalibration.I;
            if (c == null) return;
            bool l = c.leftDetected, r = c.rightDetected;
            calLeft.text = "LEFT CONTROLLER:  " + (l ? "DETECTED" : "NOT DETECTED");
            calLeft.color = l ? Green : new Color(1f, 0.45f, 0.4f);
            calRight.text = "RIGHT CONTROLLER:  " + (r ? "DETECTED" : "NOT DETECTED");
            calRight.color = r ? Green : new Color(1f, 0.45f, 0.4f);
            string m = c.message;
            Color col = new Color(1f, 0.9f, 0.45f);
            if (c.state == ControllerCalibration.State.Capturing)
                m = "CAPTURING  " + Mathf.RoundToInt(c.captureProgress * 100f) + "%  — hold still";
            else if (c.state == ControllerCalibration.State.Done)
            {
                m = "BOTH HANDS ALIGNED. LOADING...";
                col = Green;
            }
            else if (c.state == ControllerCalibration.State.NoControllers) col = new Color(1f, 0.45f, 0.4f);
            calMsg.text = m;
            calMsg.color = col;
        }

        // ------------------------------------------------------------ builders

        // Fortnite Chapter 1 style lobby, 1600x900 canvas (1.6 m x 0.9 m in VR).
        // Top navigation bar, left player panel, center 3D gorilla on a glowing
        // platform, right game-mode panel and the big yellow PLAY button.
        // Only PLAY works; every other tab / control is a visual placeholder.
        static readonly Color Navy = new Color(0.020f, 0.035f, 0.080f, 0.985f);
        static readonly Color NavyCard = new Color(0.055f, 0.085f, 0.165f, 0.95f);
        static readonly Color CardLine = new Color(0.11f, 0.16f, 0.28f, 0.95f);
        static readonly Color Gold = new Color(0.99f, 0.79f, 0.10f, 1f);
        static readonly Color GoldHover = new Color(1.00f, 0.89f, 0.34f, 1f);
        static readonly Color GoldDark = new Color(0.070f, 0.085f, 0.140f, 1f);
        static readonly Color Cyan = new Color(0.25f, 0.78f, 1.00f, 1f);
        static readonly Color Green = new Color(0.36f, 0.92f, 0.53f, 1f);

        void BuildMenu()
        {
            menuPanel = UIFactory.Panel("MainMenu", uiRoot, 1600, 900, Navy, 0.00112f);
            var t = menuPanel.transform;
            UIFactory.ImgFill(t, new Color(0.035f, 0.065f, 0.140f, 0.95f), UIFactory.gradientSprite);
            // Floor band + horizon line, like the dark lobby floor in the reference.
            UIFactory.Img(t, 0, 596, 1600, 256, new Color(0.050f, 0.090f, 0.190f, 0.55f));
            UIFactory.Img(t, 0, 596, 1600, 2, new Color(0.30f, 0.52f, 0.90f, 0.35f));

            // ---- top navigation bar ----
            UIFactory.Img(t, 0, 0, 1600, 74, new Color(0.015f, 0.028f, 0.065f, 0.96f));
            UIFactory.Img(t, 0, 72, 1600, 2, new Color(0.99f, 0.79f, 0.10f, 0.75f));
            UIFactory.Label(t, 24, 10, 170, 54, "FORTGILA", 32, TextAnchor.MiddleLeft, UIFactory.TextCol, FontStyle.Bold);
            string[] tabs = { "LOBBY", "BATTLE PASS", "CHALLENGES", "LOCKER", "ITEM SHOP", "PROFILE", "LEADERBOARDS", "STORE" };
            float[] tabW = { 104f, 148f, 148f, 104f, 140f, 118f, 170f, 96f };
            float tx = 200f;
            for (int i = 0; i < tabs.Length; i++)
            {
                if (i == 0)
                    UIFactory.DecoButton(menuPanel, tx, 14, tabW[i], 46, tabs[i], 18, Gold, GoldHover, GoldDark, true);
                else
                    UIFactory.DecoButton(menuPanel, tx, 14, tabW[i], 46, tabs[i], 16, new Color(0.075f, 0.105f, 0.185f, 0.95f), new Color(0.14f, 0.205f, 0.345f, 1f), new Color(0.80f, 0.85f, 0.93f, 1f));
                tx += tabW[i] + 6f;
            }
            // Top-right currency / menu chips (visual only, like the reference).
            UIFactory.Img(t, 1180, 18, 86, 36, new Color(0.06f, 0.10f, 0.20f, 0.95f));
            UIFactory.Img(t, 1188, 25, 22, 22, Cyan);
            UIFactory.Label(t, 1196, 25, 64, 22, "0", 15, TextAnchor.MiddleLeft, UIFactory.TextCol, FontStyle.Bold);
            UIFactory.Img(t, 1274, 18, 86, 36, new Color(0.06f, 0.10f, 0.20f, 0.95f));
            UIFactory.Img(t, 1282, 25, 22, 22, Gold);
            UIFactory.Label(t, 1290, 25, 64, 22, "0", 15, TextAnchor.MiddleLeft, UIFactory.TextCol, FontStyle.Bold);
            UIFactory.DecoButton(menuPanel, 1368, 18, 74, 36, "MENU", 13, new Color(0.08f, 0.12f, 0.22f, 0.95f), new Color(0.16f, 0.24f, 0.40f, 1f), UIFactory.TextCol);
            UIFactory.Label(t, 1450, 22, 134, 28, "SEASON 4", 13, TextAnchor.MiddleRight, new Color(0.85f, 0.74f, 0.42f, 1f), FontStyle.Bold);

            // ---- left: player information ----
            UIFactory.Img(t, 36, 96, 400, 684, new Color(0.035f, 0.060f, 0.125f, 0.92f));
            UIFactory.Img(t, 36, 96, 4, 684, Gold);
            UIFactory.Img(t, 56, 102, 360, 30, new Color(0.09f, 0.15f, 0.28f, 0.95f));
            Icon(t, 62, 106, 22, "S", new Color(0.20f, 0.62f, 0.95f, 1f));
            UIFactory.Label(t, 92, 102, 300, 30, "SEASON 4", 16, TextAnchor.MiddleLeft, UIFactory.TextCol, FontStyle.Bold);
            // Level badge (green, like the reference).
            UIFactory.Img(t, 56, 146, 88, 74, new Color(0.18f, 0.70f, 0.36f, 1f));
            UIFactory.Label(t, 56, 150, 88, 20, "LEVEL", 12, TextAnchor.MiddleCenter, GoldDark, FontStyle.Bold);
            UIFactory.Label(t, 56, 164, 88, 50, "3", 38, TextAnchor.MiddleCenter, GoldDark, FontStyle.Bold);
            nameText = UIFactory.Label(t, 160, 146, 260, 36, "Player", 26, TextAnchor.MiddleLeft, UIFactory.TextCol, FontStyle.Bold);
            UIFactory.Label(t, 160, 182, 260, 22, "ONLINE  ·  READY", 14, TextAnchor.MiddleLeft, Green, FontStyle.Bold);
            // XP progress (full, like the reference).
            UIFactory.Label(t, 56, 234, 190, 20, "XP PROGRESS", 13, TextAnchor.MiddleLeft, UIFactory.Dim, FontStyle.Bold);
            UIFactory.Label(t, 240, 234, 176, 20, "150 / 150", 13, TextAnchor.MiddleRight, UIFactory.TextCol);
            UIFactory.Img(t, 56, 258, 360, 12, new Color(0.09f, 0.13f, 0.23f, 0.95f));
            xpFill = UIFactory.Img(t, 56, 259, 360, 10, Gold);
            xpFill.type = Image.Type.Filled; xpFill.fillMethod = Image.FillMethod.Horizontal; xpFill.fillAmount = 1f;
            // Season card.
            UIFactory.Img(t, 56, 288, 360, 64, NavyCard);
            UIFactory.Img(t, 56, 288, 4, 64, Cyan);
            Icon(t, 70, 302, 34, "B", Gold);
            UIFactory.Label(t, 114, 296, 290, 24, "BATTLE PASS  ·  SEASON 4", 16, TextAnchor.MiddleLeft, UIFactory.TextCol, FontStyle.Bold);
            UIFactory.Label(t, 114, 322, 290, 22, "WEEKLY CHALLENGES AND MORE!", 12, TextAnchor.MiddleLeft, UIFactory.Dim);
            // Battle pass.
            Icon(t, 56, 372, 24, "T", Cyan);
            UIFactory.Label(t, 88, 370, 180, 28, "TIER 1", 15, TextAnchor.MiddleLeft, UIFactory.TextCol, FontStyle.Bold);
            UIFactory.Label(t, 240, 370, 176, 28, "9 / 10", 14, TextAnchor.MiddleRight, Gold, FontStyle.Bold);
            UIFactory.Img(t, 56, 404, 360, 12, new Color(0.09f, 0.13f, 0.23f, 0.95f));
            bpFill = UIFactory.Img(t, 56, 405, 360, 10, Cyan);
            bpFill.type = Image.Type.Filled; bpFill.fillMethod = Image.FillMethod.Horizontal; bpFill.fillAmount = 0.9f;
            UIFactory.Label(t, 56, 422, 360, 18, "1,000 XP TO THE NEXT TIER", 11, TextAnchor.MiddleLeft, UIFactory.Dim);
            // Daily challenges (same rows as the reference).
            UIFactory.Img(t, 56, 452, 360, 28, new Color(0.09f, 0.15f, 0.28f, 0.95f));
            UIFactory.Label(t, 66, 452, 240, 28, "DAILY CHALLENGES", 14, TextAnchor.MiddleLeft, UIFactory.TextCol, FontStyle.Bold);
            UIFactory.Label(t, 290, 452, 118, 28, "RESETS IN 14H", 11, TextAnchor.MiddleRight, UIFactory.Dim);
            Challenge(t, 488, "6", new Color(0.92f, 0.65f, 0.15f), "Place Top 6 in Squads", 0f, "0 / 1");
            Challenge(t, 548, "S", new Color(0.90f, 0.35f, 0.32f), "Sniper Rifle Eliminations", 0f, "0 / 1");
            Challenge(t, 608, "E", new Color(0.30f, 0.75f, 0.45f), "Eliminate Opponents", 0f, "0 / 10");
            // Connection status, server, footer buttons (existing menu features kept).
            statusText = UIFactory.Label(t, 56, 664, 360, 22, "Connecting...", 14, TextAnchor.MiddleLeft, Cyan, FontStyle.Bold);
            urlText = UIFactory.Label(t, 56, 688, 360, 18, "SERVER  ws://127.0.0.1:7777", 11, TextAnchor.MiddleLeft, UIFactory.Dim);
            string[] fLabels = { "NAME", "SERVER", "SETTINGS", "UPDATE", "QUIT" };
            System.Action[] fActions =
            {
                () => OpenKeyboard(1, GameManager.I.PlayerName),
                () => OpenKeyboard(2, GameManager.I.ServerUrl),
                () => ShowSettings(true),
                () => GameManager.I.OpenUpdatePage(),
                () => GameManager.I.QuitGame(),
            };
            for (int i = 0; i < fLabels.Length; i++)
                UIFactory.Button(menuPanel, 56 + i * 73, 714, 70, 42, fLabels[i], 11, fActions[i], CardLine, new Color(0.20f, 0.30f, 0.50f, 1f), UIFactory.AccentSel);
            diagText = UIFactory.Label(t, 56, 760, 360, 18, "XR: ...", 10, TextAnchor.MiddleLeft, UIFactory.Dim);

            // ---- center: character display ----
            UIFactory.ImgSprite(t, 420, 120, 760, 660, new Color(0.15f, 0.42f, 0.88f, 0.42f), UIFactory.radialSprite);
            UIFactory.ImgSprite(t, 430, 470, 740, 330, new Color(0.10f, 0.30f, 0.72f, 0.30f), UIFactory.radialSprite);
            // Empty squad slots around the character (visual only, like the reference).
            float[] slotX = { 438f, 546f, 946f, 1054f };
            for (int i = 0; i < slotX.Length; i++)
                UIFactory.DecoButton(menuPanel, slotX[i], 420, 62, 62, "+", 28, new Color(0.055f, 0.085f, 0.165f, 0.80f), new Color(0.12f, 0.19f, 0.34f, 1f), new Color(0.80f, 0.86f, 0.95f, 1f));
            lobbyName = UIFactory.Label(t, 470, 108, 660, 42, "PLAYER", 30, TextAnchor.MiddleCenter, UIFactory.TextCol, FontStyle.Bold);
            lobbyStatus = UIFactory.Label(t, 470, 148, 660, 24, "Not Ready", 15, TextAnchor.MiddleCenter, new Color(0.85f, 0.88f, 0.94f, 1f), FontStyle.Bold);
            BuildLobbyStage(t);

            // ---- right: game mode panel (reference style) ----
            UIFactory.Img(t, 1164, 96, 400, 556, new Color(0.035f, 0.060f, 0.125f, 0.92f));
            UIFactory.Img(t, 1164, 96, 4, 556, Gold);
            UIFactory.Label(t, 1196, 118, 340, 24, "GAME MODE", 15, TextAnchor.MiddleLeft, UIFactory.Dim, FontStyle.Bold);
            // Large SQUAD selection box.
            UIFactory.Img(t, 1196, 150, 336, 122, new Color(0.075f, 0.120f, 0.225f, 0.96f));
            UIFactory.Img(t, 1196, 150, 336, 4, Gold);
            UIFactory.Label(t, 1216, 170, 300, 58, "SQUAD", 46, TextAnchor.MiddleLeft, UIFactory.TextCol, FontStyle.Bold);
            UIFactory.Label(t, 1216, 232, 300, 24, "4 PLAYERS  ·  30 IN MATCH  ·  BOTS FILL EMPTY SLOTS", 12, TextAnchor.MiddleLeft, Gold, FontStyle.Bold);
            UIFactory.DecoButton(menuPanel, 1196, 286, 336, 46, "CHANGE MODE", 16, new Color(0.11f, 0.17f, 0.31f, 1f), new Color(0.18f, 0.27f, 0.47f, 1f), UIFactory.TextCol);
            // Squad fill row.
            UIFactory.Img(t, 1196, 346, 336, 66, NavyCard);
            UIFactory.Label(t, 1216, 356, 200, 24, "SQUAD FILL", 16, TextAnchor.MiddleLeft, UIFactory.TextCol, FontStyle.Bold);
            UIFactory.Label(t, 1216, 382, 240, 20, "Fill empty slots with players", 11, TextAnchor.MiddleLeft, UIFactory.Dim);
            UIFactory.Img(t, 1454, 364, 58, 28, Gold);
            UIFactory.Label(t, 1454, 365, 58, 26, "ON", 14, TextAnchor.MiddleCenter, GoldDark, FontStyle.Bold);
            UIFactory.Label(t, 1196, 428, 336, 40, "Battle Royale  ·  Build  ·  Last one standing wins", 12, TextAnchor.UpperLeft, UIFactory.Dim);

            // ---- READY button (yellow, dark text, bottom-right like the reference). ----
            UIFactory.Img(t, 1172, 680, 400, 112, new Color(0f, 0f, 0f, 0.45f));
            UIFactory.BrightButton(menuPanel, 1164, 668, 400, 112, "READY", 64, () => GameManager.I.RequestQueue(), Gold, GoldHover, GoldDark);
            UIFactory.Img(t, 1178, 674, 372, 3, new Color(1f, 0.95f, 0.65f, 0.55f));

            // ---- bottom bar (reference style) ----
            UIFactory.Img(t, 0, 852, 1600, 48, new Color(0.012f, 0.022f, 0.050f, 0.96f));
            UIFactory.Img(t, 0, 852, 1600, 2, new Color(0.16f, 0.26f, 0.45f, 0.8f));
            UIFactory.Label(t, 24, 862, 420, 28, "GLOBAL   ·   HOLD TO CHAT", 13, TextAnchor.MiddleLeft, UIFactory.Dim, FontStyle.Bold);
            UIFactory.Label(t, 1080, 862, 496, 28, "INSPECT CHALLENGES   |   NEWS", 13, TextAnchor.MiddleRight, UIFactory.Dim, FontStyle.Bold);
        }

        static void Icon(Transform t, float x, float y, float size, string ch, Color bg)
        {
            UIFactory.Img(t, x, y, size, size, bg);
            UIFactory.Label(t, x, y, size, size, ch, Mathf.RoundToInt(size * 0.58f), TextAnchor.MiddleCenter, new Color(0.04f, 0.06f, 0.12f, 1f), FontStyle.Bold);
        }

        static void Challenge(Transform t, float y, string icon, Color col, string title, float frac, string prog)
        {
            UIFactory.Img(t, 56, y, 360, 54, new Color(0.050f, 0.080f, 0.150f, 0.95f));
            Icon(t, 66, y + 9, 36, icon, col);
            UIFactory.Label(t, 112, y + 5, 190, 22, title, 14, TextAnchor.MiddleLeft, UIFactory.TextCol, FontStyle.Bold);
            UIFactory.Label(t, 286, y + 5, 62, 22, "+500", 12, TextAnchor.MiddleRight, Gold, FontStyle.Bold);
            UIFactory.Img(t, 112, y + 33, 180, 10, new Color(0.09f, 0.13f, 0.23f, 0.95f));
            var f = UIFactory.Img(t, 112, y + 34, 180, 8, col);
            f.type = Image.Type.Filled; f.fillMethod = Image.FillMethod.Horizontal; f.fillAmount = frac;
            UIFactory.Label(t, 238, y + 27, 56, 20, prog, 11, TextAnchor.MiddleLeft, UIFactory.Dim);
            // Empty reward checkbox, like the reference rows.
            UIFactory.Img(t, 372, y + 15, 24, 24, new Color(0.16f, 0.24f, 0.40f, 1f));
            UIFactory.Img(t, 375, y + 18, 18, 18, new Color(0.04f, 0.06f, 0.12f, 1f));
        }

        // 3D character + glowing circular platform in front of the lobby canvas.
        // Canvas units: 1 unit = 1 mm in VR; the panel transform scale (0.001)
        // turns the 1000x-scaled stage meshes back into real metres.
        void BuildLobbyStage(Transform t)
        {
            lobbyStage = new GameObject("LobbyStage").transform;
            lobbyStage.SetParent(t, false);
            lobbyStage.localPosition = new Vector3(0f, -195f, -70f);

            // Character (1.24 m model mesh, scaled to about 0.44 m tall on screen),
            // turned to face the player.
            var cgo = new GameObject("LobbyCharacter").transform;
            cgo.SetParent(lobbyStage, false);
            cgo.localScale = Vector3.one * 340f;
            cgo.localRotation = Quaternion.Euler(0f, 180f, 0f);
            lobbyChar = MonkeyModel.Create(cgo, "PlayerMonkey", new Color(0.68f, 0.58f, 0.46f), true, 1f);
            lobbyChar.idle = true;
            cgo.localPosition = new Vector3(0f, 18f, 10f);

            // Platform: outer glow disc, dark disc, bright ring and a faint light beam.
            lobbyGlowMat = Island.MakeUnlit("LobbyGlowMat", new Color(0.25f, 0.70f, 1.0f), true, 0.40f);
            lobbyPlatformMat = Island.MakeUnlit("LobbyPlatformMat", new Color(0.045f, 0.075f, 0.16f), false, 1f);
            lobbyBeamMat = Island.MakeUnlit("LobbyBeamMat", new Color(0.30f, 0.68f, 1.0f), true, 0.075f);
            var glow = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(glow.GetComponent<Collider>());
            glow.name = "PlatformGlow";
            glow.transform.SetParent(lobbyStage, false);
            glow.transform.localPosition = new Vector3(0f, 2f, 0f);
            glow.transform.localScale = new Vector3(470f, 8f, 470f);
            var gr = glow.GetComponent<MeshRenderer>();
            gr.sharedMaterial = lobbyGlowMat; gr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(disc.GetComponent<Collider>());
            disc.name = "PlatformDisc";
            disc.transform.SetParent(lobbyStage, false);
            disc.transform.localPosition = new Vector3(0f, 10f, 0f);
            disc.transform.localScale = new Vector3(410f, 10f, 410f);
            var dr = disc.GetComponent<MeshRenderer>();
            dr.sharedMaterial = lobbyPlatformMat; dr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var ring = new GameObject("PlatformRing");
            ring.transform.SetParent(lobbyStage, false);
            ring.transform.localPosition = new Vector3(0f, 16f, 0f);
            ring.transform.localScale = Vector3.one * 1000f;
            ring.AddComponent<MeshFilter>().sharedMesh = RingMesh(0.186f, 0.222f, 48);
            var rr = ring.AddComponent<MeshRenderer>();
            rr.sharedMaterial = Island.MakeUnlit("LobbyRingMat", new Color(1.0f, 0.86f, 0.30f), true, 0.95f);
            rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(beam.GetComponent<Collider>());
            beam.name = "PlatformBeam";
            beam.transform.SetParent(lobbyStage, false);
            beam.transform.localPosition = new Vector3(0f, 260f, 0f);
            beam.transform.localScale = new Vector3(350f, 250f, 350f);
            var br = beam.GetComponent<MeshRenderer>();
            br.sharedMaterial = lobbyBeamMat; br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Warm key light for the character only (parented to the panel, off in matches).
            var lgo = new GameObject("LobbyLight");
            lgo.transform.SetParent(lobbyStage, false);
            lgo.transform.localPosition = new Vector3(120f, 260f, -160f);
            lobbyLight = lgo.AddComponent<Light>();
            lobbyLight.type = LightType.Point;
            lobbyLight.range = 2.2f;
            lobbyLight.intensity = 1.1f;
            lobbyLight.color = new Color(1.0f, 0.93f, 0.80f);
            lobbyLight.shadows = LightShadows.None;
        }

        static Mesh RingMesh(float inner, float outer, int segs)
        {
            var v = new List<Vector3>();
            var tri = new List<int>();
            for (int i = 0; i <= segs; i++)
            {
                float a = i / (float)segs * Mathf.PI * 2f;
                float cx = Mathf.Cos(a), cz = Mathf.Sin(a);
                v.Add(new Vector3(cx * inner, 0f, cz * inner));
                v.Add(new Vector3(cx * outer, 0f, cz * outer));
            }
            for (int i = 0; i < segs; i++)
            {
                int a0 = i * 2, b0 = a0 + 1, a1 = a0 + 2, b1 = a0 + 3;
                tri.Add(a0); tri.Add(b0); tri.Add(b1);
                tri.Add(a0); tri.Add(b1); tri.Add(a1);
            }
            var mesh = new Mesh { name = "LobbyRing" };
            mesh.SetVertices(v);
            mesh.SetTriangles(tri, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        void AnimateLobby()
        {
            lobbyGlowPulse += Time.unscaledDeltaTime;
            float p = 0.5f + 0.5f * Mathf.Sin(lobbyGlowPulse * 2.1f);
            if (lobbyGlowMat != null) lobbyGlowMat.SetColor("_BaseColor", new Color(0.25f, 0.70f, 1.0f, 0.30f + p * 0.22f));
            if (lobbyLight != null) lobbyLight.intensity = 1.05f + p * 0.25f;
        }

        void BuildLobby()
        {
            lobbyPanel = UIFactory.Panel("Lobby", uiRoot, 640, 430, UIFactory.PanelBg);
            var t = lobbyPanel.transform;
            UIFactory.Img(t, 24, 22, 592, 5, UIFactory.Accent);
            UIFactory.Label(t, 24, 36, 592, 46, "MATCHMAKING", 34, TextAnchor.MiddleCenter, UIFactory.TextCol, FontStyle.Bold);
            lobbyInfo = UIFactory.Label(t, 24, 96, 592, 36, "Searching for players...", 22, TextAnchor.MiddleCenter, UIFactory.Dim);
            lobbyCount = UIFactory.Label(t, 24, 140, 592, 84, "1 / 30", 60, TextAnchor.MiddleCenter, UIFactory.TextCol, FontStyle.Bold);
            lobbyTimer = UIFactory.Label(t, 24, 236, 592, 36, "Match starts in 8s", 22, TextAnchor.MiddleCenter, UIFactory.Accent);
            UIFactory.Label(t, 24, 280, 592, 36, "Bots fill empty slots so every match has 30 players.", 16, TextAnchor.MiddleCenter, UIFactory.Dim);
            UIFactory.Button(lobbyPanel, 24, 336, 592, 66, "CANCEL", 26, () => GameManager.I.CancelQueue(), UIFactory.RowBg, UIFactory.AccentHover);
        }

        void BuildSettings()
        {
            settingsPanel = UIFactory.Panel("Settings", uiRoot, 700, 560, UIFactory.PanelBg);
            var t = settingsPanel.transform;
            UIFactory.Img(t, 24, 22, 652, 5, UIFactory.Accent);
            UIFactory.Label(t, 24, 36, 652, 46, "SETTINGS", 34, TextAnchor.MiddleCenter, UIFactory.TextCol, FontStyle.Bold);
            settingsText = UIFactory.Label(t, 30, 96, 640, 70, "", 22, TextAnchor.MiddleLeft, UIFactory.TextCol);
            UIFactory.Button(settingsPanel, 460, 162, 90, 52, "-", 30, () => AdjustVolume(-0.1f));
            UIFactory.Button(settingsPanel, 570, 162, 90, 52, "+", 30, () => AdjustVolume(0.1f));
            UIFactory.Label(t, 30, 228, 640, 30, "ARM SWING POWER", 22, TextAnchor.MiddleLeft, UIFactory.TextCol);
            UIFactory.Button(settingsPanel, 460, 228, 90, 52, "-", 30, () => AdjustArm(-0.06f));
            UIFactory.Button(settingsPanel, 570, 228, 90, 52, "+", 30, () => AdjustArm(0.06f));
            UIFactory.Label(t, 30, 300, 640, 84,
                "ARM SWING POWER scales how fast hand pushes move you.\n" +
                "Voice chat: hold the left TRIGGER in a match (push to talk).\n" +
                "Weapon models by vinish.dev (https://vinish.dev/free-3d-models/), CC BY 4.0.",
                16, TextAnchor.UpperLeft, UIFactory.Dim);
            UIFactory.Button(settingsPanel, 30, 388, 640, 56, "RECALIBRATE CONTROLLERS", 22, () => { if (ControllerCalibration.I != null) ControllerCalibration.I.BeginRecalibration(); }, UIFactory.RowBg, UIFactory.AccentHover);
            UIFactory.Button(settingsPanel, 30, 462, 640, 64, "BACK", 24, () => ShowSettings(false));
            RefreshSettings();
        }

        void BuildHud()
        {
            hudPanel = UIFactory.Panel("HUD", cam.transform, 640, 336, new Color(0.03f, 0.045f, 0.07f, 0.62f), 0.00105f, false);
            var t = hudPanel.transform;
            hudPanel.transform.localPosition = new Vector3(-0.52f, -0.44f, 0.85f);
            hudPanel.transform.localRotation = Quaternion.identity;

            hpText = UIFactory.Label(t, 16, 8, 320, 28, "HP 100", 21, TextAnchor.MiddleLeft, UIFactory.TextCol, FontStyle.Bold);
            UIFactory.Img(t, 16, 40, 330, 22, new Color(0.1f, 0.12f, 0.15f, 0.95f));
            hpFill = UIFactory.Img(t, 18, 42, 326, 18, new Color(0.25f, 0.85f, 0.35f));
            hpFill.type = Image.Type.Filled; hpFill.fillMethod = Image.FillMethod.Horizontal; hpFill.fillAmount = 1f;
            UIFactory.Img(t, 16, 68, 330, 12, new Color(0.1f, 0.12f, 0.15f, 0.95f));
            shFill = UIFactory.Img(t, 18, 70, 326, 8, new Color(0.3f, 0.65f, 1f));
            shFill.type = Image.Type.Filled; shFill.fillMethod = Image.FillMethod.Horizontal; shFill.fillAmount = 0f;

            ammoText = UIFactory.Label(t, 356, 4, 268, 52, "-- / --", 42, TextAnchor.MiddleRight, UIFactory.TextCol, FontStyle.Bold);
            weaponText = UIFactory.Label(t, 356, 58, 268, 26, "", 18, TextAnchor.MiddleRight, UIFactory.Dim);
            aliveText = UIFactory.Label(t, 16, 90, 320, 24, "ALIVE 30", 19, TextAnchor.MiddleLeft, UIFactory.TextCol, FontStyle.Bold);
            stormText = UIFactory.Label(t, 16, 116, 330, 24, "STORM --", 18, TextAnchor.MiddleLeft, new Color(0.85f, 0.7f, 1f));
            matsText = UIFactory.Label(t, 16, 142, 330, 24, "WOOD 0  BRICK 0  METAL 0", 17, TextAnchor.MiddleLeft, UIFactory.Dim);
            buildText = UIFactory.Label(t, 16, 170, 608, 24, "", 18, TextAnchor.MiddleLeft, UIFactory.Accent, FontStyle.Bold);
            hintText = UIFactory.Label(t, 16, 196, 608, 26, "", 18, TextAnchor.MiddleLeft, new Color(1f, 0.9f, 0.45f));
            nearText = UIFactory.Label(t, 16, 222, 608, 26, "", 18, TextAnchor.MiddleLeft, new Color(0.6f, 1f, 0.7f));
            for (int i = 0; i < 3; i++)
                feed[i] = UIFactory.Label(t, 356, 92 + i * 22, 268, 22, "", 15, TextAnchor.MiddleRight, new Color(1f, 0.82f, 0.7f));
            specHudText = UIFactory.Label(t, 16, 300, 608, 28, "", 20, TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.4f), FontStyle.Bold);

            // Hit marker (camera-locked small cross) and damage flash quad.
            hitmark = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(hitmark.GetComponent<Collider>());
            hitmark.name = "HitMarker";
            hitmark.transform.SetParent(cam.transform, false);
            hitmark.transform.localPosition = new Vector3(0, 0, 0.45f);
            hitmark.transform.localScale = new Vector3(0.012f, 0.012f, 0.002f);
            hitmark.GetComponent<MeshRenderer>().sharedMaterial = Island.MakeUnlit("HitmarkMat", new Color(1f, 0.9f, 0.2f), false, 1f);
            hitmark.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            hitmark.SetActive(false);
            hitmarkT = hitmark.transform;

            var dq = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(dq.GetComponent<Collider>());
            dq.name = "DamageFlash";
            dq.transform.SetParent(cam.transform, false);
            dq.transform.localPosition = new Vector3(0, 0, 0.4f);
            dq.transform.localScale = new Vector3(1.2f, 0.9f, 1f);
            damageMat = Island.MakeUnlit("DamageMat", new Color(0.9f, 0.05f, 0.05f), true, 0.0f);
            damageQuad = dq.GetComponent<MeshRenderer>();
            damageQuad.sharedMaterial = damageMat;
            damageQuad.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            dq.SetActive(false);
        }

        void BuildInventory()
        {
            invPanel = UIFactory.Panel("Backpack", uiRoot, 820, 620, UIFactory.PanelBg);
            var t = invPanel.transform;
            UIFactory.Img(t, 24, 18, 772, 5, UIFactory.Accent);
            UIFactory.Label(t, 24, 28, 772, 44, "BACKPACK", 32, TextAnchor.MiddleLeft, UIFactory.TextCol, FontStyle.Bold);
            for (int i = 0; i < 5; i++)
            {
                int idx = i;
                weaponBtns[i] = UIFactory.Button(invPanel, 24 + i * 156, 86, 148, 64, "EMPTY", 18, () => OnWeaponSlot(idx), UIFactory.RowBg, UIFactory.AccentHover, UIFactory.AccentSel);
            }
            string[] itemNames = { "BANDAGE", "MEDKIT", "SHIELD" };
            for (int i = 0; i < 3; i++)
            {
                string it = Proto.HealItems[i];
                int idx = i;
                UIFactory.Img(t, 24 + i * 258, 168, 252, 80, UIFactory.RowBg);
                itemLabels[i] = UIFactory.Label(t, 36 + i * 258, 174, 230, 30, itemNames[i] + " x0", 20, TextAnchor.MiddleLeft, UIFactory.TextCol, FontStyle.Bold);
                itemBtns[i] = UIFactory.Button(invPanel, 24 + i * 258 + 140, 204, 110, 38, "USE", 18, () => GameManager.I.RequestUse(it), UIFactory.Accent, UIFactory.AccentHover);
            }
            invAmmo = UIFactory.Label(t, 24, 262, 772, 30, "", 20, TextAnchor.MiddleLeft, UIFactory.TextCol);
            invMats = UIFactory.Label(t, 24, 296, 772, 30, "", 20, TextAnchor.MiddleLeft, UIFactory.TextCol);
            UIFactory.Label(t, 24, 334, 772, 52,
                "Point with your right hand and press TRIGGER to click.\nPick weapons, ammo, heals and materials up with GRIP near a glowing beacon.",
                16, TextAnchor.UpperLeft, UIFactory.Dim);
            UIFactory.Button(invPanel, 24, 400, 250, 54, "DROP WOOD", 18, () => GameManager.I.RequestDrop("wood"));
            UIFactory.Button(invPanel, 285, 400, 250, 54, "DROP BRICK", 18, () => GameManager.I.RequestDrop("brick"));
            UIFactory.Button(invPanel, 546, 400, 250, 54, "DROP METAL", 18, () => GameManager.I.RequestDrop("metal"));
            UIFactory.Button(invPanel, 24, 474, 772, 56, "DROP HELD WEAPON", 20, () => GameManager.I.RequestDropHeld(), UIFactory.RowBg, UIFactory.AccentHover);
            UIFactory.Button(invPanel, 24, 542, 772, 62, "CLOSE", 24, ToggleInventory, UIFactory.RowBg, UIFactory.AccentHover);
        }

        void BuildBuildPanel()
        {
            buildPanel = UIFactory.Panel("BuildPalette", uiRoot, 560, 480, UIFactory.PanelBg);
            var t = buildPanel.transform;
            UIFactory.Img(t, 20, 16, 520, 5, UIFactory.Accent);
            UIFactory.Label(t, 20, 26, 520, 42, "BUILD", 32, TextAnchor.MiddleLeft, UIFactory.TextCol, FontStyle.Bold);
            for (int i = 0; i < 4; i++)
            {
                string k = Proto.BuildKinds[i];
                float x = 20 + (i % 2) * 270, y = 80 + (i / 2) * 76;
                pieceBtns[i] = UIFactory.Button(buildPanel, x, y, 250, 64, k.ToUpper(), 22, () => GameManager.I.SelectBuildKind(k), UIFactory.RowBg, UIFactory.AccentHover, UIFactory.AccentSel);
            }
            for (int i = 0; i < 3; i++)
            {
                string m = Proto.BuildMats[i];
                matBtns[i] = UIFactory.Button(buildPanel, 20 + i * 180, 244, 160, 58, m.ToUpper(), 20, () => GameManager.I.SelectBuildMat(m), UIFactory.RowBg, UIFactory.AccentHover, UIFactory.AccentSel);
            }
            UIFactory.Label(t, 20, 314, 520, 28, "EACH PIECE COSTS 10 MATERIALS", 17, TextAnchor.MiddleLeft, UIFactory.Dim);
            UIFactory.Label(t, 20, 346, 520, 54, "TRIGGER  place    GRIP  rotate 90°\nA button  edit your wall (door / window)", 16, TextAnchor.UpperLeft, UIFactory.Dim);
            UIFactory.Button(buildPanel, 20, 408, 520, 58, "EXIT BUILD MODE", 22, () => GameManager.I.ToggleBuild(), UIFactory.RowBg, UIFactory.AccentHover);
        }

        void BuildResults()
        {
            resultsPanel = UIFactory.Panel("Results", uiRoot, 720, 460, UIFactory.PanelBg);
            var t = resultsPanel.transform;
            UIFactory.Img(t, 30, 26, 660, 6, UIFactory.Accent);
            resultsTitle = UIFactory.Label(t, 30, 44, 660, 76, "VICTORY", 56, TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.3f), FontStyle.Bold);
            resultsInfo = UIFactory.Label(t, 30, 130, 660, 44, "", 26, TextAnchor.MiddleCenter, UIFactory.TextCol);
            resultsStats = UIFactory.Label(t, 30, 184, 660, 40, "", 22, TextAnchor.MiddleCenter, UIFactory.Dim);
            resultsPlaces = UIFactory.Label(t, 60, 236, 600, 100, "", 17, TextAnchor.UpperCenter, UIFactory.Dim);
            UIFactory.Button(resultsPanel, 40, 364, 640, 72, "RETURN TO MENU", 26, () => GameManager.I.ReturnToMenu(), UIFactory.Accent, UIFactory.AccentHover);
        }

        void BuildSpec()
        {
            specPanel = UIFactory.Panel("Spectate", uiRoot, 560, 210, UIFactory.PanelBg);
            var t = specPanel.transform;
            UIFactory.Label(t, 20, 14, 520, 30, "ELIMINATED  ·  SPECTATING", 20, TextAnchor.MiddleCenter, UIFactory.Dim);
            specName = UIFactory.Label(t, 20, 48, 520, 44, "", 30, TextAnchor.MiddleCenter, UIFactory.TextCol, FontStyle.Bold);
            specInfo = UIFactory.Label(t, 20, 96, 520, 28, "Left hand Y / X: previous / next player", 15, TextAnchor.MiddleCenter, UIFactory.Dim);
            UIFactory.Button(specPanel, 20, 140, 160, 48, "PREV", 18, () => GameManager.I.SpectateStep(-1));
            UIFactory.Button(specPanel, 200, 140, 160, 48, "NEXT", 18, () => GameManager.I.SpectateStep(1));
            UIFactory.Button(specPanel, 380, 140, 160, 48, "LEAVE", 18, () => GameManager.I.LeaveMatch(), UIFactory.RowBg, UIFactory.AccentHover);
        }

        void BuildOverlays()
        {
            toastText = UIFactory.Label(uiRoot, 0, 0, 10, 10, "", 10, TextAnchor.MiddleCenter, Color.white);
            Destroy(toastText.gameObject);
        }

        // ------------------------------------------------------------ state changes

        void ShowPanel(VRPanel p)
        {
            if (p == null) return;
            Place(p, 1.2f);
            p.gameObject.SetActive(true);
        }

        // Put a world panel in front of the player at chest height, facing them.
        void Place(VRPanel p, float z)
        {
            if (p == null) return;
            p.transform.SetParent(uiRoot, false);
            p.transform.localPosition = new Vector3(0f, 1.42f, z);
            p.transform.localRotation = Quaternion.identity;
        }

        public void ShowMenu()
        {
            HideAllPanels();
            menuPanel.transform.SetParent(uiRoot, false);
            menuPanel.transform.localPosition = new Vector3(0f, 1.50f, 0.90f);
            menuPanel.transform.localRotation = Quaternion.identity;
            menuPanel.gameObject.SetActive(true);
            if (lobbyChar != null) lobbyChar.idle = true;
        }

        public void ShowLobby()
        {
            HideAllPanels();
            ShowPanel(lobbyPanel);
        }

        public void ShowSettings(bool on)
        {
            if (on) Place(settingsPanel, 1.14f);
            settingsPanel.gameObject.SetActive(on);
        }

        public void ShowResults(bool won, int placement, string winner, int kills)
        {
            HideAllPanels();
            resultsTitle.text = won ? "VICTORY ROYALE" : "ELIMINATED";
            resultsTitle.color = won ? new Color(1f, 0.85f, 0.3f) : new Color(1f, 0.45f, 0.4f);
            resultsInfo.text = won ? "You are the last player standing!" : "Winner: " + winner;
            resultsStats.text = "PLACEMENT  #" + placement + "  /  30        KILLS  " + kills;
            resultsPlaces.text = "";
            ShowPanel(resultsPanel);
            hudPanel.gameObject.SetActive(false);
        }

        public void SetPlacements(PlacementInfo[] placements)
        {
            if (placements == null) return;
            var sb = new System.Text.StringBuilder();
            int n = Mathf.Min(5, placements.Length);
            for (int i = 0; i < n; i++)
            {
                sb.Append("#").Append(placements[i].placement).Append("  ").Append(placements[i].name).Append(placements[i].bot ? "  (bot)" : "");
                if (i < n - 1) sb.Append("      ");
            }
            resultsPlaces.text = sb.ToString();
        }

        public void HideAllPanels()
        {
            menuPanel.gameObject.SetActive(false);
            lobbyPanel.gameObject.SetActive(false);
            settingsPanel.gameObject.SetActive(false);
            if (calPanel != null) calPanel.gameObject.SetActive(false);
            invPanel.gameObject.SetActive(false);
            buildPanel.gameObject.SetActive(false);
            resultsPanel.gameObject.SetActive(false);
            specPanel.gameObject.SetActive(false);
            hudPanel.gameObject.SetActive(false);
        }

        public void EnterMatch()
        {
            HideAllPanels();
            hudPanel.gameObject.SetActive(true);
            feedLines.Clear(); feedUntil = 0f;
            hintText.text = ""; nearText.text = ""; specHudText.text = "";
        }

        public void ShowSpectate()
        {
            HideAllPanels();
            hudPanel.gameObject.SetActive(true);
            ShowPanel(specPanel);
        }

        public void ToggleInventory()
        {
            bool on = !invPanel.gameObject.activeSelf;
            if (on) { buildPanel.gameObject.SetActive(false); Place(invPanel, 1.14f); RefreshInventory(); }
            invPanel.gameObject.SetActive(on);
        }

        public void ToggleBuildPanel()
        {
            bool on = !buildPanel.gameObject.activeSelf;
            GameManager.I.ToggleBuild();
            if (on) { invPanel.gameObject.SetActive(false); Place(buildPanel, 1.14f); RefreshBuildPanel(); }
            buildPanel.gameObject.SetActive(on);
        }

        public void CloseWorldPanels()
        {
            invPanel.gameObject.SetActive(false);
            buildPanel.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------ updates

        public void Tick()
        {
            if (rig == null) return;
            if (keyboard != null && TouchScreenKeyboard.isSupported)
            {
                TouchScreenKeyboard.Status st = TouchScreenKeyboard.Status.Visible;
                try { st = keyboard.status; } catch { st = TouchScreenKeyboard.Status.Canceled; }
                if (st != TouchScreenKeyboard.Status.Visible)
                {
                    if (st == TouchScreenKeyboard.Status.Done)
                    {
                        if (keyboardMode == 1) GameManager.I.SetPlayerName(keyboard.text);
                        else if (keyboardMode == 2) GameManager.I.SetServerUrl(keyboard.text);
                    }
                    keyboard = null;
                }
            }
            else if (keyboard != null) keyboard = null;

            // Pointer (right hand). On desktop (mouse) the ray follows the mouse
            // cursor. If the right controller is not tracked in XR, fall back to
            // a head-gaze pointer so buttons stay usable.
            var hand = rig.right;
            Vector3 origin, dir;
            bool click;
            if (rig.desktop && Cursor.lockState != CursorLockMode.Locked)
            {
                Ray mr = cam.ScreenPointToRay(Input.mousePosition);
                origin = mr.origin;
                dir = mr.direction;
                click = hand.triggerDown || Input.GetMouseButtonDown(0);
            }
            else if (!rig.desktop && !rig.rightTracked)
            {
                origin = rig.cam.transform.position;
                dir = rig.cam.transform.forward;
                click = hand.triggerDown || rig.left.triggerDown;
            }
            else
            {
                origin = hand.worldPos + rig.AimDir(hand) * 0.03f;
                dir = rig.AimDir(hand);
                click = hand.triggerDown;
            }
            pointer.Tick(hand, origin, dir, click);
            PointerOverUI = pointer.overUI;
            if (diagText != null)
            {
                if (Time.deltaTime > 0.0001f) fpsSmoothed = Mathf.Lerp(fpsSmoothed, 1f / Time.deltaTime, 0.05f);
                diagText.text = rig.xrModeText + "   ·   " + Mathf.RoundToInt(fpsSmoothed) + " FPS";
            }
            if (menuPanel != null && menuPanel.gameObject.activeSelf) AnimateLobby();

            float now = Time.time;
            if (hitmark.activeSelf && now > hitmarkUntil) hitmark.SetActive(false);
            if (damageQuad.gameObject.activeSelf)
            {
                damageAlpha = Mathf.Max(0f, damageAlpha - Time.deltaTime * 1.6f);
                damageMat.SetColor("_BaseColor", new Color(0.9f, 0.05f, 0.05f, damageAlpha));
                if (damageAlpha <= 0.001f) damageQuad.gameObject.SetActive(false);
            }
            if (hudPanel.gameObject.activeSelf) UpdateHud();
            if (invPanel.gameObject.activeSelf && now > nextInvRefresh) { nextInvRefresh = now + 0.15f; RefreshInventory(); }
            if (buildPanel.gameObject.activeSelf && now > nextBuildRefresh) { nextBuildRefresh = now + 0.15f; RefreshBuildPanel(); }
        }
        float nextInvRefresh, nextBuildRefresh;

        void UpdateHud()
        {
            var gm = GameManager.I;
            var pl = gm != null ? gm.player : null;
            if (pl == null) return;
            hpText.text = "HP " + pl.hp + (pl.sh > 0 ? "   +" + pl.sh + " SHIELD" : "");
            hpFill.fillAmount = Mathf.Clamp01(pl.hp / 100f);
            hpFill.color = pl.hp > 50 ? new Color(0.25f, 0.85f, 0.35f) : pl.hp > 25 ? new Color(0.95f, 0.75f, 0.2f) : new Color(0.95f, 0.25f, 0.2f);
            shFill.fillAmount = Mathf.Clamp01(pl.sh / 50f);

            var wc = pl.weapons;
            if (wc != null && wc.Held && Proto.Weapons.TryGetValue(wc.key, out var def))
            {
                int mag = pl.inv.Mag(wc.key);
                int reserve = Mathf.Max(0, pl.inv.Reserve(wc.key) - mag);
                ammoText.text = mag + " / " + reserve;
                ammoText.color = mag == 0 ? new Color(1f, 0.4f, 0.35f) : UIFactory.TextCol;
                weaponText.text = def.display.ToUpper() + (wc.state != WeaponController.RState.Ready ? "  ·  " + wc.state : "");
            }
            else
            {
                ammoText.text = "—";
                weaponText.text = "NO WEAPON";
            }
            aliveText.text = "ALIVE  " + gm.alive;
            float t = Mathf.Max(0f, gm.stormTimer);
            stormText.text = gm.stormInside ? "STORM  " + FormatTime(t) + "   SAFE" : "STORM  " + FormatTime(t) + "   OUTSIDE — GET INSIDE!";
            stormText.color = gm.stormInside ? new Color(0.8f, 0.7f, 1f) : new Color(1f, 0.45f, 0.4f);
            matsText.text = "WOOD " + pl.inv.mats[0] + "   BRICK " + pl.inv.mats[1] + "   METAL " + pl.inv.mats[2];
            var bs = BuildSystem.I;
            buildText.text = bs != null && bs.active ? "BUILD MODE: " + bs.kind.ToUpper() + " (" + bs.mat.ToUpper() + ") — TRIGGER to place, GRIP to rotate" : "";
            string hint = wc != null && wc.Held ? wc.hint : "";
            hintText.text = hint;
            nearText.text = gm.nearPickupLabel;
            specHudText.text = gm.spectatingLabel;

            for (int i = 0; i < 3; i++)
            {
                int idx = feedLines.Count - 1 - i;
                feed[i].text = idx >= 0 ? feedLines[idx] : "";
            }
        }

        static string FormatTime(float s)
        {
            int sec = Mathf.CeilToInt(Mathf.Max(0f, s));
            return (sec / 60) + ":" + (sec % 60).ToString("00");
        }

        void RefreshInventory()
        {
            var pl = GameManager.I != null ? GameManager.I.player : null;
            if (pl == null) return;
            var inv = pl.inv;
            for (int i = 0; i < 5; i++)
            {
                bool has = i < inv.weapons.Count;
                string w = has ? inv.weapons[i] : "";
                weaponBtns[i].SetLabel(has ? Proto.Weapons[w].display.ToUpper() + "\n" + inv.Mag(w) + " / " + inv.Reserve(w) : "EMPTY");
                weaponBtns[i].SetInteractable(has);
                weaponBtns[i].SetSelected(has && pl.inv.held == w);
            }
            string[] names = { "BANDAGE", "MEDKIT", "SHIELD" };
            for (int i = 0; i < 3; i++)
            {
                itemLabels[i].text = names[i] + " x" + inv.items[i];
                itemBtns[i].SetInteractable(inv.items[i] > 0);
            }
            invAmmo.text = "AMMO    LIGHT " + inv.ammo[0] + "    MEDIUM " + inv.ammo[1] + "    HEAVY " + inv.ammo[2] + "    SHELL " + inv.ammo[3];
            invMats.text = "MATERIALS    WOOD " + inv.mats[0] + "    BRICK " + inv.mats[1] + "    METAL " + inv.mats[2];
        }

        void RefreshBuildPanel()
        {
            var bs = BuildSystem.I;
            if (bs == null) return;
            for (int i = 0; i < 4; i++) pieceBtns[i].SetSelected(bs.kind == Proto.BuildKinds[i]);
            for (int i = 0; i < 3; i++) matBtns[i].SetSelected(bs.mat == Proto.BuildMats[i]);
        }

        void RefreshSettings()
        {
            settingsText.text = "MASTER VOLUME   " + Mathf.RoundToInt(volume * 100f) + "%\n\n\n\nARM SWING POWER   " + armPower.ToString("0.00") + "x";
        }

        void AdjustVolume(float d)
        {
            volume = Mathf.Clamp01(volume + d);
            AudioListener.volume = volume;
            RefreshSettings();
        }

        void AdjustArm(float d)
        {
            armPower = Mathf.Clamp(armPower + d, 0.6f, 1.6f);
            GorillaPlayer.IgnoreArmPower = armPower;
            RefreshSettings();
        }

        // ------------------------------------------------------------ events from game

        public void OnWeaponSlot(int idx)
        {
            var pl = GameManager.I.player;
            if (idx < pl.inv.weapons.Count) pl.EquipWeapon(pl.inv.weapons[idx]);
        }

        public void SetStatus(string s) { if (statusText != null) statusText.text = s; }
        public void SetName(string s)
        {
            if (nameText != null) nameText.text = s;
            if (lobbyName != null) lobbyName.text = (s ?? "PLAYER").ToUpperInvariant();
        }
        public void SetUrl(string s) { if (urlText != null) urlText.text = "SERVER  " + (s == GameManager.LocalUrl ? "STANDALONE (this device)" : s); }

        public void SetLobby(int count, int startsInMs)
        {
            lobbyCount.text = count + " / 30";
            if (count <= 1) lobbyInfo.text = "Waiting for players...";
            else lobbyInfo.text = count + " players ready";
            float s = Mathf.Max(0f, startsInMs / 1000f);
            lobbyTimer.text = "Match starts in " + s.ToString("0.0") + "s";
        }

        public void OnHitmark(bool head, bool killed)
        {
            hitmark.SetActive(true);
            hitmarkUntil = Time.time + 0.12f;
            float sc = killed ? 0.022f : head ? 0.016f : 0.012f;
            hitmarkT.localScale = new Vector3(sc, sc, 0.002f);
            AudioBank.Play2D(killed ? "kill" : "hit", 0.6f);
        }

        public void OnLocalDamaged(int amount, float[] dir)
        {
            damageAlpha = Mathf.Clamp01(damageAlpha + 0.25f + amount * 0.01f);
            damageQuad.gameObject.SetActive(true);
            damageMat.SetColor("_BaseColor", new Color(0.9f, 0.05f, 0.05f, damageAlpha));
        }

        public void OnLocalHealed()
        {
            damageAlpha = 0f;
            AudioBank.Play2D("heal", 0.7f);
        }

        public void AddFeed(string line)
        {
            feedLines.Add(line);
            if (feedLines.Count > 8) feedLines.RemoveAt(0);
        }

        public void Toast(string msg)
        {
            hintText.text = msg;
            toastUntil = Time.time + 2f;
        }

        public void SetSpectate(string name, string info)
        {
            specName.text = name;
            specInfo.text = info;
        }

        public void OpenKeyboard(int mode, string initial)
        {
            if (!TouchScreenKeyboard.isSupported) { Toast("Edit name and server in the settings file or on a touch device"); return; }
            keyboardMode = mode;
            keyboard = TouchScreenKeyboard.Open(initial ?? "", mode == 1 ? TouchScreenKeyboardType.Default : TouchScreenKeyboardType.URL, false, false, false, false, mode == 1 ? "Player name" : "Server address (ws://host:port)");
        }

        public float Volume { get { return volume; } }
        public float ArmPower { get { return armPower; } }
    }
}
