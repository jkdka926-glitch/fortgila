// Local player glue: locomotion, weapon handling, pickups, punching build
// pieces, inventory mirror, health and network input streaming.
using UnityEngine;

namespace Fortgila
{
    public class PlayerController : MonoBehaviour
    {
        public VRRig rig;
        public GorillaPlayer move;
        public WeaponController weapons;
        public NetClient net;
        public Inventory inv = new Inventory();
        public int myId;
        public int hp = 100, sh = 0;
        public bool alive;
        public int kills;
        public bool inputEnabled;
        public string pendingEquip;

        int seq;
        float nextInputAt, nextPunchAt;
        Vector3 lastPos;

        public void Init(VRRig rig, NetClient net)
        {
            this.rig = rig;
            this.net = net;
            move = gameObject.AddComponent<GorillaPlayer>();
            var wgo = new GameObject("WeaponHolder");
            wgo.transform.SetParent(rig.right.anchor, false);
            // Mount the weapon in the hand bone frame (fingers +Z, back of hand +Y),
            // not in the raw OpenXR grip frame.
            wgo.transform.localRotation = VRRig.HandFromGrip(true);
            wgo.transform.localPosition = Vector3.zero;
            weapons = gameObject.AddComponent<WeaponController>();
            weapons.Init(this, wgo.transform);
            move.physicsOn = false;
        }

        public void ResetForMatch(int id)
        {
            myId = id;
            alive = true;
            hp = 100; sh = 0; kills = 0;
            inv.Reset();
            pendingEquip = null;
            weapons.Holster();
            weapons.Equip("pistol");
            inv.held = "pistol";
            move.ResetAt(transform.position);
            move.physicsOn = true;
            inputEnabled = true;
            nextInputAt = 0f;
        }

        public void Disable()
        {
            inputEnabled = false;
            move.physicsOn = false;
            weapons.Holster();
        }

        public void OnSpectating()
        {
            alive = false;
            inputEnabled = false;
            weapons.Holster();
            move.physicsOn = false;
        }

        public void Tick(float dt)
        {
            if (move.physicsOn) move.Tick(dt);
            if (!alive || !inputEnabled) return;

            bool pointerUI = UIManager.I != null && UIManager.I.PointerOverUI;
            bool buildMode = BuildSystem.I != null && BuildSystem.I.active;

            if (rig.left.primaryDown && !pointerUI) UIManager.I.ToggleBuildPanel();
            if (rig.left.secondaryDown && !pointerUI) UIManager.I.ToggleInventory();
            buildMode = BuildSystem.I != null && BuildSystem.I.active;

            if (buildMode)
            {
                if (rig.right.triggerDown || rig.right.trigger) BuildSystem.I.TryPlace(this);
                if (rig.right.gripDown) BuildSystem.I.Rotate();
                if (rig.right.primaryDown) BuildSystem.I.TryEdit(this);
            }
            else if (weapons.Held && !pointerUI)
            {
                weapons.TryFire(this, rig.right.trigger);
            }
            weapons.Tick(this, dt);

            if (rig.right.gripDown && !buildMode && !(pointerUI && UIManager.I.BuildPanelOpen)) Interact(rig.right);
            if (rig.left.gripDown && !weapons.consumedGrip && !buildMode) Interact(rig.left);

            // Punch build pieces with fast hand motion.
            if (Time.time >= nextPunchAt)
            {
                TryPunch(rig.left);
                TryPunch(rig.right);
            }

            // Network input stream at 15 Hz.
            bool moved = (transform.position - lastPos).sqrMagnitude > 0.0001f;
            if (Time.time >= nextInputAt || moved)
            {
                nextInputAt = Time.time + 1f / 15f;
                SendInput();
            }
            lastPos = transform.position;
        }

        void Interact(Hand hand)
        {
            if (LootManager.I == null) return;
            var l = LootManager.I.FindNear(hand.worldPos, 0.95f);
            if (l == null) return;
            if (Proto.IsWeapon(l.kind))
            {
                if (inv.weapons.Count >= 5 && !inv.HasWeapon(l.kind)) { if (UIManager.I != null) UIManager.I.Toast("Weapon slots full"); return; }
                pendingEquip = l.kind;
            }
            if (net != null) net.SendTake(l.id);
        }

        void TryPunch(Hand hand)
        {
            if (!hand.touching || hand.velocity.magnitude < 2.0f) return;
            var cols = Physics.OverlapSphere(hand.worldPos, 0.2f, Layers.WorldMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < cols.Length; i++)
            {
                var piece = cols[i].GetComponentInParent<BuildPiece>();
                if (piece == null || piece.temp) continue;
                if (Vector3.Distance(transform.position, piece.transform.position) > Proto.BuildHitRange + 0.5f) continue;
                nextPunchAt = Time.time + 0.33f;
                AudioBank.Play2D("build", 0.45f, 0.8f);
                Fx.Impact(hand.worldPos, 1f);
                if (net != null) net.SendBuildHit(piece.id, 25f);
                return;
            }
        }

        public void SendInput()
        {
            if (net == null) return;
            var cam = rig.cam.transform;
            Vector3 f = cam.forward;
            float yaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Asin(Mathf.Clamp(f.y, -1f, 1f)) * Mathf.Rad2Deg;
            int st = (move.grounded ? Proto.StGrounded : 0) | (move.climbing ? Proto.StClimbing : 0);
            var msg = new InOut
            {
                seq = seq++,
                p = V(Island.ToFlat(transform.position)),
                v = V(move.velocity),
                yaw = yaw,
                pitch = pitch,
                lh = V(rig.left.worldPos),
                rh = V(rig.right.worldPos),
                lrot = Q(rig.left.worldRot),
                rrot = Q(rig.right.worldRot),
                lc = CurlMain(rig.left.curl), li = rig.left.curl[0],
                rc = CurlMain(rig.right.curl), ri = rig.right.curl[0],
                st = st,
                held = weapons.Held ? weapons.key : "",
            };
            net.SendRaw(JsonUtility.ToJson(msg));
        }

        static float[] V(Vector3 v) { return new[] { v.x, v.y, v.z }; }
        static float[] Q(Quaternion q) { return new[] { q.x, q.y, q.z, q.w }; }
        static float CurlMain(float[] c) { return (c[1] + c[2] + c[3]) / 3f; }

        // ------------------------------------------------------------ events

        public void OnInv(InvMsg m)
        {
            inv.Apply(m);
            if (!string.IsNullOrEmpty(pendingEquip) && inv.HasWeapon(pendingEquip))
            {
                inv.held = pendingEquip;
                weapons.Equip(pendingEquip);
                pendingEquip = null;
            }
            else if (string.IsNullOrEmpty(pendingEquip) && !inv.HasWeapon(inv.held))
            {
                inv.held = inv.weapons.Count > 0 ? inv.weapons[0] : "";
                if (inv.held != "") weapons.Equip(inv.held); else weapons.Holster();
            }
        }

        public void EquipWeapon(string w)
        {
            if (!inv.HasWeapon(w)) return;
            inv.held = w;
            weapons.Equip(w);
            AudioBank.Play2D("reload", 0.5f, 1.3f);
        }

        public void OnDamage(DmgMsg m)
        {
            hp = m.hp; sh = m.sh;
            if (UIManager.I != null) UIManager.I.OnLocalDamaged(m.amount, m.dir);
            AudioBank.Play2D("hurt", 0.8f);
        }

        public void Heal(int newHp, int newSh)
        {
            hp = newHp; sh = newSh;
            if (UIManager.I != null) UIManager.I.OnLocalHealed();
        }
    }
}
