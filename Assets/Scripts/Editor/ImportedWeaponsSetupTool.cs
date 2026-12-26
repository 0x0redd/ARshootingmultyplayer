using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using VRFps.Player;
using VRFps.Weapons;

namespace VRFps.Editor
{
    /// <summary>
    /// Automatically configures URP materials, normal maps, AnimatorControllers, scaling,
    /// muzzle placement, and Dual-Mode PC/VR wiring for the imported Mark 23, KRISS Vector, and M4 FBX weapons.
    /// </summary>
    public static class ImportedWeaponsSetupTool
    {
        private const string WeaponsArtRoot = "Assets/Art/Weapons";
        private const string WeaponDataFolder = "Assets/Data/Weapons";
        private const string PlayerRigPrefabPath = "Assets/Prefabs/DualModePlayerRig.prefab";
        private const string PrototypeScenePath = "Assets/Scenes/ShootingRangePrototype.unity";

        private struct WeaponAssetSpec
        {
            public string Id;
            public string DisplayName;
            public string FolderName;
            public string FbxFileName;
            public float TargetLengthMeters;
            public bool IsAutomatic;
            public float FireRate;
            public float Damage;
            public int MagazineSize;
            public float ReloadDuration;
            public float RecoilBack;
            public float RecoilUp;
            public float SoundPitch;
            public Vector3 DesktopHipPos;
            public Vector3 DesktopAdsPos;
            public Vector3 VrGripPos;
            public Vector3 VrGripEuler;
            /// <summary>
            /// Eye (camera) position the FPS arms were authored for, in FBX space. The arms + gun are placed so this
            /// point sits on the player camera at hip. An FPS camera embedded in the FBX (e.g. M4 FPS_Camera) wins.
            /// </summary>
            public Vector3 AuthoredEye;
            public MaterialMapEntry[] MaterialMaps;
        }

        /// <summary>Reload clips are sped up at most this much to reach the design reload time (keeps them natural).</summary>
        public const float MaxReloadSpeedUp = 1.4f;
        public const string ReloadSpeedParameter = "ReloadSpeed";

        private struct MaterialMapEntry
        {
            public string FbxMaterialName;
            public string MaterialFileName;
            public string AlbedoFileName;
            public string NormalFileName;
            public float Metallic;
            public float Smoothness;
        }

        private static WeaponAssetSpec[] GetSpecs()
        {
            return new[]
            {
                new WeaponAssetSpec
                {
                    Id = "Mark23",
                    DisplayName = "Mark 23",
                    FolderName = "Mark23",
                    FbxFileName = "Mark23.fbx",
                    TargetLengthMeters = 0.28f,
                    IsAutomatic = false,
                    FireRate = 6.0f,
                    Damage = 42f,
                    MagazineSize = 12,
                    ReloadDuration = 1.6f,
                    RecoilBack = 0.045f,
                    RecoilUp = 4.2f,
                    SoundPitch = 1.15f,
                    DesktopHipPos = new Vector3(0.17f, -0.16f, 0.42f),
                    DesktopAdsPos = new Vector3(0.0f, -0.055f, 0.34f),
                    VrGripPos = new Vector3(0.0f, -0.01f, 0.04f),
                    VrGripEuler = new Vector3(6f, 0f, 0f),
                    AuthoredEye = new Vector3(0.02f, 1.58f, -0.40f),
                    MaterialMaps = new[]
                    {
                        new MaterialMapEntry { FbxMaterialName = "Mark23_D", MaterialFileName = "Mat_Mark23.mat", AlbedoFileName = "Mark23_D.png", Metallic = 0.45f, Smoothness = 0.55f },
                        new MaterialMapEntry { FbxMaterialName = "Glove_D", MaterialFileName = "Mat_Mark23_Glove.mat", AlbedoFileName = "Glove_D.png", Metallic = 0.05f, Smoothness = 0.28f },
                        new MaterialMapEntry { FbxMaterialName = "Hand_D", MaterialFileName = "Mat_Mark23_Hand.mat", AlbedoFileName = "Hand_D.png", Metallic = 0.0f, Smoothness = 0.22f }
                    }
                },
                new WeaponAssetSpec
                {
                    Id = "KrissVector",
                    DisplayName = "KRISS Vector",
                    FolderName = "KrissVector",
                    FbxFileName = "Vector.fbx",
                    TargetLengthMeters = 0.48f,
                    IsAutomatic = true,
                    FireRate = 15.0f,
                    Damage = 20f,
                    MagazineSize = 25,
                    ReloadDuration = 1.85f,
                    RecoilBack = 0.032f,
                    RecoilUp = 2.2f,
                    SoundPitch = 1.32f,
                    DesktopHipPos = new Vector3(0.19f, -0.18f, 0.40f),
                    DesktopAdsPos = new Vector3(0.0f, -0.085f, 0.32f),
                    VrGripPos = new Vector3(0.0f, -0.02f, 0.06f),
                    VrGripEuler = new Vector3(6f, 0f, 0f),
                    AuthoredEye = new Vector3(0.05f, 1.47f, -0.22f),
                    MaterialMaps = new[]
                    {
                        new MaterialMapEntry { FbxMaterialName = "Vector_D", MaterialFileName = "Mat_KrissVector.mat", AlbedoFileName = "Vector_D.png", Metallic = 0.35f, Smoothness = 0.48f },
                        new MaterialMapEntry { FbxMaterialName = "Glove_D", MaterialFileName = "Mat_Vector_Glove.mat", AlbedoFileName = "Glove_D.png", Metallic = 0.05f, Smoothness = 0.28f },
                        new MaterialMapEntry { FbxMaterialName = "Hand_D", MaterialFileName = "Mat_Vector_Hand.mat", AlbedoFileName = "Hand_D.png", Metallic = 0.0f, Smoothness = 0.22f }
                    }
                },
                new WeaponAssetSpec
                {
                    Id = "M4",
                    DisplayName = "M4 Carbine",
                    FolderName = "M4",
                    FbxFileName = "M4.fbx",
                    TargetLengthMeters = 0.76f,
                    IsAutomatic = true,
                    FireRate = 10.5f,
                    Damage = 28f,
                    MagazineSize = 30,
                    ReloadDuration = 2.1f,
                    RecoilBack = 0.042f,
                    RecoilUp = 2.8f,
                    SoundPitch = 0.88f,
                    DesktopHipPos = new Vector3(0.20f, -0.19f, 0.42f),
                    DesktopAdsPos = new Vector3(0.0f, -0.095f, 0.34f),
                    VrGripPos = new Vector3(0.0f, -0.02f, 0.08f),
                    VrGripEuler = new Vector3(6f, 0f, 0f),
                    AuthoredEye = new Vector3(-0.011f, 1.539f, -0.101f), // FPS_Camera embedded in M4.fbx
                    MaterialMaps = new[]
                    {
                        new MaterialMapEntry { FbxMaterialName = "M4_D", MaterialFileName = "Mat_M4.mat", AlbedoFileName = "M4_D.png", NormalFileName = "M4_N.png", Metallic = 0.48f, Smoothness = 0.54f },
                        new MaterialMapEntry { FbxMaterialName = "Bullet5_56x45mm_D", MaterialFileName = "Mat_M4_Bullet.mat", AlbedoFileName = "Bullet5.56x45mm_D.png", NormalFileName = "Bullet5.56x45mm_N.png", Metallic = 0.85f, Smoothness = 0.72f },
                        new MaterialMapEntry { FbxMaterialName = "Glove_D", MaterialFileName = "Mat_M4_Glove.mat", AlbedoFileName = "Glove_D.png", NormalFileName = "Glove_N.png", Metallic = 0.05f, Smoothness = 0.30f },
                        new MaterialMapEntry { FbxMaterialName = "Hand_D", MaterialFileName = "Mat_M4_Hand.mat", AlbedoFileName = "Hand_D.jpg", NormalFileName = "Hand_N.png", Metallic = 0.0f, Smoothness = 0.24f }
                    }
                }
            };
        }

        public static bool HasImportedWeaponModels()
        {
            foreach (WeaponAssetSpec spec in GetSpecs())
            {
                string fbxPath = $"{WeaponsArtRoot}/{spec.FolderName}/Models/{spec.FbxFileName}";
                if (File.Exists(Path.GetFullPath(fbxPath)))
                {
                    return true;
                }
            }
            return false;
        }

        [MenuItem("Tools/VR FPS Setup/4. Apply Imported Weapons (Full Loadout)", priority = 4)]
        public static void ApplyImportedWeaponsToProject()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

            if (!HasImportedWeaponModels())
            {
                Debug.LogWarning("[ImportedWeaponsSetup] No weapon FBXs found under Assets/Art/Weapons/.");
                return;
            }

            // Ensure materials, normal maps, and AnimatorControllers are created first
            PrepareAllImportedWeaponAssets();

            // Open Prototype scene if available, otherwise update current scene
            Scene activeScene = SceneManager.GetActiveScene();
            if (activeScene.path != PrototypeScenePath && File.Exists(Path.GetFullPath(PrototypeScenePath)))
            {
                activeScene = EditorSceneManager.OpenScene(PrototypeScenePath, OpenSceneMode.Single);
            }

            DualModePlayerRig rig = Object.FindFirstObjectByType<DualModePlayerRig>();
            if (rig == null)
            {
                Debug.LogWarning("[ImportedWeaponsSetup] No DualModePlayerRig found in scene. Run 'Tools -> VR FPS Setup -> 1. One-Click Full Setup' first.");
                return;
            }

            BuildImportedWeaponsOnRig(rig);

            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);

            // Sync updated PlayerRig back to prefab
            EnsureFolder("Assets/Prefabs");
            PrefabUtility.SaveAsPrefabAssetAndConnect(rig.gameObject, PlayerRigPrefabPath, InteractionMode.AutomatedAction);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            WeaponLoadout builtLoadout = rig.GetComponent<WeaponLoadout>();
            int weaponCount = builtLoadout != null ? builtLoadout.WeaponCount : 0;
            Debug.Log($"[ImportedWeaponsSetup] Wired {weaponCount} weapons (keys 1-9, 0; scroll / Q / X / Y to cycle).");
        }

        /// <summary>
        /// Same loadout rebuild as menu 4, but edits Assets/Prefabs/DualModePlayerRig.prefab directly without opening
        /// or saving any scene. Scene instances of the rig pick the change up through the prefab.
        /// </summary>
        [MenuItem("Tools/VR FPS Setup/4b. Rebuild Weapons on Player Prefab (no scene change)", priority = 5)]
        public static void RebuildWeaponsOnPlayerPrefab()
        {
            if (!HasImportedWeaponModels())
            {
                Debug.LogWarning("[ImportedWeaponsSetup] No weapon FBXs found under Assets/Art/Weapons/.");
                return;
            }

            GameObject contents = PrefabUtility.LoadPrefabContents(PlayerRigPrefabPath);
            try
            {
                DualModePlayerRig rig = contents.GetComponent<DualModePlayerRig>();
                if (rig == null)
                {
                    Debug.LogError("[ImportedWeaponsSetup] DualModePlayerRig component missing on the player prefab.");
                    return;
                }

                List<WeaponController> weapons = BuildImportedWeaponsOnRig(rig);
                PrefabUtility.SaveAsPrefabAsset(contents, PlayerRigPrefabPath);
                AssetDatabase.SaveAssets();
                Debug.Log($"[ImportedWeaponsSetup] Rebuilt {weapons.Count} weapons on {PlayerRigPrefabPath}.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        public static void PrepareAllImportedWeaponAssets()
        {
            EnsureFolder(WeaponDataFolder);

            foreach (WeaponAssetSpec spec in GetSpecs())
            {
                string folder = $"{WeaponsArtRoot}/{spec.FolderName}";
                string fbxPath = $"{folder}/Models/{spec.FbxFileName}";
                if (!File.Exists(Path.GetFullPath(fbxPath)))
                {
                    continue;
                }

                string matFolder = $"{folder}/Materials";
                EnsureFolder(matFolder);

                // 1. Configure textures & create URP Lit materials
                var remappedMaterials = new Dictionary<string, Material>();
                foreach (MaterialMapEntry entry in spec.MaterialMaps)
                {
                    string texFolder = $"{folder}/Textures";
                    Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>($"{texFolder}/{entry.AlbedoFileName}");
                    Texture2D normal = null;

                    if (!string.IsNullOrEmpty(entry.NormalFileName))
                    {
                        string normalPath = $"{texFolder}/{entry.NormalFileName}";
                        ConfigureNormalMapImporter(normalPath);
                        normal = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
                    }

                    Material urpMat = CreateOrUpdateUrpMaterial(
                        $"{matFolder}/{entry.MaterialFileName}",
                        albedo,
                        normal,
                        entry.Metallic,
                        entry.Smoothness);

                    remappedMaterials[entry.FbxMaterialName] = urpMat;
                }

                // 2. Remap FBX materials & set Idle clip to loop
                ModelImporter importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
                if (importer != null)
                {
                    bool dirty = false;

                    if (importer.animationType != ModelImporterAnimationType.Generic)
                    {
                        importer.animationType = ModelImporterAnimationType.Generic;
                        dirty = true;
                    }

                    foreach (var kvp in remappedMaterials)
                    {
                        var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), kvp.Key);
                        importer.AddRemap(id, kvp.Value);
                        dirty = true;
                    }

                    // Ensure Idle loops cleanly
                    ModelImporterClipAnimation[] clips = importer.clipAnimations;
                    if (clips == null || clips.Length == 0)
                    {
                        clips = importer.defaultClipAnimations;
                    }

                    if (clips != null && clips.Length > 0)
                    {
                        for (int i = 0; i < clips.Length; i++)
                        {
                            if (clips[i].name.ToLowerInvariant().Contains("idle"))
                            {
                                clips[i].loopTime = true;
                            }
                        }
                        importer.clipAnimations = clips;
                        dirty = true;
                    }

                    if (dirty)
                    {
                        importer.SaveAndReimport();
                    }
                }

                // 3. Build AnimatorController from FBX animation clips
                CreateOrUpdateAnimatorController(fbxPath, $"{folder}/{spec.Id}_Animator.controller");

                // 4. Create or update WeaponConfig (reload time derived from the Reload clip so they can't drift)
                CreateOrUpdateWeaponConfig(spec, FindReloadClipLength(fbxPath));
            }
        }

        public static List<WeaponController> BuildImportedWeaponsOnRig(DualModePlayerRig rig)
        {
            PrepareAllImportedWeaponAssets();

            Transform mountRoot = rig.WeaponMountRoot;
            if (mountRoot == null)
            {
                Debug.LogError("[ImportedWeaponsSetup] WeaponMountRoot is missing on DualModePlayerRig.");
                return new List<WeaponController>();
            }

            // Clear existing weapon children safely
            for (int i = mountRoot.childCount - 1; i >= 0; i--)
            {
                Object.DestroyImmediate(mountRoot.GetChild(i).gameObject);
            }

            var builtWeapons = new List<WeaponController>();

            foreach (WeaponAssetSpec spec in GetSpecs())
            {
                string folder = $"{WeaponsArtRoot}/{spec.FolderName}";
                string fbxPath = $"{folder}/Models/{spec.FbxFileName}";
                GameObject fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
                if (fbxAsset == null)
                {
                    continue;
                }

                WeaponConfig cfg = AssetDatabase.LoadAssetAtPath<WeaponConfig>($"{WeaponDataFolder}/Weapon_{spec.Id}.asset");
                RuntimeAnimatorController animCtrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>($"{folder}/{spec.Id}_Animator.controller");
                AnimationClip idleClip = FindIdleClip(fbxPath);

                WeaponController wc = CreateImportedWeaponInstance(spec, mountRoot, fbxAsset, cfg, animCtrl, idleClip);
                builtWeapons.Add(wc);
            }

            // Asset Store packs (HK416, AK-74M, MP7, MCX, VSS, AWM, P40...) fill the remaining slots
            ExtraWeaponsSetupTool.AppendExtraWeapons(mountRoot, builtWeapons);

            WeaponLoadout loadout = rig.GetComponent<WeaponLoadout>();
            PlayerInputRouter router = rig.GetComponent<PlayerInputRouter>();
            FPSPlayerMotor motor = rig.GetComponent<FPSPlayerMotor>();
            if (loadout != null)
            {
                loadout.Configure(rig, router, motor, builtWeapons);
                EditorUtility.SetDirty(loadout);
            }

            return builtWeapons;
        }

        private static WeaponController CreateImportedWeaponInstance(
            WeaponAssetSpec spec,
            Transform parent,
            GameObject fbxAsset,
            WeaponConfig config,
            RuntimeAnimatorController animCtrl,
            AnimationClip idleClip)
        {
            var weaponGo = new GameObject($"Weapon_{spec.Id}");
            weaponGo.transform.SetParent(parent, false);

            var visualRoot = new GameObject("VisualRoot");
            visualRoot.transform.SetParent(weaponGo.transform, false);

            GameObject modelInstance = (GameObject)PrefabUtility.InstantiatePrefab(fbxAsset, visualRoot.transform);
            modelInstance.name = $"{spec.Id}_Model";
            modelInstance.transform.localPosition = Vector3.zero;
            modelInstance.transform.localRotation = Quaternion.identity;
            modelInstance.transform.localScale = Vector3.one;

            // Remove any extra Camera component embedded in the FBX (e.g., M4 FPS_Camera)
            foreach (Camera embeddedCam in modelInstance.GetComponentsInChildren<Camera>(true))
            {
                // URP auto-adds UniversalAdditionalCameraData, which must be removed before the Camera itself
                foreach (MonoBehaviour dependent in embeddedCam.GetComponents<MonoBehaviour>())
                {
                    Object.DestroyImmediate(dependent);
                }
                Object.DestroyImmediate(embeddedCam);
            }
            foreach (AudioListener embeddedListener in modelInstance.GetComponentsInChildren<AudioListener>(true))
            {
                Object.DestroyImmediate(embeddedListener);
            }

            // Collect embedded FPS arm renderers (hidden automatically in VR, visible on Desktop!)
            var armRenderers = new List<Renderer>();
            var weaponRenderers = new List<Renderer>();
            foreach (Renderer r in modelInstance.GetComponentsInChildren<Renderer>(true))
            {
                if (r is SkinnedMeshRenderer smr)
                {
                    smr.updateWhenOffscreen = true;
                }

                string n = r.gameObject.name.ToLowerInvariant();
                if (n.Contains("hand") || n.Contains("arm") || n.Contains("glove"))
                {
                    armRenderers.Add(r);
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                else
                {
                    weaponRenderers.Add(r);
                }
            }

            // Sample Idle animation pose BEFORE measuring so offsets match the actual animated holding pose
            if (idleClip != null)
            {
                idleClip.SampleAnimation(modelInstance, 0f);
            }

            // Measure the gun itself: drop the FPS arms and parts that are not on the gun in the Idle pose
            // (e.g. the M4's spare reload magazine waiting behind the camera), which skewed centring and ADS.
            weaponRenderers = KeepRenderersOnGun(weaponRenderers);
            Bounds gunBounds = ComputeAnimatedLocalBounds(weaponGo.transform, weaponRenderers);
            float maxHorizontal = Mathf.Max(gunBounds.size.x, gunBounds.size.z);

            bool hasEmbeddedArms = armRenderers.Count > 0;
            if (maxHorizontal > 0.0001f)
            {
                // Rotate so the longest barrel axis faces +Z
                if (gunBounds.size.x > gunBounds.size.z * 1.15f)
                {
                    visualRoot.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
                }

                // Auto-normalize scale only for real unit mistakes (cm/mm exports). FPS arm rigs are authored at
                // 1:1 around their camera, so rescaling them for a "real" gun length shrinks the arms with it.
                float scaleRatio = spec.TargetLengthMeters / maxHorizontal;
                bool unitMistake = scaleRatio < 0.2f || scaleRatio > 5f;
                if (unitMistake || (!hasEmbeddedArms && (scaleRatio < 0.72f || scaleRatio > 1.35f)))
                {
                    visualRoot.transform.localScale = Vector3.one * scaleRatio;
                }
            }

            // Recompute bounds in animated Idle pose after scale/rotation normalization
            gunBounds = ComputeAnimatedLocalBounds(weaponGo.transform, weaponRenderers);
            if (gunBounds.size.sqrMagnitude > 0.00001f)
            {
                // Align gun barrel center to X=0, top-mid receiver to Y=0, and grip near Z=0
                float pivotZ = gunBounds.min.z + gunBounds.size.z * 0.25f;
                Vector3 centerShift = new Vector3(-gunBounds.center.x, -gunBounds.center.y, -pivotZ);
                visualRoot.transform.localPosition += centerShift;
                gunBounds = ComputeAnimatedLocalBounds(weaponGo.transform, weaponRenderers);

                if (config != null)
                {
                    // Hip: put the eye the arms were authored for on the player camera. Placing the rig anywhere
                    // else shows the cut-off arm ends and perspective swings the gun towards the screen centre.
                    Vector3 eyeFbx = spec.AuthoredEye;
                    Camera authoredCam = modelInstance.GetComponentInChildren<Camera>(true);
                    if (authoredCam != null)
                    {
                        eyeFbx = modelInstance.transform.InverseTransformPoint(authoredCam.transform.position);
                    }

                    Vector3 hipPos = spec.DesktopHipPos;
                    if (hasEmbeddedArms && eyeFbx != Vector3.zero)
                    {
                        hipPos = -weaponGo.transform.InverseTransformPoint(modelInstance.transform.TransformPoint(eyeFbx));
                    }
                    config.desktopHipPosition = hipPos;

                    // ADS: sight line on the camera axis at the actual top iron-sight height. Keep the hip depth
                    // for arm rigs so the arms slide sideways/up instead of pushing their cut ends into view.
                    Vector3 adsPos = spec.DesktopAdsPos;
                    adsPos.x = -gunBounds.center.x;
                    adsPos.y = -(gunBounds.max.y - 0.006f);
                    if (hasEmbeddedArms) adsPos.z = hipPos.z;
                    config.desktopAdsPosition = adsPos;
                    EditorUtility.SetDirty(config);
                }
            }

            // Attach AnimatorController
            Animator animator = modelInstance.GetComponent<Animator>();
            if (animator == null)
            {
                animator = modelInstance.AddComponent<Animator>();
            }
            animator.runtimeAnimatorController = animCtrl;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            // Place MuzzlePoint at front tip of animated gun bounds and attach to main weapon bone if present
            var muzzle = new GameObject("MuzzlePoint");
            muzzle.transform.SetParent(weaponGo.transform, false);
            if (gunBounds.size.sqrMagnitude > 0.00001f)
            {
                muzzle.transform.localPosition = new Vector3(
                    gunBounds.center.x,
                    gunBounds.center.y + gunBounds.size.y * 0.18f,
                    gunBounds.max.z + 0.015f);
            }
            else
            {
                muzzle.transform.localPosition = new Vector3(0f, 0.04f, spec.TargetLengthMeters * 0.7f);
            }
            muzzle.transform.localRotation = Quaternion.identity;

            Transform mainGunBone = FindMainGunBone(modelInstance.transform);
            if (mainGunBone != null)
            {
                muzzle.transform.SetParent(mainGunBone, worldPositionStays: true);
            }

            // Muzzle Flash Light + Mesh
            var flashLightGo = new GameObject("MuzzleFlashLight");
            flashLightGo.transform.SetParent(muzzle.transform, false);
            var flashLight = flashLightGo.AddComponent<Light>();
            flashLight.type = LightType.Point;
            flashLight.color = new Color(1f, 0.8f, 0.35f);
            PipelineLighting.Configure(flashLight, 3.2f, 6000f, UnityEngine.Rendering.LightUnit.Lumen);
            flashLight.range = 4.5f;
            flashLight.enabled = false;

            var flashMesh = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            flashMesh.name = "MuzzleFlashVisual";
            Object.DestroyImmediate(flashMesh.GetComponent<Collider>());
            flashMesh.transform.SetParent(muzzle.transform, false);
            flashMesh.transform.localScale = new Vector3(0.045f, 0.045f, 0.10f);
            flashMesh.SetActive(false);

            // Laser Sight LineRenderer
            var laserGo = new GameObject("LaserSight");
            laserGo.transform.SetParent(muzzle.transform, false);
            var laserLine = laserGo.AddComponent<LineRenderer>();
            laserLine.enabled = false;

            var audioSource = weaponGo.AddComponent<AudioSource>();
            audioSource.spatialBlend = 0.65f;
            audioSource.playOnAwake = false;

            var controller = weaponGo.AddComponent<WeaponController>();
            controller.Configure(
                config,
                visualRoot.transform,
                muzzle.transform,
                flashLight,
                flashMesh,
                laserLine,
                audioSource,
                animator,
                armRenderers.ToArray());

            return controller;
        }

        /// <summary>Keeps the largest gun renderer plus every renderer touching it (drops detached spare parts).</summary>
        private static List<Renderer> KeepRenderersOnGun(List<Renderer> renderers)
        {
            Renderer main = null;
            float bestVolume = -1f;
            foreach (Renderer r in renderers)
            {
                if (r == null) continue;
                Vector3 s = r.bounds.size;
                float volume = s.x * s.y * s.z;
                if (volume > bestVolume) { bestVolume = volume; main = r; }
            }
            if (main == null) return renderers;

            Bounds gun = main.bounds;
            gun.Expand(0.04f);
            var kept = new List<Renderer>();
            foreach (Renderer r in renderers)
            {
                if (r != null && gun.Intersects(r.bounds)) kept.Add(r);
            }
            return kept;
        }

        private static AnimationClip FindIdleClip(string fbxPath)
        {
            Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
            foreach (Object obj in subAssets)
            {
                if (obj is AnimationClip clip && !clip.name.StartsWith("__preview__") &&
                    clip.name.ToLowerInvariant().Contains("idle"))
                {
                    return clip;
                }
            }
            return null;
        }

        private static Transform FindMainGunBone(Transform root)
        {
            Transform fallback = null;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                string lower = t.name.ToLowerInvariant();
                if (lower == "main_j")
                {
                    return t;
                }
                if (lower == "main" && fallback == null)
                {
                    fallback = t;
                }
            }
            return fallback;
        }

        private static Bounds ComputeAnimatedLocalBounds(Transform referenceRoot, List<Renderer> renderers)
        {
            bool hasBounds = false;
            Bounds result = new Bounds(Vector3.zero, Vector3.zero);
            Mesh tempMesh = new Mesh();

            try
            {
                for (int i = 0; i < renderers.Count; i++)
                {
                    Renderer r = renderers[i];
                    if (r == null) continue;

                    if (r is SkinnedMeshRenderer smr)
                    {
                        tempMesh.Clear();
                        smr.BakeMesh(tempMesh, useScale: false);
                        Vector3[] verts = tempMesh.vertices;
                        if (verts != null && verts.Length > 0)
                        {
                            for (int v = 0; v < verts.Length; v++)
                            {
                                Vector3 worldPt = smr.transform.TransformPoint(verts[v]);
                                Vector3 localPt = referenceRoot.InverseTransformPoint(worldPt);
                                if (!hasBounds)
                                {
                                    result = new Bounds(localPt, Vector3.zero);
                                    hasBounds = true;
                                }
                                else
                                {
                                    result.Encapsulate(localPt);
                                }
                            }
                            continue;
                        }
                    }

                    Bounds wb = r.bounds;
                    Vector3 min = wb.min;
                    Vector3 max = wb.max;

                    Vector3[] corners =
                    {
                        new Vector3(min.x, min.y, min.z),
                        new Vector3(max.x, min.y, min.z),
                        new Vector3(min.x, max.y, min.z),
                        new Vector3(max.x, max.y, min.z),
                        new Vector3(min.x, min.y, max.z),
                        new Vector3(max.x, min.y, max.z),
                        new Vector3(min.x, max.y, max.z),
                        new Vector3(max.x, max.y, max.z)
                    };

                    for (int c = 0; c < corners.Length; c++)
                    {
                        Vector3 localPt = referenceRoot.InverseTransformPoint(corners[c]);
                        if (!hasBounds)
                        {
                            result = new Bounds(localPt, Vector3.zero);
                            hasBounds = true;
                        }
                        else
                        {
                            result.Encapsulate(localPt);
                        }
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(tempMesh);
            }

            return result;
        }

        private static void ConfigureNormalMapImporter(string texturePath)
        {
            TextureImporter importer = AssetImporter.GetAtPath(texturePath) as TextureImporter;
            if (importer != null && importer.textureType != TextureImporterType.NormalMap)
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.SaveAndReimport();
            }
        }

        private static Material CreateOrUpdateUrpMaterial(
            string matPath,
            Texture2D albedo,
            Texture2D normal,
            float metallic,
            float smoothness)
        {
            // Lit material for the active pipeline (HDRP on PC, URP for Quest)
            return PipelineMaterialUtility.CreateOrUpdateLit(matPath, Color.white, metallic, smoothness, albedo, normal);
        }

        private static AnimatorController CreateOrUpdateAnimatorController(string fbxPath, string controllerPath)
        {
            Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
            AnimationClip idleClip = null;
            AnimationClip drawClip = null;
            AnimationClip fireClip = null;
            AnimationClip reloadClip = null;
            AnimationClip reloadEmptyClip = null;

            foreach (Object obj in subAssets)
            {
                if (obj is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                {
                    string lower = clip.name.ToLowerInvariant();
                    if (lower.Contains("idle")) idleClip = clip;
                    else if (lower.Contains("draw")) drawClip = clip;
                    else if (lower.Contains("fire") || lower.Contains("shoot")) fireClip = clip;
                    else if (lower.Contains("reload_empty") || lower.Contains("reloadempty")) reloadEmptyClip = clip;
                    else if (lower.Contains("reload")) reloadClip = clip;
                }
            }

            if (File.Exists(Path.GetFullPath(controllerPath)))
            {
                AssetDatabase.DeleteAsset(controllerPath);
            }

            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            controller.AddParameter(new AnimatorControllerParameter
            {
                name = ReloadSpeedParameter,
                type = AnimatorControllerParameterType.Float,
                defaultFloat = 1f
            });

            AnimatorState idleState = sm.AddState("Idle");
            idleState.motion = idleClip;
            sm.defaultState = idleState;

            AddOneShotState(sm, "Draw", drawClip, idleState, null, 0.92f, 0.08f);
            AddOneShotState(sm, "Fire", fireClip, idleState, null, 0.92f, 0.08f);
            // Reload states run at ReloadSpeed (set by WeaponController) and blend back to Idle as the reload ends
            AddOneShotState(sm, "Reload", reloadClip, idleState, ReloadSpeedParameter, 0.95f, 0.1f);
            if (reloadEmptyClip != null)
            {
                AddOneShotState(sm, "ReloadEmpty", reloadEmptyClip, idleState, ReloadSpeedParameter, 0.95f, 0.1f);
            }

            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static void AddOneShotState(AnimatorStateMachine sm, string stateName, AnimationClip clip, AnimatorState returnState,
            string speedParameter, float exitTime, float blendSeconds)
        {
            if (clip == null) return;

            AnimatorState state = sm.AddState(stateName);
            state.motion = clip;
            if (!string.IsNullOrEmpty(speedParameter))
            {
                state.speedParameter = speedParameter;
                state.speedParameterActive = true;
            }

            AnimatorStateTransition exit = state.AddTransition(returnState);
            exit.hasExitTime = true;
            exit.exitTime = exitTime;
            exit.duration = blendSeconds;
            exit.hasFixedDuration = true;
        }

        private static float FindReloadClipLength(string fbxPath)
        {
            foreach (Object obj in AssetDatabase.LoadAllAssetsAtPath(fbxPath))
            {
                if (obj is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                {
                    string lower = clip.name.ToLowerInvariant();
                    if (lower.Contains("reload") && !lower.Contains("empty")) return clip.length;
                }
            }
            return 0f;
        }

        /// <summary>
        /// Gameplay reload time for an animated weapon: the design time from the spec, but never shorter than the
        /// clip played at <see cref="MaxReloadSpeedUp"/> (faster looks wrong). WeaponController plays the clip at
        /// clipLength / reloadDuration, so the animation always ends exactly when ammo refills.
        /// </summary>
        public static float DeriveReloadDuration(float designDuration, float clipLength)
        {
            if (clipLength <= 0f) return designDuration;
            return Mathf.Max(designDuration, clipLength / MaxReloadSpeedUp);
        }

        private static WeaponConfig CreateOrUpdateWeaponConfig(WeaponAssetSpec spec, float reloadClipLength)
        {
            string path = $"{WeaponDataFolder}/Weapon_{spec.Id}.asset";
            WeaponConfig cfg = AssetDatabase.LoadAssetAtPath<WeaponConfig>(path);
            if (cfg == null)
            {
                cfg = ScriptableObject.CreateInstance<WeaponConfig>();
                AssetDatabase.CreateAsset(cfg, path);
            }

            cfg.weaponName = spec.DisplayName;
            cfg.isAutomatic = spec.IsAutomatic;
            cfg.fireRate = spec.FireRate;
            cfg.damage = spec.Damage;
            cfg.magazineSize = spec.MagazineSize;
            cfg.reloadDuration = DeriveReloadDuration(spec.ReloadDuration, reloadClipLength);
            cfg.recoilKickBack = spec.RecoilBack;
            cfg.recoilKickUpDegrees = spec.RecoilUp;
            cfg.fireSoundPitch = spec.SoundPitch;
            cfg.desktopHipPosition = spec.DesktopHipPos;
            cfg.desktopAdsPosition = spec.DesktopAdsPos;
            cfg.vrGripPositionOffset = spec.VrGripPos;
            cfg.vrGripRotationOffset = spec.VrGripEuler;

            EditorUtility.SetDirty(cfg);
            return cfg;
        }

        private static void EnsureFolder(string assetPath)
        {
            string fullPath = Path.GetFullPath(assetPath);
            if (!Directory.Exists(fullPath))
            {
                Directory.CreateDirectory(fullPath);
            }
        }
    }
}
