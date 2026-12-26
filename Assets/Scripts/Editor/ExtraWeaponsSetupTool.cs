using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRFps.Weapons;

namespace VRFps.Editor
{
    /// <summary>
    /// Adds the Asset Store weapon packs (HK416, AK-74M, MP7, MCX, VSS, AWM, SYNTax P40, ...) to the player loadout.
    /// Most of these are static (non-rigged) models authored in different units and axes, so each model is analysed
    /// from its mesh vertices to find barrel direction, up axis, scale, grip pivot, muzzle (bore line) and sight height.
    /// Called from <see cref="ImportedWeaponsSetupTool.BuildImportedWeaponsOnRig"/> so every setup menu builds the full loadout.
    /// Toggle <c>Enabled</c> on a spec to add/remove a weapon (keep Quest memory in mind: every slot stays loaded).
    /// </summary>
    public static class ExtraWeaponsSetupTool
    {
        private const string WeaponDataFolder = "Assets/Data/Weapons";
        private const string AnimatorFolder = "Assets/Data/Weapons/Animators";

        public enum WeaponClass { Pistol, Smg, Rifle, Dmr, Sniper }

        public struct ExtraWeaponSpec
        {
            public bool Enabled;
            public string Id;
            public string DisplayName;
            public string SourcePath;          // prefab or FBX
            public WeaponClass Class;
            public float TargetLengthMeters;   // real-world overall length
            public float GripFraction;         // pistol-grip position measured from the rear (0..1)
            public bool IsAutomatic;
            public float FireRate;
            public float Damage;
            public int MagazineSize;
            public float ReloadDuration;
            public float RecoilBack;
            public float RecoilUp;
            public float SoundPitch;
            public float HipSpread;
            public float AdsSpread;
            public float MaxRange;
            public float SightDrop;            // how far below the highest sight point the eye line sits (negative = above)
            public string FireAnimationFolder; // optional: folder with a *Fire* clip for prefabs that ship an Animator
            public Vector3 ManualEulerFix;     // optional extra rotation if auto-orientation picks the wrong axis
            public bool NoArms;                // true = no FPS arms (floating gun, old behaviour)
            public float LeftHandFraction;     // handguard grip position from the rear (0..1); 0 = class default
            public Vector3 RightHandNudge;     // optional weapon-space tweak of the computed palm targets
            public Vector3 LeftHandNudge;
        }

        // Armed viewmodel framing (eye at the camera): bore this far right/below the eye, pistol grip this far ahead.
        // Matches the framing of the M4 pack's authored FPS camera, which reads as a natural shouldered hold.
        private const float ArmedBoreRight = 0.075f;
        private const float ArmedBoreDown = 0.095f;

        public static ExtraWeaponSpec[] GetSpecs()
        {
            return new[]
            {
                new ExtraWeaponSpec
                {
                    Enabled = true, Id = "HK416", DisplayName = "HK416",
                    SourcePath = "Assets/Gece Studio/Rifle HK416 - Free/Prefabs/Rifle_HK416.prefab",
                    Class = WeaponClass.Rifle, TargetLengthMeters = 0.86f, GripFraction = 0.36f,
                    IsAutomatic = true, FireRate = 11.5f, Damage = 27f, MagazineSize = 30, ReloadDuration = 2.0f,
                    RecoilBack = 0.040f, RecoilUp = 2.5f, SoundPitch = 0.92f, HipSpread = 1.1f, AdsSpread = 0.12f, MaxRange = 150f,
                    SightDrop = 0.006f
                },
                new ExtraWeaponSpec
                {
                    Enabled = true, Id = "AK74M", DisplayName = "AK-74M",
                    SourcePath = "Assets/Cold War Weapons/AK74M/Prefabs/ak74m.prefab",
                    Class = WeaponClass.Rifle, TargetLengthMeters = 0.94f, GripFraction = 0.36f,
                    IsAutomatic = true, FireRate = 10f, Damage = 30f, MagazineSize = 30, ReloadDuration = 2.3f,
                    RecoilBack = 0.048f, RecoilUp = 3.2f, SoundPitch = 0.82f, HipSpread = 1.4f, AdsSpread = 0.18f, MaxRange = 150f,
                    SightDrop = 0.006f, FireAnimationFolder = "Assets/Cold War Weapons/AK74M/Animations"
                },
                new ExtraWeaponSpec
                {
                    Enabled = true, Id = "MP7", DisplayName = "MP7",
                    SourcePath = "Assets/DelthorGames/MP7/Prefabs/MP7.prefab",
                    Class = WeaponClass.Smg, TargetLengthMeters = 0.42f, GripFraction = 0.42f,
                    IsAutomatic = true, FireRate = 15.5f, Damage = 18f, MagazineSize = 40, ReloadDuration = 1.7f,
                    RecoilBack = 0.030f, RecoilUp = 1.9f, SoundPitch = 1.28f, HipSpread = 1.6f, AdsSpread = 0.25f, MaxRange = 90f,
                    SightDrop = 0.006f
                },
                new ExtraWeaponSpec
                {
                    Enabled = true, Id = "MCX", DisplayName = "SIG MCX",
                    SourcePath = "Assets/DelthorGames/MP7/Prefabs/MCX.prefab",
                    Class = WeaponClass.Rifle, TargetLengthMeters = 0.76f, GripFraction = 0.36f,
                    IsAutomatic = true, FireRate = 12f, Damage = 25f, MagazineSize = 30, ReloadDuration = 1.9f,
                    RecoilBack = 0.038f, RecoilUp = 2.3f, SoundPitch = 0.98f, HipSpread = 1.1f, AdsSpread = 0.12f, MaxRange = 140f,
                    SightDrop = 0.006f
                },
                new ExtraWeaponSpec
                {
                    Enabled = true, Id = "VSS", DisplayName = "VSS Vintorez",
                    SourcePath = "Assets/Gece Studio/Rifle VSS - Free/Prefab/Rifle_VSS.prefab",
                    Class = WeaponClass.Dmr, TargetLengthMeters = 0.89f, GripFraction = 0.40f,
                    IsAutomatic = false, FireRate = 5f, Damage = 55f, MagazineSize = 10, ReloadDuration = 2.2f,
                    RecoilBack = 0.040f, RecoilUp = 2.8f, SoundPitch = 1.45f, HipSpread = 2.0f, AdsSpread = 0.05f, MaxRange = 200f,
                    SightDrop = -0.005f // eye just above the PSO-1 optic (no scope overlay yet)
                },
                new ExtraWeaponSpec
                {
                    Enabled = true, Id = "AWM", DisplayName = "AWM",
                    SourcePath = "Assets/VCR01/VCR_AWM/Black/URP/AWMOptimizedBlackURP.prefab",
                    Class = WeaponClass.Sniper, TargetLengthMeters = 1.20f, GripFraction = 0.36f,
                    IsAutomatic = false, FireRate = 0.85f, Damage = 120f, MagazineSize = 5, ReloadDuration = 3.2f,
                    RecoilBack = 0.090f, RecoilUp = 7.5f, SoundPitch = 0.68f, HipSpread = 3.5f, AdsSpread = 0.0f, MaxRange = 400f,
                    SightDrop = -0.005f // eye just above the scope (no scope overlay yet)
                },
                new ExtraWeaponSpec
                {
                    Enabled = true, Id = "P40", DisplayName = "SYNTax P40",
                    SourcePath = "Assets/Weapons_MassConfusion/SYNTax_P40/Prefabs/SynTaxP40_Attachments_OFF.prefab",
                    Class = WeaponClass.Smg, TargetLengthMeters = 0.63f, GripFraction = 0.42f,
                    IsAutomatic = true, FireRate = 13f, Damage = 21f, MagazineSize = 32, ReloadDuration = 1.8f,
                    RecoilBack = 0.034f, RecoilUp = 2.1f, SoundPitch = 1.15f, HipSpread = 1.4f, AdsSpread = 0.2f, MaxRange = 110f,
                    SightDrop = -0.003f // no raised sight: eye just over the top of the receiver
                },

                // ---- Available but disabled by default (each extra slot costs Quest memory) ----
                new ExtraWeaponSpec
                {
                    Enabled = false, Id = "VZ54", DisplayName = "VZ 54",
                    SourcePath = "Assets/VOLKLIGHT/VZ54/HDRP/Prefab/VZ54 (HDRP).prefab",
                    Class = WeaponClass.Sniper, TargetLengthMeters = 1.15f, GripFraction = 0.33f,
                    IsAutomatic = false, FireRate = 0.9f, Damage = 110f, MagazineSize = 5, ReloadDuration = 3.0f,
                    RecoilBack = 0.085f, RecoilUp = 7f, SoundPitch = 0.72f, HipSpread = 3.5f, AdsSpread = 0f, MaxRange = 400f,
                    SightDrop = -0.005f // eye just above the scope (no scope overlay yet)
                },
                new ExtraWeaponSpec
                {
                    Enabled = false, Id = "AKM", DisplayName = "AKM",
                    SourcePath = "Assets/Weapons_ChamferZone/AKM/WPN_AKM.FBX",
                    Class = WeaponClass.Rifle, TargetLengthMeters = 0.88f, GripFraction = 0.36f,
                    IsAutomatic = true, FireRate = 10f, Damage = 32f, MagazineSize = 30, ReloadDuration = 2.3f,
                    RecoilBack = 0.050f, RecoilUp = 3.4f, SoundPitch = 0.8f, HipSpread = 1.5f, AdsSpread = 0.2f, MaxRange = 150f,
                    SightDrop = 0.006f
                },
                new ExtraWeaponSpec
                {
                    Enabled = false, Id = "Rifle4K", DisplayName = "Assault Rifle 4K",
                    SourcePath = "Assets/4K 3D Weapons Mega Pack/Rifle 1/Prefabs/Rifle 1.prefab",
                    Class = WeaponClass.Rifle, TargetLengthMeters = 0.88f, GripFraction = 0.36f,
                    IsAutomatic = true, FireRate = 11f, Damage = 27f, MagazineSize = 30, ReloadDuration = 2.1f,
                    RecoilBack = 0.042f, RecoilUp = 2.7f, SoundPitch = 0.9f, HipSpread = 1.2f, AdsSpread = 0.14f, MaxRange = 150f,
                    SightDrop = 0.006f
                },
                new ExtraWeaponSpec
                {
                    Enabled = false, Id = "Pistol4K", DisplayName = "Pistol 4K",
                    SourcePath = "Assets/4K 3D Weapons Mega Pack/Pistol 2/Prefabs/Pistol 2.prefab",
                    Class = WeaponClass.Pistol, TargetLengthMeters = 0.21f, GripFraction = 0.28f,
                    IsAutomatic = false, FireRate = 6.5f, Damage = 34f, MagazineSize = 15, ReloadDuration = 1.4f,
                    RecoilBack = 0.05f, RecoilUp = 4.2f, SoundPitch = 1.18f, HipSpread = 0.9f, AdsSpread = 0.15f, MaxRange = 80f,
                    SightDrop = 0.006f
                }
            };
        }

        /// <summary>Instantiates every enabled extra weapon under the mount and appends it to the loadout list.</summary>
        public static void AppendExtraWeapons(Transform mountRoot, List<WeaponController> weapons)
        {
            EnsureFolder(WeaponDataFolder);

            foreach (ExtraWeaponSpec spec in GetSpecs())
            {
                if (!spec.Enabled) continue;

                GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(spec.SourcePath);
                if (source == null)
                {
                    Debug.LogWarning($"[ExtraWeaponsSetup] Skipping {spec.DisplayName}: '{spec.SourcePath}' not found.");
                    continue;
                }

                WeaponConfig config = CreateOrUpdateWeaponConfig(spec);
                WeaponController wc = BuildWeapon(spec, source, config, mountRoot);
                if (wc != null)
                {
                    weapons.Add(wc);
                }
            }
        }

        private static WeaponController BuildWeapon(ExtraWeaponSpec spec, GameObject source, WeaponConfig config, Transform parent)
        {
            var weaponGo = new GameObject($"Weapon_{spec.Id}");
            weaponGo.transform.SetParent(parent, false);

            var visualRoot = new GameObject("VisualRoot");
            visualRoot.transform.SetParent(weaponGo.transform, false);

            var model = (GameObject)PrefabUtility.InstantiatePrefab(source, visualRoot.transform);
            PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            model.name = $"{spec.Id}_Model";
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;

            StripNonVisualComponents(model);
            List<Renderer> renderers = CollectLod0Renderers(model);
            ReplaceForeignPipelineMaterials(spec.DisplayName, renderers);
            foreach (Renderer r in renderers)
            {
                if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;
            }

            // 1. Orientation: barrel -> +Z, top -> +Y
            List<Vector3> pts = CollectPoints(weaponGo.transform, renderers);
            if (pts.Count < 8)
            {
                Debug.LogWarning($"[ExtraWeaponsSetup] {spec.DisplayName}: no mesh data, using raw transform.");
            }
            else
            {
                Quaternion orient = ComputeOrientation(pts, out float length);
                visualRoot.transform.localRotation = Quaternion.Euler(spec.ManualEulerFix) * orient;

                // 2. Scale to real-world length (packs ship in m, cm or arbitrary units)
                if (length > 0.0001f)
                {
                    visualRoot.transform.localScale = Vector3.one * (spec.TargetLengthMeters / length);
                }
            }

            // 3. Pivot at the pistol grip, centred on X/Y
            pts = CollectPoints(weaponGo.transform, renderers);
            Bounds b = ToBounds(pts);
            Vector3 shift = new Vector3(-b.center.x, -b.center.y, -(b.min.z + b.size.z * spec.GripFraction));
            visualRoot.transform.localPosition += shift;
            for (int i = 0; i < pts.Count; i++) pts[i] += shift;
            b.center += shift;

            float len = Mathf.Max(0.01f, b.size.z);

            // 4. Muzzle on the bore line: average height of the front 4% of the model
            float boreY = AverageY(pts, b.max.z - len * 0.04f, b.max.z, b.center.y);
            var muzzle = new GameObject("MuzzlePoint");
            muzzle.transform.SetParent(weaponGo.transform, false);
            muzzle.transform.localPosition = new Vector3(0f, boreY, b.max.z + 0.01f);
            muzzle.transform.localRotation = Quaternion.identity;

            // 5. ADS eye line: highest point over the receiver (sights / optic / rail)
            float sightTop = MaxY(pts, b.min.z + len * 0.2f, b.min.z + len * 0.65f, b.max.y);
            if (config != null)
            {
                config.desktopAdsPosition = new Vector3(0f, -(sightTop - spec.SightDrop), AdsDistance(spec.Class));
                EditorUtility.SetDirty(config);
            }

            // 6. Optional animator (e.g. AK-74M ships bolt/trigger/fire clips bound to its own hierarchy)
            Animator animator = model.GetComponent<Animator>();
            if (animator != null)
            {
                RuntimeAnimatorController ctrl = string.IsNullOrEmpty(spec.FireAnimationFolder)
                    ? null
                    : CreateFireOnlyController(spec);
                animator.runtimeAnimatorController = ctrl;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                if (ctrl == null)
                {
                    Object.DestroyImmediate(animator);
                    animator = null;
                }
            }

            // 7. Muzzle flash, laser, audio — same rig as the hand-authored weapons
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
            float flashScale = spec.Class == WeaponClass.Pistol || spec.Class == WeaponClass.Smg ? 0.045f : 0.06f;
            flashMesh.transform.localScale = new Vector3(flashScale, flashScale, flashScale * 2.2f);
            flashMesh.SetActive(false);

            var laserGo = new GameObject("LaserSight");
            laserGo.transform.SetParent(muzzle.transform, false);
            var laserLine = laserGo.AddComponent<LineRenderer>();
            laserLine.enabled = false;

            var audioSource = weaponGo.AddComponent<AudioSource>();
            audioSource.spatialBlend = 0.65f;
            audioSource.playOnAwake = false;

            var controller = weaponGo.AddComponent<WeaponController>();
            controller.Configure(config, visualRoot.transform, muzzle.transform, flashLight, flashMesh, laserLine, audioSource, animator, new Renderer[0]);

            // 8. FPS arms with two-hand IK (desktop only; hidden in VR like the embedded arms of the animated guns)
            if (!spec.NoArms && config != null)
            {
                float hipZ = ArmedHipDepth(spec.Class);
                Vector3 hip = new Vector3(ArmedBoreRight, -ArmedBoreDown - boreY, hipZ);
                config.desktopHipPosition = hip;
                // ADS pushes the gun forward for sight relief (the arms are rigid children of the gun, so reach is
                // unaffected); at the hip depth the rear sight would sit a few centimetres from the eye.
                config.desktopAdsPosition = new Vector3(0f, -(sightTop - spec.SightDrop), hipZ + AdsExtraDepth(spec.Class));
                EditorUtility.SetDirty(config);

                ViewmodelArmsBuilder.GripTargets grips = ComputeGripTargets(spec, pts, b, boreY, renderers, weaponGo.transform);
                ViewmodelArmsIK ik = ViewmodelArmsBuilder.Build(controller, hip, grips, out Renderer[] armRenderers);
                if (ik != null)
                {
                    controller.Configure(config, visualRoot.transform, muzzle.transform, flashLight, flashMesh, laserLine, audioSource, animator, armRenderers);
                    Debug.Log($"[ExtraWeaponsSetup] {spec.DisplayName} arms: right hand error {ik.HandError(ik.Right) * 100f:F2} cm, " +
                              $"left hand error {ik.HandError(ik.Left) * 100f:F2} cm, magazine parts {grips.MagazineParts.Length}.");
                }
            }

            Debug.Log($"[ExtraWeaponsSetup] Built {spec.DisplayName}: length {len:F2} m, bore {boreY:F3}, sight {sightTop:F3}.");
            return controller;
        }

        // ------------------------------------------------------------------ hand placement

        /// <summary>
        /// Palm frames (weapon space) from the mesh: right palm on the right face of the pistol grip, left palm under
        /// the handguard, left reload grab on the left face of the magazine. Frames: forward = wrist->knuckles,
        /// up = out of the palm.
        /// </summary>
        private static ViewmodelArmsBuilder.GripTargets ComputeGripTargets(ExtraWeaponSpec spec, List<Vector3> pts, Bounds b,
            float boreY, List<Renderer> renderers, Transform weaponRoot)
        {
            float len = Mathf.Max(0.01f, b.size.z);
            const float slice = 0.012f;

            // Right hand: pistol grip at Z = 0 (the pivot). Palm halfway down the grip, on its right face.
            float gripBottom = MinY(pts, -slice, slice, boreY - 0.12f, boreY - 0.02f);
            float palmY = Mathf.Lerp(gripBottom, boreY, 0.5f);
            float gripRight = MaxX(pts, -slice, slice, palmY - 0.02f, palmY + 0.02f, 0.015f);
            Vector3 rightPos = new Vector3(gripRight + 0.004f, palmY, -0.004f) + spec.RightHandNudge;
            Quaternion rightRot = Quaternion.LookRotation(new Vector3(-0.25f, 0.3f, 1f).normalized, Vector3.left);

            // Left hand: palm cupping the lower-left edge of the handguard, fingers along its left side (the glove stays
            // visible from the hip camera, which sits up and to the left of the gun, without rising into the sight line).
            float leftFrac = spec.LeftHandFraction > 0f ? spec.LeftHandFraction : LeftHandFractionFor(spec.Class);
            float leftZ = b.min.z + len * leftFrac;
            float guardBottom = MinY(pts, leftZ - slice, leftZ + slice, boreY - 0.06f, boreY + 0.05f);
            float leftY = Mathf.Lerp(guardBottom, boreY, 0.05f);
            float guardLeft = MinX(pts, leftZ - slice, leftZ + slice, leftY - 0.015f, leftY + 0.015f, -0.02f);
            Vector3 leftPos = new Vector3(guardLeft - 0.006f, leftY, leftZ) + spec.LeftHandNudge;
            Quaternion leftRot = Quaternion.LookRotation(new Vector3(0.12f, 0.05f, 0.99f).normalized, new Vector3(0.75f, 0.65f, 0f).normalized);

            // Magazine: parts named *mag* (not the release button); grab the left face, low on the magazine.
            var magParts = new List<Transform>();
            bool hasMagBounds = false;
            Bounds magBounds = default;
            foreach (Renderer r in renderers)
            {
                if (r == null) continue;
                string n = r.gameObject.name.ToLowerInvariant();
                if (!n.Contains("mag") || n.Contains("release")) continue;
                magParts.Add(r.transform);
                Bounds local = ToBounds(LocalCorners(weaponRoot, r.bounds));
                if (!hasMagBounds) { magBounds = local; hasMagBounds = true; }
                else magBounds.Encapsulate(local);
            }

            Vector3 magPos;
            if (hasMagBounds)
            {
                magPos = new Vector3(magBounds.min.x - 0.006f, magBounds.min.y + magBounds.size.y * 0.35f, magBounds.center.z);
            }
            else
            {
                // No separate magazine mesh: the magazine well sits just in front of the grip, below the bore.
                float magZ = len * 0.14f;
                float magBottom = MinY(pts, magZ - slice, magZ + slice, boreY - 0.25f, boreY - 0.03f);
                magPos = new Vector3(-0.022f, Mathf.Lerp(magBottom, boreY, 0.35f), magZ);
            }
            Quaternion magRot = Quaternion.LookRotation(new Vector3(0.1f, -0.25f, 1f).normalized, Vector3.right);

            return new ViewmodelArmsBuilder.GripTargets
            {
                RightPalm = new Pose(rightPos, rightRot),
                LeftPalm = new Pose(leftPos, leftRot),
                LeftMagPalm = new Pose(magPos, magRot),
                MagazineParts = magParts.ToArray()
            };
        }

        private static float LeftHandFractionFor(WeaponClass c)
        {
            switch (c)
            {
                case WeaponClass.Smg: return 0.68f;
                case WeaponClass.Dmr: return 0.58f;
                case WeaponClass.Sniper: return 0.50f;
                case WeaponClass.Pistol: return 0.40f;
                default: return 0.60f;
            }
        }

        private static float AdsExtraDepth(WeaponClass c)
        {
            switch (c)
            {
                case WeaponClass.Pistol: return 0.02f;
                case WeaponClass.Sniper: return 0.08f;
                default: return 0.08f;
            }
        }

        private static float ArmedHipDepth(WeaponClass c)
        {
            switch (c)
            {
                // Rifles/SMGs sit with the grip just under the eye (like the animated M4 rig) so the buffer tube and
                // the firing arm stay out of the ADS view.
                // Scoped guns stay further out so the optic does not fill the lower-right of the screen.
                case WeaponClass.Pistol: return 0.28f;
                case WeaponClass.Smg: return 0.14f;
                case WeaponClass.Dmr: return 0.16f;
                case WeaponClass.Sniper: return 0.22f;
                default: return 0.10f;
            }
        }

        private static List<Vector3> LocalCorners(Transform reference, Bounds wb)
        {
            var list = new List<Vector3>(8);
            for (int c = 0; c < 8; c++)
            {
                list.Add(reference.InverseTransformPoint(new Vector3(
                    (c & 1) == 0 ? wb.min.x : wb.max.x,
                    (c & 2) == 0 ? wb.min.y : wb.max.y,
                    (c & 4) == 0 ? wb.min.z : wb.max.z)));
            }
            return list;
        }

        private static float MinY(List<Vector3> pts, float zMin, float zMax, float fallback, float yCeiling)
        {
            float best = float.MaxValue;
            foreach (Vector3 p in pts)
            {
                if (p.z >= zMin && p.z <= zMax && p.y < best && p.y <= yCeiling) best = p.y;
            }
            return best < float.MaxValue ? best : fallback;
        }

        private static float MinX(List<Vector3> pts, float zMin, float zMax, float yMin, float yMax, float fallback)
        {
            float best = float.MaxValue;
            foreach (Vector3 p in pts)
            {
                if (p.z >= zMin && p.z <= zMax && p.y >= yMin && p.y <= yMax && p.x < best) best = p.x;
            }
            return best < float.MaxValue ? best : fallback;
        }

        private static float MaxX(List<Vector3> pts, float zMin, float zMax, float yMin, float yMax, float fallback)
        {
            float best = float.MinValue;
            foreach (Vector3 p in pts)
            {
                if (p.z >= zMin && p.z <= zMax && p.y >= yMin && p.y <= yMax && p.x > best) best = p.x;
            }
            return best > float.MinValue ? best : fallback;
        }

        // ------------------------------------------------------------------ materials

        /// <summary>
        /// Some packs ship parts with the other pipeline's default material (e.g. the AWM's SlideHandle and Plane use
        /// URP's built-in Lit, which renders magenta under HDRP). Swap those for the gun's main material.
        /// </summary>
        private static void ReplaceForeignPipelineMaterials(string weaponName, List<Renderer> renderers)
        {
            bool hdrp = VRFps.Core.RenderPipelineShaders.IsHdrp;
            var counts = new Dictionary<Material, int>();
            foreach (Renderer r in renderers)
            {
                foreach (Material m in r.sharedMaterials)
                {
                    if (m == null || IsForeign(m, hdrp)) continue;
                    counts.TryGetValue(m, out int n);
                    counts[m] = n + 1;
                }
            }

            Material main = null;
            int best = 0;
            foreach (var kv in counts)
            {
                if (kv.Value > best) { best = kv.Value; main = kv.Key; }
            }
            if (main == null) return;

            foreach (Renderer r in renderers)
            {
                Material[] mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null || IsForeign(mats[i], hdrp))
                    {
                        mats[i] = main;
                        changed = true;
                    }
                }
                if (changed)
                {
                    r.sharedMaterials = mats;
                    Debug.Log($"[ExtraWeaponsSetup] {weaponName}: '{r.name}' used a material for another pipeline, now '{main.name}'.");
                }
            }
        }

        private static bool IsForeign(Material m, bool hdrp)
        {
            Shader s = m.shader;
            if (s == null || !s.isSupported || s.name == "Hidden/InternalErrorShader") return true;
            return hdrp ? s.name.StartsWith("Universal Render Pipeline/") : s.name.StartsWith("HDRP/");
        }

        // ------------------------------------------------------------------ model analysis

        /// <summary>
        /// Finds the rotation that maps the model's barrel to +Z and its top to +Y.
        /// Longest extent = barrel axis, second longest = height axis. The muzzle end is the thinner end slice
        /// (stocks/grips are tall, barrels are thin); "down" is the side that protrudes furthest from the bore line
        /// (grip + magazine reach further below the bore than sights/optics reach above it).
        /// </summary>
        private static Quaternion ComputeOrientation(List<Vector3> pts, out float length)
        {
            Vector3[] axes = { Vector3.right, Vector3.up, Vector3.forward };
            var min = new float[3];
            var max = new float[3];
            for (int a = 0; a < 3; a++) { min[a] = float.MaxValue; max[a] = float.MinValue; }

            foreach (Vector3 p in pts)
            {
                for (int a = 0; a < 3; a++)
                {
                    float d = p[a];
                    if (d < min[a]) min[a] = d;
                    if (d > max[a]) max[a] = d;
                }
            }

            int[] order = { 0, 1, 2 };
            System.Array.Sort(order, (x, y) => (max[y] - min[y]).CompareTo(max[x] - min[x]));
            int lAxis = order[0];
            int hAxis = order[1];
            length = max[lAxis] - min[lAxis];

            float slice = length * 0.08f;
            float lowMin = float.MaxValue, lowMax = float.MinValue, highMin = float.MaxValue, highMax = float.MinValue;
            foreach (Vector3 p in pts)
            {
                float l = p[lAxis];
                float h = p[hAxis];
                if (l <= min[lAxis] + slice) { lowMin = Mathf.Min(lowMin, h); lowMax = Mathf.Max(lowMax, h); }
                if (l >= max[lAxis] - slice) { highMin = Mathf.Min(highMin, h); highMax = Mathf.Max(highMax, h); }
            }

            bool muzzleAtMax = (highMax - highMin) <= (lowMax - lowMin);
            Vector3 forward = muzzleAtMax ? axes[lAxis] : -axes[lAxis];

            // Bore line height = mean height of the muzzle slice
            double sum = 0; int count = 0;
            foreach (Vector3 p in pts)
            {
                float l = p[lAxis];
                bool inMuzzleSlice = muzzleAtMax ? l >= max[lAxis] - slice : l <= min[lAxis] + slice;
                if (inMuzzleSlice) { sum += p[hAxis]; count++; }
            }
            float bore = count > 0 ? (float)(sum / count) : (min[hAxis] + max[hAxis]) * 0.5f;
            float above = max[hAxis] - bore;
            float below = bore - min[hAxis];
            Vector3 up = below >= above ? axes[hAxis] : -axes[hAxis];

            return Quaternion.Inverse(Quaternion.LookRotation(forward, up));
        }

        private static List<Vector3> CollectPoints(Transform reference, List<Renderer> renderers)
        {
            var pts = new List<Vector3>(8192);
            var baked = new Mesh();
            try
            {
                foreach (Renderer r in renderers)
                {
                    if (r == null) continue;

                    Mesh mesh = null;
                    Matrix4x4 toRef;
                    if (r is SkinnedMeshRenderer smr)
                    {
                        baked.Clear();
                        smr.BakeMesh(baked, true);
                        mesh = baked;
                        toRef = reference.worldToLocalMatrix * Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
                    }
                    else
                    {
                        MeshFilter mf = r.GetComponent<MeshFilter>();
                        if (mf != null) mesh = mf.sharedMesh;
                        toRef = reference.worldToLocalMatrix * r.transform.localToWorldMatrix;
                    }

                    Vector3[] verts = mesh != null ? mesh.vertices : null;
                    if (verts == null || verts.Length == 0)
                    {
                        // Fallback: renderer bounds corners
                        Bounds wb = r.bounds;
                        for (int c = 0; c < 8; c++)
                        {
                            Vector3 corner = new Vector3(
                                (c & 1) == 0 ? wb.min.x : wb.max.x,
                                (c & 2) == 0 ? wb.min.y : wb.max.y,
                                (c & 4) == 0 ? wb.min.z : wb.max.z);
                            pts.Add(reference.InverseTransformPoint(corner));
                        }
                        continue;
                    }

                    int step = Mathf.Max(1, verts.Length / 6000);
                    for (int v = 0; v < verts.Length; v += step)
                    {
                        pts.Add(toRef.MultiplyPoint3x4(verts[v]));
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(baked);
            }
            return pts;
        }

        private static Bounds ToBounds(List<Vector3> pts)
        {
            if (pts.Count == 0) return new Bounds(Vector3.zero, Vector3.zero);
            var b = new Bounds(pts[0], Vector3.zero);
            for (int i = 1; i < pts.Count; i++) b.Encapsulate(pts[i]);
            return b;
        }

        private static float AverageY(List<Vector3> pts, float zMin, float zMax, float fallback)
        {
            double sum = 0; int n = 0;
            foreach (Vector3 p in pts)
            {
                if (p.z >= zMin && p.z <= zMax) { sum += p.y; n++; }
            }
            return n > 0 ? (float)(sum / n) : fallback;
        }

        private static float MaxY(List<Vector3> pts, float zMin, float zMax, float fallback)
        {
            float best = float.MinValue;
            foreach (Vector3 p in pts)
            {
                if (p.z >= zMin && p.z <= zMax && p.y > best) best = p.y;
            }
            return best > float.MinValue ? best : fallback;
        }

        // ------------------------------------------------------------------ hierarchy cleanup

        private static void StripNonVisualComponents(GameObject model)
        {
            // Scripts first: some (e.g. UniversalAdditionalCameraData) block removal of the component they depend on
            foreach (MonoBehaviour mb in model.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb != null) Object.DestroyImmediate(mb);
            }

            foreach (Component c in model.GetComponentsInChildren<Component>(true))
            {
                if (c == null) continue;
                if (c is Transform || c is MeshFilter || c is MeshRenderer || c is SkinnedMeshRenderer ||
                    c is Animator || c is LODGroup)
                {
                    continue;
                }
                Object.DestroyImmediate(c);
            }
        }

        /// <summary>Keeps only LOD0 renderers (a viewmodel is always at LOD0) and removes LODGroups.</summary>
        private static List<Renderer> CollectLod0Renderers(GameObject model)
        {
            var lowerLods = new HashSet<Renderer>();
            foreach (LODGroup group in model.GetComponentsInChildren<LODGroup>(true))
            {
                LOD[] lods = group.GetLODs();
                var lod0 = new HashSet<Renderer>(lods.Length > 0 ? lods[0].renderers : new Renderer[0]);
                for (int i = 1; i < lods.Length; i++)
                {
                    foreach (Renderer r in lods[i].renderers)
                    {
                        if (r != null && !lod0.Contains(r)) lowerLods.Add(r);
                    }
                }
                Object.DestroyImmediate(group);
            }

            foreach (Renderer r in lowerLods)
            {
                if (r == null) continue;
                if (r.transform.childCount == 0) Object.DestroyImmediate(r.gameObject);
                else r.enabled = false;
            }

            var result = new List<Renderer>();
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
            {
                if (r != null && r.enabled && r.gameObject.activeInHierarchy) result.Add(r);
            }
            return result;
        }

        // ------------------------------------------------------------------ assets

        private static RuntimeAnimatorController CreateFireOnlyController(ExtraWeaponSpec spec)
        {
            AnimationClip fireClip = null;
            foreach (string guid in AssetDatabase.FindAssets("t:AnimationClip", new[] { spec.FireAnimationFolder }))
            {
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(AssetDatabase.GUIDToAssetPath(guid));
                if (clip != null && clip.name.ToLowerInvariant().Contains("fire"))
                {
                    fireClip = clip;
                    break;
                }
            }
            if (fireClip == null) return null;

            EnsureFolder(AnimatorFolder);
            string path = $"{AnimatorFolder}/{spec.Id}_Animator.controller";
            AnimatorController controller = EnemyDummySetupTool.GetOrResetController(path);
            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            AnimatorState idle = sm.AddState("Idle");
            sm.defaultState = idle;

            AnimatorState fire = sm.AddState("Fire");
            fire.motion = fireClip;
            AnimatorStateTransition back = fire.AddTransition(idle);
            back.hasExitTime = true;
            back.exitTime = 0.95f;
            back.duration = 0.02f;
            back.hasFixedDuration = true;

            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static WeaponConfig CreateOrUpdateWeaponConfig(ExtraWeaponSpec spec)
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
            cfg.maxRange = spec.MaxRange;
            cfg.hipSpreadDegrees = spec.HipSpread;
            cfg.adsSpreadDegrees = spec.AdsSpread;
            cfg.magazineSize = spec.MagazineSize;
            cfg.reloadDuration = spec.ReloadDuration;
            cfg.recoilKickBack = spec.RecoilBack;
            cfg.recoilKickUpDegrees = spec.RecoilUp;
            cfg.fireSoundPitch = spec.SoundPitch;
            cfg.desktopHipPosition = HipPosition(spec.Class);
            cfg.vrGripPositionOffset = new Vector3(0f, -0.02f, spec.Class == WeaponClass.Pistol ? 0.04f : 0.06f);
            cfg.vrGripRotationOffset = new Vector3(6f, 0f, 0f);

            EditorUtility.SetDirty(cfg);
            return cfg;
        }

        private static Vector3 HipPosition(WeaponClass c)
        {
            switch (c)
            {
                case WeaponClass.Pistol: return new Vector3(0.17f, -0.16f, 0.42f);
                case WeaponClass.Smg: return new Vector3(0.19f, -0.18f, 0.40f);
                case WeaponClass.Sniper: return new Vector3(0.21f, -0.20f, 0.42f);
                default: return new Vector3(0.20f, -0.19f, 0.42f);
            }
        }

        private static float AdsDistance(WeaponClass c)
        {
            switch (c)
            {
                case WeaponClass.Pistol: return 0.34f;
                case WeaponClass.Smg: return 0.30f;
                case WeaponClass.Sniper: return 0.30f;
                default: return 0.32f;
            }
        }

        private static void EnsureFolder(string assetPath)
        {
            string fullPath = Path.GetFullPath(assetPath);
            if (!Directory.Exists(fullPath))
            {
                Directory.CreateDirectory(fullPath);
                AssetDatabase.Refresh();
            }
        }
    }
}
