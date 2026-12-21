// Editor tooling: one-click project setup (layers, URP, player settings,
// OpenXR for Android/Quest and Windows), main scene generation, and builds.
// Menu: Fortgila/...   Batch: -executeMethod Fortgila.EditorTools.FortgilaBuild.<Method>
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;

namespace Fortgila.EditorTools
{
    public static class FortgilaBuild
    {
        public const string ScenePath = "Assets/Fortgila/Scenes/Main.unity";
        public const string AndroidApk = "Builds/Android/Fortgila.apk";
        public const string WindowsExe = "Builds/Windows/Fortgila.exe";

        [MenuItem("Fortgila/1. Setup Project")]
        public static void Setup()
        {
            SetupLayers();
            SetupURP();
            SetupPlayerSettings();
            SetupXR(BuildTargetGroup.Android);
            SetupXR(BuildTargetGroup.Standalone);
            EnsureScene();
            AssetDatabase.SaveAssets();
            Debug.Log("[FortgilaBuild] Setup complete");
        }

        [MenuItem("Fortgila/2. Build Windows Test Player")]
        public static void BuildWindowsMenu() { Setup(); BuildWindows(); }

        [MenuItem("Fortgila/3. Build Android APK")]
        public static void BuildAndroidMenu() { Setup(); BuildAndroid(); }

        public static void SetupBatch()
        {
            try { Setup(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogError("[FortgilaBuild] Setup failed: " + e); EditorApplication.Exit(1); }
        }

        public static void SetupAndBuildWindowsBatch()
        {
            try { Setup(); BuildWindows(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogError("[FortgilaBuild] Windows build failed: " + e); EditorApplication.Exit(1); }
        }

        public static void SetupAndBuildAndroidBatch()
        {
            try { Setup(); BuildAndroid(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogError("[FortgilaBuild] Android build failed: " + e); EditorApplication.Exit(1); }
        }

        // ------------------------------------------------------------ layers

        static void SetupLayers()
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (assets == null || assets.Length == 0) { Debug.LogError("[FortgilaBuild] TagManager not found"); return; }
            var so = new SerializedObject(assets[0]);
            var layers = so.FindProperty("layers");
            SetLayer(layers, 5, "UI");
            SetLayer(layers, 8, "World");
            SetLayer(layers, 9, "Pickup");
            SetLayer(layers, 10, "Player");
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }

        static void SetLayer(SerializedProperty layers, int index, string name)
        {
            if (layers == null || index >= layers.arraySize) return;
            var el = layers.GetArrayElementAtIndex(index);
            if (el != null) el.stringValue = name;
        }

        // ------------------------------------------------------------ graphics

        static void SetupURP()
        {
            var rp = AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>("Assets/Settings/Mobile_RPAsset.asset");
            if (rp == null) { Debug.LogError("[FortgilaBuild] Mobile_RPAsset.asset not found"); return; }
            GraphicsSettings.defaultRenderPipeline = rp;

            int cur = QualitySettings.GetQualityLevel();
            string[] names = QualitySettings.names;
            for (int i = 0; i < names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = rp;
                QualitySettings.vSyncCount = 0;
                QualitySettings.shadowDistance = 70f;
                QualitySettings.lodBias = 0.8f;
                QualitySettings.skinWeights = SkinWeights.OneBone;
            }
            QualitySettings.SetQualityLevel(Mathf.Min(cur, Mathf.Max(0, names.Length - 1)), false);

            // Tune the URP asset for standalone VR: shadows on, short shadow distance, no HDR.
            var so = new SerializedObject(rp);
            SetFloat(so, "m_ShadowDistance", 60f);
            SetFloat(so, "m_ShadowCascadeCount", 1f);
            SetFloat(so, "m_SupportsHDR", 0f);
            SetFloat(so, "m_MSAA", 2f);
            SetFloat(so, "m_RenderScale", 1f);
            SetFloat(so, "m_SoftShadowsSupported", 1f);
            SetFloat(so, "m_MainLightShadowmapResolution", 2048f);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(rp);

            // URP shaders are looked up at runtime. Putting them in "Always Included
            // Shaders" compiles every variant (hundreds of thousands), so instead keep
            // one holder material per shader in Resources: the shader is then in the
            // build with only the variants the project needs.
            // The runtime creates PBR materials (albedo + normal + metallic/smoothness map,
            // opaque and transparent). Unity strips shader variants that no asset uses, so
            // the holder materials carry those textures + keywords to keep the variants in
            // the build. Without them the maps are ignored and every surface renders as a mirror.
            Directory.CreateDirectory("Assets/Fortgila/Resources/Shaders");
            string albedoP = WriteHolderTex("HolderAlbedo", new Color32(200, 200, 200, 255), TextureImporterType.Default);
            string normalP = WriteHolderTex("HolderNormal", new Color32(128, 128, 255, 255), TextureImporterType.NormalMap);
            string maskP = WriteHolderTex("HolderMask", new Color32(0, 0, 0, 255), TextureImporterType.Default);
            var albedoTex = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoP);
            var normalTex = AssetDatabase.LoadAssetAtPath<Texture2D>(normalP);
            var maskTex = AssetDatabase.LoadAssetAtPath<Texture2D>(maskP);
            MakeShaderHolder("Assets/Fortgila/Resources/Shaders/Lit.mat", "Universal Render Pipeline/Lit", albedoTex, normalTex, maskTex, false);
            MakeShaderHolder("Assets/Fortgila/Resources/Shaders/LitTransparent.mat", "Universal Render Pipeline/Lit", albedoTex, normalTex, maskTex, true);
            MakeShaderHolder("Assets/Fortgila/Resources/Shaders/Unlit.mat", "Universal Render Pipeline/Unlit", null, null, null, false);
            MakeShaderHolder("Assets/Fortgila/Resources/Shaders/Sky.mat", "Skybox/Procedural", null, null, null, false);

            // Undo any earlier always-included URP/skybox entries.
            var gsAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
            if (gsAssets != null && gsAssets.Length > 0)
            {
                var gs = new SerializedObject(gsAssets[0]);
                var arr = gs.FindProperty("m_AlwaysIncludedShaders");
                for (int i = arr.arraySize - 1; i >= 0; i--)
                {
                    var sh = arr.GetArrayElementAtIndex(i).objectReferenceValue as Shader;
                    if (sh == null) continue;
                    if (sh.name == "Universal Render Pipeline/Lit" || sh.name == "Universal Render Pipeline/Unlit" || sh.name == "Skybox/Procedural")
                    {
                        arr.DeleteArrayElementAtIndex(i);
                        Debug.Log("[FortgilaBuild] removed always-included shader: " + sh.name);
                    }
                }
                gs.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssets();
            }
        }

        static string WriteHolderTex(string name, Color32 color, TextureImporterType type)
        {
            string path = "Assets/Fortgila/Resources/Shaders/" + name + ".png";
            bool created = false;
            if (!File.Exists(path))
            {
                var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
                var px = new Color32[16];
                for (int i = 0; i < px.Length; i++) px[i] = color;
                tex.SetPixels32(px);
                tex.Apply();
                File.WriteAllBytes(path, tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
                created = true;
            }
            if (created)
            {
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                var imp = AssetImporter.GetAtPath(path) as TextureImporter;
                if (imp != null)
                {
                    imp.textureType = type;
                    imp.mipmapEnabled = false;
                    imp.sRGBTexture = type != TextureImporterType.NormalMap;
                    imp.SaveAndReimport();
                }
            }
            return path;
        }

        static void MakeShaderHolder(string path, string shaderName, Texture2D albedo, Texture2D normal, Texture2D mask, bool transparent)
        {
            var sh = Shader.Find(shaderName);
            if (sh == null) { Debug.LogWarning("[FortgilaBuild] shader not found: " + shaderName); return; }
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool isNew = mat == null;
            if (isNew) mat = new Material(sh);
            if (mat.shader != sh) mat.shader = sh;
            bool changed = isNew || mat.shader != sh;
            if (albedo != null)
            {
                if (mat.GetTexture("_BaseMap") != albedo) { mat.SetTexture("_BaseMap", albedo); changed = true; }
                if (mat.GetTexture("_BumpMap") != normal) { mat.SetTexture("_BumpMap", normal); changed = true; }
                if (mat.GetTexture("_MetallicGlossMap") != mask) { mat.SetTexture("_MetallicGlossMap", mask); changed = true; }
                if (!mat.IsKeywordEnabled("_NORMALMAP")) { mat.EnableKeyword("_NORMALMAP"); changed = true; }
                if (!mat.IsKeywordEnabled("_METALLICSPECGLOSSMAP")) { mat.EnableKeyword("_METALLICSPECGLOSSMAP"); changed = true; }
            }
            if (transparent)
            {
                if (mat.GetFloat("_Surface") != 1f) { mat.SetFloat("_Surface", 1f); changed = true; }
                if (!mat.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT")) { mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); changed = true; }
                mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_ZWrite", 0f);
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            if (isNew) AssetDatabase.CreateAsset(mat, path);
            if (changed)
            {
                EditorUtility.SetDirty(mat);
                Debug.Log("[FortgilaBuild] shader holder updated: " + path + " (" + shaderName + (albedo != null ? ", PBR variants" : "") + (transparent ? ", transparent" : "") + ")");
            }
        }

        static void SetFloat(SerializedObject so, string prop, float v)
        {
            var p = so.FindProperty(prop);
            if (p != null) p.floatValue = v;
        }

        // ------------------------------------------------------------ player settings

        static void SetupPlayerSettings()
        {
            PlayerSettings.companyName = "Fortgila";
            PlayerSettings.productName = "Fortgila";
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android, "com.fortgila.game");
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Standalone, "com.fortgila.game");
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
            PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)0;
            PlayerSettings.Android.applicationEntry = AndroidApplicationEntry.Activity;
            PlayerSettings.Android.forceInternetPermission = true;
            PlayerSettings.Android.renderOutsideSafeArea = false;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan, GraphicsDeviceType.OpenGLES3 });
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, true);
            PlayerSettings.runInBackground = true;
            PlayerSettings.Android.startInFullscreen = true;
        }

        // ------------------------------------------------------------ XR / OpenXR

        static void SetupXR(BuildTargetGroup group)
        {
            EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey, out XRGeneralSettingsPerBuildTarget perTarget);
            if (perTarget == null)
            {
                Directory.CreateDirectory("Assets/XR/Settings");
                perTarget = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(perTarget, "Assets/XR/Settings/XRGeneralSettings.asset");
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, perTarget, true);
            }

            var settings = perTarget.SettingsForBuildTarget(group);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<XRGeneralSettings>();
                settings.name = group + " XR Settings";
                AssetDatabase.AddObjectToAsset(settings, perTarget);
                perTarget.SetSettingsForBuildTarget(group, settings);
            }

            var manager = settings.Manager;
            if (manager == null)
            {
                manager = ScriptableObject.CreateInstance<XRManagerSettings>();
                manager.name = group + " XR Providers";
                AssetDatabase.AddObjectToAsset(manager, settings);
                settings.Manager = manager;
            }
            settings.InitManagerOnStart = group == BuildTargetGroup.Android;

            bool assigned = XRPackageMetadataStore.AssignLoader(manager, "UnityEngine.XR.OpenXR.OpenXRLoader", group);
            Debug.Log("[FortgilaBuild] XR loader assigned for " + group + ": " + assigned);

            try
            {
                FeatureHelpers.RefreshFeatures(group);
                var openxr = OpenXRSettings.GetSettingsForBuildTargetGroup(group);
                if (openxr == null) { Debug.LogError("[FortgilaBuild] OpenXR settings missing for " + group); return; }
                string[] want = group == BuildTargetGroup.Android
                    ? new[] { "com.unity.openxr.feature.metaquest", "com.unity.openxr.feature.input.oculustouch", "com.unity.openxr.feature.input.metaquestplus" }
                    : new[] { "com.unity.openxr.feature.input.oculustouch" };

                foreach (var id in want)
                {
                    var f = FeatureHelpers.GetFeatureWithIdForBuildTarget(group, id);
                    if (f == null) { Debug.LogWarning("[FortgilaBuild] OpenXR feature id not found (" + group + "): " + id); continue; }
                    f.enabled = true;
                    EditorUtility.SetDirty(f);
                    Debug.Log("[FortgilaBuild] OpenXR feature enabled (" + group + "): " + id + "  " + f.name);
                }
                EditorUtility.SetDirty(openxr);
            }
            catch (Exception e)
            {
                Debug.LogError("[FortgilaBuild] OpenXR feature setup failed for " + group + ": " + e.Message);
            }

            EditorUtility.SetDirty(manager);
            EditorUtility.SetDirty(settings);
            EditorUtility.SetDirty(perTarget);
            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------ scene

        [MenuItem("Fortgila/Regenerate Main Scene")]
        public static void RegenerateScene()
        {
            if (File.Exists(ScenePath)) AssetDatabase.DeleteAsset(ScenePath);
            EnsureScene(true);
        }

        public static void EnsureScene(bool force = false)
        {
            Directory.CreateDirectory("Assets/Fortgila/Scenes");
            if (!force && File.Exists(ScenePath))
            {
                if (EditorBuildSettings.scenes == null || EditorBuildSettings.scenes.Length == 0)
                    EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
                return;
            }
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("GameRoot");
            root.AddComponent<global::Fortgila.GameManager>();
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("[FortgilaBuild] Main scene created at " + ScenePath);
        }

        // Saves the generated PBR texture maps to Logs/textures for inspection.
        public static void DumpTextures()
        {
            Directory.CreateDirectory("Logs/textures");
            string[] kinds = { "sand", "grass", "rock", "snow", "dirt", "bark", "foliage", "foliage2", "plaster", "shingles", "trim", "brick", "wood", "metal", "glass", "road", "concrete", "water" };
            foreach (var k in kinds)
            {
                var mat = global::Fortgila.TexGen.Get(k);
                foreach (var prop in new[] { "_BaseMap", "_BumpMap", "_MetallicGlossMap" })
                {
                    var tex = mat.GetTexture(prop) as Texture2D;
                    if (tex == null) continue;
                    File.WriteAllBytes("Logs/textures/" + k + prop + ".png", tex.EncodeToPNG());
                }
            }
            Debug.Log("[FortgilaBuild] textures dumped to Logs/textures");
            EditorApplication.Exit(0);
        }

        // ------------------------------------------------------------ builds

        public static void BuildWindows()
        {
            EnsureScene();
            Directory.CreateDirectory("Builds/Windows");
            var opts = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = WindowsExe,
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(opts);
            Debug.Log("[FortgilaBuild] Windows build: " + report.summary.result + " size=" + report.summary.totalSize + " errors=" + report.summary.totalErrors + " time=" + report.summary.totalTime);
            if (report.summary.result != BuildResult.Succeeded) throw new Exception("Windows build failed: " + report.summary.result);
        }

        public static void BuildAndroid()
        {
            EnsureScene();
            Directory.CreateDirectory("Builds/Android");
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            var opts = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = AndroidApk,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(opts);
            Debug.Log("[FortgilaBuild] Android build: " + report.summary.result + " size=" + report.summary.totalSize + " errors=" + report.summary.totalErrors + " time=" + report.summary.totalTime);
            if (report.summary.result != BuildResult.Succeeded) throw new Exception("Android build failed: " + report.summary.result);
        }
    }
}
