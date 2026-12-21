// Player-built structures (wall, floor, ramp, roof) with materials, health,
// edits (door / window) and snapping-friendly origin conventions.
// Local space: cell footprint 3 x 3 m, origin at the bottom centre of the cell.
using System.Collections.Generic;
using UnityEngine;

namespace Fortgila
{
    public class BuildPiece : MonoBehaviour
    {
        public string id, kind, mat, edit = "";
        public float hp, maxHp;
        public int owner;
        public bool temp;

        MeshFilter mf;
        MeshRenderer mr;
        MeshCollider mc;
        MaterialPropertyBlock mpb;
        static readonly Dictionary<string, Mesh> meshCache = new Dictionary<string, Mesh>();
        static readonly Dictionary<string, Material> matCache = new Dictionary<string, Material>();
        public static readonly Dictionary<string, BuildPiece> All = new Dictionary<string, BuildPiece>();

        public static void ClearAll()
        {
            foreach (var p in All.Values) if (p != null) Destroy(p.gameObject);
            All.Clear();
        }

        public static BuildPiece Spawn(string id, string kind, string mat, Vector3 pos, float yaw, float hp, string edit, int owner, bool temp = false)
        {
            if (!string.IsNullOrEmpty(id) && All.TryGetValue(id, out var existing) && existing != null)
            {
                existing.Apply(kind, mat, pos, yaw, hp, edit, owner);
                return existing;
            }
            var go = new GameObject("Build_" + kind + "_" + mat + (temp ? "_tmp" : ""));
            go.layer = Layers.World;
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0, yaw, 0);
            var p = go.AddComponent<BuildPiece>();
            p.id = id; p.temp = temp; p.mpb = new MaterialPropertyBlock();
            p.mf = go.AddComponent<MeshFilter>();
            p.mr = go.AddComponent<MeshRenderer>();
            p.mr.sharedMaterial = MatFor(mat);
            p.mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            p.mc = go.AddComponent<MeshCollider>();
            p.Apply(kind, mat, pos, yaw, hp, edit, owner);
            if (!string.IsNullOrEmpty(id)) All[id] = p;
            return p;
        }

        public void Apply(string k, string m, Vector3 pos, float yaw, float h, string e, int own)
        {
            kind = k; mat = m; edit = e ?? ""; owner = own;
            maxHp = Proto.BuildHp(m);
            transform.position = pos;
            transform.rotation = Quaternion.Euler(0, yaw, 0);
            var mesh = MeshFor(kind, edit);
            mf.sharedMesh = mesh;
            mc.sharedMesh = mesh;
            mr.sharedMaterial = MatFor(mat);
            SetHp(h);
        }

        public void Bind(string realId)
        {
            if (!string.IsNullOrEmpty(id)) All.Remove(id);
            id = realId;
            temp = false;
            All[realId] = this;
        }

        public void SetHp(float h)
        {
            hp = Mathf.Max(0f, h);
            float frac = maxHp > 0 ? Mathf.Clamp01(hp / maxHp) : 1f;
            Color baseCol = BaseColor(mat);
            Color dmg = new Color(baseCol.r * 0.35f, baseCol.g * 0.33f, baseCol.b * 0.33f, 1f);
            mpb.SetColor("_BaseColor", Color.Lerp(dmg, baseCol, frac));
            mr.SetPropertyBlock(mpb);
        }

        public void SetEdit(string e, float h)
        {
            edit = e ?? "";
            var mesh = MeshFor(kind, edit);
            mf.sharedMesh = mesh;
            mc.sharedMesh = mesh;
            SetHp(h);
        }

        public static Color BaseColor(string m)
        {
            switch (m)
            {
                case "brick": return new Color(0.62f, 0.29f, 0.20f);
                case "metal": return new Color(0.52f, 0.56f, 0.62f);
                default: return new Color(0.56f, 0.39f, 0.21f);
            }
        }

        public static Color GhostColor(string m)
        {
            switch (m)
            {
                case "brick": return new Color(0.95f, 0.45f, 0.35f);
                case "metal": return new Color(0.70f, 0.85f, 1.0f);
                default: return new Color(0.95f, 0.75f, 0.40f);
            }
        }

        static Material MatFor(string m)
        {
            if (!matCache.TryGetValue(m, out var mat) || mat == null)
            {
                mat = new Material(Shaders.Find("Universal Render Pipeline/Lit")) { name = "Build_" + m };
                mat.SetFloat("_Metallic", m == "metal" ? 0.55f : 0f);
                mat.SetFloat("_Smoothness", m == "metal" ? 0.55f : 0.18f);
                mat.SetColor("_BaseColor", BaseColor(m));
                matCache[m] = mat;
            }
            return mat;
        }

        public static Mesh MeshFor(string kind, string edit)
        {
            string key = kind + ":" + edit;
            if (meshCache.TryGetValue(key, out var cached) && cached != null) return cached;
            var mb = new MeshBuilder(3); // 0 wood/planks, 1 trim, 2 dark
            switch (kind)
            {
                case "floor":
                    mb.Box(new Vector3(0, 0.08f, 0), new Vector3(3f, 0.16f, 3f), 0);
                    // plank grooves
                    for (int i = -1; i <= 1; i++) mb.Box(new Vector3(i * 0.95f, 0.165f, 0), new Vector3(0.06f, 0.01f, 2.9f), 1);
                    break;
                case "ramp":
                    BuildRamp(mb);
                    break;
                case "roof":
                    BuildRoof(mb);
                    break;
                default:
                    BuildWall(mb, edit);
                    break;
            }
            var mesh = mb.ToMesh("Build_" + key);
            mesh.RecalculateBounds();
            meshCache[key] = mesh;
            return mesh;
        }

        static void BuildWall(MeshBuilder mb, string edit)
        {
            const float t = 0.16f;
            if (edit == "door")
            {
                mb.Box(new Vector3(-1.1f, 1.5f, 0), new Vector3(0.8f, 3f, t), 0);
                mb.Box(new Vector3(1.1f, 1.5f, 0), new Vector3(0.8f, 3f, t), 0);
                mb.Box(new Vector3(0f, 2.55f, 0), new Vector3(1.4f, 0.9f, t), 0);
            }
            else if (edit == "window")
            {
                mb.Box(new Vector3(0f, 0.45f, 0), new Vector3(3f, 0.9f, t), 0);
                mb.Box(new Vector3(0f, 2.5f, 0), new Vector3(3f, 1f, t), 0);
                mb.Box(new Vector3(-1.05f, 1.45f, 0), new Vector3(0.9f, 1.1f, t), 0);
                mb.Box(new Vector3(1.05f, 1.45f, 0), new Vector3(0.9f, 1.1f, t), 0);
                mb.Box(new Vector3(0f, 0.95f, 0), new Vector3(1.2f, 0.1f, t + 0.05f), 1);
            }
            else
            {
                mb.Box(new Vector3(0f, 1.5f, 0), new Vector3(3f, 3f, t), 0);
                // trim beams
                mb.Box(new Vector3(0f, 0.1f, 0), new Vector3(3f, 0.2f, t + 0.06f), 1);
                mb.Box(new Vector3(0f, 2.9f, 0), new Vector3(3f, 0.2f, t + 0.06f), 1);
                mb.Box(new Vector3(-1.4f, 1.5f, 0), new Vector3(0.2f, 3f, t + 0.06f), 1);
                mb.Box(new Vector3(1.4f, 1.5f, 0), new Vector3(0.2f, 3f, t + 0.06f), 1);
            }
        }

        static void BuildRamp(MeshBuilder mb)
        {
            const float H = 3f;
            // top sloped face
            mb.Quad(new Vector3(-1.5f, 0.14f, -1.5f), new Vector3(-1.5f, H + 0.14f, 1.5f), new Vector3(1.5f, H + 0.14f, 1.5f), new Vector3(1.5f, 0.14f, -1.5f), 0);
            // back face
            mb.Quad(new Vector3(-1.5f, 0f, 1.5f), new Vector3(1.5f, 0f, 1.5f), new Vector3(1.5f, H + 0.14f, 1.5f), new Vector3(-1.5f, H + 0.14f, 1.5f), 1);
            // bottom
            mb.Quad(new Vector3(-1.5f, 0f, 1.5f), new Vector3(-1.5f, 0f, -1.5f), new Vector3(1.5f, 0f, -1.5f), new Vector3(1.5f, 0f, 1.5f), 1);
            // sides
            mb.Tri(new Vector3(1.5f, 0f, -1.5f), new Vector3(1.5f, H + 0.14f, 1.5f), new Vector3(1.5f, 0f, 1.5f), 1);
            mb.Tri(new Vector3(-1.5f, 0f, -1.5f), new Vector3(-1.5f, 0f, 1.5f), new Vector3(-1.5f, H + 0.14f, 1.5f), 1);
            // ribs
            for (int i = 0; i < 3; i++)
            {
                float z = -1f + i * 1f;
                float y = (z + 1.5f) / 3f * H;
                mb.Box(new Vector3(0, y + 0.16f, z), new Vector3(3f, 0.06f, 0.1f), 1);
            }
        }

        static void BuildRoof(MeshBuilder mb)
        {
            const float H = 1.8f;
            Vector3 apex = new Vector3(0, H, 0);
            Vector3 a = new Vector3(-1.5f, 0, 1.5f), b = new Vector3(1.5f, 0, 1.5f), c = new Vector3(1.5f, 0, -1.5f), d = new Vector3(-1.5f, 0, -1.5f);
            mb.Tri(a, b, apex, 0);
            mb.Tri(b, c, apex, 0);
            mb.Tri(c, d, apex, 0);
            mb.Tri(d, a, apex, 0);
            mb.Box(new Vector3(0, 0.06f, 0), new Vector3(3f, 0.12f, 3f), 1);
            mb.Box(new Vector3(0, H - 0.05f, 0), new Vector3(0.16f, 0.2f, 0.16f), 1);
        }
    }
}
