// Scripted end-to-end check for automated testing (-fortgilaScript).
// After a match starts it drives real game actions through the same code
// paths the VR controllers use and logs [FortgilaScript] markers:
// inventory, pistol shot, material loot, wall build, wall edit (door), wall
// destroy, weapon pickup and equip, heal item pickup + use, and dropping
// materials. Inactive in normal play.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Fortgila
{
    public class AutoPilot : MonoBehaviour
    {
        int step;
        float t;
        bool done;
        string lootId, lootKind, mat, buildId, healId, useItem;
        LootPickup target;
        int pendingFire, hitCount;
        int healBefore, useBefore, dropBefore, dropN, matsBefore, lootCountBefore;
        Vector3 moveTarget;
        bool moving;
        int respawnBefore;
        float respawnGroundY;

        void Start() { Debug.Log("[FortgilaScript] autopilot armed"); }

        void Next() { step++; t = 0f; }

        void Update()
        {
            var gm = GameManager.I;
            if (gm == null || done) return;
            if (gm.state != GameState.Playing) { t = 0f; return; }
            var p = gm.player;
            if (p == null) return;
            if (moving)
            {
                // Move in 15 m hops so the server's 25 m anti-teleport check accepts each step.
                t += Time.deltaTime;
                if (t >= 0.12f)
                {
                    Vector3 cur = gm.rig.transform.position;
                    Vector3 d = moveTarget - cur; d.y = 0f;
                    float dist = d.magnitude;
                    Vector3 next = dist <= 15f ? moveTarget : cur + d.normalized * 15f;
                    next = Island.OnGround(next.x, next.z, 0.3f);
                    gm.rig.transform.position = next;
                    p.move.ResetAt(next);
                    t = 0f;
                    if (dist <= 15f) { moving = false; t = 0f; }
                }
                return;
            }
            t += Time.deltaTime;
            var inv = p.inv;

            switch (step)
            {
                case 0: // wait for the starting inventory
                    if (t > 1.2f)
                    {
                        Debug.Log("[FortgilaScript] INV weapons=" + string.Join(",", inv.weapons.ToArray()) + " light=" + inv.ammo[0] + " mats=" + inv.mats[0] + "/" + inv.mats[1] + "/" + inv.mats[2] + " held=" + inv.held);
                        Next();
                    }
                    break;

                case 1: // fire one pistol shot through the normal weapon code path
                    if (t > 0.3f && p.weapons.Held)
                    {
                        pendingFire = inv.ammo[0];
                        gm.rig.right.triggerDown = true;
                        p.weapons.TryFire(p, true);
                        gm.rig.right.triggerDown = false;
                        Next();
                    }
                    break;

                case 2: // server inventory shows the used round; go to material loot
                    if (t > 0.7f)
                    {
                        Debug.Log("[FortgilaScript] FIRE " + (inv.ammo[0] < pendingFire ? "OK" : "FAIL") + " lightBefore=" + pendingFire + " lightAfter=" + inv.ammo[0]);
                        target = FindLoot(false, false);
                        if (target != null) Teleport(gm, target); else Debug.Log("[FortgilaScript] LOOT SKIP no material loot on map");
                        Next();
                    }
                    break;

                case 3: // pick up materials
                    if (t > 0.5f)
                    {
                        if (target != null) { lootId = target.id; lootKind = target.kind; gm.net.SendTake(lootId); }
                        Next();
                    }
                    break;

                case 4:
                    if (t > 0.8f)
                    {
                        if (lootId != null)
                        {
                            bool gone = LootManager.I.Find(lootId) == null;
                            Debug.Log("[FortgilaScript] LOOT " + (gone ? "OK" : "FAIL") + " kind=" + lootKind + " mats=" + inv.mats[0] + "/" + inv.mats[1] + "/" + inv.mats[2]);
                        }
                        mat = inv.mats[0] >= (int)Proto.BuildCost ? "wood" : inv.mats[1] >= (int)Proto.BuildCost ? "brick" : inv.mats[2] >= (int)Proto.BuildCost ? "metal" : null;
                        if (mat != null)
                        {
                            Vector3 f = gm.rig.cam.transform.forward; f.y = 0f; if (f.sqrMagnitude < 0.01f) f = Vector3.forward;
                            Vector3 pos = gm.rig.transform.position + f.normalized * 2.4f;
                            gm.net.SendBuild("wall", mat, pos, 0f);
                        }
                        else Debug.Log("[FortgilaScript] BUILD SKIP not enough materials");
                        Next();
                    }
                    break;

                case 5: // wall placed: edit it into a door
                    if (t > 0.8f)
                    {
                        if (mat != null)
                        {
                            buildId = null;
                            foreach (var kv in BuildPiece.All) { if (kv.Value != null && !kv.Value.temp) { buildId = kv.Key; break; } }
                            Debug.Log("[FortgilaScript] BUILD " + (buildId != null ? "OK" : "FAIL") + " pieces=" + BuildPiece.All.Count + " mat=" + mat + " mats=" + inv.mats[0] + "/" + inv.mats[1] + "/" + inv.mats[2]);
                            if (buildId != null) gm.net.SendEdit(buildId, "door");
                        }
                        Next();
                    }
                    break;

                case 6:
                    if (t > 0.7f)
                    {
                        if (buildId != null && BuildPiece.All.TryGetValue(buildId, out var piece) && piece != null)
                            Debug.Log("[FortgilaScript] EDIT " + (piece.edit == "door" ? "OK" : "FAIL") + " edit=" + piece.edit + " hp=" + piece.hp);
                        Next();
                    }
                    break;

                case 7: // hit the wall with a punch-like 60 damage every 0.3 s until it breaks
                    if (buildId == null || !BuildPiece.All.ContainsKey(buildId)) { Next(); break; }
                    if (t > 0.3f) { gm.net.SendBuildHit(buildId, 60f); t = 0f; hitCount++; }
                    break;

                case 8:
                    if (t > 0.7f)
                    {
                        bool destroyed = buildId == null || !BuildPiece.All.ContainsKey(buildId);
                        Debug.Log("[FortgilaScript] BUILD_DESTROY " + (destroyed ? "OK" : "FAIL") + " hits=" + hitCount + " mats=" + inv.mats[0] + "/" + inv.mats[1] + "/" + inv.mats[2]);
                        target = FindLoot(true, false);
                        if (target != null) Teleport(gm, target);
                        Next();
                    }
                    break;

                case 9: // pick up a weapon
                    if (t > 0.5f)
                    {
                        if (target != null) { lootId = target.id; lootKind = target.kind; p.pendingEquip = target.kind; gm.net.SendTake(lootId); }
                        Next();
                    }
                    break;

                case 10:
                    if (t > 0.9f)
                    {
                        if (lootId != null)
                            Debug.Log("[FortgilaScript] WEAPON_PICKUP " + (inv.HasWeapon(lootKind) ? "OK" : "FAIL") + " kind=" + lootKind + " weapons=" + string.Join(",", inv.weapons.ToArray()) + " held=" + inv.held);
                        target = FindLoot(false, true);
                        if (target != null) Teleport(gm, target); else Debug.Log("[FortgilaScript] HEAL SKIP no heal loot on map");
                        Next();
                    }
                    break;

                case 11: // pick up a heal item
                    if (t > 0.5f)
                    {
                        if (target != null) { healId = target.id; lootKind = target.kind; healBefore = inv.HealCount(); gm.net.SendTake(healId); }
                        Next();
                    }
                    break;

                case 12:
                    if (t > 0.9f)
                    {
                        if (healId != null)
                        {
                            Debug.Log("[FortgilaScript] HEAL_PICKUP " + (inv.HealCount() > healBefore ? "OK" : "FAIL") + " kind=" + lootKind + " items=" + inv.items[0] + "/" + inv.items[1] + "/" + inv.items[2]);
                            useItem = inv.items[0] > 0 ? "bandage" : inv.items[1] > 0 ? "medkit" : inv.items[2] > 0 ? "shield" : null;
                            if (useItem != null) { useBefore = inv.HealCount(); gm.net.SendUse(useItem); }
                        }
                        Next();
                    }
                    break;

                case 13:
                    if (t > 0.9f)
                    {
                        if (healId != null && useItem != null)
                            Debug.Log("[FortgilaScript] USE " + (inv.HealCount() < useBefore ? "OK" : "FAIL") + " item=" + useItem + " items=" + inv.items[0] + "/" + inv.items[1] + "/" + inv.items[2] + " hp=" + p.hp + " sh=" + p.sh);
                        // Drop 10 of the first material we own.
                        dropN = 0;
                        for (int i = 0; i < 3 && dropN == 0; i++)
                        {
                            if (inv.mats[i] >= 10)
                            {
                                string k = Proto.BuildMats[i];
                                matsBefore = inv.mats[i];
                                dropN = 10;
                                lootCountBefore = LootCount();
                                Vector3 f = gm.rig.cam.transform.forward; f.y = 0f; if (f.sqrMagnitude < 0.01f) f = Vector3.forward;
                                Vector3 pos = gm.rig.transform.position + f.normalized * 1.2f;
                                gm.net.SendDrop(k, dropN, pos);
                                mat = k;
                            }
                        }
                        if (dropN == 0) Debug.Log("[FortgilaScript] DROP SKIP no materials");
                        Next();
                    }
                    break;

                case 14:
                    if (t > 0.9f)
                    {
                        if (dropN > 0)
                        {
                            int idx = Inventory.MatIndex(mat);
                            bool ok = inv.mats[idx] == matsBefore - dropN && LootCount() > lootCountBefore;
                            Debug.Log("[FortgilaScript] DROP " + (ok ? "OK" : "FAIL") + " kind=" + mat + " n=" + dropN + " mats=" + inv.mats[0] + "/" + inv.mats[1] + "/" + inv.mats[2] + " lootCount=" + lootCountBefore + "->" + LootCount());
                        }
                        // Gravity test: lift the body 3 m above the ground and let it fall.
                        // Gravity must pull it back onto the floor (no hovering).
                        Vector3 cur = gm.rig.transform.position;
                        respawnGroundY = GroundColliderY(cur);
                        float solid = Mathf.Max(respawnGroundY, Island.WaterLevel);
                        Vector3 up = cur; up.y = solid + 3f;
                        gm.rig.transform.position = up;
                        p.move.ResetAt(up);
                        p.move.grounded = false;
                        Next();
                    }
                    break;

                case 15: // gravity test result, then the fall-through respawn test
                    if (t > 1.4f)
                    {
                        Vector3 pos = gm.rig.transform.position;
                        float solid = Mathf.Max(respawnGroundY, Island.WaterLevel);
                        bool landed = p.move.grounded && pos.y <= solid + 0.14f && pos.y >= solid - 0.35f;
                        Debug.Log("[FortgilaScript] GRAVITY " + (landed ? "OK" : "FAIL") + " drop=3.00 y=" + pos.y.ToString("0.00") + " groundY=" + solid.ToString("0.00") + " grounded=" + p.move.grounded + " airTime=" + p.move.airTime.ToString("0.00") + " vy=" + p.move.velocity.y.ToString("0.00"));
                        // Fall-through test: move the body 12 m below the terrain. The safe
                        // respawn must put the player back on solid ground.
                        respawnBefore = p.move.respawnCount;
                        Vector3 below = gm.rig.transform.position;
                        respawnGroundY = GroundColliderY(below);
                        gm.rig.transform.position = new Vector3(below.x, below.y - 12f, below.z);
                        Next();
                    }
                    break;

                case 16:
                    if (t > 0.8f)
                    {
                        Vector3 pos = gm.rig.transform.position;
                        bool ok = p.move.respawnCount > respawnBefore && pos.y > respawnGroundY - 1f;
                        Debug.Log("[FortgilaScript] RESPAWN " + (ok ? "OK" : "FAIL") + " count=" + p.move.respawnCount + " y=" + pos.y.ToString("0.00") + " groundY=" + respawnGroundY.ToString("0.00") + " grounded=" + p.move.grounded);
                        // Continue with the hand mapping + locomotion physics checks.
                        // They log AUTOPILOT_DONE when they finish.
                        done = true;
                        gameObject.AddComponent<PlayerPhysicsTest>();
                        Next();
                    }
                    break;
            }
        }

        // Real ground surface under a point: the world collider if present, else the height field.
        static float GroundColliderY(Vector3 p)
        {
            float h = Island.HeightAt(p.x, p.z);
            if (Physics.Raycast(new Vector3(p.x, h + 25f, p.z), Vector3.down, out RaycastHit hit, 60f, Layers.WorldMask, QueryTriggerInteraction.Ignore))
                return hit.point.y;
            return h;
        }

        static int LootCount()
        {
            int n = 0;
            if (LootManager.I != null) foreach (var l in LootManager.I.All) if (l != null) n++;
            return n;
        }

        void Teleport(GameManager gm, LootPickup l)
        {
            moveTarget = Island.OnGround(l.pos.x + 1.0f, l.pos.z + 1.0f, 0.3f);
            moving = true;
            t = 0f;
        }

        // weapon=false, heal=true  -> heal items
        // weapon=false, heal=false -> materials or ammo
        // weapon=true              -> any non-pistol weapon
        static LootPickup FindLoot(bool weapon, bool heal)
        {
            if (LootManager.I == null) return null;
            LootPickup best = null; float bestD = float.MaxValue;
            Vector3 me = GameManager.I.rig.transform.position;
            foreach (var l in LootManager.I.All)
            {
                if (l == null || l.go == null) continue;
                bool isWeapon = Proto.IsWeapon(l.kind);
                bool isHeal = l.kind == "bandage" || l.kind == "medkit" || l.kind == "shield";
                if (weapon)
                {
                    if (!isWeapon || l.kind == "pistol") continue;
                }
                else if (heal)
                {
                    if (!isHeal) continue;
                }
                else
                {
                    if (isWeapon || isHeal || l.kind.StartsWith("ammo_")) continue;
                }
                float d = (l.pos - me).sqrMagnitude;
                if (d < bestD) { bestD = d; best = l; }
            }
            return best;
        }
    }
}
