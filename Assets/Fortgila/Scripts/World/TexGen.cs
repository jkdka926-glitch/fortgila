// Procedural PBR textures generated on the device at startup (no image files):
// albedo, height-derived normal map and a metallic (R) / smoothness (A) map
// for every surface type. Textures tile seamlessly and are sized for Quest:
// 128x128 RGBA32 with mips (about 22 KB each in memory).
using System.Collections.Generic;
using UnityEngine;

namespace Fortgila
{
    public static class TexGen
    {
        public const int Size = 128;
        const int S = Size;
        static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();

        // ------------------------------------------------------------ noise

        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1274126177);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFFu) / 16777216f;
            }
        }

        static int Mod(int a, int m) { a %= m; return a < 0 ? a + m : a; }

        static float PNoise(float x, float y, int period, int seed)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float fx = x - xi, fy = y - yi;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            int x0 = Mod(xi, period), x1 = Mod(xi + 1, period), y0 = Mod(yi, period), y1 = Mod(yi + 1, period);
            float a = Hash(x0, y0, seed), b = Hash(x1, y0, seed), c = Hash(x0, y1, seed), d = Hash(x1, y1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        static float Fbm(float u, float v, int period, int oct, int seed)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            int p = period;
            for (int i = 0; i < oct; i++)
            {
                sum += PNoise(u * p, v * p, p, seed + i * 17) * amp;
                norm += amp; amp *= 0.5f; p *= 2;
            }
            return sum / norm;
        }

        static float Clamp01(float v) { return v < 0f ? 0f : v > 1f ? 1f : v; }

        // ------------------------------------------------------------ surface recipes

        // Each recipe fills colour, height (drives the normal map), smoothness and metalness for one texel.
        static void Eval(string kind, float u, float v, out Color c, out float h, out float sm, out float me)
        {
            me = 0f;
            switch (kind)
            {
                case "grass":
                {
                    float n = Fbm(u, v, 6, 4, 11);
                    float blades = PNoise(u * 64f, v * 18f, 64, 3) * 0.5f + PNoise(u * 24f, v * 48f, 48, 7) * 0.5f;
                    float dry = Mathf.SmoothStep(0.62f, 0.8f, Fbm(u, v, 4, 3, 41));
                    Color g1 = new Color(0.13f, 0.28f, 0.08f), g2 = new Color(0.34f, 0.50f, 0.17f);
                    c = Color.Lerp(g1, g2, Clamp01(n * 0.8f + blades * 0.4f));
                    c = Color.Lerp(c, new Color(0.52f, 0.50f, 0.22f), dry * 0.45f);
                    c *= 0.82f + blades * 0.36f;
                    h = blades * 0.7f + n * 0.3f;
                    sm = 0.08f + blades * 0.08f;
                    break;
                }
                case "sand":
                {
                    float ripple = Mathf.Sin((v * 22f + Fbm(u, v, 4, 3, 5) * 3.5f) * Mathf.PI * 2f) * 0.5f + 0.5f;
                    float grain = Hash((int)(u * S), (int)(v * S), 9);
                    float n = Fbm(u, v, 5, 3, 21);
                    c = Color.Lerp(new Color(0.72f, 0.62f, 0.43f), new Color(0.88f, 0.81f, 0.63f), Clamp01(n * 0.55f + ripple * 0.3f + grain * 0.25f));
                    c = Color.Lerp(c, new Color(0.58f, 0.50f, 0.36f), Mathf.SmoothStep(0.68f, 0.85f, Fbm(u, v, 3, 2, 77)) * 0.5f);
                    h = ripple * 0.8f + grain * 0.2f;
                    sm = 0.14f + ripple * 0.08f;
                    break;
                }
                case "rock":
                {
                    float n = Fbm(u, v, 4, 5, 33);
                    float crack = Mathf.Abs(Fbm(u, v, 6, 4, 51) - 0.5f) * 2f;
                    float strata = PNoise(u * 4f, v * 22f, 22, 13);
                    c = Color.Lerp(new Color(0.30f, 0.29f, 0.28f), new Color(0.58f, 0.56f, 0.53f), Clamp01(n * 0.8f + strata * 0.3f));
                    c = Color.Lerp(c, new Color(0.20f, 0.19f, 0.19f), Mathf.SmoothStep(0.0f, 0.10f, crack) < 0.5f ? 0.55f : 0f);
                    float moss = Mathf.SmoothStep(0.62f, 0.82f, Fbm(u, v, 5, 3, 91));
                    c = Color.Lerp(c, new Color(0.22f, 0.30f, 0.14f), moss * 0.4f);
                    h = n * 0.6f + strata * 0.2f + Mathf.Min(crack, 0.3f) * 0.8f + moss * 0.1f;
                    sm = 0.16f + n * 0.14f;
                    break;
                }
                case "snow":
                {
                    float n = Fbm(u, v, 5, 4, 61);
                    float drift = Mathf.Sin((u + Fbm(u, v, 3, 2, 7) * 0.6f) * 6f * Mathf.PI * 2f) * 0.5f + 0.5f;
                    float spark = Hash((int)(u * S), (int)(v * S), 5) > 0.94f ? 0.08f : 0f;
                    c = Color.Lerp(new Color(0.80f, 0.85f, 0.91f), new Color(0.96f, 0.97f, 0.99f), Clamp01(drift * 0.6f + n * 0.4f)) + new Color(spark, spark, spark);
                    h = drift * 0.6f + n * 0.4f;
                    sm = 0.28f + n * 0.14f;
                    break;
                }
                case "dirt":
                {
                    float n = Fbm(u, v, 5, 4, 81);
                    float pebble = Hash((int)(u * S), (int)(v * S), 12);
                    float patch = Mathf.SmoothStep(0.55f, 0.78f, Fbm(u, v, 3, 3, 19));
                    c = Color.Lerp(new Color(0.40f, 0.30f, 0.19f), new Color(0.64f, 0.52f, 0.35f), Clamp01(n * 0.7f + pebble * 0.3f));
                    c = Color.Lerp(c, new Color(0.50f, 0.50f, 0.46f), patch * pebble * 0.4f);
                    h = n * 0.6f + pebble * 0.25f;
                    sm = 0.08f + n * 0.08f;
                    break;
                }
                case "bark":
                {
                    float ridges = PNoise(u * 14f, v * 3f + Fbm(u, v, 4, 2, 3) * 2f, 14, 27);
                    float ridge2 = PNoise(u * 32f, v * 6f, 32, 29);
                    float n = Fbm(u, v, 4, 3, 23);
                    float t = Clamp01(ridges * 0.65f + ridge2 * 0.35f);
                    c = Color.Lerp(new Color(0.17f, 0.12f, 0.08f), new Color(0.42f, 0.31f, 0.20f), t);
                    c = Color.Lerp(c, new Color(0.30f, 0.33f, 0.22f), Mathf.SmoothStep(0.6f, 0.85f, n) * 0.3f);
                    h = t;
                    sm = 0.10f + t * 0.08f;
                    break;
                }
                case "foliage":
                case "foliage2":
                {
                    int seed = kind == "foliage" ? 45 : 67;
                    float n = Fbm(u, v, 7, 4, seed);
                    float leaves = PNoise(u * 40f, v * 40f, 40, seed + 3) * 0.6f + PNoise(u * 18f, v * 26f, 26, seed + 5) * 0.4f;
                    Color lo = kind == "foliage" ? new Color(0.06f, 0.20f, 0.07f) : new Color(0.11f, 0.26f, 0.07f);
                    Color hi = kind == "foliage" ? new Color(0.24f, 0.46f, 0.16f) : new Color(0.36f, 0.52f, 0.16f);
                    c = Color.Lerp(lo, hi, Clamp01(leaves * 0.8f + n * 0.35f));
                    h = leaves;
                    sm = 0.14f + leaves * 0.12f;
                    break;
                }
                case "plaster":
                {
                    float n = Fbm(u, v, 6, 4, 101);
                    float grain = Hash((int)(u * S), (int)(v * S), 3);
                    float streak = Mathf.SmoothStep(0.55f, 0.85f, PNoise(u * 20f, v * 3f, 20, 107));
                    float damp = Mathf.SmoothStep(0.62f, 0.9f, Fbm(u, v, 3, 3, 113)) * Mathf.Clamp01(v * 1.6f - 0.35f);
                    c = Color.Lerp(new Color(0.74f, 0.69f, 0.58f), new Color(0.90f, 0.86f, 0.76f), Clamp01(n * 0.6f + grain * 0.4f));
                    c = Color.Lerp(c, new Color(0.52f, 0.47f, 0.39f), streak * 0.35f + damp * 0.45f);
                    h = n * 0.55f + grain * 0.45f;
                    sm = 0.12f + grain * 0.08f;
                    break;
                }
                case "shingles":
                {
                    int rows = 8, cols = 6;
                    float rv = v * rows;
                    int row = Mathf.FloorToInt(rv);
                    float fy = rv - row;
                    float cu = u * cols + (row % 2) * 0.5f;
                    int col = Mathf.FloorToInt(cu);
                    float fx = cu - col;
                    float edge = Mathf.Min(fx, 1f - fx) * cols;
                    float lip = 1f - fy; // shingle hangs down to 0
                    float tone = Hash(col, row, 131);
                    float n = Fbm(u, v, 5, 3, 137);
                    Color a = new Color(0.34f, 0.15f, 0.10f), b = new Color(0.58f, 0.27f, 0.17f);
                    if (tone > 0.72f) { a = new Color(0.26f, 0.18f, 0.15f); b = new Color(0.42f, 0.28f, 0.22f); }
                    c = Color.Lerp(a, b, Clamp01(tone * 0.6f + n * 0.4f + (fy - 0.5f) * 0.25f));
                    c *= 0.72f + 0.28f * Mathf.SmoothStep(0f, 0.25f, edge) * Mathf.SmoothStep(0f, 0.12f, fy);
                    h = 0.25f + fy * 0.6f + Mathf.Min(edge, 0.4f) * 0.4f + n * 0.1f;
                    sm = 0.20f + tone * 0.14f;
                    break;
                }
                case "trim":
                {
                    float grain = PNoise(u * 5f + Fbm(u, v, 3, 2, 151) * 0.6f, v * 48f, 48, 157);
                    float n = Fbm(u, v, 6, 3, 163);
                    c = Color.Lerp(new Color(0.10f, 0.075f, 0.06f), new Color(0.24f, 0.17f, 0.12f), Clamp01(grain * 0.7f + n * 0.3f));
                    h = grain * 0.5f + n * 0.3f;
                    sm = 0.24f + grain * 0.10f;
                    break;
                }
                case "brick":
                {
                    int rows = 8, cols = 4;
                    float rv = v * rows;
                    int row = Mathf.FloorToInt(rv);
                    float fy = rv - row;
                    float cu = u * cols + (row % 2) * 0.5f;
                    int col = Mathf.FloorToInt(cu);
                    float fx = cu - col;
                    float mortarH = fy < 0.12f ? 1f : 0f;
                    float mortarV = fx < 0.06f ? 1f : 0f;
                    bool mortar = mortarH + mortarV > 0f;
                    float tone = Hash(col, row, 173);
                    float n = Fbm(u, v, 7, 3, 179);
                    if (mortar)
                    {
                        c = Color.Lerp(new Color(0.52f, 0.50f, 0.45f), new Color(0.66f, 0.63f, 0.57f), n);
                        h = 0.15f + n * 0.1f; sm = 0.08f;
                    }
                    else
                    {
                        c = Color.Lerp(new Color(0.38f, 0.17f, 0.12f), new Color(0.64f, 0.33f, 0.22f), Clamp01(tone * 0.65f + n * 0.45f));
                        if (tone > 0.8f) c = Color.Lerp(c, new Color(0.42f, 0.22f, 0.16f), 0.6f);
                        h = 0.62f + n * 0.28f + (0.5f - Mathf.Abs(fy - 0.55f)) * 0.25f;
                        sm = 0.14f + tone * 0.10f;
                    }
                    break;
                }
                case "wood":
                {
                    float plank = u * 4f;
                    int pIdx = Mathf.FloorToInt(plank);
                    float pu = plank - pIdx;
                    float seam = pu < 0.05f || pu > 0.95f ? 1f : 0f;
                    float grain = PNoise(u * 3f, v * 36f + pIdx * 7.3f + Fbm(u, v, 3, 2, 191) * 4f, 36, 193 + pIdx);
                    float n = Fbm(u, v, 6, 3, 197);
                    float tone = Hash(pIdx, 0, 199);
                    c = Color.Lerp(new Color(0.36f, 0.24f, 0.13f), new Color(0.68f, 0.51f, 0.31f), Clamp01(grain * 0.65f + n * 0.3f + tone * 0.15f));
                    if (seam > 0f) { c *= 0.42f; }
                    h = seam > 0f ? 0.1f : 0.45f + grain * 0.4f + n * 0.15f;
                    sm = seam > 0f ? 0.08f : 0.26f + grain * 0.12f;
                    break;
                }
                case "metal":
                {
                    float ridge = Mathf.Sin(u * 12f * Mathf.PI * 2f) * 0.5f + 0.5f;
                    float brush = PNoise(u * 4f, v * 64f, 64, 211) * 0.5f + PNoise(u * 8f, v * 32f, 32, 223) * 0.5f;
                    float rust = Mathf.SmoothStep(0.66f, 0.86f, Fbm(u, v, 5, 4, 227));
                    float n = Fbm(u, v, 4, 3, 229);
                    c = Color.Lerp(new Color(0.42f, 0.45f, 0.48f), new Color(0.72f, 0.74f, 0.77f), Clamp01(ridge * 0.55f + brush * 0.45f));
                    c = Color.Lerp(c, new Color(0.42f, 0.24f, 0.12f), rust * 0.75f);
                    h = ridge * 0.8f + brush * 0.2f;
                    sm = Mathf.Lerp(0.52f + brush * 0.18f, 0.12f, rust);
                    me = Mathf.Lerp(0.88f, 0.15f, rust);
                    break;
                }
                case "glass":
                {
                    float n = Fbm(u, v, 5, 3, 239);
                    float dust = Mathf.SmoothStep(0.62f, 0.9f, Fbm(u, v, 4, 3, 241));
                    c = Color.Lerp(new Color(0.42f, 0.60f, 0.72f, 0.30f), new Color(0.72f, 0.84f, 0.90f, 0.42f), Clamp01(n * 0.7f + dust * 0.5f));
                    h = n * 0.15f;
                    sm = Mathf.Lerp(0.96f, 0.55f, dust);
                    break;
                }
                case "road":
                {
                    float n = Fbm(u, v, 6, 4, 251);
                    float stone = Hash((int)(u * S), (int)(v * S), 257);
                    float crack = Mathf.Abs(Fbm(u, v, 4, 4, 263) - 0.5f) * 2f;
                    c = Color.Lerp(new Color(0.10f, 0.10f, 0.11f), new Color(0.24f, 0.24f, 0.25f), Clamp01(n * 0.55f + stone * 0.55f));
                    if (crack < 0.035f) c *= 0.45f;
                    float patch = Mathf.SmoothStep(0.68f, 0.86f, Fbm(u, v, 3, 2, 269));
                    c = Color.Lerp(c, new Color(0.30f, 0.29f, 0.27f), patch * 0.4f);
                    h = n * 0.4f + stone * 0.5f - (crack < 0.035f ? 0.3f : 0f);
                    sm = 0.18f + n * 0.12f + (crack < 0.035f ? -0.1f : 0f);
                    break;
                }
                case "concrete":
                {
                    float n = Fbm(u, v, 6, 4, 271);
                    float grain = Hash((int)(u * S), (int)(v * S), 277);
                    float pit = grain > 0.965f ? 1f : 0f;
                    float stain = Mathf.SmoothStep(0.6f, 0.88f, Fbm(u, v, 3, 3, 281));
                    c = Color.Lerp(new Color(0.33f, 0.32f, 0.30f), new Color(0.52f, 0.50f, 0.46f), Clamp01(n * 0.6f + grain * 0.4f));
                    c = Color.Lerp(c, new Color(0.24f, 0.23f, 0.21f), stain * 0.45f);
                    if (pit > 0f) c *= 0.6f;
                    h = n * 0.5f + grain * 0.3f - pit * 0.4f;
                    sm = 0.10f + n * 0.08f;
                    break;
                }
                case "water":
                {
                    float w1 = Mathf.Sin((u * 5f + Fbm(u, v, 4, 3, 283) * 1.6f) * Mathf.PI * 2f);
                    float w2 = Mathf.Sin((v * 7f + Fbm(u, v, 5, 3, 293) * 1.8f) * Mathf.PI * 2f);
                    float w = w1 * 0.5f + w2 * 0.5f;
                    c = Color.Lerp(new Color(0.015f, 0.075f, 0.15f, 0.94f), new Color(0.04f, 0.16f, 0.26f, 0.95f), Clamp01(0.5f + w * 0.4f));
                    h = w;
                    sm = 0.68f;
                    break;
                }
                case "fur":
                {
                    float strand = PNoise(u * 72f, v * 12f + Fbm(u, v, 4, 2, 301) * 2.6f, 72, 307) * 0.6f
                                 + PNoise(u * 34f + 0.5f, v * 8f, 34, 311) * 0.4f;
                    float n = Fbm(u, v, 5, 3, 313);
                    c = Color.Lerp(new Color(0.16f, 0.10f, 0.065f), new Color(0.60f, 0.44f, 0.27f), Clamp01(strand * 0.7f + n * 0.4f));
                    h = strand;
                    sm = 0.14f + strand * 0.12f;
                    break;
                }
                case "skin":
                {
                    float n = Fbm(u, v, 6, 4, 317);
                    float pores = Hash((int)(u * S), (int)(v * S), 319);
                    c = Color.Lerp(new Color(0.20f, 0.155f, 0.13f), new Color(0.36f, 0.28f, 0.23f), Clamp01(n * 0.7f + pores * 0.3f));
                    h = n * 0.5f + pores * 0.3f;
                    sm = 0.22f + n * 0.14f;
                    break;
                }
                case "gunmetal":
                {
                    float brush = PNoise(u * 6f, v * 64f, 64, 331) * 0.6f + PNoise(u * 12f, v * 32f, 32, 337) * 0.4f;
                    float n = Fbm(u, v, 5, 3, 339);
                    float wear = Mathf.SmoothStep(0.70f, 0.90f, Fbm(u, v, 4, 3, 347));
                    c = Color.Lerp(new Color(0.055f, 0.06f, 0.065f), new Color(0.24f, 0.25f, 0.27f), Clamp01(brush * 0.5f + n * 0.5f));
                    c = Color.Lerp(c, new Color(0.46f, 0.47f, 0.49f), wear * 0.55f);
                    h = brush * 0.6f + n * 0.4f;
                    sm = Mathf.Lerp(0.58f + brush * 0.2f, 0.80f, wear);
                    me = Mathf.Lerp(0.92f, 0.78f, wear);
                    break;
                }
                case "polymer":
                {
                    float stipple = Hash((int)(u * S), (int)(v * S), 353);
                    float n = Fbm(u, v, 6, 3, 359);
                    c = Color.Lerp(new Color(0.035f, 0.036f, 0.04f), new Color(0.105f, 0.105f, 0.115f), Clamp01(n * 0.6f + stipple * 0.5f));
                    h = stipple * 0.6f + n * 0.4f;
                    sm = 0.24f + stipple * 0.12f;
                    break;
                }
                case "dark":
                {
                    float n = Fbm(u, v, 6, 3, 361);
                    c = Color.Lerp(new Color(0.02f, 0.018f, 0.016f), new Color(0.07f, 0.055f, 0.045f), n);
                    h = n * 0.3f; sm = 0.24f;
                    break;
                }
                case "eyeWhite":
                {
                    float n = Fbm(u, v, 6, 2, 367);
                    c = Color.Lerp(new Color(0.82f, 0.78f, 0.68f), new Color(0.96f, 0.94f, 0.88f), n);
                    h = 0.5f; sm = 0.62f;
                    break;
                }
                case "eye":
                {
                    c = new Color(0.015f, 0.012f, 0.01f, 1f);
                    h = 0.5f; sm = 0.9f;
                    break;
                }
                default:
                    c = Color.gray; h = 0.5f; sm = 0.2f; break;
            }
        }

        // ------------------------------------------------------------ material factory

        public static Material Get(string kind)
        {
            if (cache.TryGetValue(kind, out var cached) && cached != null) return cached;

            int n = S * S;
            var albedo = new Color[n];
            var height = new float[n];
            var smooth = new float[n];
            var metal = new float[n];

            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    Eval(kind, (x + 0.5f) / S, (y + 0.5f) / S, out Color c, out float h, out float sm, out float me);
                    int i = y * S + x;
                    albedo[i] = c; height[i] = h; smooth[i] = Clamp01(sm); metal[i] = Clamp01(me);
                }
            }

            var aTex = new Texture2D(S, S, TextureFormat.RGBA32, true, false)
            {
                name = "Tex_" + kind + "_Albedo", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 2
            };
            aTex.SetPixels(albedo);
            aTex.Apply(true, false);

            var nTex = BuildNormal(height, kind);
            var mTex = new Texture2D(S, S, TextureFormat.RGBA32, true, true)
            {
                name = "Tex_" + kind + "_Mask", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear
            };
            var mp = new Color32[n];
            for (int i = 0; i < n; i++)
            {
                byte me = (byte)(metal[i] * 255f), sm = (byte)(smooth[i] * 255f);
                mp[i] = new Color32(me, me, me, sm);
            }
            mTex.SetPixels32(mp);
            mTex.Apply(true, false);

            bool transparent = kind == "glass" || kind == "water";
            bool emissiveMetal = false;
            var mat = new Material(Shaders.Find("Universal Render Pipeline/Lit")) { name = "PBR_" + kind };
            mat.SetColor("_BaseColor", Color.white);
            mat.SetTexture("_BaseMap", aTex);
            mat.SetTextureScale("_BaseMap", Vector2.one);
            mat.SetTexture("_BumpMap", nTex);
            mat.SetFloat("_BumpScale", kind == "water" ? 0.55f : 0.9f);
            mat.EnableKeyword("_NORMALMAP");
            mat.SetTexture("_MetallicGlossMap", mTex);
            mat.SetFloat("_Metallic", 1f);
            mat.SetFloat("_Smoothness", 1f);
            mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            mat.SetFloat("_WorkflowMode", 1f);
            mat.enableInstancing = true;

            if (kind == "water")
            {
                // Big ocean plane: repeat the ripple normal many times.
                mat.SetTextureScale("_BaseMap", new Vector2(90f, 90f));
                mat.SetTextureScale("_BumpMap", new Vector2(90f, 90f));
            }
            if (transparent)
            {
                Color bc = kind == "glass" ? new Color(1f, 1f, 1f, 0.45f) : new Color(1f, 1f, 1f, 0.96f);
                mat.SetColor("_BaseColor", bc);
                if (kind == "water") mat.SetFloat("_Smoothness", 0.7f);
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 0f);
                mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_ZWrite", 0f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.SetFloat("_Smoothness", 1f);
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            if (emissiveMetal) mat.EnableKeyword("_EMISSION");

            cache[kind] = mat;
            return mat;
        }

        static Texture2D BuildNormal(float[] h, string kind)
        {
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, true, true)
            {
                name = "Tex_" + kind + "_Normal", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 2
            };
            float strength = kind == "water" ? 1.6f : 3.2f;
            if (kind == "glass") strength = 0.3f;
            if (kind == "bark" || kind == "brick" || kind == "shingles" || kind == "wood") strength = 4.2f;
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float l = h[y * S + Mod(x - 1, S)], r = h[y * S + Mod(x + 1, S)];
                    float d = h[Mod(y - 1, S) * S + x], u = h[Mod(y + 1, S) * S + x];
                    Vector3 n = new Vector3(-(r - l) * strength, -(u - d) * strength, 1f).normalized;
                    px[y * S + x] = new Color32((byte)((n.x * 0.5f + 0.5f) * 255f), (byte)((n.y * 0.5f + 0.5f) * 255f), (byte)((n.z * 0.5f + 0.5f) * 255f), 255);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(true, false);
            return tex;
        }

        // A simple sky-gradient cubemap used as the scene reflection source so
        // metal, glass and water show sky/ground reflections without a baked probe.
        public static Cubemap BuildSkyReflection()
        {
            const int cs = 16;
            var cube = new Cubemap(cs, TextureFormat.RGBA32, true) { name = "SkyReflection" };
            Color top = new Color(0.22f, 0.40f, 0.74f), horizon = new Color(0.50f, 0.58f, 0.70f), bottom = new Color(0.14f, 0.17f, 0.11f);
            Color sun = new Color(1f, 0.96f, 0.86f);
            Color[] faces = new Color[cs * cs];
            CubemapFace[] list = { CubemapFace.PositiveX, CubemapFace.NegativeX, CubemapFace.PositiveY, CubemapFace.NegativeY, CubemapFace.PositiveZ, CubemapFace.NegativeZ };
            for (int f = 0; f < 6; f++)
            {
                for (int y = 0; y < cs; y++)
                {
                    for (int x = 0; x < cs; x++)
                    {
                        float u = (x + 0.5f) / cs * 2f - 1f, v = (y + 0.5f) / cs * 2f - 1f;
                        Vector3 dir;
                        switch (list[f])
                        {
                            case CubemapFace.PositiveX: dir = new Vector3(1f, -v, -u); break;
                            case CubemapFace.NegativeX: dir = new Vector3(-1f, -v, u); break;
                            case CubemapFace.PositiveY: dir = new Vector3(u, 1f, v); break;
                            case CubemapFace.NegativeY: dir = new Vector3(u, -1f, -v); break;
                            case CubemapFace.PositiveZ: dir = new Vector3(u, -v, 1f); break;
                            default: dir = new Vector3(-u, -v, -1f); break;
                        }
                        dir.Normalize();
                        Color c = dir.y >= 0f
                            ? Color.Lerp(horizon, top, Mathf.Pow(dir.y, 0.55f))
                            : Color.Lerp(new Color(0.34f, 0.38f, 0.42f), bottom, Mathf.Pow(-dir.y, 0.5f));
                        Vector3 sunDir = Quaternion.Euler(48f, -35f, 0f) * Vector3.back;
                        float sd = Vector3.Dot(dir, sunDir);
                        if (sd > 0.985f) c = Color.Lerp(c, sun, 0.9f);
                        else if (sd > 0.9f) c = Color.Lerp(c, sun, (sd - 0.9f) * 3f);
                        faces[y * cs + x] = c;
                    }
                }
                cube.SetPixels(faces, list[f]);
            }
            cube.Apply(true, false);
            return cube;
        }
    }
}
