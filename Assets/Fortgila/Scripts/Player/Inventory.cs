// Local mirror of the server-authoritative inventory.
using System.Collections.Generic;
using UnityEngine;

namespace Fortgila
{
    public class Inventory
    {
        public readonly List<string> weapons = new List<string>();
        public readonly int[] ammo = new int[4];   // light, medium, heavy, shell
        public readonly int[] mats = new int[3];   // wood, brick, metal
        public readonly int[] items = new int[3];  // bandage, medkit, shield
        public readonly Dictionary<string, int> mags = new Dictionary<string, int>();
        public string held = "";

        public static int AmmoIndex(string type)
        {
            switch (type) { case "light": return 0; case "medium": return 1; case "heavy": return 2; case "shell": return 3; }
            return 0;
        }

        public static int MatIndex(string m)
        {
            switch (m) { case "brick": return 1; case "metal": return 2; }
            return 0;
        }

        public void Reset()
        {
            weapons.Clear(); mags.Clear(); held = "";
            for (int i = 0; i < 4; i++) ammo[i] = 0;
            for (int i = 0; i < 3; i++) { mats[i] = 0; items[i] = 0; }
        }

        public void Apply(InvMsg m)
        {
            weapons.Clear();
            if (m.weapons != null) weapons.AddRange(m.weapons);
            if (m.ammo != null) { ammo[0] = m.ammo.light; ammo[1] = m.ammo.medium; ammo[2] = m.ammo.heavy; ammo[3] = m.ammo.shell; }
            if (m.mats != null) { mats[0] = m.mats.wood; mats[1] = m.mats.brick; mats[2] = m.mats.metal; }
            if (m.items != null) { items[0] = m.items.bandage; items[1] = m.items.medkit; items[2] = m.items.shield; }
            // Drop mags for weapons no longer owned.
            var keys = new List<string>(mags.Keys);
            foreach (var k in keys) if (!weapons.Contains(k)) mags.Remove(k);
            // New weapons start with a full magazine.
            foreach (var w in weapons)
            {
                if (!mags.ContainsKey(w) && Proto.Weapons.TryGetValue(w, out var def)) mags[w] = def.mag;
            }
        }

        public int Mag(string w)
        {
            return mags.TryGetValue(w, out int n) ? n : 0;
        }

        public void SetMag(string w, int n)
        {
            mags[w] = Mathf.Max(0, n);
        }

        public int Reserve(string w)
        {
            if (!Proto.Weapons.TryGetValue(w, out var def)) return 0;
            return ammo[AmmoIndex(def.ammo)];
        }

        public bool HasWeapon(string w) { return weapons.Contains(w); }
        public int Mat(string m) { return mats[MatIndex(m)]; }
        public int Item(string item)
        {
            switch (item) { case "bandage": return items[0]; case "medkit": return items[1]; case "shield": return items[2]; }
            return 0;
        }
        public int HealCount()
        {
            return items[0] + items[1] + items[2];
        }
    }
}
