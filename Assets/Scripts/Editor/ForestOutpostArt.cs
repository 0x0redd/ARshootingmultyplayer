using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using VRFps.Core;

namespace VRFps.Editor
{
    /// <summary>
    /// Dresses the Forest Outpost with the Blender meshes in Assets/Art/ForestOutpost/Models
    /// (source: ArtSource/build_outpost_meshes.py, CC0 textures from Poly Haven).
    /// The builder's box primitives stay as the gameplay colliders; only their renderers are turned off, and the
    /// matching mesh is added under each root at identity (the meshes are authored in the roots' local space).
    /// </summary>
    public static class ForestOutpostArt
    {
        private const string ModelFolder = "Assets/Art/ForestOutpost/Models";
        private const string TextureFolder = "Assets/Art/ForestOutpost/Textures";
        private const string MaterialFolder = "Assets/Materials/ForestOutpost";
        private const string VisualName = "Visual";

        // FBX material slot name -> (texture set, tint, metallic remap max, smoothness scale)
        private static readonly (string slot, string tex, Color tint, float metalMax, float smoothMax)[] MaterialSpecs =
        {
            ("OP_Concrete", "concrete_wall_008", new Color(0.8f, 0.83f, 0.88f), 0f, 0.9f),
            ("OP_Wood", "weathered_planks", Color.white, 0f, 0.85f),
            ("OP_Hessian", "hessian_230", new Color(0.8f, 0.77f, 0.7f), 0f, 0.6f),
            ("OP_Metal", "corrugated_iron_02", new Color(0.8f, 0.8f, 0.8f), 1f, 1f),
        };

        public static bool ArtAvailable => AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelFolder}/SM_Bunker.fbx") != null;

        [MenuItem("Tools/VR FPS Setup/7b. Apply Outpost Art (open scene)", priority = 8)]
        public static void ApplyToOpenSceneMenu()
        {
            GameObject outpost = GameObject.Find("Outpost");
            if (outpost == null)
            {
                EditorUtility.DisplayDialog("Outpost Art", "No 'Outpost' root in the open scene. Open ForestOutpost.unity first.", "OK");
                return;
            }
            string summary = DressOutpost(outpost.transform);
            EditorSceneManager.MarkSceneDirty(outpost.scene);
            Debug.Log(summary);
        }

        /// <summary>Sets up import settings and materials, then dresses every structure under the Outpost root. Returns a summary.</summary>
        public static string DressOutpost(Transform outpost)
        {
            if (!ArtAvailable) return "[ForestOutpostArt] Models not found; the outpost keeps its placeholder boxes.";

            Dictionary<string, Material> mats = EnsureMaterials();
            EnsureModelImports(mats);

            int dressed = 0;
            dressed += Dress(outpost.Find("Bunker"), "SM_Bunker") ? 1 : 0;
            dressed += Dress(outpost.Find("Watchtower"), "SM_Watchtower") ? 1 : 0;
            foreach (string side in new[] { "N", "S" }) dressed += Dress(outpost.Find($"PerimeterWall_{side}"), "SM_PerimeterWall_High") ? 1 : 0;
            foreach (string side in new[] { "E", "W" }) dressed += Dress(outpost.Find($"PerimeterWall_{side}"), "SM_PerimeterWall_Low") ? 1 : 0;
            foreach (string side in new[] { "N", "S", "E", "W" }) dressed += Dress(outpost.Find($"SandbagLine_{side}"), "SM_SandbagLine") ? 1 : 0;

            int crates = 0;
            Transform crateRoot = outpost.Find("SupplyCrates");
            Mesh crateMesh = LoadMesh("SM_Crate");
            if (crateRoot != null && crateMesh != null)
            {
                foreach (Transform crate in crateRoot)
                {
                    var mf = crate.GetComponent<MeshFilter>();
                    var mr = crate.GetComponent<MeshRenderer>();
                    if (mf == null || mr == null) continue;
                    mf.sharedMesh = crateMesh;          // unit crate; the box keeps its 1.1 scale and BoxCollider
                    mr.sharedMaterial = mats["OP_Wood"];
                    crates++;
                }
            }
            return $"[ForestOutpostArt] Dressed {dressed} structures and {crates} crates.";
        }

        private static bool Dress(Transform root, string model)
        {
            if (root == null) return false;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelFolder}/{model}.fbx");
            if (prefab == null) return false;

            Transform old = root.Find(VisualName);
            if (old != null) Object.DestroyImmediate(old.gameObject);

            // Hide the placeholder boxes (colliders stay for movement, cover and hit detection)
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true)) r.enabled = false;

            var visual = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            visual.name = VisualName;
            visual.transform.SetParent(root, false);
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;
            visual.transform.localScale = Vector3.one;
            foreach (Transform t in visual.GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.isStatic = true;
                foreach (var c in t.GetComponents<Collider>()) Object.DestroyImmediate(c);
            }
            return true;
        }

        private static Mesh LoadMesh(string model)
        {
            foreach (Object o in AssetDatabase.LoadAllAssetsAtPath($"{ModelFolder}/{model}.fbx"))
                if (o is Mesh m) return m;
            return null;
        }

        // ------------------------------------------------------------------ materials & imports

        private static Dictionary<string, Material> EnsureMaterials()
        {
            var result = new Dictionary<string, Material>();
            foreach (var spec in MaterialSpecs)
            {
                Texture2D albedo = Texture($"T_{spec.tex}_BaseColor.jpg", TextureImporterType.Default, true);
                Texture2D normal = Texture($"T_{spec.tex}_Normal.jpg", TextureImporterType.NormalMap, false);
                Texture2D mask = Texture($"T_{spec.tex}_MaskMap.png", TextureImporterType.Default, false);

                Material mat = PipelineMaterialUtility.CreateOrUpdateLit($"{MaterialFolder}/Mat_{spec.slot}.mat", spec.tint,
                    spec.metalMax > 0f ? 0.6f : 0f, 0.3f, albedo, normal);
                if (RenderPipelineShaders.IsHdrp && mask != null)
                {
                    mat.SetTexture("_MaskMap", mask);
                    if (mat.HasProperty("_MetallicRemapMin")) mat.SetFloat("_MetallicRemapMin", 0f);
                    if (mat.HasProperty("_MetallicRemapMax")) mat.SetFloat("_MetallicRemapMax", spec.metalMax);
                    if (mat.HasProperty("_SmoothnessRemapMin")) mat.SetFloat("_SmoothnessRemapMin", 0f);
                    if (mat.HasProperty("_SmoothnessRemapMax")) mat.SetFloat("_SmoothnessRemapMax", spec.smoothMax);
                    if (mat.HasProperty("_AORemapMin")) mat.SetFloat("_AORemapMin", 0f);
                    if (mat.HasProperty("_AORemapMax")) mat.SetFloat("_AORemapMax", 1f);
                    HdrpMaterialConverterTool.ValidateHdrpMaterial(mat);
                }
                EditorUtility.SetDirty(mat);
                result[spec.slot] = mat;
            }
            AssetDatabase.SaveAssets();
            return result;
        }

        private static Texture2D Texture(string file, TextureImporterType type, bool srgb)
        {
            string path = $"{TextureFolder}/{file}";
            if (AssetImporter.GetAtPath(path) is TextureImporter ti)
            {
                bool changed = ti.textureType != type || ti.sRGBTexture != srgb || ti.maxTextureSize != 2048;
                if (changed)
                {
                    ti.textureType = type;
                    ti.sRGBTexture = srgb;
                    ti.maxTextureSize = 2048;
                    ti.mipmapEnabled = true;
                    ti.anisoLevel = 4;
                    ti.SaveAndReimport();
                }
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static void EnsureModelImports(Dictionary<string, Material> mats)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { ModelFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!(AssetImporter.GetAtPath(path) is ModelImporter mi)) continue;
                bool changed = false;
                if (mi.materialImportMode != ModelImporterMaterialImportMode.ImportViaMaterialDescription) { mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription; changed = true; }
                if (mi.addCollider) { mi.addCollider = false; changed = true; }
                if (mi.importAnimation) { mi.importAnimation = false; changed = true; }
                if (mi.animationType != ModelImporterAnimationType.None) { mi.animationType = ModelImporterAnimationType.None; changed = true; }
                if (mi.importCameras || mi.importLights) { mi.importCameras = false; mi.importLights = false; changed = true; }
                if (mi.importNormals != ModelImporterNormals.Import) { mi.importNormals = ModelImporterNormals.Import; changed = true; }
                if (!mi.generateSecondaryUV) { mi.generateSecondaryUV = true; changed = true; }

                var existing = mi.GetExternalObjectMap();
                foreach (var kv in mats)
                {
                    var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key);
                    if (!existing.TryGetValue(id, out Object current) || current != kv.Value)
                    {
                        mi.AddRemap(id, kv.Value);
                        changed = true;
                    }
                }
                if (changed) mi.SaveAndReimport();
            }
        }
    }
}
