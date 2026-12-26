using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Rendering.Universal.ShaderGUI;
using UnityEngine;
using UnityEngine.Rendering;
using VRFps.Core;

namespace VRFps.Editor
{
    /// <summary>
    /// Converts third-party Asset Store materials to URP (the Quest / VR configuration):
    ///   - Built-in "Standard" / "Standard (Specular setup)"  -> URP Lit
    ///   - HDRP "Lit" (mask-map workflow)                       -> URP Lit (mask map reused as metallic/smoothness + occlusion)
    ///   - Built-in / HDRP "Autodesk Interactive"              -> URP Autodesk Interactive (identical property names)
    ///   - HDRP "Unlit"                                         -> URP Unlit
    /// The reverse direction (URP -> HDRP, the PC configuration) lives in <see cref="HdrpMaterialConverterTool"/>;
    /// menu item 5 picks the direction from the active render pipeline.
    /// Texture and value data is read from the material's serialized properties, so this also repairs
    /// materials whose shader is already missing (e.g. after the HDRP package was removed). Safe to re-run.
    /// </summary>
    public static class UrpMaterialConverterTool
    {
        private const string UrpLitName = "Universal Render Pipeline/Lit";
        private const string UrpAutodeskName = "Universal Render Pipeline/Autodesk Interactive/AutodeskInteractive";
        private const string UrpAutodeskMaskedName = "Universal Render Pipeline/Autodesk Interactive/AutodeskInteractiveMasked";
        private const string UrpAutodeskTransparentName = "Universal Render Pipeline/Autodesk Interactive/AutodeskInteractiveTransparent";

        // Project-owned folders that are already URP and never need conversion
        private static readonly string[] SkipFolders =
        {
            "Assets/Scripts/", "Assets/Settings/", "Assets/XR/", "Assets/XRI/", "Assets/TutorialInfo/"
        };

        private enum SourceKind { None, Standard, StandardSpecular, HdrpLit, Autodesk, HdrpUnlit }

        [MenuItem("Tools/VR FPS Setup/5. Convert Materials to Active Pipeline (URP or HDRP)", priority = 5)]
        public static void ConvertAllMenu()
        {
            if (RenderPipelineShaders.IsHdrp)
            {
                HdrpMaterialConverterTool.ConvertAllMenu();
                return;
            }

            int converted = ConvertAllMaterials(out List<string> log);
            foreach (string line in log)
            {
                Debug.Log(line);
            }
            HdrpMaterialConverterTool.ApplyPipelineLightingToPrototype();
            Debug.Log($"[UrpMaterialConverter] Converted {converted} material(s) to URP.");
        }

        public static int ConvertAllMaterials(out List<string> log)
        {
            log = new List<string>();
            Shader urpLit = Shader.Find(UrpLitName);
            Shader urpAutodesk = Shader.Find(UrpAutodeskName);
            if (urpLit == null || urpAutodesk == null)
            {
                Debug.LogError("[UrpMaterialConverter] URP shaders not found. Is the Universal Render Pipeline package installed?");
                return 0;
            }

            var normalMapPaths = new HashSet<string>();
            var linearTexturePaths = new HashSet<string>();
            int converted = 0;

            try
            {
                AssetDatabase.StartAssetEditing();
                foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets" }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (!path.EndsWith(".mat") || IsSkipped(path))
                    {
                        continue;
                    }

                    Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (mat == null)
                    {
                        continue;
                    }

                    SourceKind kind = Classify(mat);
                    if (kind == SourceKind.None)
                    {
                        // Already URP: still repair Autodesk materials converted by an earlier version of this tool
                        if (mat.shader != null && mat.shader.name.StartsWith("Universal Render Pipeline/Autodesk Interactive") &&
                            RepairAutodeskEmission(mat))
                        {
                            EditorUtility.SetDirty(mat);
                            converted++;
                            log.Add($"[UrpMaterialConverter] {path}: cleared unused white emission");
                        }
                        continue;
                    }

                    string fromShader = mat.shader != null ? mat.shader.name : "<missing>";
                    var saved = new SavedProps(mat);

                    switch (kind)
                    {
                        case SourceKind.Standard:
                        case SourceKind.StandardSpecular:
                            ConvertStandard(mat, saved, urpLit, kind == SourceKind.StandardSpecular, normalMapPaths);
                            break;
                        case SourceKind.HdrpLit:
                            ConvertHdrpLit(mat, saved, urpLit, normalMapPaths, linearTexturePaths);
                            break;
                        case SourceKind.Autodesk:
                            ConvertAutodesk(mat, saved, fromShader, urpAutodesk, normalMapPaths);
                            break;
                        case SourceKind.HdrpUnlit:
                            ConvertHdrpUnlit(mat, saved);
                            break;
                    }

                    EditorUtility.SetDirty(mat);
                    converted++;
                    log.Add($"[UrpMaterialConverter] {path}: {fromShader} -> {mat.shader.name}");
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }

            FixTextureImporters(normalMapPaths, linearTexturePaths, log);
            AssetDatabase.SaveAssets();
            return converted;
        }

        private static bool IsSkipped(string path)
        {
            foreach (string folder in SkipFolders)
            {
                if (path.StartsWith(folder))
                {
                    return true;
                }
            }
            return false;
        }

        private static SourceKind Classify(Material mat)
        {
            string name = mat.shader != null ? mat.shader.name : string.Empty;

            if (name == "Standard") return SourceKind.Standard;
            if (name == "Standard (Specular setup)") return SourceKind.StandardSpecular;
            if (name == "HDRP/Lit" || name == "HDRP/LitTessellation") return SourceKind.HdrpLit;
            if (name == "Autodesk Interactive" || name.StartsWith("HDRP/Autodesk Interactive")) return SourceKind.Autodesk;
            if (name == "HDRP/Unlit") return SourceKind.HdrpUnlit;

            // Shader missing (e.g. HDRP removed): infer the original workflow from the saved properties
            if (mat.shader == null || name == "Hidden/InternalErrorShader")
            {
                var saved = new SavedProps(mat);
                if (saved.HasTexEnv("_BaseColorMap") || saved.HasTexEnv("_MaskMap")) return SourceKind.HdrpLit;
                if (saved.HasFloat("_UseColorMap")) return SourceKind.Autodesk;
                if (saved.HasTexEnv("_MainTex")) return SourceKind.Standard;
            }

            return SourceKind.None;
        }

        // ---------------------------------------------------------------- Built-in Standard -> URP Lit

        private static void ConvertStandard(Material mat, SavedProps p, Shader urpLit, bool specularSetup, HashSet<string> normalMaps)
        {
            Texture mainTex = p.Tex("_MainTex", out Vector2 scale, out Vector2 offset);
            Color color = p.Color("_Color", Color.white);
            Texture bump = p.Tex("_BumpMap");
            float bumpScale = p.Float("_BumpScale", 1f);
            Texture metalGloss = p.Tex("_MetallicGlossMap");
            Texture specGloss = p.Tex("_SpecGlossMap");
            Color specColor = p.Color("_SpecColor", new Color(0.2f, 0.2f, 0.2f, 1f));
            float metallic = p.Float("_Metallic", 0f);
            float glossiness = p.Float("_Glossiness", 0.5f);
            float glossMapScale = p.Float("_GlossMapScale", 1f);
            float smoothChannel = p.Float("_SmoothnessTextureChannel", 0f);
            Texture occlusion = p.Tex("_OcclusionMap");
            float occlusionStrength = p.Float("_OcclusionStrength", 1f);
            Texture emissionMap = p.Tex("_EmissionMap");
            Color emissionColor = p.Color("_EmissionColor", Color.black);
            float mode = p.Float("_Mode", 0f);
            float cutoff = p.Float("_Cutoff", 0.5f);

            SwitchShader(mat, urpLit);

            mat.SetTexture("_BaseMap", mainTex);
            mat.SetTextureScale("_BaseMap", scale);
            mat.SetTextureOffset("_BaseMap", offset);
            mat.SetColor("_BaseColor", color);

            mat.SetTexture("_BumpMap", bump);
            mat.SetFloat("_BumpScale", bumpScale);
            TrackTexture(bump, normalMaps);

            Texture glossSource = specularSetup ? specGloss : metalGloss;
            mat.SetFloat("_WorkflowMode", specularSetup ? 0f : 1f);
            if (specularSetup)
            {
                mat.SetTexture("_SpecGlossMap", specGloss);
                mat.SetColor("_SpecColor", specColor);
            }
            else
            {
                mat.SetTexture("_MetallicGlossMap", metalGloss);
                mat.SetFloat("_Metallic", metallic);
            }

            // Standard uses _GlossMapScale when a gloss texture is present, _Glossiness otherwise
            mat.SetFloat("_Smoothness", glossSource != null ? glossMapScale : glossiness);
            mat.SetFloat("_SmoothnessTextureChannel", smoothChannel);

            mat.SetTexture("_OcclusionMap", occlusion);
            mat.SetFloat("_OcclusionStrength", occlusionStrength);

            bool emissive = emissionMap != null || emissionColor.maxColorComponent > 0.01f;
            mat.SetTexture("_EmissionMap", emissionMap);
            mat.SetColor("_EmissionColor", emissive ? emissionColor : Color.black);
            mat.globalIlluminationFlags = emissive ? MaterialGlobalIlluminationFlags.BakedEmissive : MaterialGlobalIlluminationFlags.EmissiveIsBlack;

            // _Mode: 0 Opaque, 1 Cutout, 2 Fade, 3 Transparent
            mat.SetFloat("_Surface", mode >= 2f ? 1f : 0f);
            mat.SetFloat("_Blend", mode >= 3f ? 1f : 0f); // 0 Alpha, 1 Premultiply
            mat.SetFloat("_AlphaClip", Mathf.Approximately(mode, 1f) ? 1f : 0f);
            mat.SetFloat("_Cutoff", cutoff);

            ApplyUrpLitKeywords(mat);
        }

        // ---------------------------------------------------------------- HDRP Lit -> URP Lit

        private static void ConvertHdrpLit(Material mat, SavedProps p, Shader urpLit, HashSet<string> normalMaps, HashSet<string> linearTextures)
        {
            Texture baseMap = p.Tex("_BaseColorMap", out Vector2 scale, out Vector2 offset);
            Color baseColor = p.Color("_BaseColor", Color.white);
            Texture normal = p.Tex("_NormalMap");
            float normalScale = p.Float("_NormalScale", 1f);
            Texture mask = p.Tex("_MaskMap");
            float metallic = p.Float("_Metallic", 0f);
            float smoothness = p.Float("_Smoothness", 0.5f);
            float smoothRemapMax = p.Float("_SmoothnessRemapMax", 1f);
            float aoRemapMin = p.Float("_AORemapMin", 0f);
            Texture emissive = p.Tex("_EmissiveColorMap");
            Color emissiveColor = p.Color("_EmissiveColorLDR", p.Color("_EmissiveColor", Color.black));
            float alphaCutoffEnable = p.Float("_AlphaCutoffEnable", 0f);
            float alphaCutoff = p.Float("_AlphaCutoff", 0.5f);
            float surfaceType = p.Float("_SurfaceType", 0f);
            float doubleSided = p.Float("_DoubleSidedEnable", 0f);

            SwitchShader(mat, urpLit);

            mat.SetTexture("_BaseMap", baseMap);
            mat.SetTextureScale("_BaseMap", scale);
            mat.SetTextureOffset("_BaseMap", offset);
            mat.SetColor("_BaseColor", baseColor);

            mat.SetTexture("_BumpMap", normal);
            mat.SetFloat("_BumpScale", normalScale);
            TrackTexture(normal, normalMaps);

            // HDRP mask map: R = metallic, G = AO, B = detail mask, A = smoothness.
            // URP metallic map reads R (metallic) + A (smoothness); URP occlusion reads G.
            mat.SetFloat("_WorkflowMode", 1f);
            mat.SetTexture("_MetallicGlossMap", mask);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", mask != null ? smoothRemapMax : smoothness);
            mat.SetFloat("_SmoothnessTextureChannel", 0f);
            mat.SetTexture("_OcclusionMap", mask);
            mat.SetFloat("_OcclusionStrength", mask != null ? 1f - aoRemapMin : 1f);
            TrackTexture(mask, linearTextures);

            bool isEmissive = emissive != null || emissiveColor.maxColorComponent > 0.01f;
            mat.SetTexture("_EmissionMap", emissive);
            mat.SetColor("_EmissionColor", isEmissive ? emissiveColor : Color.black);

            mat.SetFloat("_Surface", surfaceType >= 1f ? 1f : 0f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_AlphaClip", alphaCutoffEnable);
            mat.SetFloat("_Cutoff", alphaCutoff);
            mat.SetFloat("_Cull", doubleSided >= 1f ? (float)CullMode.Off : (float)CullMode.Back);

            ApplyUrpLitKeywords(mat);
        }

        // ---------------------------------------------------------------- HDRP Unlit -> URP Unlit

        private static void ConvertHdrpUnlit(Material mat, SavedProps p)
        {
            Texture map = p.Tex("_UnlitColorMap", out Vector2 scale, out Vector2 offset);
            Color color = p.Color("_UnlitColor", Color.white);
            float surfaceType = p.Float("_SurfaceType", 0f);
            float alphaCutoffEnable = p.Float("_AlphaCutoffEnable", 0f);

            Shader urpUnlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (urpUnlit == null) return;

            SwitchShader(mat, urpUnlit);
            mat.SetTexture("_BaseMap", map);
            mat.SetTextureScale("_BaseMap", scale);
            mat.SetTextureOffset("_BaseMap", offset);
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Surface", surfaceType >= 1f ? 1f : 0f);
            mat.SetFloat("_AlphaClip", alphaCutoffEnable);
            BaseShaderGUI.SetMaterialKeywords(mat);
        }

        // ---------------------------------------------------------------- Autodesk Interactive -> URP Autodesk Interactive

        private static void ConvertAutodesk(Material mat, SavedProps p, string fromShader, Shader urpAutodesk, HashSet<string> normalMaps)
        {
            Shader target = urpAutodesk;
            if (fromShader.Contains("Masked"))
            {
                target = Shader.Find(UrpAutodeskMaskedName) ?? urpAutodesk;
            }
            else if (fromShader.Contains("Transparent"))
            {
                target = Shader.Find(UrpAutodeskTransparentName) ?? urpAutodesk;
            }

            // Built-in Autodesk uses the same property names as the URP graph, but the built-in version
            // relies on texture presence rather than _Use*Map toggles, so derive the toggles explicitly.
            Texture colorMap = p.Tex("_MainTex");
            Texture bump = p.Tex("_BumpMap");
            Texture metalMap = p.Tex("_MetallicGlossMap");
            Texture roughMap = p.Tex("_SpecGlossMap");
            Texture emissionMap = p.Tex("_EmissionMap");
            Texture aoMap = p.Tex("_OcclusionMap");

            SwitchShader(mat, target);

            SetIfHas(mat, "_UseColorMap", colorMap != null ? 1f : 0f);
            SetIfHas(mat, "_UseNormalMap", bump != null ? 1f : 0f);
            SetIfHas(mat, "_UseMetallicMap", metalMap != null ? 1f : 0f);
            SetIfHas(mat, "_UseRoughnessMap", roughMap != null ? 1f : 0f);
            SetIfHas(mat, "_UseEmissiveMap", emissionMap != null ? 1f : 0f);
            SetIfHas(mat, "_UseAoMap", aoMap != null ? 1f : 0f);
            TrackTexture(bump, normalMaps);
            RepairAutodeskEmission(mat);
        }

        /// <summary>
        /// The URP Autodesk Interactive graph emits <c>_EmissionColor</c> as a constant when no emissive map is used.
        /// Built-in Autodesk materials often carry an unused white emission colour, which would make the whole mesh
        /// glow flat white in URP, so clear it unless an emissive map is actually assigned.
        /// </summary>
        private static bool RepairAutodeskEmission(Material mat)
        {
            if (!mat.HasProperty("_UseEmissiveMap") || !mat.HasProperty("_EmissionColor")) return false;
            bool usesMap = mat.GetFloat("_UseEmissiveMap") > 0.5f && mat.GetTexture("_EmissionMap") != null;
            if (usesMap || mat.GetColor("_EmissionColor").maxColorComponent <= 0.001f) return false;

            mat.SetColor("_EmissionColor", Color.black);
            return true;
        }

        // ---------------------------------------------------------------- helpers

        private static void SwitchShader(Material mat, Shader shader)
        {
            mat.shader = shader;
            mat.shaderKeywords = new string[0];
            mat.renderQueue = -1;
        }

        private static void ApplyUrpLitKeywords(Material mat)
        {
            // Same calls URP's Lit ShaderGUI performs when a material is validated in the Inspector
            BaseShaderGUI.SetMaterialKeywords(mat, LitGUI.SetMaterialKeywords);
        }

        private static void SetIfHas(Material mat, string prop, float value)
        {
            if (mat.HasProperty(prop))
            {
                mat.SetFloat(prop, value);
            }
        }

        private static void TrackTexture(Texture tex, HashSet<string> set)
        {
            if (tex == null) return;
            string path = AssetDatabase.GetAssetPath(tex);
            if (!string.IsNullOrEmpty(path)) set.Add(path);
        }

        private static void FixTextureImporters(HashSet<string> normalMaps, HashSet<string> linearTextures, List<string> log)
        {
            var toReimport = new List<TextureImporter>();
            foreach (string path in normalMaps)
            {
                if (AssetImporter.GetAtPath(path) is TextureImporter ti && ti.textureType != TextureImporterType.NormalMap)
                {
                    ti.textureType = TextureImporterType.NormalMap;
                    toReimport.Add(ti);
                    log.Add($"[UrpMaterialConverter] Marked as normal map: {path}");
                }
            }

            foreach (string path in linearTextures)
            {
                if (AssetImporter.GetAtPath(path) is TextureImporter ti && ti.sRGBTexture)
                {
                    ti.sRGBTexture = false;
                    if (!toReimport.Contains(ti)) toReimport.Add(ti);
                    log.Add($"[UrpMaterialConverter] Marked mask map as linear: {path}");
                }
            }

            if (toReimport.Count == 0) return;

            try
            {
                AssetDatabase.StartAssetEditing();
                foreach (TextureImporter ti in toReimport)
                {
                    ti.SaveAndReimport();
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
        }

        /// <summary>
        /// Reads textures/floats/colors straight from the serialized material data, so values survive
        /// even when the current shader does not declare the property (or is missing entirely).
        /// </summary>
        internal sealed class SavedProps
        {
            private readonly Dictionary<string, SerializedProperty> _tex = new Dictionary<string, SerializedProperty>();
            private readonly Dictionary<string, float> _floats = new Dictionary<string, float>();
            private readonly Dictionary<string, Color> _colors = new Dictionary<string, Color>();

            public SavedProps(Material mat)
            {
                var so = new SerializedObject(mat);
                SerializedProperty saved = so.FindProperty("m_SavedProperties");
                if (saved == null) return;

                SerializedProperty texEnvs = saved.FindPropertyRelative("m_TexEnvs");
                for (int i = 0; texEnvs != null && i < texEnvs.arraySize; i++)
                {
                    SerializedProperty pair = texEnvs.GetArrayElementAtIndex(i);
                    _tex[pair.FindPropertyRelative("first").stringValue] = pair.FindPropertyRelative("second");
                }

                SerializedProperty floats = saved.FindPropertyRelative("m_Floats");
                for (int i = 0; floats != null && i < floats.arraySize; i++)
                {
                    SerializedProperty pair = floats.GetArrayElementAtIndex(i);
                    _floats[pair.FindPropertyRelative("first").stringValue] = pair.FindPropertyRelative("second").floatValue;
                }

                SerializedProperty colors = saved.FindPropertyRelative("m_Colors");
                for (int i = 0; colors != null && i < colors.arraySize; i++)
                {
                    SerializedProperty pair = colors.GetArrayElementAtIndex(i);
                    _colors[pair.FindPropertyRelative("first").stringValue] = pair.FindPropertyRelative("second").colorValue;
                }
            }

            public bool HasTexEnv(string name) => _tex.TryGetValue(name, out SerializedProperty p) &&
                                                 p.FindPropertyRelative("m_Texture").objectReferenceValue != null;

            public bool HasFloat(string name) => _floats.ContainsKey(name);

            public Texture Tex(string name) => Tex(name, out _, out _);

            public Texture Tex(string name, out Vector2 scale, out Vector2 offset)
            {
                scale = Vector2.one;
                offset = Vector2.zero;
                if (!_tex.TryGetValue(name, out SerializedProperty p)) return null;
                scale = p.FindPropertyRelative("m_Scale").vector2Value;
                offset = p.FindPropertyRelative("m_Offset").vector2Value;
                return p.FindPropertyRelative("m_Texture").objectReferenceValue as Texture;
            }

            public float Float(string name, float fallback) => _floats.TryGetValue(name, out float v) ? v : fallback;

            public Color Color(string name, Color fallback) => _colors.TryGetValue(name, out Color c) ? c : fallback;
        }
    }
}
