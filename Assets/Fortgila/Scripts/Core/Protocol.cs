// Network protocol DTOs and shared gameplay constants.
// Mirrors Fortgila/Server/src/protocol.js and Server/PROTOCOL.md.
using System;
using System.Collections.Generic;

namespace Fortgila
{
    public class WeaponDef
    {
        public string key, display, ammo;
        public int dmg, mag;
        public float interval, range, reloadTime, spread;
        public bool auto;
        public WeaponDef(string key, string display, int dmg, float interval, int mag, float reloadTime, float range, string ammo, float spread, bool auto)
        {
            this.key = key; this.display = display; this.dmg = dmg; this.interval = interval; this.mag = mag;
            this.reloadTime = reloadTime; this.range = range; this.ammo = ammo; this.spread = spread; this.auto = auto;
        }
    }

    public static class Proto
    {
        public const int Ver = 1;
        public const int MaxPlayers = 30;
        public const int StGrounded = 1, StClimbing = 2, StSpectating = 4, StCrouch = 8;
        public const float BuildCost = 10f, BuildRange = 14f, BuildHitRange = 6f, BuildMaxHitDmg = 60f, BuildSalvage = 5f;
        public const float BuildEditFactor = 0.25f;

        public static readonly string[] AmmoTypes = { "light", "medium", "heavy", "shell" };
        public static readonly string[] BuildKinds = { "wall", "floor", "ramp", "roof" };
        public static readonly string[] BuildMats = { "wood", "brick", "metal" };
        public static readonly string[] HealItems = { "bandage", "medkit", "shield" };

        public static readonly Dictionary<string, WeaponDef> Weapons = new Dictionary<string, WeaponDef>
        {
            { "pistol",  new WeaponDef("pistol",  "Pistol",  24, 0.18f,  12, 1.3f, 80f,  "light",  0.6f, false) },
            { "smg",     new WeaponDef("smg",     "SMG",     17, 0.085f, 30, 1.6f, 90f,  "light",  1.0f, true)  },
            { "ar",      new WeaponDef("ar",      "Rifle",   30, 0.12f,  30, 1.8f, 180f, "medium", 0.5f, true)  },
            { "shotgun", new WeaponDef("shotgun", "Shotgun", 88, 0.85f,  5,  2.2f, 25f,  "shell",  3.0f, false) },
            { "sniper",  new WeaponDef("sniper",  "Sniper",  95, 1.2f,   5,  2.4f, 500f, "heavy",  0.15f, false) },
        };

        public static float BuildHp(string mat)
        {
            switch (mat) { case "brick": return 250f; case "metal": return 350f; default: return 150f; }
        }

        public static bool IsWeapon(string k) { return k != null && Weapons.ContainsKey(k); }
        public static string Title(string k)
        {
            if (string.IsNullOrEmpty(k)) return "";
            return char.ToUpper(k[0]) + k.Substring(1).Replace('_', ' ');
        }
    }

    // ---- incoming ----
    [Serializable] public class TMsg { public string t; }
    [Serializable] public class WelcomeMsg { public string t; public int id; public string name; public float serverTime; public int online; }
    [Serializable] public class QueuedMsg { public string t; public int count; public int startsInMs; }
    [Serializable] public class StormState { public float cx, cz, r, tx, tz, tr, t, dps; public int ph; }
    [Serializable] public class PlayerInfo { public int id; public string name; public bool bot; public float[] spawn; }
    [Serializable] public class LootInfo { public string id, k; public float x, y, z; public int n; }
    [Serializable] public class StartMsg { public string t, matchId; public int you, seed, bots; public PlayerInfo[] players; public LootInfo[] loot; public StormState storm; }
    [Serializable] public class SnapPlayer { public int id; public float[] p; public float yaw, pitch; public float[] v, lh, rh; public float[] lrot, rrot; public float lc, li, rc, ri; public int st, hp, sh; public string held; }
    [Serializable] public class SnapMsg { public string t; public float time; public int alive, ph; public StormState storm; public SnapPlayer[] players; }
    [Serializable] public class AmmoObj { public int light, medium, heavy, shell; }
    [Serializable] public class MatsObj { public int wood, brick, metal; }
    [Serializable] public class ItemsObj { public int bandage, medkit, shield; }
    [Serializable] public class InvMsg { public string t; public string[] weapons; public AmmoObj ammo; public MatsObj mats; public ItemsObj items; }
    [Serializable] public class FxMsg { public string t, k, w; public int by; public float[] o, e; public int hit; }
    [Serializable] public class DmgMsg { public string t, name; public int by; public int amount, hp, sh; public float[] dir; }
    [Serializable] public class HitmarkMsg { public string t; public bool head, killed; public int dmg; }
    [Serializable] public class ElimMsg { public string t; public int id, by, alive; public string byName; }
    [Serializable] public class DeathMsg { public string t, byName; public int by, placement, spectate; }
    [Serializable] public class WinnerInfo { public int id; public string name; public bool bot; }
    [Serializable] public class PlacementInfo { public int id, placement; public string name; public bool bot; }
    [Serializable] public class EndMsg { public string t; public WinnerInfo winner; public bool youWon; public PlacementInfo[] placements; }
    [Serializable] public class LootEvt { public string t, id; public int by; }
    [Serializable] public class LootAddMsg { public string t; public LootInfo l; }
    [Serializable] public class BuildInfo { public string id, k, m; public float[] p; public float yaw, hp; public int o; public string edit; }
    [Serializable] public class BuildMsg { public string t; public BuildInfo b; }
    [Serializable] public class BuildEditMsg { public string t, id, e; public float hp; }
    [Serializable] public class BuildHpMsg { public string t, id; public float hp; }
    [Serializable] public class BuildDelMsg { public string t, id; public int by; }
    [Serializable] public class HealMsg { public string t, item; public int by, hp, sh; }
    [Serializable] public class ErrMsg { public string t, msg; }
    [Serializable] public class PongMsg { public string t; public int ts; public float time; }

    // ---- outgoing ----
    [Serializable] public class HelloOut { public string t = "hello", name; public int ver = Proto.Ver; }
    [Serializable] public class TypeOut { public string t; public TypeOut(string t) { this.t = t; } }
    [Serializable] public class InOut { public string t = "in"; public int seq; public float[] p, v, lh, rh, lrot, rrot; public float yaw, pitch; public float lc, li, rc, ri; public int st; public string held; }
    [Serializable] public class ShotOut { public string t = "shot"; public int seq; public string w; public float[] o, d; }
    [Serializable] public class TakeOut { public string t = "take"; public string id; }
    [Serializable] public class DropOut { public string t = "drop"; public string k; public int n; public float[] p; }
    [Serializable] public class UseOut { public string t = "use"; public string item; }
    [Serializable] public class BuildOut { public string t = "build"; public string k, m; public float[] p; public float yaw; }
    [Serializable] public class EditOut { public string t = "edit"; public string id, e; }
    [Serializable] public class BuildHitOut { public string t = "buildHit"; public string id; public float dmg; }
    [Serializable] public class PingOut { public string t = "ping"; public int ts; }
}
