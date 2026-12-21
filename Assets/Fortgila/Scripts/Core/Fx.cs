// Pooled visual effects: tracers, muzzle flashes and impact puffs.
using System.Collections.Generic;
using UnityEngine;

namespace Fortgila
{
    public static class Fx
    {
        static Transform root;
        static readonly List<LineRenderer> tracers = new List<LineRenderer>();
        static readonly List<float> tracerUntil = new List<float>();
        static readonly List<Transform> flashes = new List<Transform>();
        static readonly List<float> flashUntil = new List<float>();
        static readonly List<Transform> puffs = new List<Transform>();
        static readonly List<float> puffUntil = new List<float>();
        static int nextTracer, nextFlash, nextPuff;
        static Material lineMat, puffMat, flashMat;

        public static void Init(Transform parent)
        {
            if (root != null) return;
            var go = new GameObject("FxPool");
            go.transform.SetParent(parent, false);
            root = go.transform;

            lineMat = new Material(Shaders.Find("Universal Render Pipeline/Unlit"));
            lineMat.SetColor("_BaseColor", new Color(1f, 0.92f, 0.6f, 0.9f));

            puffMat = new Material(Shaders.Find("Universal Render Pipeline/Unlit"));
            puffMat.SetColor("_BaseColor", new Color(1f, 0.85f, 0.5f, 0.85f));

            flashMat = new Material(Shaders.Find("Universal Render Pipeline/Unlit"));
            flashMat.SetColor("_BaseColor", new Color(1f, 0.8f, 0.4f, 0.95f));

            for (int i = 0; i < 16; i++)
            {
                var tgo = new GameObject("Tracer" + i);
                tgo.transform.SetParent(root, false);
                var lr = tgo.AddComponent<LineRenderer>();
                lr.material = lineMat;
                lr.positionCount = 2;
                lr.startWidth = 0.03f;
                lr.endWidth = 0.015f;
                lr.useWorldSpace = true;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.enabled = false;
                tracers.Add(lr);
                tracerUntil.Add(0f);
            }
            for (int i = 0; i < 8; i++)
            {
                var f = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                f.name = "MuzzleFlash" + i;
                Object.Destroy(f.GetComponent<Collider>());
                f.transform.SetParent(root, false);
                f.transform.localScale = Vector3.one * 0.14f;
                f.GetComponent<Renderer>().sharedMaterial = flashMat;
                f.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                f.SetActive(false);
                flashes.Add(f.transform);
                flashUntil.Add(0f);

                var p = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                p.name = "Impact" + i;
                Object.Destroy(p.GetComponent<Collider>());
                p.transform.SetParent(root, false);
                p.GetComponent<Renderer>().sharedMaterial = puffMat;
                p.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                p.SetActive(false);
                puffs.Add(p.transform);
                puffUntil.Add(0f);
            }
        }

        public static void Tracer(Vector3 from, Vector3 to, float life = 0.07f)
        {
            if (root == null) return;
            int i = nextTracer++ % tracers.Count;
            var lr = tracers[i];
            lr.SetPosition(0, from);
            lr.SetPosition(1, to);
            lr.enabled = true;
            tracerUntil[i] = Time.time + life;
        }

        public static void MuzzleFlash(Vector3 pos, float size = 1f)
        {
            if (root == null) return;
            int i = nextFlash++ % flashes.Count;
            var f = flashes[i];
            f.position = pos;
            f.localScale = Vector3.one * 0.16f * size;
            f.gameObject.SetActive(true);
            flashUntil[i] = Time.time + 0.045f;
        }

        public static void Impact(Vector3 pos, float size = 1f)
        {
            if (root == null) return;
            int i = nextPuff++ % puffs.Count;
            var p = puffs[i];
            p.position = pos;
            p.localScale = Vector3.one * 0.12f * size;
            p.gameObject.SetActive(true);
            puffUntil[i] = Time.time + 0.12f;
        }

        public static void Tick()
        {
            if (root == null) return;
            float now = Time.time;
            for (int i = 0; i < tracers.Count; i++)
                if (tracers[i].enabled && now > tracerUntil[i]) tracers[i].enabled = false;
            for (int i = 0; i < flashes.Count; i++)
                if (flashes[i].gameObject.activeSelf && now > flashUntil[i]) flashes[i].gameObject.SetActive(false);
            for (int i = 0; i < puffs.Count; i++)
            {
                if (!puffs[i].gameObject.activeSelf) continue;
                float k = Mathf.Clamp01((puffUntil[i] - now) / 0.12f);
                puffs[i].localScale = Vector3.one * Mathf.Lerp(0.3f, 0.12f, k);
                if (now > puffUntil[i]) puffs[i].gameObject.SetActive(false);
            }
        }
    }
}
