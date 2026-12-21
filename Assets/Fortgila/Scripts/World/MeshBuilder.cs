// Small procedural mesh builder used for the island chunks, build pieces and props.
// UVs are world-projected (one texture tile per 2.5 m) so PBR textures keep a
// constant texel density on every wall, roof, rock and build piece.
using System.Collections.Generic;
using UnityEngine;

namespace Fortgila
{
    public class MeshBuilder
    {
        public const float UvScale = 0.4f;
        public readonly List<Vector3> verts = new List<Vector3>();
        public readonly List<Vector3> normals = new List<Vector3>();
        public readonly List<Vector2> uvs = new List<Vector2>();
        readonly List<int>[] subs;

        public MeshBuilder(int subCount)
        {
            subs = new List<int>[subCount];
            for (int i = 0; i < subCount; i++) subs[i] = new List<int>();
        }

        static Vector2 ProjectUV(Vector3 p, Vector3 n)
        {
            float ax = Mathf.Abs(n.x), ay = Mathf.Abs(n.y), az = Mathf.Abs(n.z);
            if (ay >= ax && ay >= az) return new Vector2(p.x, p.z) * UvScale;
            if (ax >= az) return new Vector2(p.z, p.y) * UvScale;
            return new Vector2(p.x, p.y) * UvScale;
        }

        public void QuadUV(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, int sub)
        {
            if (n.sqrMagnitude < 1e-8f) n = Vector3.Cross(b - a, c - a).normalized;
            int i0 = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
            normals.Add(n); normals.Add(n); normals.Add(n); normals.Add(n);
            uvs.Add(ua); uvs.Add(ub); uvs.Add(uc); uvs.Add(ud);
            var s = subs[sub];
            s.Add(i0); s.Add(i0 + 1); s.Add(i0 + 2);
            s.Add(i0); s.Add(i0 + 2); s.Add(i0 + 3);
        }

        // Quad with per-vertex normals (smooth shading, used for terrain).
        public void QuadSmooth(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 na, Vector3 nb, Vector3 nc, Vector3 nd, int sub)
        {
            Vector3 n = Vector3.Cross(b - a, c - a).normalized;
            int i0 = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
            normals.Add(na); normals.Add(nb); normals.Add(nc); normals.Add(nd);
            uvs.Add(ProjectUV(a, n)); uvs.Add(ProjectUV(b, n)); uvs.Add(ProjectUV(c, n)); uvs.Add(ProjectUV(d, n));
            var s = subs[sub];
            s.Add(i0); s.Add(i0 + 1); s.Add(i0 + 2);
            s.Add(i0); s.Add(i0 + 2); s.Add(i0 + 3);
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int sub)
        {
            Vector3 n = Vector3.Cross(b - a, c - a).normalized;
            if (n.sqrMagnitude < 1e-8f) n = Vector3.Cross(c - a, d - a).normalized;
            QuadUV(a, b, c, d, n, ProjectUV(a, n), ProjectUV(b, n), ProjectUV(c, n), ProjectUV(d, n), sub);
        }

        public void Tri(Vector3 a, Vector3 b, Vector3 c, int sub)
        {
            Vector3 n = Vector3.Cross(b - a, c - a).normalized;
            int i0 = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c);
            normals.Add(n); normals.Add(n); normals.Add(n);
            uvs.Add(ProjectUV(a, n)); uvs.Add(ProjectUV(b, n)); uvs.Add(ProjectUV(c, n));
            var s = subs[sub];
            s.Add(i0); s.Add(i0 + 1); s.Add(i0 + 2);
        }

        public void Box(Vector3 center, Vector3 size, Quaternion rot, int sub)
        {
            Vector3 X = rot * new Vector3(size.x * 0.5f, 0, 0);
            Vector3 Y = rot * new Vector3(0, size.y * 0.5f, 0);
            Vector3 Z = rot * new Vector3(0, 0, size.z * 0.5f);
            Vector3 c = center;
            // +Z
            Quad(c - X - Y + Z, c + X - Y + Z, c + X + Y + Z, c - X + Y + Z, sub);
            // -Z
            Quad(c + X - Y - Z, c - X - Y - Z, c - X + Y - Z, c + X + Y - Z, sub);
            // +X
            Quad(c + X - Y + Z, c + X - Y - Z, c + X + Y - Z, c + X + Y + Z, sub);
            // -X
            Quad(c - X - Y - Z, c - X - Y + Z, c - X + Y + Z, c - X + Y - Z, sub);
            // +Y
            Quad(c - X + Y + Z, c + X + Y + Z, c + X + Y - Z, c - X + Y - Z, sub);
            // -Y
            Quad(c - X - Y - Z, c + X - Y - Z, c + X - Y + Z, c - X - Y + Z, sub);
        }

        public void Box(Vector3 center, Vector3 size, int sub)
        {
            Box(center, size, Quaternion.identity, sub);
        }

        // Tapered cylinder / cone: rTop may be 0. Side UVs wrap around the
        // circumference and rise with height so bark, metal and trunks tile correctly.
        public void Cylinder(Vector3 basePos, float rBottom, float rTop, float height, int sides, int sub)
        {
            for (int i = 0; i < sides; i++)
            {
                float a0 = i / (float)sides * Mathf.PI * 2f;
                float a1 = (i + 1) / (float)sides * Mathf.PI * 2f;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0));
                Vector3 d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
                Vector3 p0 = basePos + d0 * rBottom;
                Vector3 p1 = basePos + d1 * rBottom;
                Vector3 p2 = basePos + Vector3.up * height + d1 * rTop;
                Vector3 p3 = basePos + Vector3.up * height + d0 * rTop;
                Vector3 n = Vector3.Cross(p3 - p0, p2 - p0).normalized;
                if (n.sqrMagnitude < 1e-8f) n = d0;
                float u0 = a0 * Mathf.Max(rBottom, 0.2f) * UvScale * 2f;
                float u1 = a1 * Mathf.Max(rBottom, 0.2f) * UvScale * 2f;
                float v0 = 0f, v1 = height * UvScale;
                QuadUV(p0, p3, p2, p1, n, new Vector2(u0, v0), new Vector2(u0, v1), new Vector2(u1, v1), new Vector2(u1, v0), sub);
            }
        }

        // Add a sunken, noise-displaced sphere: used for rocks and foliage clumps.
        static float RockNoise(Vector3 p, int seed)
        {
            float n = Mathf.PerlinNoise(p.x * 1.7f + seed * 3.1f, p.z * 1.7f + p.y * 1.3f + seed * 1.7f);
            float n2 = Mathf.PerlinNoise(p.y * 3.3f + seed * 5.3f, p.x * 3.1f + p.z * 2.7f);
            return 0.72f + n * 0.36f + n2 * 0.14f;
        }

        public void Rock(Vector3 center, float radius, Vector3 scale, Quaternion rot, int seed, int sub)
        {
            const int rings = 5, segs = 7;
            Vector3[,] grid = new Vector3[rings + 1, segs + 1];
            for (int r = 0; r <= rings; r++)
            {
                float phi = Mathf.PI * r / rings;
                float y = Mathf.Cos(phi), rad = Mathf.Sin(phi);
                for (int s = 0; s <= segs; s++)
                {
                    float th = Mathf.PI * 2f * s / segs;
                    Vector3 dir = new Vector3(Mathf.Cos(th) * rad, y, Mathf.Sin(th) * rad);
                    float k = RockNoise(dir, seed) * radius;
                    Vector3 p = Vector3.Scale(dir * k, scale);
                    grid[r, s] = center + rot * p;
                }
            }
            for (int r = 0; r < rings; r++)
                for (int s = 0; s < segs; s++)
                {
                    Vector3 a = grid[r, s], b = grid[r, s + 1], c = grid[r + 1, s + 1], d = grid[r + 1, s];
                    Vector3 n = Vector3.Cross(b - a, c - a);
                    Vector3 outward = (a + b + c + d) * 0.25f - center;
                    if (n.sqrMagnitude < 1e-9f || Vector3.Dot(n, outward) < 0f) Quad(a, d, c, b, sub);
                    else Quad(a, b, c, d, sub);
                }
        }

        // Foliage clump: irregular smooth-shaded blob (normals point radially out
        // of the clump so the sun shades it softly instead of faceting).
        public void Blob(Vector3 center, float radius, Vector3 scale, int seed, int sub)
        {
            const int rings = 6, segs = 9;
            Vector3[,] grid = new Vector3[rings + 1, segs + 1];
            Vector3[,] nrm = new Vector3[rings + 1, segs + 1];
            for (int r = 0; r <= rings; r++)
            {
                float phi = Mathf.PI * r / rings;
                float y = Mathf.Cos(phi), rad = Mathf.Sin(phi);
                for (int s = 0; s <= segs; s++)
                {
                    float th = Mathf.PI * 2f * s / segs;
                    Vector3 dir = new Vector3(Mathf.Cos(th) * rad, y, Mathf.Sin(th) * rad);
                    float k = RockNoise(dir, seed) * radius;
                    Vector3 p = Vector3.Scale(dir * k, scale);
                    grid[r, s] = center + p;
                    nrm[r, s] = Vector3.Scale(dir, new Vector3(1f / scale.x, 1f / scale.y, 1f / scale.z)).normalized;
                }
            }
            for (int r = 0; r < rings; r++)
                for (int s = 0; s < segs; s++)
                {
                    Vector3 a = grid[r, s], b = grid[r, s + 1], c = grid[r + 1, s + 1], d = grid[r + 1, s];
                    Vector3 n = Vector3.Cross(b - a, c - a);
                    Vector3 outward = (a + b + c + d) * 0.25f - center;
                    if (n.sqrMagnitude < 1e-9f) continue;
                    if (Vector3.Dot(n, outward) < 0f) QuadSmooth(a, d, c, b, nrm[r, s], nrm[r + 1, s], nrm[r + 1, s + 1], nrm[r, s + 1], sub);
                    else QuadSmooth(a, b, c, d, nrm[r, s], nrm[r, s + 1], nrm[r + 1, s + 1], nrm[r + 1, s], sub);
                }
        }

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name };
            if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = subs.Length;
            for (int i = 0; i < subs.Length; i++) mesh.SetTriangles(subs[i], i);
            mesh.RecalculateBounds();
            return mesh;
        }

        public bool HasTris(int sub) { return subs[sub].Count > 0; }
    }
}
