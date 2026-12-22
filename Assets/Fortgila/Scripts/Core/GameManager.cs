// Central client glue: builds the whole runtime scene, owns the network
// connection and match state machine, and routes server messages to the
// movement, weapon, building, loot, UI and voice systems.
using System.Collections.Generic;
using UnityEngine;

namespace Fortgila
{
    public enum GameState { Menu, Queued, Playing, Spectating, Results }

    public class GameManager : MonoBehaviour
    {
        public static GameManager I;
        public const string DefaultUrl = "ws://127.0.0.1:7777";
        // Standalone mode: the match server runs inside this app (no internet needed).
        public const string LocalUrl = "local";
        public bool LocalMode { get { return net != null && net.IsLocal; } }

        [Header("State")]
        public GameState state = GameState.Menu;
        public PlayerController player;
        public VRRig rig;
        public NetClient net;
        public int myId;
        public int alive = 30;
        public bool stormInside = true;
        public float stormTimer;
        public string nearPickupLabel = "";
        public string spectatingLabel = "";

        public string PlayerName { get; private set; } = "Player";
        public string ServerUrl { get; private set; } = DefaultUrl;

        StormState storm;
        int spectateId = -1;
        float reconnectAt;
        bool welcomed, helloSent;
        bool autoTest, autoQueued;
        int snapCount;
        bool testLoggedStart, testLoggedSnaps;
        bool debugSpawn;
        float debugX, debugZ, debugYaw;

        // Storm wall visual (a large transparent cylinder).
        GameObject stormWall;
        Material stormMat;

        // ------------------------------------------------------------ bootstrap

        void Awake()
        {
            I = this;
            Application.targetFrameRate = 72;
            QualitySettings.vSyncCount = 0;

            PlayerName = PlayerPrefs.GetString("fg_name", "Player");
            // On the headset the game is standalone by default: the match runs on the device.
            string defUrl = Application.platform == RuntimePlatform.Android ? LocalUrl : DefaultUrl;
            ServerUrl = PlayerPrefs.GetString("fg_url", defUrl);
            autoTest = HasArg("-fortgilaTest");
            if (HasArg("-fortgilaLocal") || HasArg("-fortgilaFastStorm")) { ServerUrl = LocalUrl; autoTest = autoTest || HasArg("-fortgilaFastStorm"); }
            if (autoTest) PlayerName = "TestPilot";
            if (HasArg("-fortgilaScript")) gameObject.AddComponent<AutoPilot>();

            AudioBank.Init(transform);
            Fx.Init(transform);
            rig = VRRig.Create(transform);
            Island.Create(transform);

            // Network
            var ngo = new GameObject("NetClient");
            ngo.transform.SetParent(transform, false);
            net = ngo.AddComponent<NetClient>();
            net.OnJson = OnJson;
            net.OnBinary = OnBinary;
            net.OnStatus = OnStatus;

            // Player lives on the rig root so transform.position is the body.
            player = rig.gameObject.AddComponent<PlayerController>();
            player.Init(rig, net);

            UIManager.Create(rig);
            ControllerCalibration.Create(transform, rig);
            BuildSystem.Create(transform);
            LootManager.Create(transform);
            RemotePlayers.Create(transform);
            var vgo = new GameObject("VoiceChat");
            vgo.transform.SetParent(transform, false);
            var voice = vgo.AddComponent<VoiceChat>();
            voice.Init(net);

            BuildStormWall();

            // Initial spawn area (beach camp) while in the menu.
            rig.transform.position = Island.SafeSpawn(40f, -345f, 0.1f);
            rig.transform.rotation = Quaternion.Euler(0f, 20f, 0f);
            // Test helper: -fortgilaSpawn x,z,yaw moves the menu viewpoint (screenshots).
            string[] cli = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < cli.Length - 1; i++)
            {
                if (cli[i] != "-fortgilaSpawn") continue;
                string[] parts = cli[i + 1].Split(',');
                if (parts.Length >= 2 && float.TryParse(parts[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float sx) &&
                    float.TryParse(parts[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float sz))
                {
                    float syaw = 0f;
                    if (parts.Length >= 3) float.TryParse(parts[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out syaw);
                    rig.transform.position = Island.SafeSpawn(sx, sz, 0.1f);
                    rig.transform.rotation = Quaternion.Euler(0f, syaw, 0f);
                    debugSpawn = true;
                    debugX = sx; debugZ = sz; debugYaw = syaw;
                }
            }
            player.Disable();

            UIManager.I.SetName(PlayerName);
            UIManager.I.SetUrl(ServerUrl);
            UIManager.I.SetStatus("Connecting...");
        }

        void Start()
        {
            Connect();
            if (autoTest)
            {
                Debug.Log("[FortgilaTest] boot ok, target " + ServerUrl + " local=" + net.IsLocal);
                Cursor.lockState = CursorLockMode.None;
                // Test builds: show the player collision shapes (body + hand spheres).
                PlayerColliderDebug.Attach(rig.gameObject);
            }
        }

        static bool HasArg(string a)
        {
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++) if (args[i] == a) return true;
            return false;
        }

        void Connect()
        {
            helloSent = false;
            welcomed = false;
            UIManager.I.SetStatus("Connecting...");
            net.Connect(ServerUrl);
        }

        void OnStatus(bool ok, string msg)
        {
            if (ok)
            {
                if (!helloSent) { helloSent = true; net.SendHello(PlayerName); }
                UIManager.I.SetStatus("Connected — ready to play");
                return;
            }
            UIManager.I.SetStatus("Disconnected — retrying...");
            if (state == GameState.Queued || state == GameState.Playing || state == GameState.Spectating || state == GameState.Results)
                ReturnToMenu();
            reconnectAt = Time.unscaledTime + 2.5f;
        }

        // ------------------------------------------------------------ update

        void Update()
        {
            float dt = Time.deltaTime;
            float udt = Time.unscaledDeltaTime;

            rig.Tick(dt);
            if (UIManager.I != null) UIManager.I.Tick();

            var build = BuildSystem.I;
            if (player != null && build != null && player.alive && player.inputEnabled)
                build.TickGhost(player);

            if (player != null) player.Tick(dt);
            if (VoiceChat.I != null) VoiceChat.I.Tick();

            Fx.Tick();
            UpdateStorm(dt);
            UpdateSpectate(dt);
            UpdateNearLabel();

            if (!net.Connected && Time.unscaledTime >= reconnectAt && reconnectAt > 0f)
            {
                reconnectAt = 0f;
                Connect();
            }

            if (autoTest && !autoQueued && welcomed && state == GameState.Menu)
            {
                autoQueued = true;
                RequestQueue();
            }
        }

        void UpdateStorm(float dt)
        {
            if (storm == null || stormWall == null) { if (stormWall != null) stormWall.SetActive(false); return; }
            bool show = state == GameState.Playing || state == GameState.Spectating || state == GameState.Queued;
            if (stormWall.activeSelf != show) stormWall.SetActive(show);
            if (!show) return;
            float r = Mathf.Max(1f, storm.r);
            stormWall.transform.position = new Vector3(storm.cx, 60f, storm.cz);
            stormWall.transform.localScale = new Vector3(r * 2f, 120f, r * 2f);
            stormTimer = Mathf.Max(0f, storm.t / 1000f);
            Vector3 p = rig.transform.position;
            float dx = p.x - storm.cx, dz = p.z - storm.cz;
            stormInside = dx * dx + dz * dz <= storm.r * storm.r;
        }

        void BuildStormWall()
        {
            stormWall = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(stormWall.GetComponent<Collider>());
            stormWall.name = "StormWall";
            stormWall.transform.SetParent(transform, false);
            stormMat = Island.MakeUnlit("StormWallMat", new Color(0.55f, 0.25f, 0.95f), true, 0.22f);
            stormMat.SetFloat("_Cull", 0f);
            var mr = stormWall.GetComponent<MeshRenderer>();
            mr.sharedMaterial = stormMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            stormWall.SetActive(false);
        }

        void UpdateSpectate(float dt)
        {
            if (state != GameState.Spectating || RemotePlayers.I == null) { spectatingLabel = ""; return; }
            var target = RemotePlayers.I.Get(spectateId);
            if (target == null)
            {
                // Pick the first alive remote player.
                spectateId = -1;
                foreach (var rp in RemotePlayers.I.All)
                {
                    if (rp != null) { spectateId = rp.id; target = rp; break; }
                }
            }
            if (target == null) { spectatingLabel = "NO PLAYERS LEFT"; return; }
            // Left hand Y / X switch the spectated player.
            if (rig.left.primaryDown) SpectateStep(-1);
            if (rig.left.secondaryDown) SpectateStep(1);
            Vector3 want = target.transform.position;
            Vector3 ground = Island.OnGround(want.x, want.z, 0f);
            want.y = Mathf.Max(want.y, ground.y);
            rig.transform.position = Vector3.Lerp(rig.transform.position, want, 1f - Mathf.Exp(-8f * dt));
            spectatingLabel = "SPECTATING  " + target.playerName;
            if (UIManager.I != null)
                UIManager.I.SetSpectate(target.playerName, "Left hand Y / X: previous / next player");
        }

        void UpdateNearLabel()
        {
            if (state != GameState.Playing || player == null || !player.alive || LootManager.I == null) { nearPickupLabel = ""; return; }
            var l = LootManager.I.FindNear(rig.right.worldPos, 0.95f);
            if (l == null) l = LootManager.I.FindNear(rig.left.worldPos, 0.95f);
            nearPickupLabel = l != null ? "GRIP: take " + ItemLabel(l.k) : "";
        }

        public static string ItemLabel(string kind)
        {
            if (string.IsNullOrEmpty(kind)) return "";
            if (Proto.IsWeapon(kind)) return Proto.Weapons[kind].display;
            if (kind.StartsWith("ammo_")) return "ammo (" + kind.Substring(5) + ")";
            switch (kind)
            {
                case "bandage": return "bandage";
                case "medkit": return "medkit";
                case "shield": return "shield potion";
            }
            return kind;
        }

        // ------------------------------------------------------------ menu / lobby requests

        public void RequestQueue()
        {
            if (!net.Connected) { UIManager.I.Toast("Not connected to a server"); return; }
            net.SendQueue();
        }

        public void CancelQueue()
        {
            net.SendLeaveQueue();
            if (state == GameState.Queued) state = GameState.Menu;
            UIManager.I.ShowMenu();
        }

        public void QuitGame()
        {
            Application.Quit();
        }

        // GitHub release page. On the headset this opens the Meta Quest Browser
        // (in-app browser panel); tapping Fortgila.apk there downloads the new
        // version and starts the Android installer.
        public const string UpdateUrl = "https://github.com/jkdka926-glitch/fortgila/releases/latest";

        public void OpenUpdatePage()
        {
            AudioBank.Play2D("ui", 0.6f);
            if (UIManager.I != null) UIManager.I.Toast("Opening GitHub - download Fortgila.apk, then tap it to install");
            Debug.Log("[Fortgila] update page: " + UpdateUrl);
            Application.OpenURL(UpdateUrl);
        }

        public void SetPlayerName(string n)
        {
            n = string.IsNullOrEmpty(n) ? "Player" : n.Trim();
            if (n.Length > 16) n = n.Substring(0, 16);
            PlayerName = n;
            PlayerPrefs.SetString("fg_name", n);
            UIManager.I.SetName(n);
        }

        public void SetServerUrl(string url)
        {
            url = string.IsNullOrEmpty(url) ? DefaultUrl : url.Trim();
            string low = url.ToLowerInvariant();
            if (low == LocalUrl || low == "standalone" || low == "solo" || low == "offline")
            {
                url = LocalUrl;
            }
            else
            {
                if (!url.StartsWith("ws://") && !url.StartsWith("wss://")) url = "ws://" + url;
                if (!url.StartsWith("ws://") && !url.StartsWith("wss://")) url = DefaultUrl;
            }
            ServerUrl = url;
            PlayerPrefs.SetString("fg_url", url);
            UIManager.I.SetUrl(url);
            Connect();
        }

        public void ToggleBuild()
        {
            if (BuildSystem.I == null) return;
            if (player == null || !player.alive || state != GameState.Playing) { BuildSystem.I.SetMode(false); return; }
            BuildSystem.I.Toggle();
        }

        public void SelectBuildKind(string k) { if (BuildSystem.I != null) BuildSystem.I.SelectKind(k); }
        public void SelectBuildMat(string m) { if (BuildSystem.I != null) BuildSystem.I.SelectMat(m); }

        public void RequestUse(string item)
        {
            if (state == GameState.Playing && player.alive) net.SendUse(item);
        }

        public void RequestDrop(string kind)
        {
            if (state != GameState.Playing || !player.alive) return;
            int idx = Inventory.MatIndex(kind);
            int n = Mathf.Min(50, player.inv.mats[idx]);
            if (n <= 0) { UIManager.I.Toast("Nothing to drop"); return; }
            net.SendDrop(kind, n, DropPos());
        }

        public void RequestDropHeld()
        {
            if (state != GameState.Playing || !player.alive) return;
            string w = player.inv.held;
            if (string.IsNullOrEmpty(w)) return;
            player.pendingEquip = null;
            net.SendDrop(w, 1, DropPos());
        }

        Vector3 DropPos()
        {
            Vector3 f = rig.cam.transform.forward; f.y = 0f;
            if (f.sqrMagnitude < 0.01f) f = Vector3.forward;
            Vector3 p = rig.transform.position + f.normalized * 1.4f;
            p.y = Mathf.Max(Island.HeightAt(p.x, p.z), Island.WaterLevel) + 0.1f;
            return p;
        }

        public void LeaveMatch()
        {
            net.SendLeave();
            ReturnToMenu();
        }

        public void ReturnToMenu()
        {
            state = GameState.Menu;
            storm = null; spectateId = -1;
            if (BuildSystem.I != null) BuildSystem.I.ClearAll();
            if (LootManager.I != null) LootManager.I.Clear();
            if (RemotePlayers.I != null) RemotePlayers.I.Clear();
            if (VoiceChat.I != null) VoiceChat.I.ClearMatch();
            if (player != null) player.Disable();
            alive = 30;
            UIManager.I.ShowMenu();
        }

        public void SpectateStep(int dir)
        {
            if (state != GameState.Spectating || RemotePlayers.I == null) return;
            var list = new List<RemotePlayer>();
            foreach (var rp in RemotePlayers.I.All) if (rp != null) list.Add(rp);
            if (list.Count == 0) return;
            list.Sort((a, b) => a.id.CompareTo(b.id));
            int cur = list.FindIndex(x => x.id == spectateId);
            cur = ((cur < 0 ? 0 : cur) + dir + list.Count) % list.Count;
            spectateId = list[cur].id;
        }

        // ------------------------------------------------------------ network events

        void OnBinary(byte[] data)
        {
            if (VoiceChat.I != null) VoiceChat.I.OnVoice(data);
        }

        void OnJson(string json)
        {
            string t = JsonUtility.FromJson<TMsg>(json).t;
            if (string.IsNullOrEmpty(t)) return;
            switch (t)
            {
                case "welcome": OnWelcome(JsonUtility.FromJson<WelcomeMsg>(json)); break;
                case "queued": OnQueued(JsonUtility.FromJson<QueuedMsg>(json)); break;
                case "queueCount": OnQueued(JsonUtility.FromJson<QueuedMsg>(json)); break;
                case "start": OnStart(JsonUtility.FromJson<StartMsg>(json)); break;
                case "snap": OnSnap(JsonUtility.FromJson<SnapMsg>(json)); break;
                case "inv": OnInv(JsonUtility.FromJson<InvMsg>(json)); break;
                case "fx": OnFx(JsonUtility.FromJson<FxMsg>(json)); break;
                case "dmg": OnDmg(JsonUtility.FromJson<DmgMsg>(json)); break;
                case "hitmark": OnHitmark(JsonUtility.FromJson<HitmarkMsg>(json)); break;
                case "elim": OnElim(JsonUtility.FromJson<ElimMsg>(json)); break;
                case "death": OnDeath(JsonUtility.FromJson<DeathMsg>(json)); break;
                case "end": OnEnd(JsonUtility.FromJson<EndMsg>(json)); break;
                case "loot": OnLoot(JsonUtility.FromJson<LootEvt>(json)); break;
                case "lootAdd": OnLootAdd(JsonUtility.FromJson<LootAddMsg>(json)); break;
                case "build": OnBuild(JsonUtility.FromJson<BuildMsg>(json)); break;
                case "buildEdit": OnBuildEdit(JsonUtility.FromJson<BuildEditMsg>(json)); break;
                case "buildHp": OnBuildHp(JsonUtility.FromJson<BuildHpMsg>(json)); break;
                case "buildDel": OnBuildDel(JsonUtility.FromJson<BuildDelMsg>(json)); break;
                case "heal": OnHeal(JsonUtility.FromJson<HealMsg>(json)); break;
                case "err": OnErr(JsonUtility.FromJson<ErrMsg>(json)); break;
                case "pong": break;
            }
        }

        void OnWelcome(WelcomeMsg m)
        {
            welcomed = true;
            helloSent = true;
            if (state == GameState.Menu)
            {
                UIManager.I.SetStatus("Connected — ready to play");
                Debug.Log("[Fortgila] welcome id=" + m.id + " online=" + m.online);
            }
        }

        void OnQueued(QueuedMsg m)
        {
            if (state == GameState.Menu || state == GameState.Queued)
            {
                if (state == GameState.Menu) { state = GameState.Queued; UIManager.I.ShowLobby(); Debug.Log("[Fortgila] queued count=" + m.count + " startsIn=" + m.startsInMs); }
                UIManager.I.SetLobby(m.count, m.startsInMs);
            }
        }

        void OnStart(StartMsg m)
        {
            Debug.Log("[Fortgila] OnStart begin you=" + m.you + " players=" + (m.players != null ? m.players.Length : 0) + " loot=" + (m.loot != null ? m.loot.Length : 0));
            state = GameState.Playing;
            myId = m.you;
            storm = m.storm;
            alive = m.players != null ? m.players.Length : 30;
            spectateId = -1;
            snapCount = 0;

            if (BuildSystem.I != null) BuildSystem.I.ClearAll();
            if (RemotePlayers.I != null) RemotePlayers.I.Clear();
            if (LootManager.I != null) LootManager.I.SpawnAll(m.loot);
            Debug.Log("[Fortgila] OnStart loot spawned");
            if (VoiceChat.I != null && !net.IsLocal) VoiceChat.I.BeginMatch();

            Vector3 mySpawn = new Vector3(0f, 10f, 0f);
            if (m.players != null)
            {
                for (int i = 0; i < m.players.Length; i++)
                {
                    var p = m.players[i];
                    Vector3 pos = Island.SafeSpawn(p.spawn != null && p.spawn.Length == 3 ? p.spawn[0] : 0f,
                                                  p.spawn != null && p.spawn.Length == 3 ? p.spawn[2] : 0f, 0.15f);
                    if (p.id == myId) mySpawn = pos;
                    else if (RemotePlayers.I != null) RemotePlayers.I.Spawn(p, pos);
                }
            }
            Debug.Log("[Fortgila] OnStart remotes spawned");

            rig.transform.position = mySpawn;
            rig.transform.rotation = Quaternion.identity;
            if (debugSpawn)
            {
                rig.transform.position = Island.SafeSpawn(debugX, debugZ, 0.15f);
                rig.transform.rotation = Quaternion.Euler(0f, debugYaw, 0f);
                Vector3 o = rig.transform.position + Vector3.up * 1.5f;
                if (Physics.Raycast(o, Vector3.down, out RaycastHit gh, 20f, Layers.WorldMask))
                {
                    var mr2 = gh.collider.GetComponent<MeshRenderer>();
                    string matName = "?";
                    if (mr2 != null && mr2.sharedMaterials != null && gh.collider is MeshCollider mcol && mcol.sharedMesh != null)
                    {
                        int tri = gh.triangleIndex;
                        int sub = 0;
                        for (int s = 0; s < mcol.sharedMesh.subMeshCount; s++)
                        {
                            var desc = mcol.sharedMesh.GetSubMesh(s);
                            if (tri >= desc.indexStart / 3 && tri < (desc.indexStart + desc.indexCount) / 3) { sub = s; break; }
                        }
                        if (sub < mr2.sharedMaterials.Length && mr2.sharedMaterials[sub] != null) matName = mr2.sharedMaterials[sub].name;
                        else matName = "sub " + sub + " of " + mr2.sharedMaterials.Length;
                    }
                    Debug.Log("[FortgilaTest] ground hit " + gh.collider.name + " layer=" + gh.collider.gameObject.layer + " hitY=" + gh.point.y.ToString("0.00") + " mat=" + matName + " terrainY=" + Island.HeightAt(debugX, debugZ).ToString("0.00") + " rigY=" + rig.transform.position.y.ToString("0.00"));
                }
                else Debug.Log("[FortgilaTest] ground ray missed at " + debugX + "," + debugZ);
            }
            player.kills = 0;
            player.pendingEquip = null;
            player.ResetForMatch(myId);
            // Spawn sanity: the player must stand on solid ground, never inside geometry.
            {
                Vector3 sp = Island.SafeSpawn(rig.transform.position.x, rig.transform.position.z, 0.25f);
                if (Vector3.Distance(sp, rig.transform.position) > 0.05f && sp.y > rig.transform.position.y) rig.transform.position = sp;
                bool groundHit = Physics.Raycast(rig.transform.position + Vector3.up * 1.5f, Vector3.down, out RaycastHit sh, 8f, Layers.WorldMask, QueryTriggerInteraction.Ignore);
                bool blocked = Physics.CheckSphere(rig.transform.position + Vector3.up * GorillaPlayer.CenterOffset, GorillaPlayer.Radius - 0.02f, Layers.WorldMask, QueryTriggerInteraction.Ignore);
                Debug.Log("[FortgilaTest] SPAWN pos=" + rig.transform.position.ToString("0.00") + " groundHit=" + groundHit + (groundHit ? " hitY=" + sh.point.y.ToString("0.00") : "") + " blocked=" + blocked + " terrainY=" + Island.HeightAt(rig.transform.position.x, rig.transform.position.z).ToString("0.00") + " eyeY=" + rig.cam.transform.position.y.ToString("0.00") + " xrFloor=" + rig.floorOrigin + " xrOffset=" + rig.originYOffset.ToString("0.00") + " desktop=" + rig.desktop);
            }
            Debug.Log("[Fortgila] OnStart player reset");
            UIManager.I.EnterMatch();
            Debug.Log("[Fortgila] OnStart ui entered");

            if (autoTest && !testLoggedStart)
            {
                testLoggedStart = true;
                Debug.Log("[FortgilaTest] MATCH_STARTED id=" + m.matchId + " you=" + m.you + " players=" + alive + " bots=" + m.bots + " loot=" + (m.loot != null ? m.loot.Length : 0));
            }
        }

        void OnSnap(SnapMsg m)
        {
            if (state != GameState.Playing && state != GameState.Spectating) return;
            alive = m.alive;
            storm = m.storm;
            if (RemotePlayers.I != null) RemotePlayers.I.ApplySnapshot(m);
            snapCount++;
            if (autoTest && !testLoggedSnaps && snapCount >= 5)
            {
                testLoggedSnaps = true;
                Debug.Log("[FortgilaTest] SNAPS_OK count=" + snapCount + " alive=" + m.alive + " stormR=" + (m.storm != null ? m.storm.r : 0f));
            }
        }

        void OnInv(InvMsg m)
        {
            if (player != null) player.OnInv(m);
        }

        void OnFx(FxMsg m)
        {
            if (m.o == null || m.e == null || m.o.Length != 3 || m.e.Length != 3) return;
            Vector3 o = new Vector3(m.o[0], m.o[1], m.o[2]);
            Vector3 e = new Vector3(m.e[0], m.e[1], m.e[2]);
            if (m.by != myId)
            {
                Fx.MuzzleFlash(o, (m.w == "shotgun" || m.w == "sniper") ? 1.7f : 1f);
                Fx.Tracer(o, e);
                AudioBank.Play3D("shot_" + m.w, o, 0.9f);
            }
            if (m.hit > 0) Fx.Impact(e, 1.4f);
        }

        void OnDmg(DmgMsg m)
        {
            if (player == null) return;
            player.OnDamage(m);
            if (m.by != myId && state == GameState.Playing)
            {
                string who = m.by > 0 ? m.name : m.name;
                UIManager.I.AddFeed((m.by > 0 ? who + " hit you" : who + " damage") + "  -" + m.amount);
            }
        }

        void OnHitmark(HitmarkMsg m)
        {
            if (UIManager.I != null) UIManager.I.OnHitmark(m.head, m.killed);
            if (m.killed && player != null) player.kills++;
        }

        void OnElim(ElimMsg m)
        {
            alive = m.alive;
            var rp = RemotePlayers.I != null ? RemotePlayers.I.Get(m.id) : null;
            string victim = m.id == myId ? "You" : (rp != null ? rp.playerName : "Player " + m.id);
            string killer = m.by > 0 ? (m.byName ?? "Player") : (m.byName ?? "Storm");
            string line = killer + (m.by > 0 ? " eliminated " : " killed ") + victim;
            if (UIManager.I != null) UIManager.I.AddFeed(line);
            if (rp != null) RemotePlayers.I.Remove(m.id);
        }

        void OnDeath(DeathMsg m)
        {
            if (player != null) player.OnSpectating();
            state = GameState.Spectating;
            resultPlacement = m.placement;
            spectateId = m.spectate;
            if (RemotePlayers.I != null && RemotePlayers.I.Get(spectateId) == null)
            {
                spectateId = -1;
                foreach (var rp in RemotePlayers.I.All) { if (rp != null) { spectateId = rp.id; break; } }
            }
            if (BuildSystem.I != null) BuildSystem.I.SetMode(false);
            if (UIManager.I != null)
            {
                UIManager.I.ShowSpectate();
                UIManager.I.CloseWorldPanels();
            }
            AudioBank.Play2D("break", 0.6f);
            Debug.Log("[Fortgila] eliminated by " + m.byName + " placement=" + m.placement);
            if (autoTest) Debug.Log("[FortgilaTest] DEATH placement=" + m.placement + " by=" + m.byName);
        }

        int resultPlacement = 0;

        void OnEnd(EndMsg m)
        {
            state = GameState.Results;
            if (player != null) player.Disable();
            if (BuildSystem.I != null) BuildSystem.I.SetMode(false);
            if (VoiceChat.I != null) VoiceChat.I.ClearMatch();

            string winnerName = m.winner != null ? m.winner.name : "Nobody";
            bool won = m.youWon || (m.winner != null && m.winner.id == myId);
            int placement = 1;
            if (!won && m.placements != null)
            {
                for (int i = 0; i < m.placements.Length; i++)
                    if (m.placements[i].id == myId) { placement = m.placements[i].placement; break; }
            }
            if (UIManager.I != null)
            {
                UIManager.I.ShowResults(won, placement, winnerName, player != null ? player.kills : 0);
                UIManager.I.SetPlacements(m.placements);
            }
            Debug.Log("[FortgilaTest] MATCH_END winner=" + winnerName + " youWon=" + won + " placement=" + placement + " kills=" + (player != null ? player.kills : 0));
        }

        void OnLoot(LootEvt m)
        {
            if (LootManager.I == null) return;
            var it = LootManager.I.Find(m.id);
            string label = it != null ? ItemLabel(it.kind) : "item";
            LootManager.I.Remove(m.id);
            if (m.by == myId)
            {
                AudioBank.Play2D("pickup", 0.7f);
                if (UIManager.I != null) UIManager.I.Toast("Picked up " + label);
            }
        }

        void OnLootAdd(LootAddMsg m)
        {
            if (LootManager.I != null) LootManager.I.Add(m.l);
        }

        void OnBuild(BuildMsg m)
        {
            if (m.b != null && BuildSystem.I != null) BuildSystem.I.HandleBuild(m.b);
        }

        void OnBuildEdit(BuildEditMsg m) { if (BuildSystem.I != null) BuildSystem.I.HandleEdit(m.id, m.e, m.hp); }
        void OnBuildHp(BuildHpMsg m) { if (BuildSystem.I != null) BuildSystem.I.HandleHp(m.id, m.hp); }
        void OnBuildDel(BuildDelMsg m) { if (BuildSystem.I != null) BuildSystem.I.HandleDel(m.id, m.by); }

        void OnHeal(HealMsg m)
        {
            if (m.by == myId && player != null) player.Heal(m.hp, m.sh);
        }

        void OnErr(ErrMsg m)
        {
            Debug.LogWarning("[Fortgila] server error: " + m.msg);
            if (BuildSystem.I != null) BuildSystem.I.HandleErr();
            if (UIManager.I != null) UIManager.I.Toast(m.msg ?? "Action failed");
        }
    }
}
