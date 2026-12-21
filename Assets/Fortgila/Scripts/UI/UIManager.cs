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
        VRPanel menuPanel, lobbyPanel, settingsPanel, hudPanel, invPanel, buildPanel, resultsPanel, specPanel;
        // Menu texts
        Text statusText, nameText, urlText, diagText;
        float fpsSmoothed = 72f;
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
            BuildHud();
            BuildInventory();
            BuildBuildPanel();
            BuildResults();
            BuildSpec();
            BuildOverlays();

            pointer = new VRPointer();
            pointer.Init(rig.right.anchor);
            ShowMenu();
        }

        // ------------------------------------------------------------ builders

        void BuildMenu()
        {
            menuPanel = UIFactory.Panel("MainMenu", uiRoot, 760, 900, UIFactory.PanelBg);
            var t = menuPanel.transform;
            UIFactory.Img(t, 40, 26, 680, 6, UIFactory.Accent);
            UIFactory.Label(t, 40, 40, 680, 70, "FORTGILA", 60, TextAnchor.MiddleCenter, UIFactory.TextCol, FontStyle.Bold);
            UIFactory.Label(t, 40, 112, 680, 28, "VR BATTLE ROYALE  ·  30 PLAYERS  ·  ONE ISLAND", 18, TextAnchor.MiddleCenter, UIFactory.Dim);
            statusText = UIFactory.Label(t, 40, 152, 680, 32, "Connecting...", 21, TextAnchor.MiddleCenter, UIFactory.Accent);

            nameText = UIFactory.Label(t, 40, 204, 430, 46, "PLAYER  Player", 21, TextAnchor.MiddleLeft, UIFactory.TextCol);
            UIFactory.Button(menuPanel, 500, 204, 220, 46, "CHANGE", 18, () => OpenKeyboard(1, GameManager.I.PlayerName), UIFactory.RowBg, UIFactory.Accent);
            urlText = UIFactory.Label(t, 40, 258, 450, 46, "SERVER  ws://127.0.0.1:7777", 16, TextAnchor.MiddleLeft, UIFactory.TextCol);
            UIFactory.Button(menuPanel, 500, 258, 220, 46, "CHANGE", 18, () => OpenKeyboard(2, GameManager.I.ServerUrl), UIFactory.RowBg, UIFactory.Accent);

            UIFactory.Button(menuPanel, 40, 336, 680, 88, "PLAY", 38, () => GameManager.I.RequestQueue(), UIFactory.Accent, UIFactory.AccentHover);
            UIFactory.Button(menuPanel, 40, 438, 680, 56, "SETTINGS", 24, () => ShowSettings(true));
            UIFactory.Button(menuPanel, 40, 502, 680, 50, "UPDATE  ·  GITHUB", 20, () => GameManager.I.OpenUpdatePage(), UIFactory.RowBg, UIFactory.Accent);
            UIFactory.Button(menuPanel, 40, 560, 680, 46, "QUIT", 20, () => GameManager.I.QuitGame());
            UIFactory.Label(t, 40, 618, 680, 230,
                "MOVE   swing and push your hands on the ground, walls and trees\n" +
                "CLIMB   grab surfaces and pull yourself up with your hands\n" +
                "FIRE   right TRIGGER      RELOAD   left hand on magazine + GRIP\n" +
                "BUILD   left Y button      BACKPACK   left X button\n" +
                "GRAB LOOT   GRIP near a glowing beacon\n" +
                "TALK   hold left TRIGGER (push to talk)",
                17, TextAnchor.UpperLeft, UIFactory.Dim);
            diagText = UIFactory.Label(t, 40, 856, 680, 30, "XR: ...", 15, TextAnchor.MiddleCenter, UIFactory.Dim);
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
            UIFactory.Label(t, 30, 308, 640, 150,
                "ARM SWING POWER scales how fast hand pushes move you.\n" +
                "Voice chat: hold the left TRIGGER in a match (push to talk).\n" +
                "Everything you hear is generated in real time; there are no audio files.\n" +
                "Change your name and server address in the main menu.",
                17, TextAnchor.UpperLeft, UIFactory.Dim);
            UIFactory.Button(settingsPanel, 30, 470, 640, 64, "BACK", 24, () => ShowSettings(false));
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
            ShowPanel(menuPanel);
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

            // Pointer (right hand). If the right controller is not tracked in XR,
            // fall back to a head-gaze pointer so buttons stay usable.
            var hand = rig.right;
            Vector3 origin, dir;
            bool click;
            if (!rig.desktop && !rig.rightTracked)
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
        public void SetName(string s) { if (nameText != null) nameText.text = "PLAYER  " + s; }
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
