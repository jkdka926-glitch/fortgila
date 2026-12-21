// Small procedural mesh builder used for the island chunks, build pieces and props.
using System.Collections.Generic;
using UnityEngine;

namespace Fortgila
{
    public class MeshBuilder
    {
        public readonly List<Vector3> verts = new List<Vector3>();
        public readonly List<Vector3> normals = new List<Vector3>();
        public readonly List<Vector2> uvs = new List<Vector2>();
        readonly List<int>[] subs;

        public MeshBuilder(int subCount)
        {
            subs = new List<int>[subCount];
            for (int i = 0; i < subCount; i++) subs[i] = new List<int>();
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int sub)
        {
            Vector3 n = Vector3.Cross(b - a, c - a).normalized;
            if (n.sqrMagnitude < 1e-8f) n = Vector3.Cross(c - a, d - a).normalized;
            int i0 = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
            for (int i = 0; i < 4; i++) normals.Add(n);
            uvs.Add(new Vector2(0, 0)); uvs.Add(new Vector2(0, 1)); uvs.Add(new Vector2(1, 1)); uvs.Add(new Vector2(1, 0));
            var s = subs[sub];
            s.Add(i0); s.Add(i0 + 1); s.Add(i0 + 2);
            s.Add(i0); s.Add(i0 + 2); s.Add(i0 + 3);
        }

        public void Tri(Vector3 a, Vector3 b, Vector3 c, int sub)
        {
            Vector3 n = Vector3.Cross(b - a, c - a).normalized;
            int i0 = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c);
            normals.Add(n); normals.Add(n); normals.Add(n);
            uvs.Add(new Vector2(0, 0)); uvs.Add(new Vector2(0, 1)); uvs.Add(new Vector2(1, 1));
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

        // Tapered cylinder / cone: rTop may be 0.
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
                Quad(p0, p3, p2, p1, sub);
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
