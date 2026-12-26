using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEditor.Rendering.Universal.ShaderGUI;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using VRFps.Core;
using SavedProps = VRFps.Editor.UrpMaterialConverterTool.SavedProps;

namespace VRFps.Editor
{
    /// <summary>
    /// Converts materials to HDRP for the PC / desktop configuration (the reverse of <see cref="UrpMaterialConverterTool"/>):
    ///   - URP Lit / Simple Lit / Complex Lit / Baked Lit -> HDRP Lit. Materials that came from HDRP originally still carry
    ///     their HDRP properties (mask map, base color map), so they are restored as-is. Everything else is rewritten as
    ///     Built-in Standard and passed through HDRP's own upgrader, which packs metallic + AO + smoothness into a mask map
    ///     (saved next to the material as "*_MaskMap.png").
    ///   - URP Unlit                                -> HDRP Unlit
    ///   - URP Autodesk Interactive (+Masked/Transparent) -> HDRP Autodesk Interactive (identical property names)
    ///   - Leftover Built-in Standard / Unlit       -> HDRP via the same upgrader
    /// No compile-time reference to HDRP types, so the project still compiles after HDRP is removed for Quest builds.
    /// </summary>
    public static class HdrpMaterialConverterTool
    {
        private const string HdAutodeskPrefix = "HDRP/Autodesk Interactive/";
        private const string UrpAutodeskPrefix = "Universal Render Pipeline/Autodesk Interactive/";

        private static readonly string[] SkipFolders = { "Assets/Scripts/", "Assets/XR/", "Assets/XRI/", "Assets/TutorialInfo/" };

        private static readonly HashSet<string> UrpLitShaders = new HashSet<string>
        {
            "Universal Render Pipeline/Lit",
            "Universal Render Pipeline/Simple Lit",
            "Universal Render Pipeline/Complex Lit",
            "Universal Render Pipeline/Baked Lit",
        };

        private static readonly HashSet<string> BuiltInUpgradable = new HashSet<string>
        {
            "Standard", "Standard (Specular setup)", "Standard (Roughness setup)",
            "Unlit/Color", "Unlit/Texture", "Unlit/Transparent", "Unlit/Transparent Cutout",
        };

        public static void ConvertAllMenu()
        {
            int converted = ConvertAllMaterials(out List<string> log);
            foreach (string line in log)
            {
                Debug.Log(line);
            }
            ApplyPipelineLightingToPrototype();
            Debug.Log($"[HdrpMaterialConverter] Converted {converted} material(s) to HDRP.");
        }

        internal const string PrototypeScenePath = "Assets/Scenes/ShootingRangePrototype.unity";
        internal const string RigPrefabPath = "Assets/Prefabs/DualModePlayerRig.prefab";

        /// <summary>Menu 5 tail: lights + volumes for whichever pipeline is now active.</summary>
        internal static void ApplyPipelineLightingToPrototype()
        {
            var log = new List<string>();
            PipelineLighting.ApplyToPrototypeContent(PrototypeScenePath, RigPrefabPath, log);
            foreach (string line in log)
            {
                Debug.Log(line);
            }
        }

        public static int ConvertAllMaterials(out List<string> log)
        {
            log = new List<string>();
            Shader hdLit = Shader.Find(RenderPipelineShaders.HdrpLit);
            Shader hdUnlit = Shader.Find(RenderPipelineShaders.HdrpUnlit);
            Shader standard = Shader.Find("Standard");
            Shader standardSpec = Shader.Find("Standard (Specular setup)");
            List<MaterialUpgrader> upgraders = GetHdrpUpgraders();
            if (hdLit == null || hdUnlit == null || upgraders == null)
            {
                Debug.LogError("[HdrpMaterialConverter] HDRP shaders/upgraders not found. Is the High Definition RP package installed?");
                return 0;
            }

            int converted = 0;
            // No StartAssetEditing here: HDRP's upgrader writes and imports packed mask-map textures as it goes.
            string[] guids = AssetDatabase.FindAssets("t:Material", new[] { "Assets" });
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (!path.EndsWith(".mat") || IsSkipped(path)) continue;

                Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null) continue;

                string from = mat.shader != null ? mat.shader.name : "<missing>";
                bool missing = mat.shader == null || from == "Hidden/InternalErrorShader";
                var saved = new SavedProps(mat);

                if (i % 10 == 0)
                {
                    EditorUtility.DisplayProgressBar("Converting materials to HDRP", path, (float)i / guids.Length);
                }

                try
                {
                    if (UrpLitShaders.Contains(from) || (missing && saved.HasTexEnv("_BaseMap")))
                    {
                        if (CanRestoreOriginalHdrp(saved))
                        {
                            SwitchShader(mat, hdLit);
                            log.Add($"[HdrpMaterialConverter] {path}: {from} -> HDRP/Lit (restored original HDRP properties)");
                        }
                        else
                        {
                            RewriteUrpLitAsStandard(mat, saved, standard, standardSpec);
                            MaterialUpgrader.Upgrade(mat, upgraders, MaterialUpgrader.UpgradeFlags.None);
                            ApplyDoubleSided(mat, saved);
                            log.Add($"[HdrpMaterialConverter] {path}: {from} -> {mat.shader.name}");
                        }
                    }
                    else if (from == RenderPipelineShaders.UrpUnlit)
                    {
                        ConvertUrpUnlit(mat, saved, hdUnlit);
                        log.Add($"[HdrpMaterialConverter] {path}: {from} -> HDRP/Unlit");
                    }
                    else if (from.StartsWith(UrpAutodeskPrefix))
                    {
                        Shader target = Shader.Find(HdAutodeskPrefix + from.Substring(UrpAutodeskPrefix.Length));
                        if (target == null) { log.Add($"[HdrpMaterialConverter] {path}: no HDRP equivalent for {from}"); continue; }
                        mat.shader = target;
                        log.Add($"[HdrpMaterialConverter] {path}: {from} -> {target.name}");
                    }
                    else if (BuiltInUpgradable.Contains(from))
                    {
                        MaterialUpgrader.Upgrade(mat, upgraders, MaterialUpgrader.UpgradeFlags.None);
                        log.Add($"[HdrpMaterialConverter] {path}: {from} -> {mat.shader.name}");
                    }
                    else
                    {
                        continue;
                    }

                    ValidateHdrpMaterial(mat);
                    EditorUtility.SetDirty(mat);
                    converted++;
                }
                catch (Exception e)
                {
                    log.Add($"[HdrpMaterialConverter] {path}: FAILED ({e.Message})");
                }
            }

            EditorUtility.ClearProgressBar();
            AssetDatabase.SaveAssets();
            return converted;
        }

        /// <summary>
        /// A material converted HDRP -> URP by <see cref="UrpMaterialConverterTool"/> keeps its HDRP properties.
        /// Restore them only if they still match what URP is showing (same base texture), so edits made in URP win.
        /// </summary>
        private static bool CanRestoreOriginalHdrp(SavedProps p)
        {
            if (!p.HasTexEnv("_MaskMap") && !p.HasTexEnv("_BaseColorMap")) return false;
            return p.Tex("_BaseColorMap") == p.Tex("_BaseMap");
        }

        private static void RewriteUrpLitAsStandard(Material mat, SavedProps p, Shader standard, Shader standardSpec)
        {
            Texture baseMap = p.Tex("_BaseMap", out Vector2 scale, out Vector2 offset);
            Color baseColor = p.Color("_BaseColor", Color.white);
            Texture bump = p.Tex("_BumpMap");
            float bumpScale = p.Float("_BumpScale", 1f);
            bool specular = p.Float("_WorkflowMode", 1f) < 0.5f;
            Texture metalGloss = p.Tex("_MetallicGlossMap");
            Texture specGloss = p.Tex("_SpecGlossMap");
            Color specColor = p.Color("_SpecColor", new Color(0.2f, 0.2f, 0.2f, 1f));
            float metallic = p.Float("_Metallic", 0f);
            float smoothness = p.Float("_Smoothness", 0.5f);
            float smoothChannel = p.Float("_SmoothnessTextureChannel", 0f);
            Texture occlusion = p.Tex("_OcclusionMap");
            float occlusionStrength = p.Float("_OcclusionStrength", 1f);
            Texture emissionMap = p.Tex("_EmissionMap");
            Color emissionColor = p.Color("_EmissionColor", Color.black);
            bool transparent = p.Float("_Surface", 0f) >= 0.5f;
            bool premultiply = p.Float("_Blend", 0f) >= 0.5f;
            bool alphaClip = p.Float("_AlphaClip", 0f) >= 0.5f;
            float cutoff = p.Float("_Cutoff", 0.5f);

            SwitchShader(mat, specular && standardSpec != null ? standardSpec : standard);

            mat.SetTexture("_MainTex", baseMap);
            mat.SetTextureScale("_MainTex", scale);
            mat.SetTextureOffset("_MainTex", offset);
            mat.SetColor("_Color", baseColor);
            mat.SetTexture("_BumpMap", bump);
            mat.SetFloat("_BumpScale", bumpScale);
            if (specular)
            {
                mat.SetTexture("_SpecGlossMap", specGloss);
                mat.SetColor("_SpecColor", specColor);
            }
            else
            {
                mat.SetTexture("_MetallicGlossMap", metalGloss);
                mat.SetFloat("_Metallic", metallic);
            }

            // URP uses _Smoothness both as the value and as the scale applied to a gloss texture
            mat.SetFloat("_Glossiness", smoothness);
            mat.SetFloat("_GlossMapScale", smoothness);
            mat.SetFloat("_SmoothnessTextureChannel", smoothChannel);
            mat.SetTexture("_OcclusionMap", occlusion);
            mat.SetFloat("_OcclusionStrength", occlusionStrength);

            bool emissive = emissionMap != null || emissionColor.maxColorComponent > 0.01f;
            mat.SetTexture("_EmissionMap", emissionMap);
            mat.SetColor("_EmissionColor", emissive ? emissionColor : Color.black);
            if (emissive) mat.EnableKeyword("_EMISSION");

            // Standard _Mode: 0 Opaque, 1 Cutout, 2 Fade, 3 Transparent
            float mode = transparent ? (premultiply ? 3f : 2f) : (alphaClip ? 1f : 0f);
            mat.SetFloat("_Mode", mode);
            mat.SetFloat("_Cutoff", cutoff);
            if (alphaClip) mat.EnableKeyword("_ALPHATEST_ON");
        }

        private static void ApplyDoubleSided(Material mat, SavedProps p)
        {
            // URP _Cull: 0 = Off (double sided)
            if (p.HasFloat("_Cull") && p.Float("_Cull", 2f) < 0.5f && mat.HasProperty("_DoubleSidedEnable"))
            {
                mat.SetFloat("_DoubleSidedEnable", 1f);
            }
        }

        private static void ConvertUrpUnlit(Material mat, SavedProps p, Shader hdUnlit)
        {
            Texture map = p.Tex("_BaseMap", out Vector2 scale, out Vector2 offset);
            Color color = p.Color("_BaseColor", Color.white);
            bool transparent = p.Float("_Surface", 0f) >= 0.5f;
            bool alphaClip = p.Float("_AlphaClip", 0f) >= 0.5f;

            SwitchShader(mat, hdUnlit);
            mat.SetTexture("_UnlitColorMap", map);
            mat.SetTextureScale("_UnlitColorMap", scale);
            mat.SetTextureOffset("_UnlitColorMap", offset);
            mat.SetColor("_UnlitColor", color);
            mat.SetFloat("_SurfaceType", transparent ? 1f : 0f);
            mat.SetFloat("_AlphaCutoffEnable", alphaClip ? 1f : 0f);
        }

        private static void SwitchShader(Material mat, Shader shader)
        {
            mat.shader = shader;
            mat.shaderKeywords = new string[0];
            mat.renderQueue = -1;
        }

        private static bool IsSkipped(string path)
        {
            foreach (string folder in SkipFolders)
            {
                if (path.StartsWith(folder)) return true;
            }
            return false;
        }

        // ---------------------------------------------------------------- HDRP access without compile-time references

        private static List<MaterialUpgrader> GetHdrpUpgraders()
        {
            Type t = Type.GetType("UnityEditor.Rendering.HighDefinition.UpgradeStandardShaderMaterials, Unity.RenderPipelines.HighDefinition.Editor");
            MethodInfo m = t?.GetMethod("GetHDUpgraders", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            return m?.Invoke(null, null) as List<MaterialUpgrader>;
        }

        private static MethodInfo _validate;

        /// <summary>Runs HDRP's material validation (keywords, passes, render queue), same as the HDRP material Inspector.</summary>
        public static void ValidateHdrpMaterial(Material mat)
        {
            if (_validate == null)
            {
                Type t = Type.GetType("UnityEngine.Rendering.HighDefinition.HDMaterial, Unity.RenderPipelines.HighDefinition.Runtime");
                _validate = t?.GetMethod("ValidateMaterial", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(Material) }, null);
            }
            _validate?.Invoke(null, new object[] { mat });
        }
    }

    /// <summary>
    /// Light setup for the active pipeline. URP uses relative intensities; HDRP uses physical units
    /// (sun ~100 000 lux, point lights in lumens) together with exposure from the scene's Volume.
    /// </summary>
    public static class PipelineLighting
    {
        public const string HdrpVolumeProfilePath = "Assets/Settings/HDRP/ShootingRange_HDRP_Profile.asset";
        public const string UrpVolumeProfilePath = "Assets/Settings/SampleSceneProfile.asset";

        public static void Configure(Light light, float urpIntensity, float hdrpIntensity, LightUnit hdrpUnit)
        {
            if (!RenderPipelineShaders.IsHdrp)
            {
                light.intensity = urpIntensity;
                return;
            }

            Type data = Type.GetType("UnityEngine.Rendering.HighDefinition.HDAdditionalLightData, Unity.RenderPipelines.HighDefinition.Runtime");
            if (data != null && light.GetComponent(data) == null)
            {
                light.gameObject.AddComponent(data);
            }
            light.lightUnit = hdrpUnit;
            light.intensity = hdrpIntensity;
        }

        /// <summary>
        /// Adds one global Volume per pipeline (URP post-processing, HDRP sky + exposure). Volume components only
        /// affect their own pipeline, so both can live in the scene and it renders correctly in either configuration.
        /// </summary>
        public static void EnsureVolumes(Scene scene)
        {
            EnsureVolume(scene, "Global Volume", UrpVolumeProfilePath);
            EnsureVolume(scene, "Global Volume (HDRP)", HdrpVolumeProfilePath);
        }

        private static void EnsureVolume(Scene scene, string name, string profilePath)
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
            if (profile == null) return;

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == name && root.TryGetComponent(out Volume existing))
                {
                    existing.sharedProfile = profile;
                    return;
                }
            }

            var go = new GameObject(name);
            SceneManager.MoveGameObjectToScene(go, scene);
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;
        }

        /// <summary>Sets the sun and muzzle-flash lights to the values for the active pipeline.</summary>
        public static int ApplyToLights(IEnumerable<Light> lights)
        {
            int n = 0;
            foreach (Light l in lights)
            {
                if (l.type == LightType.Directional && l.name == "Directional Light")
                {
                    Configure(l, 1.85f, 100000f, LightUnit.Lux);
                    n++;
                }
                else if (l.name == "MuzzleFlashLight")
                {
                    Configure(l, 3.2f, 6000f, LightUnit.Lumen);
                    n++;
                }
                else
                {
                    continue;
                }
                EditorUtility.SetDirty(l);
            }
            return n;
        }

        /// <summary>
        /// Re-applies pipeline lighting to the prototype scene and the player rig prefab. Opens the scene additively
        /// (and closes it again) if it isn't loaded, so whatever scene the user has open is left alone.
        /// </summary>
        public static void ApplyToPrototypeContent(string scenePath, string rigPrefabPath, List<string> log)
        {
            Scene scene = SceneManager.GetSceneByPath(scenePath);
            bool openedHere = false;
            if (!scene.isLoaded)
            {
                if (!System.IO.File.Exists(scenePath)) return;
                scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
                openedHere = true;
            }

            var lights = new List<Light>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                lights.AddRange(root.GetComponentsInChildren<Light>(true));
            }
            int n = ApplyToLights(lights);
            EnsureVolumes(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            log.Add($"[PipelineLighting] {scenePath}: updated {n} light(s), volumes for URP + HDRP");
            if (openedHere)
            {
                EditorSceneManager.CloseScene(scene, true);
            }

            if (System.IO.File.Exists(rigPrefabPath))
            {
                GameObject rig = PrefabUtility.LoadPrefabContents(rigPrefabPath);
                try
                {
                    int m = ApplyToLights(rig.GetComponentsInChildren<Light>(true));
                    PrefabUtility.SaveAsPrefabAsset(rig, rigPrefabPath);
                    log.Add($"[PipelineLighting] {rigPrefabPath}: updated {m} light(s)");
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(rig);
                }
            }
        }
    }

    /// <summary>
    /// Creates/updates simple Lit materials for the active pipeline (used by the setup tools).
    /// </summary>
    public static class PipelineMaterialUtility
    {
        public static Material CreateOrUpdateLit(string path, Color color, float metallic, float smoothness,
                                                 Texture2D albedo = null, Texture2D normal = null, bool overwriteExisting = true)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null && !overwriteExisting) return mat;

            Shader lit = RenderPipelineShaders.LitShader;
            bool hdrp = RenderPipelineShaders.IsHdrp;
            if (mat == null)
            {
                mat = new Material(lit);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != lit)
            {
                mat.shader = lit;
            }

            mat.SetColor("_BaseColor", color);
            if (albedo != null) mat.SetTexture(hdrp ? "_BaseColorMap" : "_BaseMap", albedo);
            if (normal != null)
            {
                mat.SetTexture(hdrp ? "_NormalMap" : "_BumpMap", normal);
                mat.SetFloat(hdrp ? "_NormalScale" : "_BumpScale", 1f);
            }
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);

            if (hdrp)
            {
                HdrpMaterialConverterTool.ValidateHdrpMaterial(mat);
            }
            else if (lit.name == RenderPipelineShaders.UrpLit)
            {
                BaseShaderGUI.SetMaterialKeywords(mat, LitGUI.SetMaterialKeywords);
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
