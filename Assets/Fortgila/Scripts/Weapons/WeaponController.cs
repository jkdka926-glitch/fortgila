// Held weapon: firing with recoil and tracers, plus manual VR reloading
// (eject magazine, insert new magazine, rack the bolt) using the left hand.
using System.Collections.Generic;
using UnityEngine;

namespace Fortgila
{
    public class WeaponController : MonoBehaviour
    {
        public enum RState { Ready, MagOut, Inserting, Bolt }
        public string key = "";
        public RState state = RState.Ready;
        public string hint = "";
        public bool consumedGrip;

        readonly Dictionary<string, WeaponModel> models = new Dictionary<string, WeaponModel>();
        WeaponModel model;
        Transform holder;
        PlayerController pc;
        float nextFireAt, insertAt, boltStartZ;
        bool boltArmed;
        Vector3 restPos = new Vector3(0.015f, -0.085f, 0.125f);
        Vector3 kick;

        public bool Held { get { return model != null && key != ""; } }
        public Transform Root { get { return model != null ? model.root.transform : null; } }

        public void Init(PlayerController owner, Transform handHolder)
        {
            pc = owner;
            holder = handHolder;
        }

        public void Equip(string k)
        {
            if (k == key && model != null && model.root.activeSelf) return;
            if (string.IsNullOrEmpty(k) || !Proto.Weapons.ContainsKey(k))
            {
                Holster();
                return;
            }
            if (model != null) { model.root.SetActive(false); model.root.transform.SetParent(transform, false); }
            key = k;
            state = RState.Ready; hint = ""; kick = Vector3.zero;
            if (!models.TryGetValue(k, out model) || model == null)
            {
                model = WeaponCatalog.Build(k);
                models[k] = model;
            }
            model.root.transform.SetParent(holder, false);
            model.root.transform.localPosition = restPos;
            model.root.transform.localRotation = Quaternion.identity;
            model.root.SetActive(true);
        }

        public void Holster()
        {
            if (model != null)
            {
                model.root.SetActive(false);
                model.root.transform.SetParent(transform, false);
            }
            key = "";
            state = RState.Ready;
            hint = "";
        }

        public void Tick(PlayerController owner, float dt)
        {
            pc = owner;
            consumedGrip = false;
            if (!Held)
            {
                hint = "";
                return;
            }
            // Recoil recovery.
            kick = Vector3.Lerp(kick, Vector3.zero, 1f - Mathf.Exp(-11f * dt));
            model.root.transform.localPosition = restPos + new Vector3(0f, 0f, -kick.z);
            model.root.transform.localRotation = Quaternion.Euler(-kick.x, kick.y, 0f);
            ReloadTick(owner, dt);
        }

        // Call when the trigger is held (auto) or just pressed (semi).
        public void TryFire(PlayerController owner, bool triggerHeld)
        {
            if (!Held || state != RState.Ready) return;
            var def = Proto.Weapons[key];
            var right = owner.rig.right;
            bool want = def.auto ? triggerHeld : right.triggerDown;
            if (!want) return;
            float now = Time.time;
            if (now < nextFireAt) return;
            if (owner.inv.Mag(key) <= 0)
            {
                if (right.triggerDown)
                {
                    AudioBank.Play2D("dry", 0.6f);
                    hint = owner.inv.Reserve(key) > 0 ? "Reload: left hand on the magazine, press GRIP" : "No ammo";
                }
                return;
            }
            nextFireAt = now + def.interval;
            owner.inv.SetMag(key, owner.inv.Mag(key) - 1);

            Vector3 dir = owner.rig.AimDir(right);
            dir = Quaternion.Euler(Random.Range(-def.spread, def.spread), Random.Range(-def.spread, def.spread), 0f) * dir;
            Vector3 origin = model.muzzle.position;
            Vector3 end = origin + dir * def.range;
            if (Physics.Raycast(origin, dir, out RaycastHit hit, def.range, Layers.WorldMask, QueryTriggerInteraction.Ignore))
            {
                end = hit.point;
                Fx.Impact(hit.point, key == "shotgun" || key == "sniper" ? 1.8f : 1f);
            }
            Fx.MuzzleFlash(origin, (key == "shotgun" || key == "sniper") ? 1.7f : 1f);
            Fx.Tracer(origin + dir * 0.04f, end);
            AudioBank.Play2D("shot_" + key, 0.8f, Random.Range(0.96f, 1.04f));
            if (owner.net != null) owner.net.SendShot(key, Island.ToFlat(origin), Island.FlatDir(origin, dir));

            float rotKick = key == "shotgun" ? 8f : key == "sniper" ? 6.5f : key == "pistol" ? 3.2f : 2.2f;
            kick += new Vector3(rotKick, Random.Range(-0.9f, 0.9f), key == "pistol" ? 0.032f : 0.02f);
            hint = owner.inv.Mag(key) == 0 && owner.inv.Reserve(key) > 0 ? "Reload: left hand on the magazine, press GRIP" : "";
        }

        void ReloadTick(PlayerController owner, float dt)
        {
            var def = Proto.Weapons[key];
            var left = owner.rig.left;
            int mag = owner.inv.Mag(key);
            int res = owner.inv.Reserve(key);
            Vector3 lp = model.root.transform.InverseTransformPoint(left.worldPos);

            if (state == RState.Ready)
            {
                if (mag < def.mag && res > 0 && hint == "") hint = "Reload: left hand on the magazine, press GRIP";
                if (left.gripDown && mag < def.mag && res > 0 && Vector3.Distance(lp, model.mag.localPosition) < 0.19f)
                {
                    consumedGrip = true;
                    owner.inv.SetMag(key, 0);
                    state = RState.MagOut;
                    AudioBank.Play2D("reload", 0.7f, 0.85f);
                    hint = "Insert a magazine: left hand at the mag well, press GRIP";
                }
            }
            else if (state == RState.MagOut)
            {
                if (left.gripDown && res > 0 && Vector3.Distance(lp, model.magWell.localPosition) < 0.2f)
                {
                    consumedGrip = true;
                    state = RState.Inserting;
                    insertAt = Time.time + Mathf.Max(0.25f, def.reloadTime * 0.45f);
                    AudioBank.Play2D("reload", 0.6f, 0.95f);
                    hint = "Inserting magazine...";
                }
                else if (left.gripDown && res <= 0)
                {
                    consumedGrip = true;
                    hint = "No spare ammo: tap GRIP near the magazine to close";
                }
            }
            else if (state == RState.Inserting)
            {
                if (Time.time >= insertAt)
                {
                    int newMag = Mathf.Min(def.mag, res);
                    owner.inv.SetMag(key, newMag);
                    if (key == "pistol" || newMag == 0)
                    {
                        state = RState.Ready;
                        AudioBank.Play2D("reload", 0.85f, 1.2f);
                        hint = newMag == 0 ? "No ammo" : "";
                    }
                    else
                    {
                        state = RState.Bolt;
                        boltArmed = false;
                        hint = "Rack the bolt: hold GRIP at the bolt and pull the hand back";
                    }
                }
            }
            else if (state == RState.Bolt)
            {
                if (left.gripDown && Vector3.Distance(lp, model.bolt.localPosition) < 0.2f)
                {
                    consumedGrip = true;
                    boltArmed = true;
                    boltStartZ = lp.z;
                }
                if (boltArmed)
                {
                    if (!left.grip) boltArmed = false;
                    else if (boltStartZ - lp.z > 0.075f)
                    {
                        boltArmed = false;
                        state = RState.Ready;
                        AudioBank.Play2D("reload", 0.9f, 1.25f);
                        hint = "";
                    }
                }
            }
        }
    }
}
