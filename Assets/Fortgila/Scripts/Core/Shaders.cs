// Runtime shader lookup. URP shaders are only present in a player build when
// an asset references them, so the editor setup stores one holder material per
// shader in Resources/Shaders. Those are loaded here, then Shader.Find works.
using UnityEngine;

namespace Fortgila
{
    public static class Shaders
    {
        static Shader lit, unlit, sky;

        public static void Ensure()
        {
            if (lit != null && unlit != null && sky != null) return;
            if (lit == null) lit = Load("Shaders/Lit", "Universal Render Pipeline/Lit");
            if (unlit == null) unlit = Load("Shaders/Unlit", "Universal Render Pipeline/Unlit");
            if (sky == null) sky = Load("Shaders/Sky", "Skybox/Procedural");
        }

        static Shader Load(string resource, string fallbackName)
        {
            var mat = Resources.Load<Material>(resource);
            if (mat != null && mat.shader != null) return mat.shader;
            return Shader.Find(fallbackName);
        }

        public static Shader Find(string name)
        {
            Ensure();
            switch (name)
            {
                case "Universal Render Pipeline/Lit": return lit != null ? lit : Shader.Find(name);
                case "Universal Render Pipeline/Unlit": return unlit != null ? unlit : Shader.Find(name);
                case "Skybox/Procedural": return sky != null ? sky : Shader.Find(name);
            }
            return Shader.Find(name);
        }
    }
}
