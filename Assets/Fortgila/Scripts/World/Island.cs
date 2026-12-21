// Procedural island: terrain, ocean, mountains, lakes, a river, forests of
// climbable trees, towns with detailed buildings and hidden cabins.
// All world geometry is combined into 4x4 chunk meshes (one MeshCollider each)
// to keep draw calls and physics cheap on Quest. Surfaces use procedural PBR
// materials from TexGen (albedo + normal + metallic/smoothness maps).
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

        // Material (submesh) slots.
        const int M_Sand = 0, M_Grass = 1, M_Rock = 2, M_Snow = 3, M_Dirt = 4, M_Bark = 5, M_Foliage = 6,
                  M_Plaster = 7, M_Roof = 8, M_Trim = 9, M_Brick = 10, M_Wood = 11, M_Metal = 12,
                  M_Glass = 13, M_Road = 14, M_Concrete = 15, M_Foliage2 = 16, M_Count = 17;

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

        // Spawn point that is always above solid ground and not inside a building,
        // tree or rock. Lifts the point up until the player body sphere is free.
        public static Vector3 SafeSpawn(float x, float z, float lift = 0.35f)
        {
            if (float.IsNaN(x)) x = 0f;
            if (float.IsNaN(z)) z = 0f;
            float r = Mathf.Sqrt(x * x + z * z);
            if (r > 440f) { float k = 440f / r; x *= k; z *= k; }
            // If the point is under water (ocean, lake, river), walk it toward the
            // island centre until it reaches solid land.
            for (int k = 0; k < 80 && HeightAt(x, z) < 0.8f; k++)
            {
                x *= 0.94f; z *= 0.94f;
            }
            Vector3 p = OnGround(x, z, lift);
            Physics.SyncTransforms();
            for (int i = 0; i < 30; i++)
            {
                Vector3 center = p + Vector3.up * GorillaPlayer.CenterOffset;
                if (!Physics.CheckSphere(center, GorillaPlayer.Radius + 0.06f, Layers.WorldMask, QueryTriggerInteraction.Ignore)) break;
                p.y += 0.5f;
            }
            return p;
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
            float t0 = Time.realtimeSinceStartup;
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
                    var mb = new MeshBuilder(M_Count);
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
                            mb.QuadSmooth(a, d, c, b, N(i, j), N(i, j + 1), N(i + 1, j + 1), N(i + 1, j), sub);
                        }
                    }
                    var go = new GameObject("Chunk_" + cx + "_" + cz);
                    go.transform.SetParent(transform, false);
                    go.layer = Layers.World;
                    var mf = go.AddComponent<MeshFilter>();
                    var mr = go.AddComponent<MeshRenderer>();
                    chunks.Add(go);
                    fillers.Add(new PendingChunk { go = go, terrainMb = mb, mb = new MeshBuilder(M_Count), mf = mf, mr = mr, cx = cx, cz = cz });
                }
            }

            Decorate();
            FinishChunks();

            // Ocean plane (PBR water with ripple normal map).
            var water = GameObject.CreatePrimitive(PrimitiveType.Plane);
            water.name = "Ocean";
            Destroy(water.GetComponent<Collider>());
            water.transform.SetParent(transform, false);
            water.transform.position = new Vector3(0, WaterLevel, 0);
            water.transform.localScale = new Vector3(140f, 1f, 140f);
            var wr = water.GetComponent<MeshRenderer>();
            wr.sharedMaterial = TexGen.Get("water");
            wr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            SetupLighting();
            Debug.Log("[Fortgila] world generated in " + (Time.realtimeSinceStartup - t0).ToString("0.00") + "s");
        }

        struct PendingChunk { public GameObject go; public MeshBuilder terrainMb, mb; public MeshFilter mf; public MeshRenderer mr; public int cx, cz; }
        readonly List<PendingChunk> fillers = new List<PendingChunk>();

        Vector3 V(int i, int j)
        {
            float step = Size / Cells;
            return new Vector3(-Half + i * step, heights[i, j], -Half + j * step);
        }

        Vector3 N(int i, int j)
        {
            float step = Size / Cells;
            int ia = Mathf.Max(0, i - 1), ib = Mathf.Min(Cells, i + 1);
            int ja = Mathf.Max(0, j - 1), jb = Mathf.Min(Cells, j + 1);
            float dx = (heights[ib, j] - heights[ia, j]) / ((ib - ia) * step);
            float dz = (heights[i, jb] - heights[i, ja]) / ((jb - ja) * step);
            return new Vector3(-dx, 1f, -dz).normalized;
        }

        int Biome(float h, float slope, float x, float z)
        {
            if (h < 1.3f) return M_Sand;              // sand
            if (h > 74f) return M_Snow;               // snow
            if (slope > 0.95f) return M_Rock;         // rock
            if (InTown(x, z, 0f)) return M_Dirt;      // dirt ground
            return M_Grass;                           // grass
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
                // Terrain mesh: receives shadows but does not cast them. Casting would
                // make the low-resolution sun shadow map self-shadow the ground
                // (shadow acne), which darkened the whole terrain to ambient light.
                var tmesh = p.terrainMb.ToMesh(p.go.name);
                p.mf.sharedMesh = tmesh;
                p.mr.sharedMaterials = mats;
                p.mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                p.mr.receiveShadows = true;
                var tmc = p.go.AddComponent<MeshCollider>();
                tmc.sharedMesh = tmesh;

                // Props: buildings, trees, rocks, crates (cast and receive shadows).
                var pgo = new GameObject(p.go.name + "_Props");
                pgo.transform.SetParent(transform, false);
                pgo.layer = Layers.World;
                // Vertices are already in world space, so the object stays at the origin.
                var pmf = pgo.AddComponent<MeshFilter>();
                var pmr = pgo.AddComponent<MeshRenderer>();
                var pmesh = p.mb.ToMesh(pgo.name);
                pmf.sharedMesh = pmesh;
                pmr.sharedMaterials = mats;
                pmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                pmr.receiveShadows = true;
                var pmc = pgo.AddComponent<MeshCollider>();
                pmc.sharedMesh = pmesh;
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
            // Boulders and rock outcrops.
            for (int i = 0; i < 190; i++)
            {
                float x = (float)(rng.NextDouble() * 2 - 1) * 470f;
                float z = (float)(rng.NextDouble() * 2 - 1) * 470f;
                float h = HeightAt(x, z);
                if (h < 0.6f || InTown(x, z, 2f)) continue;
                float s = 0.6f + (float)rng.NextDouble() * 1.7f;
                var ch = ChunkAt(x, z);
                ch.mb.Rock(new Vector3(x, h + s * 0.25f, z), s, new Vector3(1.25f, 0.8f, 1.05f),
                    Quaternion.Euler((float)rng.NextDouble() * 25f - 12f, (float)rng.NextDouble() * 360f, 0f), i * 31 + 7, M_Rock);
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
            // Lighthouse landmark on the south-east coast.
            AddLighthouse(118f, -392f);
            // Wooden dock / pier at the south beach for a landmark.
            for (int i = 0; i < 10; i++)
            {
                var ch = ChunkAt(0, -455f - i * 3f);
                float z = -452f - i * 3f;
                float h = Mathf.Max(HeightAt(0, z), 0.4f);
                ch.mb.Box(new Vector3(0, h + 0.55f, z), new Vector3(3f, 0.18f, 2.6f), M_Wood);
                if (i % 3 == 0)
                {
                    ch.mb.Box(new Vector3(-1.3f, h - 0.2f, z), new Vector3(0.22f, 2.8f, 0.22f), M_Wood);
                    ch.mb.Box(new Vector3(1.3f, h - 0.2f, z), new Vector3(0.22f, 2.8f, 0.22f), M_Wood);
                }
            }
        }

        void AddTree(float x, float y, float z, float s)
        {
            var ch = ChunkAt(x, z);
            Vector3 b = new Vector3(x, y - 0.35f, z);
            // Trunk with root flare.
            ch.mb.Cylinder(b, 0.56f * s, 0.30f * s, 0.55f * s, 7, M_Bark);
            ch.mb.Cylinder(b + Vector3.up * (0.35f * s), 0.34f * s, 0.20f * s, 3.4f * s, 7, M_Bark);
            bool pine = ((int)(x * 7 + z * 13) & 1) == 0;
            int leafMat = ((int)(x * 3 + z * 5) & 1) == 0 ? M_Foliage : M_Foliage2;
            if (pine)
            {
                for (int i = 0; i < 4; i++)
                {
                    float r = (1.95f - i * 0.36f) * s;
                    float hgt = (2.3f - i * 0.18f) * s;
                    ch.mb.Cylinder(b + Vector3.up * ((2.1f + i * 1.20f) * s), r, 0f, hgt, 8, leafMat);
                }
            }
            else
            {
                // Broadleaf crown: overlapping displaced blobs.
                Vector3 top = b + Vector3.up * (4.3f * s);
                ch.mb.Blob(top + new Vector3(0, 0.9f * s, 0), 2.0f * s, new Vector3(1.2f, 0.95f, 1.15f), 11 + (int)(x * 0.7f), leafMat);
                ch.mb.Blob(top + new Vector3(1.15f * s, -0.1f * s, 0.45f * s), 1.45f * s, new Vector3(1.1f, 0.85f, 1.1f), 23 + (int)(z * 0.7f), leafMat);
                ch.mb.Blob(top + new Vector3(-0.95f * s, -0.35f * s, -0.6f * s), 1.55f * s, new Vector3(1.1f, 0.8f, 1.05f), 37 + (int)((x + z) * 0.5f), leafMat);
            }
        }

        // ------------------------------------------------------------ buildings

        struct Opening
        {
            public float x0, x1, y0, y1;
            public bool door;
        }

        static Opening Door(float x, float width, float height)
        {
            return new Opening { x0 = x - width * 0.5f, x1 = x + width * 0.5f, y0 = 0f, y1 = height, door = true };
        }

        static Opening Window(float x, float width, float sill, float height)
        {
            return new Opening { x0 = x - width * 0.5f, x1 = x + width * 0.5f, y0 = sill, y1 = sill + height, door = false };
        }

        void BuildTown(TownDef town, int seed, System.Random rng)
        {
            // Cross roads through the town centre (flat ground area).
            {
                var rc = ChunkAt(town.c.x, town.c.y);
                float ry = town.y + 0.035f;
                rc.mb.Box(new Vector3(town.c.x, ry, town.c.y), new Vector3(46f, 0.07f, 3.6f), M_Road);
                rc.mb.Box(new Vector3(town.c.x, ry + 0.005f, town.c.y), new Vector3(3.6f, 0.07f, 46f), M_Road);
            }

            int lots = 8;
            for (int i = 0; i < lots; i++)
            {
                float ang = (i / (float)lots) * Mathf.PI * 2f + seed * 0.7f + (float)rng.NextDouble() * 0.3f;
                float rad = 12f + (float)rng.NextDouble() * 16f;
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

            // Crates, barrels and stone blocks around town.
            for (int i = 0; i < 16; i++)
            {
                float ang = (float)(rng.NextDouble() * Mathf.PI * 2f);
                float rad = 7f + (float)rng.NextDouble() * 24f;
                float x = town.c.x + Mathf.Cos(ang) * rad, z = town.c.y + Mathf.Sin(ang) * rad;
                if (Mathf.Abs(x - town.c.x) < 3f || Mathf.Abs(z - town.c.y) < 3f) continue; // keep the roads clear
                float y = town.y;
                var ch = ChunkAt(x, z);
                int kind = i % 3;
                if (kind == 0)
                {
                    float s = 0.75f + (float)rng.NextDouble() * 0.35f;
                    float yaw = (float)rng.NextDouble() * 90f;
                    ch.mb.Box(new Vector3(x, y + s * 0.5f, z), new Vector3(s, s, s), Quaternion.Euler(0, yaw, 0), M_Wood);
                    ch.mb.Box(new Vector3(x, y + s * 0.5f, z), new Vector3(s + 0.05f, 0.08f, s + 0.05f), Quaternion.Euler(0, yaw, 0), M_Trim);
                }
                else if (kind == 1)
                {
                    ch.mb.Cylinder(new Vector3(x, y, z), 0.34f, 0.34f, 0.95f, 9, M_Metal);
                    ch.mb.Cylinder(new Vector3(x, y + 0.3f, z), 0.36f, 0.36f, 0.06f, 9, M_Metal);
                    ch.mb.Cylinder(new Vector3(x, y + 0.62f, z), 0.36f, 0.36f, 0.06f, 9, M_Metal);
                }
                else
                {
                    float w2 = 0.7f + (float)rng.NextDouble() * 0.5f;
                    ch.mb.Box(new Vector3(x, y + w2 * 0.35f, z), new Vector3(w2, w2 * 0.7f, w2), Quaternion.Euler(0, (float)rng.NextDouble() * 60f, 0), M_Concrete);
                }
            }
        }

        void AddBuilding(float x, float groundY, float z, float w, float d, float h, float yaw, System.Random rng, float ruin)
        {
            var ch = ChunkAt(x, z);
            Quaternion rot = Quaternion.Euler(0, yaw, 0);
            Vector3 origin = new Vector3(x, groundY, z);
            float t = 0.35f;
            bool ruinWalls = ruin > 0.3f && rng.NextDouble() < 0.5;
            int wallMat = rng.NextDouble() < 0.45 ? M_Brick : M_Plaster;
            bool hasChimney = rng.NextDouble() < 0.55;

            // Concrete foundation plinth (sunk into slopes), with the plank floor on top.
            ch.mb.Box(origin + rot * new Vector3(0, -0.15f, 0), new Vector3(w + 0.5f, 0.9f, d + 0.5f), rot, M_Concrete);
            ch.mb.Box(origin + rot * new Vector3(0, 0.33f, 0), new Vector3(w - 0.3f, 0.10f, d - 0.3f), rot, M_Wood);

            float doorX = ((float)rng.NextDouble() - 0.5f) * Mathf.Max(0.5f, w - 3f);
            float winY = Mathf.Min(1.05f, h * 0.36f);
            float winH = Mathf.Min(1.15f, h * 0.36f);

            // Front (+Z) wall: door + windows.
            var frontOps = new List<Opening>();
            frontOps.Add(Door(doorX, 1.05f, Mathf.Min(2.1f, h - 0.35f)));
            if (w >= 6f) frontOps.Add(Window(-w * 0.30f, 0.95f, winY, winH));
            if (w >= 8.5f) frontOps.Add(Window(w * 0.32f, 0.95f, winY, winH));
            if (ruinWalls) frontOps.RemoveAt(0);
            AddWall(ch, origin, rot, new Vector3(0, 0, d * 0.5f), false, w, h, t, wallMat, frontOps.ToArray());

            // Back (-Z) wall: windows.
            var backOps = new List<Opening>();
            if (!ruinWalls)
            {
                if (w >= 6f) backOps.Add(Window(-w * 0.24f, 0.95f, winY, winH));
                if (w >= 8f) backOps.Add(Window(w * 0.24f, 0.95f, winY, winH));
            }
            AddWall(ch, origin, rot, new Vector3(0, 0, -d * 0.5f), false, w, h, t, wallMat, backOps.ToArray());

            // Side walls (+X / -X).
            var sideA = new List<Opening>();
            if (!ruinWalls && d >= 5f) sideA.Add(Window(0f, 0.9f, winY, winH));
            AddWall(ch, origin, rot, new Vector3(w * 0.5f, 0, 0), true, d, h, t, wallMat, sideA.ToArray());
            var sideB = new List<Opening>();
            if (!ruinWalls && rng.NextDouble() < 0.7 && d >= 5f) sideB.Add(Window(0f, 0.9f, winY, winH));
            AddWall(ch, origin, rot, new Vector3(-w * 0.5f, 0, 0), true, d, h, t, wallMat, sideB.ToArray());

            // Gable roof: two sloped shingle slabs, overhang and a ridge cap.
            float rise = 1.6f + (float)rng.NextDouble() * 1.2f;
            float ov = 0.45f;
            float halfSpan = d * 0.5f + ov;
            float slopeLen = Mathf.Sqrt(halfSpan * halfSpan + (rise + 0.15f) * (rise + 0.15f));
            float ang = Mathf.Atan2(rise + 0.15f, halfSpan) * Mathf.Rad2Deg;
            float midY = h + (rise - 0.15f) * 0.5f + 0.05f;
            Quaternion r1 = rot * Quaternion.Euler(ang, 0, 0);
            Quaternion r2 = rot * Quaternion.Euler(-ang, 0, 0);
            ch.mb.Box(origin + rot * new Vector3(0, midY, halfSpan * 0.5f), new Vector3(w + 0.9f, 0.18f, slopeLen + 0.2f), r1, M_Roof);
            ch.mb.Box(origin + rot * new Vector3(0, midY, -halfSpan * 0.5f), new Vector3(w + 0.9f, 0.18f, slopeLen + 0.2f), r2, M_Roof);
            ch.mb.Box(origin + rot * new Vector3(0, h + rise + 0.10f, 0), new Vector3(w + 1.0f, 0.14f, 0.34f), rot, M_Roof);
            // Timber gable ends closing the triangles under the roof.
            Vector3 gaL = origin + rot * new Vector3(w * 0.5f, 0, d * 0.5f);
            Vector3 gaR = origin + rot * new Vector3(w * 0.5f, 0, -d * 0.5f);
            Vector3 gaT = origin + rot * new Vector3(w * 0.5f, rise, 0);
            Vector3 gaL2 = origin + rot * new Vector3(-w * 0.5f, 0, d * 0.5f);
            Vector3 gaR2 = origin + rot * new Vector3(-w * 0.5f, 0, -d * 0.5f);
            Vector3 gaT2 = origin + rot * new Vector3(-w * 0.5f, rise, 0);
            Vector3 up = Vector3.up * h;
            // +X gable
            ch.mb.Tri(gaL + up, gaR + up, gaT + up, M_Wood);
            ch.mb.Tri(gaL2 + up + Vector3.up * 0f, gaT2 + up, gaR2 + up, M_Wood);
            // Timber barge-boards on the front gable edges.
            if (!ruinWalls)
            {
                float bAng = ang;
                ch.mb.Box(origin + rot * new Vector3(w * 0.5f + 0.04f, h + rise * 0.5f + 0.1f, halfSpan * 0.5f), new Vector3(0.12f, 0.16f, slopeLen), rot * Quaternion.Euler(bAng, 0, 0), M_Trim);
                ch.mb.Box(origin + rot * new Vector3(w * 0.5f + 0.04f, h + rise * 0.5f + 0.1f, -halfSpan * 0.5f), new Vector3(0.12f, 0.16f, slopeLen), rot * Quaternion.Euler(-bAng, 0, 0), M_Trim);
            }
            // Chimney.
            if (hasChimney && !ruinWalls)
            {
                float cx2 = w * 0.26f, cz2 = -d * 0.16f;
                ch.mb.Box(origin + rot * new Vector3(cx2, h + rise * 0.55f, cz2), new Vector3(0.62f, rise + 1.5f, 0.62f), rot, M_Brick);
                ch.mb.Box(origin + rot * new Vector3(cx2, h + rise * 0.55f + (rise + 1.5f) * 0.5f + 0.06f, cz2), new Vector3(0.78f, 0.14f, 0.78f), rot, M_Concrete);
            }
            // Small porch roof over some doors.
            if (!ruinWalls && rng.NextDouble() < 0.5)
            {
                ch.mb.Box(origin + rot * new Vector3(doorX, Mathf.Min(2.5f, h - 0.15f), d * 0.5f + 0.65f), new Vector3(2.2f, 0.12f, 1.5f), rot * Quaternion.Euler(-8f, 0, 0), M_Roof);
                ch.mb.Box(origin + rot * new Vector3(doorX - 0.95f, 1.15f, d * 0.5f + 1.15f), new Vector3(0.14f, 2.3f, 0.14f), rot, M_Wood);
                ch.mb.Box(origin + rot * new Vector3(doorX + 0.95f, 1.15f, d * 0.5f + 1.15f), new Vector3(0.14f, 2.3f, 0.14f), rot, M_Wood);
            }
        }

        // Wall with solid bands and openings (doors / windows). Frames, glass and
        // door slabs are added for each opening; the rest of the wall is one box
        // per solid segment so collision stays simple and cheap.
        void AddWall(PendingChunk ch, Vector3 origin, Quaternion rot, Vector3 baseCenter, bool alongZ, float length, float height, float thick, int matIdx, Opening[] ops)
        {
            var ys = new List<float> { 0f, height };
            for (int i = 0; i < ops.Length; i++)
            {
                ys.Add(Mathf.Clamp(ops[i].y0, 0f, height));
                ys.Add(Mathf.Clamp(ops[i].y1, 0f, height));
            }
            ys.Sort();

            for (int yi = 0; yi < ys.Count - 1; yi++)
            {
                float ya = ys[yi], yb = ys[yi + 1];
                if (yb - ya < 0.02f) continue;
                var cuts = new List<Vector2>();
                for (int i = 0; i < ops.Length; i++)
                    if (ops[i].y0 <= ya + 0.005f && ops[i].y1 >= yb - 0.005f)
                        cuts.Add(new Vector2(Mathf.Clamp(ops[i].x0, -length * 0.5f, length * 0.5f), Mathf.Clamp(ops[i].x1, -length * 0.5f, length * 0.5f)));
                cuts.Sort((p, q) => p.x.CompareTo(q.x));
                float cx = -length * 0.5f;
                for (int i = 0; i <= cuts.Count; i++)
                {
                    float segEnd = i < cuts.Count ? cuts[i].x : length * 0.5f;
                    if (segEnd - cx > 0.02f)
                        WallBox(ch, origin, rot, baseCenter, alongZ, (cx + segEnd) * 0.5f, segEnd - cx, ya, yb - ya, thick, matIdx);
                    if (i < cuts.Count) cx = Mathf.Max(cx, cuts[i].y);
                }
            }

            // Frames, glass, doors.
            for (int i = 0; i < ops.Length; i++)
            {
                var o = ops[i];
                float ow = o.x1 - o.x0, oh = o.y1 - o.y0;
                float ox = (o.x0 + o.x1) * 0.5f;
                float fw = 0.09f;
                // Jambs
                WallBox(ch, origin, rot, baseCenter, alongZ, o.x0 - fw * 0.5f, fw, o.y0, oh + fw, thick + 0.08f, M_Trim);
                WallBox(ch, origin, rot, baseCenter, alongZ, o.x1 + fw * 0.5f, fw, o.y0, oh + fw, thick + 0.08f, M_Trim);
                // Head
                WallBox(ch, origin, rot, baseCenter, alongZ, ox, ow + fw * 2f, o.y1 + fw * 0.4f, fw, thick + 0.08f, M_Trim);
                if (o.door)
                {
                    // Door slab, ajar into the room.
                    float dw = ow - 0.04f, dh = oh - 0.04f;
                    float ajar = 22f;
                    Vector3 hingeLocal = baseCenter + (alongZ ? new Vector3(0, 0.02f, o.x0 + 0.02f) : new Vector3(o.x0 + 0.02f, 0.02f, 0));
                    Vector3 axis = alongZ ? Vector3.forward : Vector3.right;
                    Vector3 dir = Quaternion.Euler(0, ajar, 0) * axis;
                    Vector3 centerLocal = hingeLocal + dir * (dw * 0.5f) + Vector3.up * (dh * 0.5f);
                    Vector3 size = alongZ ? new Vector3(0.055f, dh, dw) : new Vector3(dw, dh, 0.055f);
                    ch.mb.Box(origin + rot * centerLocal, size, rot * Quaternion.Euler(0, ajar, 0), M_Wood);
                }
                else
                {
                    // Sill
                    WallBox(ch, origin, rot, baseCenter, alongZ, ox, ow + fw * 2f + 0.06f, o.y0 - fw * 0.6f, fw * 0.7f, thick + 0.16f, M_Trim);
                    // Glass pane (slightly inset, with a centre mullion).
                    WallBox(ch, origin, rot, baseCenter, alongZ, ox, ow - 0.02f, o.y0 + 0.01f, oh - 0.02f, 0.04f, M_Glass);
                    WallBox(ch, origin, rot, baseCenter, alongZ, ox, 0.05f, o.y0, oh, thick * 0.5f, M_Trim);
                    WallBox(ch, origin, rot, baseCenter, alongZ, ox, ow, o.y0 + (oh - 0.05f) * 0.5f, 0.05f, thick * 0.6f, M_Trim);
                }
            }
        }

        void WallBox(PendingChunk ch, Vector3 origin, Quaternion rot, Vector3 baseCenter, bool alongZ, float uCenter, float du, float yBottom, float dy, float thick, int matIdx)
        {
            Vector3 size = alongZ ? new Vector3(thick, dy, du) : new Vector3(du, dy, thick);
            Vector3 local = baseCenter + (alongZ ? new Vector3(0, yBottom + dy * 0.5f, uCenter) : new Vector3(uCenter, yBottom + dy * 0.5f, 0));
            ch.mb.Box(origin + rot * local, size, rot, matIdx);
        }

        void AddTower(float x, float z, System.Random rng)
        {
            float y = HeightAt(x, z);
            var ch = ChunkAt(x, z);
            // Concrete footings + timber legs.
            for (int i = 0; i < 4; i++)
            {
                float ox = (i % 2 == 0 ? -1 : 1) * 1.8f;
                float oz = (i < 2 ? -1 : 1) * 1.8f;
                ch.mb.Box(new Vector3(x + ox, y + 0.2f, z + oz), new Vector3(0.8f, 0.7f, 0.8f), M_Concrete);
                ch.mb.Box(new Vector3(x + ox, y + 7f, z + oz), new Vector3(0.42f, 14f, 0.42f), M_Wood);
            }
            // Cross braces.
            for (int side = 0; side < 4; side++)
            {
                bool alongX = side < 2;
                float sign = side % 2 == 0 ? -1f : 1f;
                float off = 1.8f * sign;
                for (int lvl = 0; lvl < 3; lvl++)
                {
                    float cy = y + 2.6f + lvl * 4.2f;
                    Vector3 c = alongX ? new Vector3(x, cy, z + off) : new Vector3(x + off, cy, z);
                    Vector3 s = alongX ? new Vector3(3.9f, 0.12f, 0.12f) : new Vector3(0.12f, 0.12f, 3.9f);
                    Quaternion r = alongX ? Quaternion.Euler(0, 0, lvl % 2 == 0 ? 28f : -28f) : Quaternion.Euler(lvl % 2 == 0 ? 28f : -28f, 0, 0);
                    ch.mb.Box(c, s, r, M_Wood);
                }
            }
            // Platform and rails.
            ch.mb.Box(new Vector3(x, y + 14.1f, z), new Vector3(5.2f, 0.3f, 5.2f), M_Wood);
            ch.mb.Box(new Vector3(x, y + 15f, z + 2.4f), new Vector3(5f, 1.2f, 0.16f), M_Wood);
            ch.mb.Box(new Vector3(x, y + 15f, z - 2.4f), new Vector3(5f, 1.2f, 0.16f), M_Wood);
            ch.mb.Box(new Vector3(x + 2.4f, y + 15f, z), new Vector3(0.16f, 1.2f, 5f), M_Wood);
            ch.mb.Box(new Vector3(x - 2.4f, y + 15f, z), new Vector3(0.16f, 1.2f, 5f), M_Wood);
            // Roof.
            ch.mb.Box(new Vector3(x, y + 17.2f, z), new Vector3(6f, 0.25f, 6f), M_Roof);
            // Ladder rungs.
            for (int r = 0; r < 14; r++)
                ch.mb.Box(new Vector3(x + 1.9f, y + 1f + r, z), new Vector3(0.9f, 0.12f, 0.12f), M_Metal);
        }

        void AddLighthouse(float x, float z)
        {
            float y = HeightAt(x, z);
            if (y < 1.2f) y = 1.2f;
            var ch = ChunkAt(x, z);
            Vector3 o = new Vector3(x, y, z);
            // Stone plinth.
            ch.mb.Cylinder(o - Vector3.up * 1.2f, 3.4f, 3.2f, 1.6f, 14, M_Concrete);
            // Tapered tower: white plaster with two red bands.
            ch.mb.Cylinder(o + Vector3.up * 0.4f, 2.6f, 2.0f, 12f, 16, M_Plaster);
            ch.mb.Cylinder(o + Vector3.up * 4.2f, 2.36f, 2.28f, 1.1f, 16, M_Roof);
            ch.mb.Cylinder(o + Vector3.up * 8.6f, 2.14f, 2.06f, 1.1f, 16, M_Roof);
            // Gallery deck and rail.
            ch.mb.Cylinder(o + Vector3.up * 12.4f, 2.9f, 2.9f, 0.3f, 16, M_Concrete);
            ch.mb.Cylinder(o + Vector3.up * 12.7f, 2.75f, 2.75f, 0.9f, 16, M_Metal);
            // Lantern room: glass drum with metal posts and a cone roof.
            ch.mb.Cylinder(o + Vector3.up * 12.7f, 1.45f, 1.45f, 2.2f, 12, M_Glass);
            for (int i = 0; i < 6; i++)
            {
                float a = i / 6f * Mathf.PI * 2f;
                Vector3 p = o + new Vector3(Mathf.Cos(a) * 1.5f, 12.7f, Mathf.Sin(a) * 1.5f);
                ch.mb.Box(p + Vector3.up * 1.1f, new Vector3(0.16f, 2.2f, 0.16f), M_Metal);
            }
            ch.mb.Cylinder(o + Vector3.up * 14.9f, 1.95f, 0.05f, 1.8f, 12, M_Roof);
            ch.mb.Cylinder(o + Vector3.up * 16.7f, 0.09f, 0.02f, 1.3f, 6, M_Metal);
            // Door and stone step on the land side.
            ch.mb.Box(o + new Vector3(-2.45f, 1.35f, 0f), new Vector3(0.5f, 2.0f, 1.1f), M_Trim);
            ch.mb.Box(o + new Vector3(-2.8f, 0.35f, 0f), new Vector3(0.9f, 0.5f, 1.6f), M_Concrete);
            // Small keeper hut next to the tower.
            AddBuilding(x - 7f, HeightAt(x - 7f, z + 3f), z + 3f, 5f, 4.2f, 2.8f, 90f, new System.Random(4242), 0.05f);
        }

        // ------------------------------------------------------------ materials/light

        Material[] MakeMaterials()
        {
            var list = new[]
            {
                TexGen.Get("sand"),      // 0
                TexGen.Get("grass"),     // 1
                TexGen.Get("rock"),      // 2
                TexGen.Get("snow"),      // 3
                TexGen.Get("dirt"),      // 4
                TexGen.Get("bark"),      // 5
                TexGen.Get("foliage"),   // 6
                TexGen.Get("plaster"),   // 7
                TexGen.Get("shingles"),  // 8
                TexGen.Get("trim"),      // 9
                TexGen.Get("brick"),     // 10
                TexGen.Get("wood"),      // 11
                TexGen.Get("metal"),     // 12
                TexGen.Get("glass"),     // 13
                TexGen.Get("road"),      // 14
                TexGen.Get("concrete"),  // 15
                TexGen.Get("foliage2"),  // 16
            };
            // Diagnostic: -fortgilaFlatMats paints terrain biomes in flat debug colours.
            string[] cli = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < cli.Length; i++)
            {
                if (cli[i] != "-fortgilaFlatMats") continue;
                list[M_Sand] = MakeMat("DBG_sand", Color.yellow, 0, 0.2f);
                list[M_Grass] = MakeMat("DBG_grass", Color.green, 0, 0.2f);
                list[M_Rock] = MakeMat("DBG_rock", Color.blue, 0, 0.2f);
                list[M_Snow] = MakeMat("DBG_snow", Color.white, 0, 0.2f);
                list[M_Dirt] = MakeMat("DBG_dirt", Color.red, 0, 0.2f);
            }
            return list;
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
            RenderSettings.ambientSkyColor = new Color(0.36f, 0.45f, 0.58f);
            RenderSettings.ambientEquatorColor = new Color(0.32f, 0.34f, 0.32f);
            RenderSettings.ambientGroundColor = new Color(0.17f, 0.15f, 0.12f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.62f, 0.74f, 0.86f);
            RenderSettings.fogStartDistance = 170f;
            RenderSettings.fogEndDistance = 700f;

            // Sky / environment reflections from a small generated sky cubemap.
            var sky = new Material(Shaders.Find("Skybox/Procedural"));
            sky.SetFloat("_SunSize", 0.035f);
            sky.SetFloat("_SunSizeConvergence", 6f);
            sky.SetFloat("_AtmosphereThickness", 0.9f);
            sky.SetColor("_SkyTint", new Color(0.5f, 0.5f, 0.55f));
            sky.SetColor("_GroundColor", new Color(0.45f, 0.5f, 0.55f));
            sky.SetFloat("_Exposure", 1.15f);
            RenderSettings.skybox = sky;
            RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = TexGen.BuildSkyReflection();
            RenderSettings.reflectionIntensity = 0.6f;
            RenderSettings.reflectionBounces = 1;

            var lgo = new GameObject("Sun");
            lgo.transform.SetParent(transform, false);
            lgo.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
            var l = lgo.AddComponent<Light>();
            l.type = LightType.Directional;
            l.color = new Color(1f, 0.95f, 0.85f);
            l.intensity = 1.4f;
            l.shadows = LightShadows.Soft;
            l.shadowStrength = 0.82f;
            l.shadowBias = 0.04f;
            l.shadowNormalBias = 0.5f;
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
