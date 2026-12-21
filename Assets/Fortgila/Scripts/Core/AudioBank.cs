// Procedurally generated sound effects (no audio assets needed) and a small
// pooled playback helper. Runs on any platform with the built-in audio module.
using System.Collections.Generic;
using UnityEngine;

namespace Fortgila
{
    public static class AudioBank
    {
        const int Rate = 22050;
        static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        static readonly List<AudioSource> pool2D = new List<AudioSource>();
        static readonly List<AudioSource> pool3D = new List<AudioSource>();
        static Transform root;
        static int next2D, next3D;

        public static void Init(Transform parent)
        {
            if (root != null) return;
            var go = new GameObject("SfxPool");
            go.transform.SetParent(parent, false);
            root = go.transform;
            for (int i = 0; i < 8; i++) pool2D.Add(MakeSource("sfx2d_" + i, false));
            for (int i = 0; i < 14; i++) pool3D.Add(MakeSource("sfx3d_" + i, true));

            clips["shot_pistol"] = Synth("shot_pistol", 0.22f, (t) => Noise(t, 90f, 0.06f) * 0.9f + Tone(t, 150f, 28f) * 0.7f);
            clips["shot_smg"] = Synth("shot_smg", 0.16f, (t) => Noise(t, 70f, 0.04f) * 0.8f + Tone(t, 190f, 34f) * 0.5f);
            clips["shot_ar"] = Synth("shot_ar", 0.28f, (t) => Noise(t, 60f, 0.08f) * 1.0f + Tone(t, 110f, 22f) * 0.8f);
            clips["shot_shotgun"] = Synth("shot_shotgun", 0.5f, (t) => Noise(t, 26f, 0.16f) * 1.1f + Tone(t, 70f, 12f) * 0.9f);
            clips["shot_sniper"] = Synth("shot_sniper", 0.7f, (t) => Noise(t, 18f, 0.2f) * 1.1f + Tone(t, 62f, 8f) * 1.0f);
            clips["reload"] = Synth("reload", 0.12f, (t) => Click(t, 0.02f, 900f) + Click(t - 0.06f, 0.02f, 650f) * 0.8f);
            clips["dry"] = Synth("dry", 0.06f, (t) => Click(t, 0.015f, 1400f) * 0.6f);
            clips["hit"] = Synth("hit", 0.07f, (t) => Tone(t, 1400f, 60f) * 0.8f);
            clips["kill"] = Synth("kill", 0.22f, (t) => Tone(t, 1500f, 22f) * 0.8f + Tone(t, 2200f, 18f) * 0.5f);
            clips["build"] = Synth("build", 0.18f, (t) => Tone(t, 130f, 26f) * 1.0f + Noise(t, 120f, 0.03f) * 0.4f);
            clips["break"] = Synth("break", 0.35f, (t) => Noise(t, 16f, 0.1f) * 0.9f + Tone(t, 85f, 14f) * 0.6f);
            clips["hurt"] = Synth("hurt", 0.2f, (t) => Noise(t, 24f, 0.08f) * 0.7f + Tone(t, 95f, 10f) * 0.5f);
            clips["heal"] = Synth("heal", 0.45f, (t) => Tone(t, 420f + t * 900f, 5f) * 0.5f);
            clips["ui"] = Synth("ui", 0.05f, (t) => Tone(t, 880f, 70f) * 0.5f);
            clips["pickup"] = Synth("pickup", 0.09f, (t) => Tone(t, 660f + t * 3000f, 40f) * 0.5f);
            clips["step"] = Synth("step", 0.07f, (t) => Noise(t, 50f, 0.02f) * 0.25f);
            clips["storm"] = Synth("storm", 1.5f, (t) => (Mathf.PerlinNoise(t * 3f, 0.3f) - 0.5f) * 0.5f * Mathf.Sin(t * Mathf.PI / 1.5f));
        }

        static AudioSource MakeSource(string name, bool spatial)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = spatial ? 1f : 0f;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = 3f;
            s.maxDistance = 110f;
            s.dopplerLevel = 0f;
            return s;
        }

        public static void Play2D(string key, float vol = 1f, float pitch = 1f)
        {
            if (!clips.TryGetValue(key, out var clip)) return;
            var s = pool2D[next2D++ % pool2D.Count];
            s.pitch = pitch;
            s.PlayOneShot(clip, vol);
        }

        public static void Play3D(string key, Vector3 pos, float vol = 1f, float pitch = 1f)
        {
            if (!clips.TryGetValue(key, out var clip)) return;
            var s = pool3D[next3D++ % pool3D.Count];
            s.transform.position = pos;
            s.pitch = pitch;
            s.PlayOneShot(clip, vol);
        }

        static float Noise(float t, float decay, float attack)
        {
            if (t < 0) return 0f;
            float env = Mathf.Exp(-t * decay) * Mathf.Clamp01(t / attack);
            float n = Mathf.PerlinNoise(t * 9000f + 0.17f, t * 1300f + 0.31f) * 2f - 1f;
            return n * env;
        }

        static float Tone(float t, float freq, float decay)
        {
            if (t < 0) return 0f;
            return Mathf.Sin(t * freq * Mathf.PI * 2f) * Mathf.Exp(-t * decay) * Mathf.Clamp01(t * 200f + 0.02f);
        }

        static float Click(float t, float len, float freq)
        {
            if (t < 0 || t > len) return 0f;
            return Mathf.Sin(t * freq * Mathf.PI * 2f) * (1f - t / len);
        }

        static AudioClip Synth(string name, float length, System.Func<float, float> fn)
        {
            int n = Mathf.CeilToInt(length * Rate);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float v = fn(i / (float)Rate);
                data[i] = Mathf.Clamp(v, -1f, 1f) * 0.6f;
            }
            var clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
