// Fortnite-style instant building for VR controllers:
//  - select piece (wall / floor / ramp / roof) and material (wood / brick / metal)
//  - ghost previews the snapped placement from the right hand
//  - trigger places instantly (client prediction, server authoritative)
//  - grip rotates the piece by 90 degrees
//  - primary (A) edits an owned wall into a door / window
//  - punch structures with your hands to damage / destroy them
using System.Collections.Generic;
using UnityEngine;

namespace Fortgila
{
    public class BuildSystem : MonoBehaviour
    {
        public static BuildSystem I;
        public bool active;
        public string kind = "wall";
        public string mat = "wood";
        public int rotSteps;
        public float cost => Proto.BuildCost;

        GameObject ghost;
        MeshFilter ghostMf;
        MeshRenderer ghostMr;
        Mesh currentGhostMesh;
        MeshCollider ghostMc;
        Material ghostMat;

        struct Prediction { public BuildPiece piece; }
        readonly List<Prediction> predictions = new List<Prediction>();
        float nextPlaceAt;
        Vector3 ghostPos;
        float ghostYaw;
        bool ghostValid;

        public static BuildSystem Create(Transform parent)
        {
            var go = new GameObject("BuildSystem");
            go.transform.SetParent(parent, false);
            I = go.AddComponent<BuildSystem>();
            I.Init();
            return I;
        }

        void Init()
        {
            ghost = new GameObject("BuildGhost");
            ghost.layer = Layers.World;
            ghostMf = ghost.AddComponent<MeshFilter>();
            ghostMr = ghost.AddComponent<MeshRenderer>();
            ghostMc = ghost.AddComponent<MeshCollider>();
            ghostMat = Island.MakeUnlit("BuildGhostMat", new Color(0.4f, 0.9f, 1f), true, 0.45f);
            ghostMr.sharedMaterial = ghostMat;
            ghostMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ghost.SetActive(false);
        }

        public void SetMode(bool on)
        {
            active = on;
            rotSteps = 0;
            if (ghost != null) ghost.SetActive(on);
        }

        public void Toggle() { SetMode(!active); }

        public void SelectKind(string k)
        {
            kind = k; rotSteps = 0;
            AudioBank.Play2D("ui", 0.5f);
        }

        public void SelectMat(string m)
        {
            mat = m;
            AudioBank.Play2D("ui", 0.5f);
        }

        public void Rotate()
        {
            rotSteps = (rotSteps + 1) % 4;
            AudioBank.Play2D("ui", 0.4f, 1.2f);
        }

        public void ClearAll()
        {
            predictions.Clear();
            BuildPiece.ClearAll();
            if (ghost != null) ghost.SetActive(false);
            active = false;
            rotSteps = 0;
        }

        // ------------------------------------------------------------ ghost

        public void TickGhost(PlayerController pc)
        {
            if (!active || ghost == null) { if (ghost != null && ghost.activeSelf) ghost.SetActive(false); return; }
            if (!ghost.activeSelf) ghost.SetActive(true);
            var hand = pc.rig.right;
            Vector3 origin = hand.worldPos;
            Vector3 dir = pc.rig.AimDir(hand);
            Vector3 point; Vector3 normal = Vector3.up;
            if (Physics.Raycast(origin, dir, out RaycastHit hit, 14f, Layers.WorldMask, QueryTriggerInteraction.Ignore))
            {
                point = hit.point; normal = hit.normal;
            }
            else
            {
                point = origin + dir * 7f;
                float g = Island.HeightAt(point.x, point.z);
                point.y = Mathf.Max(point.y, g);
            }
            ComputeSnap(pc, point, normal, out ghostPos, out ghostYaw);

            if (currentGhostMesh != BuildPiece.MeshFor(kind, ""))
            {
                currentGhostMesh = BuildPiece.MeshFor(kind, "");
                ghostMf.sharedMesh = currentGhostMesh;
            }
            ghost.transform.position = ghostPos;
            ghost.transform.rotation = Quaternion.Euler(0, ghostYaw, 0);

            ghostValid = pc.inv.Mat(mat) >= Proto.BuildCost && Vector3.Distance(pc.transform.position, ghostPos) <= Proto.BuildRange + 1.5f;
            Color c = ghostValid ? BuildPiece.GhostColor(mat) : new Color(1f, 0.25f, 0.2f);
            c.a = 0.45f;
            ghostMat.SetColor("_BaseColor", c);
        }

        void ComputeSnap(PlayerController pc, Vector3 point, Vector3 normal, out Vector3 pos, out float yaw)
        {
            const float g = 3f;
            float facingYaw = pc.rig.cam.transform.eulerAngles.y;
            int face = Mathf.RoundToInt(facingYaw / 90f) % 4; // 0:+Z 1:+X 2:-Z 3:-X
            if (face < 0) face += 4;
            Vector3 fdir = Quaternion.Euler(0, face * 90f, 0) * Vector3.forward;
            float cx = (Mathf.Floor(point.x / g) + 0.5f) * g;
            float cz = (Mathf.Floor(point.z / g) + 0.5f) * g;
            float yBase = Mathf.Round(point.y / g) * g;

            switch (kind)
            {
                case "floor":
                    pos = new Vector3(cx, yBase, cz);
                    yaw = 0;
                    break;
                case "roof":
                    pos = new Vector3(cx, yBase + g, cz);
                    yaw = rotSteps * 90f;
                    break;
                case "ramp":
                    pos = new Vector3(cx, yBase, cz);
                    yaw = face * 90f + rotSteps * 90f;
                    break;
                default: // wall
                    if (Mathf.Abs(normal.y) < 0.6f)
                    {
                        // Aimed at a wall-like surface: align to the nearest grid line along the normal axis.
                        if (Mathf.Abs(normal.x) > Mathf.Abs(normal.z))
                        {
                            pos = new Vector3(Mathf.Round(point.x / g) * g, yBase, cz);
                            yaw = 90f;
                        }
                        else
                        {
                            pos = new Vector3(cx, yBase, Mathf.Round(point.z / g) * g);
                            yaw = 0f;
                        }
                        yaw += rotSteps * 90f;
                    }
                    else
                    {
                        // Aimed at ground: put the wall on the edge of the cell you face.
                        pos = new Vector3(cx, yBase, cz) + fdir * (g * 0.5f);
                        yaw = face * 90f + rotSteps * 90f;
                    }
                    break;
            }
        }

        // ------------------------------------------------------------ actions

        public void TryPlace(PlayerController pc)
        {
            if (!active) return;
            if (pc.inv.Mat(mat) < Proto.BuildCost)
            {
                if (Time.time >= nextPlaceAt) UIManager.I.Toast("Not enough " + mat + " (need 10)");
                nextPlaceAt = Time.time + 0.8f;
                return;
            }
            if (!ghostValid) return;
            if (Time.time < nextPlaceAt) return;
            nextPlaceAt = Time.time + 0.14f;
            if (Vector3.Distance(pc.transform.position, ghostPos) > Proto.BuildRange + 1.5f) return;
            // Local prediction, replaced by the server-echoed piece.
            var tmp = BuildPiece.Spawn("", kind, mat, ghostPos, ghostYaw, Proto.BuildHp(mat), "", pc.myId, true);
            predictions.Add(new Prediction { piece = tmp });
            if (predictions.Count > 12) predictions.RemoveAt(0);
            AudioBank.Play2D("build", 0.75f, Random.Range(0.95f, 1.08f));
            if (pc.net != null) pc.net.SendBuild(kind, mat, ghostPos, ghostYaw);
        }

        public void TryEdit(PlayerController pc)
        {
            var hand = pc.rig.right;
            if (!Physics.Raycast(hand.worldPos, pc.rig.AimDir(hand), out RaycastHit hit, 6f, Layers.WorldMask, QueryTriggerInteraction.Ignore)) return;
            var piece = hit.collider.GetComponentInParent<BuildPiece>();
            if (piece == null || piece.temp) return;
            if (piece.owner != pc.myId || piece.kind != "wall") { UIManager.I.Toast("Only your own walls can be edited"); return; }
            string next = piece.edit == "" ? "door" : piece.edit == "door" ? "window" : "";
            if (pc.net != null) pc.net.SendEdit(piece.id, next);
            AudioBank.Play2D("build", 0.6f, 1.3f);
        }

        // ------------------------------------------------------------ server events

        public void HandleBuild(BuildInfo b)
        {
            Vector3 pos = Island.FromFlat(b.p);
            if (b.o == (GameManager.I != null ? GameManager.I.myId : -1))
            {
                for (int i = predictions.Count - 1; i >= 0; i--)
                {
                    var pp = predictions[i];
                    if (pp.piece == null) { predictions.RemoveAt(i); continue; }
                    if (pp.piece.temp && pp.piece.kind == b.k && pp.piece.mat == b.m && Vector3.Distance(pp.piece.transform.position, pos) < 0.05f)
                    {
                        pp.piece.Bind(b.id);
                        predictions.RemoveAt(i);
                        return;
                    }
                }
            }
            BuildPiece.Spawn(b.id, b.k, b.m, pos, b.yaw, b.hp, b.edit, b.o);
        }

        public void HandleEdit(string id, string e, float hp)
        {
            if (BuildPiece.All.TryGetValue(id, out var p) && p != null) p.SetEdit(e, hp);
        }

        public void HandleHp(string id, float hp)
        {
            if (BuildPiece.All.TryGetValue(id, out var p) && p != null) p.SetHp(hp);
        }

        public void HandleDel(string id, int by)
        {
            if (BuildPiece.All.TryGetValue(id, out var p) && p != null)
            {
                BuildPiece.All.Remove(id);
                if (p != null)
                {
                    Fx.Impact(p.transform.position + Vector3.up * 1.2f, 3f);
                    Destroy(p.gameObject);
                }
                AudioBank.Play3D("break", p != null ? p.transform.position : Vector3.zero, 0.8f);
            }
        }

        public void HandleErr()
        {
            if (predictions.Count > 0)
            {
                var last = predictions[predictions.Count - 1];
                predictions.RemoveAt(predictions.Count - 1);
                if (last.piece != null) Destroy(last.piece.gameObject);
            }
        }
    }
}
