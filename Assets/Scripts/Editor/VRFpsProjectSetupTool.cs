using System.Collections.Generic;
using System.IO;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;
using UnityEngine.XR.OpenXR.Features.Interactions;
using UnityEngine.XR.OpenXR.Features.MetaQuestSupport;
using VRFps.Combat;
using VRFps.Player;
using VRFps.UI;
using VRFps.Weapons;

namespace VRFps.Editor
{
    /// <summary>
    /// One-click Unity Editor setup tool that:
    /// 1. Configures OpenXR for both PCVR (Quest Link / Air Link) and Standalone Meta Quest 3S (Android).
    /// 2. Builds the playable Dual-Mode Shooting Range Prototype scene, URP materials, WeaponConfig assets, and PlayerRig prefab.
    /// </summary>
    public static class VRFpsProjectSetupTool
    {
        private const string PrototypeScenePath = "Assets/Scenes/ShootingRangePrototype.unity";
        private const string MaterialsFolder = "Assets/Materials/Prototype";
        private const string WeaponDataFolder = "Assets/Data/Weapons";
        private const string PrefabsFolder = "Assets/Prefabs";
        private const string InputActionsPath = "Assets/InputSystem_Actions.inputactions";

        [MenuItem("Tools/VR FPS Setup/1. One-Click Full Setup (XR + Prototype Scene)", priority = 1)]
        public static void RunFullSetup()
        {
            ConfigureXRAndQuest3SSettings();
            BuildShootingRangePrototypeScene();
            Debug.Log("[VRFpsSetup] Full setup complete! Press Play to test on PC (WASD+Mouse) or connect your Meta Quest 3S.");
        }

        [MenuItem("Tools/VR FPS Setup/2. Configure OpenXR & Meta Quest 3S Settings", priority = 2)]
        public static void ConfigureXRAndQuest3SSettings()
        {
            // Android / Quest 3S baseline PlayerSettings
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            if (PlayerSettings.Android.minSdkVersion < AndroidSdkVersions.AndroidApiLevel29)
            {
                PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
            }
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan, GraphicsDeviceType.OpenGLES3 });

            // Configure XR Plug-in Management for both Standalone (PC Link / Air Link) and Android (Quest 3S Standalone)
            ConfigureOpenXRForTarget(BuildTargetGroup.Standalone, enableMetaQuestFeature: false);
            ConfigureOpenXRForTarget(BuildTargetGroup.Android, enableMetaQuestFeature: true);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[VRFpsSetup] Configured OpenXR (Standalone PCVR + Android Meta Quest 3S) and Touch Plus controller profiles.");
        }

        private static void ConfigureOpenXRForTarget(BuildTargetGroup group, bool enableMetaQuestFeature)
        {
            XRGeneralSettingsPerBuildTarget buildTargetSettings = null;
            EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey, out buildTargetSettings);
            if (buildTargetSettings == null)
            {
                string xrFolder = "Assets/XR";
                EnsureFolder(xrFolder);
                buildTargetSettings = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(buildTargetSettings, $"{xrFolder}/XRGeneralSettingsPerBuildTarget.asset");
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, buildTargetSettings, true);
            }

            if (!buildTargetSettings.HasSettingsForBuildTarget(group))
            {
                buildTargetSettings.CreateDefaultSettingsForBuildTarget(group);
            }

            if (!buildTargetSettings.HasManagerSettingsForBuildTarget(group))
            {
                buildTargetSettings.CreateDefaultManagerSettingsForBuildTarget(group);
            }

            XRGeneralSettings general = buildTargetSettings.SettingsForBuildTarget(group);
            XRManagerSettings manager = buildTargetSettings.ManagerSettingsForBuildTarget(group);

            if (general != null)
            {
                general.InitManagerOnStart = true;
                EditorUtility.SetDirty(general);
            }

            if (manager != null)
            {
                bool alreadyAssigned = false;
                if (manager.activeLoaders != null)
                {
                    foreach (XRLoader loader in manager.activeLoaders)
                    {
                        if (loader is OpenXRLoader)
                        {
                            alreadyAssigned = true;
                            break;
                        }
                    }
                }

                if (!alreadyAssigned)
                {
                    XRPackageMetadataStore.AssignLoader(manager, typeof(OpenXRLoader).FullName, group);
                }

                EditorUtility.SetDirty(manager);
            }

            FeatureHelpers.RefreshFeatures(group);

            EnableOpenXRFeature(group, MetaQuestTouchPlusControllerProfile.featureId);
            EnableOpenXRFeature(group, OculusTouchControllerProfile.featureId);

            if (enableMetaQuestFeature)
            {
                EnableOpenXRFeature(group, MetaQuestFeature.featureId);
            }

            OpenXRSettings openXrSettings = OpenXRSettings.GetSettingsForBuildTargetGroup(group);
            if (openXrSettings != null)
            {
                openXrSettings.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced;
                EditorUtility.SetDirty(openXrSettings);
            }

            EditorUtility.SetDirty(buildTargetSettings);
        }

        private static void EnableOpenXRFeature(BuildTargetGroup group, string featureId)
        {
            OpenXRFeature feature = FeatureHelpers.GetFeatureWithIdForBuildTarget(group, featureId);
            if (feature != null)
            {
                feature.enabled = true;
                EditorUtility.SetDirty(feature);
            }
        }

        [MenuItem("Tools/VR FPS Setup/3. Build Shooting Range Prototype Scene", priority = 3)]
        public static void BuildShootingRangePrototypeScene()
        {
            EnsureFolder("Assets/Scenes");
            EnsureFolder(MaterialsFolder);
            EnsureFolder(WeaponDataFolder);
            EnsureFolder(PrefabsFolder);

            // Create clean URP materials
            Material matFloor = GetOrCreateUrpMaterial($"{MaterialsFolder}/Mat_Floor.mat", new Color(0.24f, 0.26f, 0.30f), 0.25f);
            Material matWall = GetOrCreateUrpMaterial($"{MaterialsFolder}/Mat_Wall.mat", new Color(0.36f, 0.39f, 0.44f), 0.15f);
            Material matCover = GetOrCreateUrpMaterial($"{MaterialsFolder}/Mat_CoverConcrete.mat", new Color(0.55f, 0.54f, 0.50f), 0.10f);
            Material matAccent = GetOrCreateUrpMaterial($"{MaterialsFolder}/Mat_AccentOrange.mat", new Color(0.90f, 0.42f, 0.12f), 0.35f);
            Material matObstacle = GetOrCreateUrpMaterial($"{MaterialsFolder}/Mat_ObstacleBlue.mat", new Color(0.20f, 0.50f, 0.78f), 0.35f);
            Material matWeaponDark = GetOrCreateUrpMaterial($"{MaterialsFolder}/Mat_WeaponDark.mat", new Color(0.14f, 0.15f, 0.17f), 0.55f);
            Material matWeaponAccent = GetOrCreateUrpMaterial($"{MaterialsFolder}/Mat_WeaponAccent.mat", new Color(0.32f, 0.36f, 0.42f), 0.65f);
            Material matHand = GetOrCreateUrpMaterial($"{MaterialsFolder}/Mat_VRHand.mat", new Color(0.22f, 0.65f, 0.85f), 0.35f);
            Material matTargetBody = GetOrCreateUrpMaterial($"{MaterialsFolder}/Mat_TargetBody.mat", new Color(0.82f, 0.22f, 0.22f), 0.2f);
            Material matTargetBullseye = GetOrCreateUrpMaterial($"{MaterialsFolder}/Mat_TargetBullseye.mat", new Color(0.98f, 0.86f, 0.18f), 0.3f);
            Material matTargetStand = GetOrCreateUrpMaterial($"{MaterialsFolder}/Mat_TargetStand.mat", new Color(0.18f, 0.19f, 0.21f), 0.4f);

            // Create WeaponConfig ScriptableObjects
            WeaponConfig pistolConfig = GetOrCreateWeaponConfig(
                $"{WeaponDataFolder}/Weapon_TacticalPistol.asset",
                "Tactical Pistol",
                isAuto: false,
                fireRate: 6f,
                damage: 35f,
                magSize: 15,
                reloadDur: 1.25f,
                recoilBack: 0.055f,
                recoilUp: 4.5f,
                pitch: 1.15f,
                desktopHip: new Vector3(0.22f, -0.20f, 0.45f),
                desktopAds: new Vector3(0.0f, -0.105f, 0.33f));

            WeaponConfig rifleConfig = GetOrCreateWeaponConfig(
                $"{WeaponDataFolder}/Weapon_AssaultRifle.asset",
                "Assault Rifle",
                isAuto: true,
                fireRate: 10.5f,
                damage: 25f,
                magSize: 30,
                reloadDur: 1.75f,
                recoilBack: 0.042f,
                recoilUp: 2.6f,
                pitch: 0.88f,
                desktopHip: new Vector3(0.24f, -0.22f, 0.50f),
                desktopAds: new Vector3(0.0f, -0.125f, 0.34f));

            // Create fresh scene
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Lighting & Global Volume
            CreateLightingAndVolume();

            // Environment: Tactical Shooting Range + Movement Test Lane
            GameObject envRoot = new GameObject("Environment");
            BuildShootingRangeArena(envRoot.transform, matFloor, matWall, matCover, matAccent, matObstacle);

            // World-space Scoreboard
            ShootingRangeScoreboard scoreboard = CreateScoreboard(envRoot.transform);

            // Reactive Targets (Static, Multi-Distance, and Moving Lanes)
            GameObject targetsRoot = new GameObject("Targets");
            CreateTarget(targetsRoot.transform, "Target_10m_Left", new Vector3(-3.5f, 0f, 10f), matTargetBody, matTargetBullseye, matTargetStand, scoreboard, patrol: false, 0f, 0f);
            CreateTarget(targetsRoot.transform, "Target_10m_Center", new Vector3(0f, 0f, 10f), matTargetBody, matTargetBullseye, matTargetStand, scoreboard, patrol: false, 0f, 0f);
            CreateTarget(targetsRoot.transform, "Target_10m_Right", new Vector3(3.5f, 0f, 10f), matTargetBody, matTargetBullseye, matTargetStand, scoreboard, patrol: false, 0f, 0f);
            CreateTarget(targetsRoot.transform, "Target_18m_Moving", new Vector3(0f, 0f, 18f), matTargetBody, matTargetBullseye, matTargetStand, scoreboard, patrol: true, 4.2f, 1.55f);
            CreateTarget(targetsRoot.transform, "Target_26m_Left", new Vector3(-4.5f, 0f, 26f), matTargetBody, matTargetBullseye, matTargetStand, scoreboard, patrol: false, 0f, 0f);
            CreateTarget(targetsRoot.transform, "Target_26m_Moving", new Vector3(1.5f, 0f, 26f), matTargetBody, matTargetBullseye, matTargetStand, scoreboard, patrol: true, 3.2f, 2.1f);
            CreateTarget(targetsRoot.transform, "Target_32m_Long", new Vector3(0f, 0f, 32f), matTargetBody, matTargetBullseye, matTargetStand, scoreboard, patrol: false, 0f, 0f);

            // Character enemy dummies (Female Zombie, Survivalist soldiers) from the imported packs
            EnemyDummySetupTool.PlaceDummiesInScene(scoreboard);

            // Dual-Mode Player Rig (PC + Meta Quest 3S)
            GameObject playerRigObj = CreateDualModePlayerRig(pistolConfig, rifleConfig, matWeaponDark, matWeaponAccent, matHand);
            playerRigObj.transform.position = new Vector3(0f, 0.05f, -4f);

            // Save PlayerRig Prefab for easy reuse
            PrefabUtility.SaveAsPrefabAssetAndConnect(playerRigObj, $"{PrefabsFolder}/DualModePlayerRig.prefab", InteractionMode.AutomatedAction);

            // Save Scene & add as first scene in Build Settings
            EditorSceneManager.SaveScene(scene, PrototypeScenePath);
            AddSceneToBuildSettings(PrototypeScenePath);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[VRFpsSetup] Built prototype scene at '{PrototypeScenePath}' and prefab at '{PrefabsFolder}/DualModePlayerRig.prefab'.");
        }

        private static void CreateLightingAndVolume()
        {
            var lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            PipelineLighting.Configure(light, 1.85f, 100000f, LightUnit.Lux);
            light.color = new Color(1f, 0.96f, 0.90f);
            light.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(48f, -32f, 0f);

            // One volume per pipeline: URP post-processing + HDRP sky/exposure (each pipeline ignores the other's)
            PipelineLighting.EnsureVolumes(lightGo.scene);
        }

        private static void BuildShootingRangeArena(
            Transform parent,
            Material floorMat,
            Material wallMat,
            Material coverMat,
            Material accentMat,
            Material obstacleMat)
        {
            // Main floor (32m wide x 54m long)
            CreateBox("Floor", parent, new Vector3(0f, -0.25f, 12f), new Vector3(32f, 0.5f, 54f), floorMat);

            // Perimeter walls
            CreateBox("Wall_Back", parent, new Vector3(0f, 3f, -15f), new Vector3(32f, 6f, 0.5f), wallMat);
            CreateBox("Wall_Backstop", parent, new Vector3(0f, 4f, 39f), new Vector3(32f, 8f, 0.8f), wallMat);
            CreateBox("Wall_Left", parent, new Vector3(-16f, 3f, 12f), new Vector3(0.5f, 6f, 54f), wallMat);
            CreateBox("Wall_Right", parent, new Vector3(16f, 3f, 12f), new Vector3(0.5f, 6f, 54f), wallMat);

            // Firing line strip & distance marker strips (10m, 20m, 30m)
            CreateBox("FiringLine_Strip", parent, new Vector3(0f, 0.01f, 0f), new Vector3(18f, 0.02f, 0.25f), accentMat);
            CreateBox("DistanceLine_10m", parent, new Vector3(0f, 0.01f, 10f), new Vector3(14f, 0.02f, 0.14f), accentMat);
            CreateBox("DistanceLine_20m", parent, new Vector3(0f, 0.01f, 20f), new Vector3(14f, 0.02f, 0.14f), accentMat);
            CreateBox("DistanceLine_30m", parent, new Vector3(0f, 0.01f, 30f), new Vector3(14f, 0.02f, 0.14f), accentMat);

            // Tactical cover barriers (placeholders ready to replace with Concrete Barriers Pack!)
            GameObject coverGroup = new GameObject("CoverBarriers");
            coverGroup.transform.SetParent(parent);
            CreateBox("Cover_CrouchLeft", coverGroup.transform, new Vector3(-3.8f, 0.6f, 1.5f), new Vector3(2.4f, 1.2f, 0.45f), coverMat);
            CreateBox("Cover_CrouchRight", coverGroup.transform, new Vector3(3.8f, 0.6f, 1.5f), new Vector3(2.4f, 1.2f, 0.45f), coverMat);
            CreateBox("Cover_TallMidLeft", coverGroup.transform, new Vector3(-6.2f, 1.15f, 13f), new Vector3(2.6f, 2.3f, 0.5f), coverMat);
            CreateBox("Cover_TallMidRight", coverGroup.transform, new Vector3(6.2f, 1.15f, 15f), new Vector3(2.6f, 2.3f, 0.5f), coverMat);

            // Right-side Movement Test Course: Jump platforms + Crouch tunnel (to test Space, Ctrl, Shift!)
            GameObject courseGroup = new GameObject("MovementTestCourse");
            courseGroup.transform.SetParent(parent);

            // Jump steps
            CreateBox("JumpStep_Low", courseGroup.transform, new Vector3(11.5f, 0.35f, -2f), new Vector3(3.2f, 0.7f, 2.4f), obstacleMat);
            CreateBox("JumpStep_Mid", courseGroup.transform, new Vector3(11.5f, 0.75f, 1.2f), new Vector3(3.2f, 1.5f, 2.4f), obstacleMat);
            CreateBox("JumpStep_High", courseGroup.transform, new Vector3(11.5f, 1.15f, 4.4f), new Vector3(3.2f, 2.3f, 2.8f), obstacleMat);

            // Crouch beam tunnel (1.42m clearance -> standing 1.8m blocked, crouching 1.15m walks right underneath!)
            CreateBox("CrouchTunnel_PillarL", courseGroup.transform, new Vector3(9.6f, 1.2f, 10.5f), new Vector3(0.4f, 2.4f, 3.6f), coverMat);
            CreateBox("CrouchTunnel_PillarR", courseGroup.transform, new Vector3(13.4f, 1.2f, 10.5f), new Vector3(0.4f, 2.4f, 3.6f), coverMat);
            CreateBox("CrouchTunnel_Roof", courseGroup.transform, new Vector3(11.5f, 1.92f, 10.5f), new Vector3(4.2f, 1.0f, 3.6f), accentMat);

            // Left-side Physics Crate Stack (fun to shoot!)
            GameObject cratesGroup = new GameObject("PhysicsCrates");
            cratesGroup.transform.SetParent(parent);
            CreatePhysicsCrate("Crate_1", cratesGroup.transform, new Vector3(-10.5f, 0.45f, 4f), 0.9f, obstacleMat);
            CreatePhysicsCrate("Crate_2", cratesGroup.transform, new Vector3(-11.5f, 0.45f, 4f), 0.9f, obstacleMat);
            CreatePhysicsCrate("Crate_3", cratesGroup.transform, new Vector3(-11.0f, 1.35f, 4f), 0.9f, accentMat);
        }

        private static ShootingRangeScoreboard CreateScoreboard(Transform parent)
        {
            var boardRoot = new GameObject("Scoreboard");
            boardRoot.transform.SetParent(parent);
            boardRoot.transform.position = new Vector3(0f, 4.3f, 12f);

            var canvas = boardRoot.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rect = boardRoot.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(640f, 220f);
            rect.localScale = Vector3.one * 0.0065f;

            var bg = CreateUiImage("Background", boardRoot.transform, new Color(0.08f, 0.10f, 0.14f, 0.90f));
            StretchFull(bg.rectTransform);

            Text text = CreateUiText("ScoreText", boardRoot.transform, "SHOOTING RANGE", 32, TextAnchor.MiddleCenter, Color.white);
            StretchFull(text.rectTransform, 18f);

            var scoreboard = boardRoot.AddComponent<ShootingRangeScoreboard>();
            scoreboard.SetScoreText(text);
            return scoreboard;
        }

        private static void CreateTarget(
            Transform parent,
            string name,
            Vector3 position,
            Material bodyMat,
            Material bullseyeMat,
            Material standMat,
            ShootingRangeScoreboard scoreboard,
            bool patrol,
            float patrolDistance,
            float patrolSpeed)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent);
            root.transform.position = position;

            // Static base plate
            CreateBox("Base", root.transform, new Vector3(0f, 0.08f, 0f), new Vector3(1.1f, 0.16f, 0.8f), standMat);

            // Pivoting silhouette stand
            var pivot = new GameObject("Pivot");
            pivot.transform.SetParent(root.transform);
            pivot.transform.localPosition = new Vector3(0f, 0.16f, 0f);

            CreateBox("Post", pivot.transform, new Vector3(0f, 0.45f, 0f), new Vector3(0.14f, 0.9f, 0.14f), standMat);

            GameObject torso = CreateBox("Torso", pivot.transform, new Vector3(0f, 1.32f, 0f), new Vector3(0.75f, 0.95f, 0.12f), bodyMat);
            GameObject bullseye = CreateBox("Bullseye", pivot.transform, new Vector3(0f, 1.55f, -0.07f), new Vector3(0.28f, 0.28f, 0.05f), bullseyeMat);
            bullseye.name = "Bullseye";

            var target = root.AddComponent<ReactiveTarget>();
            target.Configure(pivot.transform, torso.GetComponent<Renderer>(), scoreboard, patrol, patrolDistance, patrolSpeed);
        }

        private static GameObject CreateDualModePlayerRig(
            WeaponConfig pistolConfig,
            WeaponConfig rifleConfig,
            Material weaponDarkMat,
            Material weaponAccentMat,
            Material handMat)
        {
            var rigRoot = new GameObject("PlayerRig");
            rigRoot.tag = "Player";

            // CharacterController
            var cc = rigRoot.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.32f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.stepOffset = 0.4f;

            // XR Origin (active in VR, disabled automatically in Desktop mode)
            var xrOrigin = rigRoot.AddComponent<XROrigin>();
            xrOrigin.Origin = rigRoot;
            xrOrigin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Floor;

            var inputRouter = rigRoot.AddComponent<PlayerInputRouter>();
            var inputAsset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
            inputRouter.SetInputActionAsset(inputAsset);

            var dualRig = rigRoot.AddComponent<DualModePlayerRig>();
            var motor = rigRoot.AddComponent<FPSPlayerMotor>();
            var loadout = rigRoot.AddComponent<WeaponLoadout>();

            // CameraOffset
            var camOffset = new GameObject("CameraOffset");
            camOffset.transform.SetParent(rigRoot.transform, false);
            camOffset.transform.localPosition = new Vector3(0f, 1.62f, 0f);
            xrOrigin.CameraFloorOffsetObject = camOffset;

            // Main Camera + Head TrackedPoseDriver
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(camOffset.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 500f;
            cam.fieldOfView = 75f;
            camGo.AddComponent<AudioListener>();
            if (!VRFps.Core.RenderPipelineShaders.IsHdrp)
            {
                // HDRP adds its own HDAdditionalCameraData automatically
                var urpCamData = camGo.AddComponent<UniversalAdditionalCameraData>();
                urpCamData.renderPostProcessing = true;
            }

            var headPose = camGo.AddComponent<TrackedPoseDriver>();
            ConfigurePoseDriver(headPose, "<XRHMD>/centerEyePosition", "<XRHMD>/centerEyeRotation");
            xrOrigin.Camera = cam;

            // Desktop Weapon Anchor (child of Main Camera)
            var desktopWeaponAnchor = new GameObject("DesktopWeaponAnchor");
            desktopWeaponAnchor.transform.SetParent(camGo.transform, false);

            // Left Hand Anchor (Navigation, Menus, Weapon Switch, Wrist HUD)
            var leftHand = new GameObject("LeftHandAnchor");
            leftHand.transform.SetParent(camOffset.transform, false);
            var leftPose = leftHand.AddComponent<TrackedPoseDriver>();
            ConfigurePoseDriver(leftPose, "<XRController>{LeftHand}/devicePosition", "<XRController>{LeftHand}/deviceRotation");

            GameObject leftVisual = CreateStylizedHandVisual("LeftHandVisual", leftHand.transform, handMat);

            var wristHudAnchor = new GameObject("VRWristHudAnchor");
            wristHudAnchor.transform.SetParent(leftHand.transform, false);
            wristHudAnchor.transform.localPosition = new Vector3(0.06f, 0.08f, -0.04f);
            wristHudAnchor.transform.localRotation = Quaternion.Euler(28f, 35f, 0f);

            // Right Hand Anchor (Physical Weapon Aiming & Shooting)
            var rightHand = new GameObject("RightHandAnchor");
            rightHand.transform.SetParent(camOffset.transform, false);
            var rightPose = rightHand.AddComponent<TrackedPoseDriver>();
            ConfigurePoseDriver(rightPose, "<XRController>{RightHand}/devicePosition", "<XRController>{RightHand}/deviceRotation");

            GameObject rightVisual = CreateStylizedHandVisual("RightHandVisual", rightHand.transform, handMat);

            var vrWeaponAnchor = new GameObject("VRWeaponAnchor");
            vrWeaponAnchor.transform.SetParent(rightHand.transform, false);

            // Shared WeaponMountRoot (re-parented dynamically between DesktopWeaponAnchor and VRWeaponAnchor)
            var weaponMountRoot = new GameObject("WeaponMountRoot");
            weaponMountRoot.transform.SetParent(desktopWeaponAnchor.transform, false);

            dualRig.ConfigureReferences(
                camOffset.transform,
                cam,
                headPose,
                leftHand.transform,
                leftPose,
                leftVisual,
                rightHand.transform,
                rightPose,
                rightVisual,
                desktopWeaponAnchor.transform,
                vrWeaponAnchor.transform,
                weaponMountRoot.transform,
                wristHudAnchor.transform,
                inputRouter);

            motor.ConfigureReferences(dualRig, inputRouter);

            List<WeaponController> equippedWeapons;
            if (ImportedWeaponsSetupTool.HasImportedWeaponModels())
            {
                equippedWeapons = ImportedWeaponsSetupTool.BuildImportedWeaponsOnRig(dualRig);
            }
            else
            {
                WeaponController pistol = CreateStarterWeapon("Weapon_TacticalPistol", weaponMountRoot.transform, pistolConfig, weaponDarkMat, weaponAccentMat, isRifle: false);
                WeaponController rifle = CreateStarterWeapon("Weapon_AssaultRifle", weaponMountRoot.transform, rifleConfig, weaponDarkMat, weaponAccentMat, isRifle: true);
                equippedWeapons = new List<WeaponController> { pistol, rifle };
            }

            loadout.Configure(dualRig, inputRouter, motor, equippedWeapons);

            // Dual-Mode HUD (Desktop Screen Overlay + VR Left-Wrist Canvas)
            CreateDualModeHud(rigRoot, dualRig, inputRouter, loadout, wristHudAnchor.transform);

            return rigRoot;
        }

        private static GameObject CreateStylizedHandVisual(string name, Transform parent, Material handMat)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            GameObject palm = CreateBox("Palm", root.transform, new Vector3(0f, 0f, -0.02f), new Vector3(0.08f, 0.035f, 0.11f), handMat);
            Object.DestroyImmediate(palm.GetComponent<Collider>());
            return root;
        }

        private static WeaponController CreateStarterWeapon(
            string name,
            Transform parent,
            WeaponConfig config,
            Material darkMat,
            Material accentMat,
            bool isRifle)
        {
            var weaponGo = new GameObject(name);
            weaponGo.transform.SetParent(parent, false);

            // VisualRoot: swap in any imported Asset Store weapon prefab under here!
            var visualRoot = new GameObject("VisualRoot");
            visualRoot.transform.SetParent(weaponGo.transform, false);

            if (isRifle)
            {
                CreateNoColliderBox("Receiver", visualRoot.transform, new Vector3(0f, 0.02f, 0.08f), new Vector3(0.058f, 0.085f, 0.36f), darkMat);
                CreateNoColliderBox("Barrel", visualRoot.transform, new Vector3(0f, 0.035f, 0.36f), new Vector3(0.028f, 0.028f, 0.28f), accentMat);
                CreateNoColliderBox("Handguard", visualRoot.transform, new Vector3(0f, 0.025f, 0.26f), new Vector3(0.052f, 0.062f, 0.22f), accentMat);
                CreateNoColliderBox("Grip", visualRoot.transform, new Vector3(0f, -0.065f, -0.02f), new Vector3(0.038f, 0.11f, 0.048f), darkMat, new Vector3(14f, 0f, 0f));
                CreateNoColliderBox("Magazine", visualRoot.transform, new Vector3(0f, -0.075f, 0.12f), new Vector3(0.034f, 0.13f, 0.065f), darkMat, new Vector3(-8f, 0f, 0f));
                CreateNoColliderBox("Stock", visualRoot.transform, new Vector3(0f, 0.005f, -0.18f), new Vector3(0.045f, 0.095f, 0.20f), darkMat);
                CreateNoColliderBox("SightRear", visualRoot.transform, new Vector3(0f, 0.082f, 0.02f), new Vector3(0.034f, 0.036f, 0.045f), accentMat);
                CreateNoColliderBox("SightFront", visualRoot.transform, new Vector3(0f, 0.082f, 0.34f), new Vector3(0.012f, 0.032f, 0.016f), accentMat);
            }
            else
            {
                CreateNoColliderBox("Slide", visualRoot.transform, new Vector3(0f, 0.035f, 0.06f), new Vector3(0.036f, 0.042f, 0.21f), accentMat);
                CreateNoColliderBox("Frame", visualRoot.transform, new Vector3(0f, 0.005f, 0.045f), new Vector3(0.034f, 0.032f, 0.18f), darkMat);
                CreateNoColliderBox("Grip", visualRoot.transform, new Vector3(0f, -0.055f, -0.02f), new Vector3(0.032f, 0.105f, 0.048f), darkMat, new Vector3(15f, 0f, 0f));
                CreateNoColliderBox("SightFront", visualRoot.transform, new Vector3(0f, 0.062f, 0.145f), new Vector3(0.008f, 0.014f, 0.012f), darkMat);
            }

            // MuzzlePoint
            var muzzle = new GameObject("MuzzlePoint");
            muzzle.transform.SetParent(weaponGo.transform, false);
            muzzle.transform.localPosition = isRifle ? new Vector3(0f, 0.035f, 0.51f) : new Vector3(0f, 0.035f, 0.175f);

            // Muzzle Flash Light + Mesh
            var flashLightGo = new GameObject("MuzzleFlashLight");
            flashLightGo.transform.SetParent(muzzle.transform, false);
            var flashLight = flashLightGo.AddComponent<Light>();
            flashLight.type = LightType.Point;
            flashLight.color = new Color(1f, 0.8f, 0.35f);
            PipelineLighting.Configure(flashLight, 3.2f, 6000f, LightUnit.Lumen);
            flashLight.range = 4.5f;
            flashLight.enabled = false;

            var flashMesh = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            flashMesh.name = "MuzzleFlashVisual";
            Object.DestroyImmediate(flashMesh.GetComponent<Collider>());
            flashMesh.transform.SetParent(muzzle.transform, false);
            flashMesh.transform.localScale = new Vector3(0.05f, 0.05f, 0.11f);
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
            controller.Configure(config, visualRoot.transform, muzzle.transform, flashLight, flashMesh, laserLine, audioSource);
            return controller;
        }

        private static void CreateDualModeHud(
            GameObject playerRigRoot,
            DualModePlayerRig rig,
            PlayerInputRouter router,
            WeaponLoadout loadout,
            Transform vrWristAnchor)
        {
            var hudController = playerRigRoot.AddComponent<PlayerHudController>();

            // 1) Desktop Screen-Space Overlay Canvas
            var desktopCanvasGo = new GameObject("DesktopHUDCanvas");
            desktopCanvasGo.transform.SetParent(playerRigRoot.transform, false);
            var desktopCanvas = desktopCanvasGo.AddComponent<Canvas>();
            desktopCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = desktopCanvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            desktopCanvasGo.AddComponent<GraphicRaycaster>();

            // Center Crosshair
            Image crossH = CreateUiImage("Crosshair_H", desktopCanvasGo.transform, new Color(1f, 1f, 1f, 0.85f));
            crossH.rectTransform.sizeDelta = new Vector2(18f, 2f);
            Image crossV = CreateUiImage("Crosshair_V", desktopCanvasGo.transform, new Color(1f, 1f, 1f, 0.85f));
            crossV.rectTransform.sizeDelta = new Vector2(2f, 18f);

            // Hitmarker
            Image hitmarker = CreateUiImage("Hitmarker", desktopCanvasGo.transform, Color.white);
            hitmarker.rectTransform.sizeDelta = new Vector2(26f, 26f);
            hitmarker.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            hitmarker.enabled = false;

            // Top-Left Quick Info Badge
            Image topLeftPanel = CreateUiImage("TopLeftBadge", desktopCanvasGo.transform, new Color(0.06f, 0.08f, 0.12f, 0.68f));
            topLeftPanel.rectTransform.anchorMin = new Vector2(0f, 1f);
            topLeftPanel.rectTransform.anchorMax = new Vector2(0f, 1f);
            topLeftPanel.rectTransform.pivot = new Vector2(0f, 1f);
            topLeftPanel.rectTransform.anchoredPosition = new Vector2(24f, -24f);
            topLeftPanel.rectTransform.sizeDelta = new Vector2(360f, 64f);
            Text topLeftText = CreateUiText("ModeHint", topLeftPanel.transform, "PC DESKTOP TEST MODE\nPress [TAB] or [ESC] for Controls", 18, TextAnchor.MiddleLeft, Color.white);
            StretchFull(topLeftText.rectTransform, 14f);

            // Bottom-Right Weapon / Ammo Panel
            Image ammoPanel = CreateUiImage("AmmoPanel", desktopCanvasGo.transform, new Color(0.06f, 0.08f, 0.12f, 0.72f));
            ammoPanel.rectTransform.anchorMin = new Vector2(1f, 0f);
            ammoPanel.rectTransform.anchorMax = new Vector2(1f, 0f);
            ammoPanel.rectTransform.pivot = new Vector2(1f, 0f);
            ammoPanel.rectTransform.anchoredPosition = new Vector2(-28f, 28f);
            ammoPanel.rectTransform.sizeDelta = new Vector2(300f, 120f);

            Text desktopWeaponText = CreateUiText("WeaponName", ammoPanel.transform, "TACTICAL PISTOL", 22, TextAnchor.UpperRight, new Color(0.85f, 0.90f, 1f));
            desktopWeaponText.rectTransform.anchorMin = new Vector2(0f, 0.55f);
            desktopWeaponText.rectTransform.anchorMax = new Vector2(1f, 1f);
            desktopWeaponText.rectTransform.offsetMin = new Vector2(16f, 0f);
            desktopWeaponText.rectTransform.offsetMax = new Vector2(-16f, -12f);

            Text desktopAmmoText = CreateUiText("AmmoCount", ammoPanel.transform, "15 / 15", 42, TextAnchor.LowerRight, Color.white);
            desktopAmmoText.rectTransform.anchorMin = new Vector2(0f, 0.14f);
            desktopAmmoText.rectTransform.anchorMax = new Vector2(1f, 0.65f);
            desktopAmmoText.rectTransform.offsetMin = new Vector2(16f, 4f);
            desktopAmmoText.rectTransform.offsetMax = new Vector2(-16f, 0f);

            Image dReloadBg = CreateUiImage("ReloadBarBg", ammoPanel.transform, new Color(1f, 1f, 1f, 0.2f));
            dReloadBg.rectTransform.anchorMin = new Vector2(0f, 0f);
            dReloadBg.rectTransform.anchorMax = new Vector2(1f, 0f);
            dReloadBg.rectTransform.pivot = new Vector2(0.5f, 0f);
            dReloadBg.rectTransform.anchoredPosition = new Vector2(0f, 10f);
            dReloadBg.rectTransform.sizeDelta = new Vector2(-32f, 8f);

            Image dReloadFill = CreateUiImage("ReloadBarFill", dReloadBg.transform, new Color(0.95f, 0.62f, 0.15f, 1f));
            StretchFull(dReloadFill.rectTransform);
            dReloadBg.gameObject.SetActive(false);

            // Desktop Controls Overlay (TAB / ESC)
            Image dMenuPanel = CreateUiImage("DesktopControlsMenu", desktopCanvasGo.transform, new Color(0.05f, 0.07f, 0.10f, 0.90f));
            dMenuPanel.rectTransform.sizeDelta = new Vector2(740f, 460f);
            Text dMenuText = CreateUiText(
                "ControlsText",
                dMenuPanel.transform,
                "CONTROLS — DUAL MODE (PC & META QUEST 3S)\n\n" +
                "PC DESKTOP:\n" +
                "  W / A / S / D  — Move          |  Mouse — Aim / Look\n" +
                "  Left Click — Shoot             |  Right Click — Aim Down Sights\n" +
                "  Shift — Sprint                 |  Ctrl / C — Crouch\n" +
                "  Space — Jump                   |  R — Reload\n" +
                "  1-9, 0 / Q / Scroll — Switch |  L — Toggle Laser\n\n" +
                "META QUEST 3S (OPENXR):\n" +
                "  Left Hand: Stick = Move | Click/Grip = Sprint | X/Y = Switch | Menu = HUD | Trigger = Laser\n" +
                "  Right Hand: Aim = Weapon | Trigger = Shoot | B = Reload | Stick = Turn | A = Jump | Click = Crouch\n\n" +
                "Press [TAB] or [ESC] to resume.",
                21,
                TextAnchor.MiddleLeft,
                Color.white);
            StretchFull(dMenuText.rectTransform, 28f);
            dMenuPanel.gameObject.SetActive(false);

            // 2) VR Left-Wrist World-Space Canvas
            var vrCanvasGo = new GameObject("VRWristHUDCanvas");
            vrCanvasGo.transform.SetParent(vrWristAnchor, false);
            var vrCanvas = vrCanvasGo.AddComponent<Canvas>();
            vrCanvas.renderMode = RenderMode.WorldSpace;
            var vrRect = vrCanvasGo.GetComponent<RectTransform>();
            vrRect.sizeDelta = new Vector2(300f, 160f);
            vrRect.localScale = Vector3.one * 0.00075f;

            Image vrBg = CreateUiImage("WristBg", vrCanvasGo.transform, new Color(0.05f, 0.08f, 0.13f, 0.85f));
            StretchFull(vrBg.rectTransform);

            Text vrWeaponText = CreateUiText("VRWeaponName", vrCanvasGo.transform, "TACTICAL PISTOL", 26, TextAnchor.UpperCenter, new Color(0.8f, 0.9f, 1f));
            vrWeaponText.rectTransform.anchorMin = new Vector2(0f, 0.6f);
            vrWeaponText.rectTransform.anchorMax = new Vector2(1f, 1f);
            vrWeaponText.rectTransform.offsetMin = new Vector2(10f, 0f);
            vrWeaponText.rectTransform.offsetMax = new Vector2(-10f, -10f);

            Text vrAmmoText = CreateUiText("VRAmmoCount", vrCanvasGo.transform, "15 / 15", 46, TextAnchor.MiddleCenter, Color.white);
            vrAmmoText.rectTransform.anchorMin = new Vector2(0f, 0.18f);
            vrAmmoText.rectTransform.anchorMax = new Vector2(1f, 0.68f);
            vrAmmoText.rectTransform.offsetMin = Vector2.zero;
            vrAmmoText.rectTransform.offsetMax = Vector2.zero;

            Image vrReloadBg = CreateUiImage("VRReloadBg", vrCanvasGo.transform, new Color(1f, 1f, 1f, 0.2f));
            vrReloadBg.rectTransform.anchorMin = new Vector2(0f, 0f);
            vrReloadBg.rectTransform.anchorMax = new Vector2(1f, 0f);
            vrReloadBg.rectTransform.pivot = new Vector2(0.5f, 0f);
            vrReloadBg.rectTransform.anchoredPosition = new Vector2(0f, 12f);
            vrReloadBg.rectTransform.sizeDelta = new Vector2(-24f, 12f);

            Image vrReloadFill = CreateUiImage("VRReloadFill", vrReloadBg.transform, new Color(0.95f, 0.62f, 0.15f, 1f));
            StretchFull(vrReloadFill.rectTransform);
            vrReloadBg.gameObject.SetActive(false);

            // VR Quick Controls Card above wrist (toggled by Left Menu button)
            Image vrMenuPanel = CreateUiImage("VRControlsCard", vrCanvasGo.transform, new Color(0.05f, 0.08f, 0.13f, 0.92f));
            vrMenuPanel.rectTransform.anchoredPosition = new Vector2(0f, 200f);
            vrMenuPanel.rectTransform.sizeDelta = new Vector2(420f, 210f);
            Text vrMenuText = CreateUiText(
                "VRControlsText",
                vrMenuPanel.transform,
                "QUEST 3S CONTROLS\n" +
                "L-Stick: Move | L-Grip: Sprint\n" +
                "X / Y: Switch Weapon | L-Trig: Laser\n" +
                "R-Trig: Fire | B: Reload\n" +
                "R-Stick: Turn | A: Jump | R-Click: Crouch",
                20,
                TextAnchor.MiddleLeft,
                Color.white);
            StretchFull(vrMenuText.rectTransform, 14f);
            vrMenuPanel.gameObject.SetActive(false);

            vrCanvasGo.SetActive(false);

            hudController.Configure(
                rig,
                router,
                loadout,
                desktopCanvasGo,
                desktopWeaponText,
                desktopAmmoText,
                dReloadFill,
                dReloadBg.gameObject,
                hitmarker,
                dMenuPanel.gameObject,
                vrCanvasGo,
                vrWeaponText,
                vrAmmoText,
                vrReloadFill,
                vrReloadBg.gameObject,
                vrMenuPanel.gameObject);
        }

        private static void ConfigurePoseDriver(TrackedPoseDriver driver, string posBinding, string rotBinding)
        {
            driver.trackingType = TrackedPoseDriver.TrackingType.RotationAndPosition;
            driver.updateType = TrackedPoseDriver.UpdateType.UpdateAndBeforeRender;

            var posAction = new InputAction("Position", InputActionType.Value, posBinding, expectedControlType: "Vector3");
            var rotAction = new InputAction("Rotation", InputActionType.Value, rotBinding, expectedControlType: "Quaternion");

            driver.positionInput = new InputActionProperty(posAction);
            driver.rotationInput = new InputActionProperty(rotAction);
        }

        private static GameObject CreateBox(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static GameObject CreateNoColliderBox(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat, Vector3 localEuler = default)
        {
            GameObject go = CreateBox(name, parent, localPos, scale, mat);
            go.transform.localRotation = Quaternion.Euler(localEuler);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        private static void CreatePhysicsCrate(string name, Transform parent, Vector3 pos, float size, Material mat)
        {
            GameObject crate = CreateBox(name, parent, pos, Vector3.one * size, mat);
            var rb = crate.AddComponent<Rigidbody>();
            rb.mass = 2.5f;
        }

        private static Image CreateUiImage(string name, Transform parent, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private static Text CreateUiText(string name, Transform parent, string content, int fontSize, TextAnchor alignment, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var text = go.AddComponent<Text>();
            text.text = content;
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = fontSize;
            text.alignment = alignment;
            text.color = color;
            text.raycastTarget = false;
            return text;
        }

        private static void StretchFull(RectTransform rt, float padding = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padding, padding);
            rt.offsetMax = new Vector2(-padding, -padding);
        }

        private static Material GetOrCreateUrpMaterial(string path, Color color, float smoothness)
        {
            // Existing materials are kept (menu 5 converts them between URP and HDRP)
            return PipelineMaterialUtility.CreateOrUpdateLit(path, color, 0f, smoothness, overwriteExisting: false);
        }

        private static WeaponConfig GetOrCreateWeaponConfig(
            string path,
            string weaponName,
            bool isAuto,
            float fireRate,
            float damage,
            int magSize,
            float reloadDur,
            float recoilBack,
            float recoilUp,
            float pitch,
            Vector3 desktopHip,
            Vector3 desktopAds)
        {
            WeaponConfig existing = AssetDatabase.LoadAssetAtPath<WeaponConfig>(path);
            if (existing != null) return existing;

            var cfg = ScriptableObject.CreateInstance<WeaponConfig>();
            cfg.weaponName = weaponName;
            cfg.isAutomatic = isAuto;
            cfg.fireRate = fireRate;
            cfg.damage = damage;
            cfg.magazineSize = magSize;
            cfg.reloadDuration = reloadDur;
            cfg.recoilKickBack = recoilBack;
            cfg.recoilKickUpDegrees = recoilUp;
            cfg.fireSoundPitch = pitch;
            cfg.desktopHipPosition = desktopHip;
            cfg.desktopAdsPosition = desktopAds;

            AssetDatabase.CreateAsset(cfg, path);
            return cfg;
        }

        private static void AddSceneToBuildSettings(string scenePath)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            scenes.RemoveAll(s => s.path == scenePath);
            scenes.Insert(0, new EditorBuildSettingsScene(scenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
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
