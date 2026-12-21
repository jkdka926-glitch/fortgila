// Procedural island: terrain, ocean, mountains, lakes, a river, forests of
// climbable trees, towns with abandoned buildings and hidden cabins.
// All world geometry is combined into 4x4 chunk meshes (one MeshCollider each)
// to keep draw calls and physics cheap on Quest.
using System.Collections.Generic;
using UnityEngine;

namespace Fortgila
{
    public class Island : MonoBehaviour
    {
        public const float Half = 540f;
        public const float WaterLevel = 0f;
        const int Cells = 128;
        const int Chunks = 4;
        const float Size = Half * 2f;
        public static Island I;

        public struct TownDef { public Vector2 c; public float r; public float y; public string name; }
        public static readonly Vector2[] TownCenters =
        {
            new Vector2(200f, 40f), new Vector2(30f, 230f), new Vector2(-190f, 170f),
            new Vector2(-230f, -60f), new Vector2(-40f, -220f), new Vector2(210f, -170f),
        };
        public static readonly string[] TownNames = { "Ridgewood", "Palm Bay", "Old Mill", "Stonefall", "Lakeside", "Dustgate" };
        public static TownDef[] Towns;
        static readonly Vector2[] MountainDefs =
        {
            new Vector2(110f, 70f), new Vector2(-200f, 150f), new Vector2(-70f, -260f),
        };
        static readonly float[] MountainH = { 92f, 78f, 84f };
        static readonly Vector2[] LakeDefs = { new Vector2(205f, -95f), new Vector2(-140f, -30f) };
        static readonly float[] LakeR = { 44f, 30f };
        static readonly float[] LakeD = { 10f, 8f };

        Material[] mats;
        float[,] heights;
        readonly List<GameObject> chunks = new List<GameObject>();

        // ------------------------------------------------------------ height

        static float RawHeight(float x, float z)
        {
            float r = Mathf.Sqrt(x * x + z * z);
            float land = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(505f, 345f, r));
            float h = -7f + land * 12f;
            float n = Mathf.PerlinNoise(x * 0.0062f + 40f, z * 0.0062f + 40f);
            float n2 = Mathf.PerlinNoise(x * 0.021f + 11f, z * 0.021f + 7f);
            h += ((n * 0.75f + n2 * 0.25f) - 0.42f) * 16f * land;

            for (int i = 0; i < MountainDefs.Length; i++)
            {
                float d = Vector2.Distance(new Vector2(x, z), MountainDefs[i]);
                if (d < 150f)
                {
                    float k = 1f - d / 150f;
                    float ridge = Mathf.PerlinNoise(x * 0.03f + i * 13f, z * 0.03f + i * 7f) * 0.35f + 0.65f;
                    h += MountainH[i] * k * k * (2f - k) * ridge;
                }
            }
            for (int i = 0; i < LakeDefs.Length; i++)
            {
                float d = Vector2.Distance(new Vector2(x, z), LakeDefs[i]);
                if (d < LakeR[i])
                {
                    float k = 1f - d / LakeR[i];
                    h -= LakeD[i] * Mathf.SmoothStep(0f, 1f, k * 1.6f);
                }
            }
            // River from the east lake to the coast.
            if (x > 200f && x < 520f)
            {
                float rz = -95f + Mathf.Sin((x - 205f) * 0.032f) * 24f - (x - 205f) * 0.12f;
                float d = Mathf.Abs(z - rz);
                if (d < 13f)
                {
                    float k = 1f - d / 13f;
                    h -= 6.5f * Mathf.SmoothStep(0f, 1f, k * 1.5f);
                }
            }
            return h;
        }

        public static float HeightAt(float x, float z)
        {
            float h = RawHeight(x, z);
            if (Towns == null) InitTowns();
            for (int i = 0; i < Towns.Length; i++)
            {
                float d = Vector2.Distance(new Vector2(x, z), Towns[i].c);
                if (d < Towns[i].r * 1.35f)
                {
                    float w = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Towns[i].r * 0.72f, Towns[i].r * 1.35f, d));
                    h = Mathf.Lerp(h, Towns[i].y, w);
                }
            }
            return h;
        }

        static void InitTowns()
        {
            Towns = new TownDef[TownCenters.Length];
            for (int i = 0; i < Towns.Length; i++)
            {
                float y = Mathf.Max(5f, RawHeight(TownCenters[i].x, TownCenters[i].y));
                Towns[i] = new TownDef { c = TownCenters[i], r = 36f, y = y, name = TownNames[i] };
            }
        }

        public static Vector3 OnGround(float x, float z, float lift = 0f)
        {
            return new Vector3(x, Mathf.Max(HeightAt(x, z), WaterLevel + 0.05f) + lift, z);
        }

        // The game server simulates a flat plane (y = 0 is the ground). Positions
        // sent to it use height above the terrain; positions from it are lifted
        // back onto the terrain. This keeps hit checks and distances correct on
        // hills and mountains.
        public static Vector3 ToFlat(Vector3 w)
        {
            return new Vector3(w.x, w.y - OnGround(w.x, w.z, 0f).y, w.z);
        }

        public static Vector3 FromFlat(float[] p)
        {
            Vector3 g = OnGround(p[0], p[2], 0f);
            return new Vector3(p[0], g.y + p[1], p[2]);
        }

        public static Vector3 FlatDir(Vector3 worldOrigin, Vector3 dir)
        {
            Vector3 o = ToFlat(worldOrigin);
            Vector3 far = ToFlat(worldOrigin + dir * 60f);
            Vector3 d = far - o;
            return d.sqrMagnitude < 1e-6f ? dir : d.normalized;
        }

        public static bool InTown(float x, float z, float pad = 4f)
        {
            if (Towns == null) InitTowns();
            for (int i = 0; i < Towns.Length; i++)
                if (Vector2.Distance(new Vector2(x, z), Towns[i].c) < Towns[i].r + pad) return true;
            return false;
        }

        // ------------------------------------------------------------ build

        public static Island Create(Transform parent)
        {
            var go = new GameObject("Island");
            go.transform.SetParent(parent, false);
            I = go.AddComponent<Island>();
            I.Generate();
            return I;
        }

        void Generate()
        {
            if (Towns == null) InitTowns();
            mats = MakeMaterials();
            heights = new float[Cells + 1, Cells + 1];
            float step = Size / Cells;
            for (int i = 0; i <= Cells; i++)
                for (int j = 0; j <= Cells; j++)
                    heights[i, j] = HeightAt(-Half + i * step, -Half + j * step);

            int chunkCells = Cells / Chunks;
            for (int cx = 0; cx < Chunks; cx++)
            {
                for (int cz = 0; cz < Chunks; cz++)
                {
                    var mb = new MeshBuilder(mats.Length);
                    int i0 = cx * chunkCells, j0 = cz * chunkCells;
                    for (int i = i0; i < i0 + chunkCells; i++)
                    {
                        for (int j = j0; j < j0 + chunkCells; j++)
                        {
                            Vector3 a = V(i, j), b = V(i + 1, j), c = V(i + 1, j + 1), d = V(i, j + 1);
                            float hc = (a.y + c.y) * 0.5f;
                            float slope = Mathf.Abs(a.y - c.y) / step + Mathf.Abs(b.y - d.y) / step;
                            int sub = Biome(hc, slope, a.x + step * 0.5f, a.z + step * 0.5f);
                            // Wound so the face normal points up (+Y); a,b,c,d would face down.
                            mb.Quad(a, d, c, b, sub);
                        }
                    }
                    var go = new GameObject("Chunk_" + cx + "_" + cz);
                    go.transform.SetParent(transform, false);
                    go.layer = Layers.World;
                    var mf = go.AddComponent<MeshFilter>();
                    var mr = go.AddComponent<MeshRenderer>();
                    chunks.Add(go);
                    fillers.Add(new PendingChunk { go = go, mb = mb, mf = mf, mr = mr, cx = cx, cz = cz });
                }
            }

            Decorate();
            FinishChunks();

            // Ocean plane + invisible water floor collider (so you can stand/wade shallowly).
            var water = GameObject.CreatePrimitive(PrimitiveType.Plane);
            water.name = "Ocean";
            Destroy(water.GetComponent<Collider>());
            water.transform.SetParent(transform, false);
            water.transform.position = new Vector3(0, WaterLevel, 0);
            water.transform.localScale = new Vector3(140f, 1f, 140f);
            var wr = water.GetComponent<MeshRenderer>();
            wr.sharedMaterial = MakeMat("OceanMat", new Color(0.05f, 0.27f, 0.42f), 0.15f, 0.92f, true, 0.88f);
            wr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            SetupLighting();
        }

        struct PendingChunk { public GameObject go; public MeshBuilder mb; public MeshFilter mf; public MeshRenderer mr; public int cx, cz; }
        readonly List<PendingChunk> fillers = new List<PendingChunk>();

        Vector3 V(int i, int j)
        {
            float step = Size / Cells;
            return new Vector3(-Half + i * step, heights[i, j], -Half + j * step);
        }

        int Biome(float h, float slope, float x, float z)
        {
            if (h < 1.3f) return 0;              // sand
            if (h > 74f) return 3;               // snow
            if (slope > 0.95f) return 2;         // rock
            if (InTown(x, z, 0f)) return 4;      // dirt ground
            return 1;                            // grass
        }

        PendingChunk ChunkAt(float x, float z)
        {
            float c = Size / Chunks;
            int cx = Mathf.Clamp(Mathf.FloorToInt((x + Half) / c), 0, Chunks - 1);
            int cz = Mathf.Clamp(Mathf.FloorToInt((z + Half) / c), 0, Chunks - 1);
            // fillers are created in cx-major, cz-minor order
            return fillers[cx * Chunks + cz];
        }

        void FinishChunks()
        {
            for (int k = 0; k < fillers.Count; k++)
            {
                var p = fillers[k];
                var mesh = p.mb.ToMesh(p.go.name);
                p.mf.sharedMesh = mesh;
                p.mr.sharedMaterials = mats;
                var mc = p.go.AddComponent<MeshCollider>();
                mc.sharedMesh = mesh;
            }
        }

        // ------------------------------------------------------------ decor

        void Decorate()
        {
            // Trees in forest clusters.
            var rng = new System.Random(1337);
            int placed = 0;
            for (int i = 0; i < 5200 && placed < 430; i++)
            {
                float x = (float)(rng.NextDouble() * 2 - 1) * 480f;
                float z = (float)(rng.NextDouble() * 2 - 1) * 480f;
                float forest = Mathf.PerlinNoise(x * 0.011f + 71f, z * 0.011f + 23f);
                if (forest < 0.56f) continue;
                float h = HeightAt(x, z);
                if (h < 3.2f || h > 66f || InTown(x, z, 10f)) continue;
                float slope = Mathf.Abs(HeightAt(x + 2f, z) - HeightAt(x - 2f, z)) + Mathf.Abs(HeightAt(x, z + 2f) - HeightAt(x, z - 2f));
                if (slope > 2.2f) continue;
                AddTree(x, h, z, 0.8f + (float)rng.NextDouble() * 0.7f);
                placed++;
            }
            // Rocks.
            for (int i = 0; i < 160; i++)
            {
                float x = (float)(rng.NextDouble() * 2 - 1) * 470f;
                float z = (float)(rng.NextDouble() * 2 - 1) * 470f;
                float h = HeightAt(x, z);
                if (h < 1f || InTown(x, z, 2f)) continue;
                float s = 0.7f + (float)rng.NextDouble() * 1.8f;
                var ch = ChunkAt(x, z);
                ch.mb.Box(new Vector3(x, h + s * 0.3f, z), new Vector3(s * 1.6f, s * 1.1f, s * 1.3f), Quaternion.Euler(0, (float)rng.NextDouble() * 90f, (float)rng.NextDouble() * 20f - 10f), 2);
            }
            // Towns.
            for (int t = 0; t < Towns.Length; t++) BuildTown(Towns[t], t, rng);
            // Hidden cabins.
            for (int i = 0; i < 12; i++)
            {
                float ang = (float)(rng.NextDouble() * Mathf.PI * 2f);
                float rad = 110f + (float)rng.NextDouble() * 250f;
                float x = Mathf.Cos(ang) * rad, z = Mathf.Sin(ang) * rad;
                if (InTown(x, z, 12f)) continue;
                float h = HeightAt(x, z);
                if (h < 3f || h > 60f) continue;
                AddBuilding(x, h, z, 7f + (float)rng.NextDouble() * 3f, 5f, 3f + (float)rng.NextDouble() * 1.2f, (float)(rng.NextDouble() * 360f), rng, 0.35f);
            }
            // Watch towers on two hills (large structures).
            AddTower(60f, 150f, rng);
            AddTower(-110f, -120f, rng);
            // Wooden dock / pier at the south beach for a landmark.
            for (int i = 0; i < 10; i++)
            {
                var ch = ChunkAt(0, -455f - i * 3f);
                float z = -452f - i * 3f;
                float h = Mathf.Max(HeightAt(0, z), 0.4f);
                ch.mb.Box(new Vector3(0, h + 0.55f, z), new Vector3(3f, 0.18f, 2.6f), 5);
                if (i % 3 == 0)
                {
                    ch.mb.Box(new Vector3(-1.3f, h - 0.2f, z), new Vector3(0.2f, 2.6f, 0.2f), 5);
                    ch.mb.Box(new Vector3(1.3f, h - 0.2f, z), new Vector3(0.2f, 2.6f, 0.2f), 5);
                }
            }
        }

        void AddTree(float x, float y, float z, float s)
        {
            var ch = ChunkAt(x, z);
            Vector3 b = new Vector3(x, y - 0.3f, z);
            ch.mb.Cylinder(b, 0.34f * s, 0.2f * s, 3.4f * s, 6, 5);
            ch.mb.Cylinder(b + Vector3.up * (2.6f * s), 1.75f * s, 0f, 3.3f * s, 7, 6);
            ch.mb.Cylinder(b + Vector3.up * (4.6f * s), 1.25f * s, 0f, 2.8f * s, 7, 6);
        }

        void BuildTown(TownDef town, int seed, System.Random rng)
        {
            int lots = 8;
            for (int i = 0; i < lots; i++)
            {
                float ang = (i / (float)lots) * Mathf.PI * 2f + seed * 0.7f + (float)rng.NextDouble() * 0.3f;
                float rad = 10f + (float)rng.NextDouble() * 18f;
                float x = town.c.x + Mathf.Cos(ang) * rad;
                float z = town.c.y + Mathf.Sin(ang) * rad;
                float w = 6f + (float)rng.NextDouble() * 5f;
                float d = 5f + (float)rng.NextDouble() * 4f;
                float hgt = 3.2f + (float)rng.NextDouble() * 3.8f;
                float yaw = (float)(rng.NextDouble() * 360f);
                bool ruined = rng.NextDouble() < 0.35;
                AddBuilding(x, town.y, z, w, d, hgt, yaw, rng, ruined ? 0.6f : 0.08f);
            }
            // A central hall / warehouse in every town.
            AddBuilding(town.c.x, town.y, town.c.y, 14f, 9f, 6f, seed * 37f, rng, 0.1f);
        }

        void AddBuilding(float x, float groundY, float z, float w, float d, float h, float yaw, System.Random rng, float ruin)
        {
            var ch = ChunkAt(x, z);
            Quaternion rot = Quaternion.Euler(0, yaw, 0);
            Vector3 origin = new Vector3(x, groundY, z);
            float t = 0.35f;
            bool ruinWalls = ruin > 0.3f && rng.NextDouble() < 0.5;
            // Walls (four slabs, with gaps for windows / doors as separate blocks).
            float wallH = h;
            // front/back walls along X, side walls along Z
            AddWall(ch, origin, rot, new Vector3(0, wallH * 0.5f, d * 0.5f), w, wallH, t, ruinWalls && rng.NextDouble() < 0.5);
            AddWall(ch, origin, rot, new Vector3(0, wallH * 0.5f, -d * 0.5f), w, wallH, t, ruinWalls);
            AddWall(ch, origin, rot, new Vector3(w * 0.5f, wallH * 0.5f, 0), d, wallH, t, false, true);
            AddWall(ch, origin, rot, new Vector3(-w * 0.5f, wallH * 0.5f, 0), d, wallH, t, ruinWalls && rng.NextDouble() < 0.4f, true);
            // Roof: two sloped slabs forming a gable.
            float rise = 1.6f + (float)rng.NextDouble() * 1.2f;
            float slopeLen = Mathf.Sqrt((d * 0.5f) * (d * 0.5f) + rise * rise);
            float ang = Mathf.Atan2(rise, d * 0.5f) * Mathf.Rad2Deg;
            Quaternion r1 = rot * Quaternion.Euler(ang, 0, 0);
            Quaternion r2 = rot * Quaternion.Euler(-ang, 0, 0);
            ch.mb.Box(origin + rot * new Vector3(0, h + rise * 0.5f, d * 0.25f), new Vector3(w + 0.6f, 0.22f, slopeLen + 0.2f), r1, 8);
            ch.mb.Box(origin + rot * new Vector3(0, h + rise * 0.5f, -d * 0.25f), new Vector3(w + 0.6f, 0.22f, slopeLen + 0.2f), r2, 8);
            // Floor
            ch.mb.Box(origin + Vector3.up * 0.08f, new Vector3(w + 0.4f, 0.16f, d + 0.4f), rot, 7);
            // Window frames (dark panels) on the side walls.
            if (!ruinWalls)
            {
                ch.mb.Box(origin + rot * new Vector3(w * 0.5f + 0.02f, h * 0.58f, 0), new Vector3(0.1f, 1.1f, 0.9f), rot, 9);
                ch.mb.Box(origin + rot * new Vector3(-w * 0.5f - 0.02f, h * 0.58f, 0), new Vector3(0.1f, 1.1f, 0.9f), rot, 9);
                ch.mb.Box(origin + rot * new Vector3(w * 0.25f, h * 0.6f, d * 0.5f + 0.02f), new Vector3(0.9f, 1.0f, 0.1f), rot, 9);
            }
        }

        // Wall with an optional doorway gap for ruins.
        void AddWall(PendingChunk ch, Vector3 origin, Quaternion rot, Vector3 localCenter, float length, float height, float thick, bool gap, bool alongZ = false)
        {
            if (!gap)
            {
                Vector3 size = alongZ ? new Vector3(thick, height, length) : new Vector3(length, height, thick);
                ch.mb.Box(origin + rot * localCenter, size, rot, 7);
                return;
            }
            // Two side pillars + top lintel (a broken wall look).
            float pw = length * 0.28f;
            float gapW = length - pw * 2f;
            float lowH = height * 0.35f;
            Vector3 s1 = alongZ ? new Vector3(thick, height, pw) : new Vector3(pw, height, thick);
            Vector3 s2 = alongZ ? new Vector3(thick, lowH, gapW) : new Vector3(gapW, lowH, thick);
            Vector3 off = alongZ ? new Vector3(0, 0, (length - pw) * 0.5f) : new Vector3((length - pw) * 0.5f, 0, 0);
            Vector3 off2 = alongZ ? new Vector3(0, (lowH - lowH) * 0.5f, 0) : Vector3.zero;
            ch.mb.Box(origin + rot * (localCenter + off), s1, rot, 7);
            ch.mb.Box(origin + rot * (localCenter - off), s1, rot, 7);
            ch.mb.Box(origin + rot * (localCenter + off2 - Vector3.up * (height - lowH) * 0.5f), s2, rot, 7);
        }

        void AddTower(float x, float z, System.Random rng)
        {
            float y = HeightAt(x, z);
            var ch = ChunkAt(x, z);
            // Legs
            for (int i = 0; i < 4; i++)
            {
                float ox = (i % 2 == 0 ? -1 : 1) * 1.8f;
                float oz = (i < 2 ? -1 : 1) * 1.8f;
                ch.mb.Box(new Vector3(x + ox, y + 7f, z + oz), new Vector3(0.45f, 14f, 0.45f), 5);
            }
            // Platform and rails
            ch.mb.Box(new Vector3(x, y + 14.1f, z), new Vector3(5f, 0.3f, 5f), 5);
            ch.mb.Box(new Vector3(x, y + 15f, z + 2.4f), new Vector3(5f, 1.2f, 0.18f), 5);
            ch.mb.Box(new Vector3(x, y + 15f, z - 2.4f), new Vector3(5f, 1.2f, 0.18f), 5);
            ch.mb.Box(new Vector3(x + 2.4f, y + 15f, z), new Vector3(0.18f, 1.2f, 5f), 5);
            ch.mb.Box(new Vector3(x - 2.4f, y + 15f, z), new Vector3(0.18f, 1.2f, 5f), 5);
            // Roof
            ch.mb.Box(new Vector3(x, y + 17.2f, z), new Vector3(6f, 0.25f, 6f), 8);
            // Ladder-ish rungs on one side
            for (int r = 0; r < 14; r++)
                ch.mb.Box(new Vector3(x + 1.9f, y + 1f + r, z), new Vector3(0.9f, 0.12f, 0.12f), 5);
        }

        // ------------------------------------------------------------ materials/light

        Material[] MakeMaterials()
        {
            return new[]
            {
                MakeMat("Sand", new Color(0.80f, 0.72f, 0.52f), 0f, 0.12f),
                MakeMat("Grass", new Color(0.24f, 0.42f, 0.17f), 0f, 0.1f),
                MakeMat("Rock", new Color(0.42f, 0.41f, 0.40f), 0.05f, 0.15f),
                MakeMat("Snow", new Color(0.86f, 0.88f, 0.92f), 0f, 0.25f),
                MakeMat("Dirt", new Color(0.52f, 0.44f, 0.33f), 0f, 0.08f),
                MakeMat("Trunk", new Color(0.30f, 0.21f, 0.13f), 0f, 0.08f),
                MakeMat("Foliage", new Color(0.13f, 0.33f, 0.14f), 0f, 0.12f),
                MakeMat("Wall", new Color(0.68f, 0.62f, 0.52f), 0f, 0.12f),
                MakeMat("Roof", new Color(0.42f, 0.22f, 0.17f), 0f, 0.15f),
                MakeMat("Window", new Color(0.10f, 0.16f, 0.22f), 0.1f, 0.85f),
            };
        }

        public static Material MakeMat(string name, Color c, float metallic, float smoothness, bool transparent = false, float alpha = 1f)
        {
            var m = new Material(Shaders.Find("Universal Render Pipeline/Lit")) { name = name };
            c.a = alpha;
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            if (transparent)
            {
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            return m;
        }

        public static Material MakeUnlit(string name, Color c, bool transparent = true, float alpha = 1f)
        {
            var m = new Material(Shaders.Find("Universal Render Pipeline/Unlit")) { name = name };
            c.a = alpha;
            m.SetColor("_BaseColor", c);
            if (transparent)
            {
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            return m;
        }

        void SetupLighting()
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.46f, 0.56f, 0.70f);
            RenderSettings.ambientEquatorColor = new Color(0.38f, 0.40f, 0.38f);
            RenderSettings.ambientGroundColor = new Color(0.20f, 0.18f, 0.15f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.62f, 0.74f, 0.86f);
            RenderSettings.fogStartDistance = 170f;
            RenderSettings.fogEndDistance = 700f;

            var sky = new Material(Shaders.Find("Skybox/Procedural"));
            sky.SetFloat("_SunSize", 0.035f);
            sky.SetFloat("_AtmosphereThickness", 0.9f);
            sky.SetColor("_SkyTint", new Color(0.5f, 0.5f, 0.55f));
            sky.SetColor("_GroundColor", new Color(0.45f, 0.5f, 0.55f));
            sky.SetFloat("_Exposure", 1.15f);
            RenderSettings.skybox = sky;

            var lgo = new GameObject("Sun");
            lgo.transform.SetParent(transform, false);
            lgo.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
            var l = lgo.AddComponent<Light>();
            l.type = LightType.Directional;
            l.color = new Color(1f, 0.95f, 0.84f);
            l.intensity = 1.5f;
            l.shadows = LightShadows.Soft;
            l.shadowStrength = 0.75f;
            l.shadowBias = 0.06f;
            RenderSettings.sun = l;
        }
    }

    public static class Layers
    {
        public const int World = 8;
        public const int Pickup = 9;
        public const int Player = 10;
        public const int UI = 5;
        public const int WorldMask = 1 << World;
        public const int PickupMask = 1 << Pickup;
        public const int PlayerMask = 1 << Player;
        public const int UIMask = 1 << UI;
    }
}
