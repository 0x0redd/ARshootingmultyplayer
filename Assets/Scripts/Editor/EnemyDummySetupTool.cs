using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using VRFps.Combat;
using VRFps.Core;

namespace VRFps.Editor
{
    /// <summary>
    /// Builds shootable character dummies from the imported character packs (Female Zombie, Survivalist)
    /// and places them in the shooting range. Non-humanoid models fall back to bounds-based hitboxes. Humanoid rigs get the "Humanoid Idle Motion"
    /// (or the pack's own clip) for idle and the Starter Assets walk cycle for patrols.
    /// </summary>
    public static class EnemyDummySetupTool
    {
        private const string PrototypeScenePath = "Assets/Scenes/ShootingRangePrototype.unity";
        private const string PrefabFolder = "Assets/Prefabs/Enemies";
        private const string DataFolder = "Assets/Data/Enemies";
        private const string EnemiesRootName = "Enemies";

        private const string ViewportIdleClip = "Assets/Viewport/Animation/Animation.anim";
        private const string StarterWalkClip = "Assets/Survivalist/StarterAssets/ThirdPersonController/Character/Animations/Locomotion--Walk_N.anim.fbx";
        private const string StarterIdleClip = "Assets/Survivalist/StarterAssets/ThirdPersonController/Character/Animations/Stand--Idle.anim.fbx";

        private static readonly Vector3 PlayerSpawn = new Vector3(0f, 0f, -4f);

        private struct DummySpec
        {
            public string Id;
            public string SourcePrefab;
            public float Health;
            public string[] IdleClipSources; // first clip found (and longer than 0.5 s) wins
            public string WalkClipSource;
            public float WalkAnimSpeed;
        }

        private struct Placement
        {
            public string DummyId;
            public string Name;
            public Vector3 Position;
            public bool Patrol;
            public Vector3 PatrolAxis;
            public float PatrolDistance;
            public float PatrolSpeed;
        }

        private static DummySpec[] GetSpecs()
        {
            return new[]
            {
                new DummySpec
                {
                    Id = "FemaleZombie",
                    SourcePrefab = "Assets/Female Zombie/Prefabs/Female Zombie.prefab",
                    Health = 140f,
                    IdleClipSources = new[] { "Assets/Female Zombie/Art/Mesh/Female Zombie.fbx", ViewportIdleClip, StarterIdleClip },
                    WalkClipSource = StarterWalkClip,
                    WalkAnimSpeed = 1.6f
                },
                new DummySpec
                {
                    Id = "Survivalist",
                    SourcePrefab = "Assets/Survivalist/Prefab/Survivalist (1).prefab",
                    Health = 100f,
                    IdleClipSources = new[] { ViewportIdleClip, StarterIdleClip },
                    WalkClipSource = StarterWalkClip,
                    WalkAnimSpeed = 1.6f
                },
                new DummySpec
                {
                    Id = "SurvivalistB",
                    SourcePrefab = "Assets/Survivalist/Prefab/Survivalist (3).prefab", // alternate outfit
                    Health = 100f,
                    IdleClipSources = new[] { StarterIdleClip, ViewportIdleClip },
                    WalkClipSource = StarterWalkClip,
                    WalkAnimSpeed = 1.6f
                }
            };
        }

        private static Placement[] GetPlacements()
        {
            return new[]
            {
                new Placement { DummyId = "FemaleZombie", Name = "Zombie_Patrol_20m", Position = new Vector3(-9f, 0f, 20f), Patrol = true, PatrolAxis = Vector3.right, PatrolDistance = 3f, PatrolSpeed = 0.8f },
                new Placement { DummyId = "Survivalist", Name = "Soldier_Static_24m", Position = new Vector3(8.5f, 0f, 24f) },
                new Placement { DummyId = "Survivalist", Name = "Soldier_Patrol_35m", Position = new Vector3(-5f, 0f, 35f), Patrol = true, PatrolAxis = Vector3.right, PatrolDistance = 4f, PatrolSpeed = 1.4f },
                new Placement { DummyId = "FemaleZombie", Name = "Zombie_Static_29m", Position = new Vector3(4f, 0f, 29.5f) },
                new Placement { DummyId = "SurvivalistB", Name = "Soldier_Static_21m", Position = new Vector3(12f, 0f, 21f) }
            };
        }

        [MenuItem("Tools/VR FPS Setup/6. Build Enemy Dummies (Zombie, Soldier)", priority = 6)]
        public static void BuildDummiesMenu()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != PrototypeScenePath && File.Exists(Path.GetFullPath(PrototypeScenePath)))
            {
                scene = EditorSceneManager.OpenScene(PrototypeScenePath, OpenSceneMode.Single);
            }

            var scoreboard = Object.FindFirstObjectByType<ShootingRangeScoreboard>();
            int placed = PlaceDummiesInScene(scoreboard);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log($"[EnemyDummySetup] Placed {placed} enemy dummies in '{scene.path}'.");
        }

        /// <summary>Builds the dummy prefabs and (re)places them under an "Enemies" root in the active scene.</summary>
        public static int PlaceDummiesInScene(ShootingRangeScoreboard scoreboard)
        {
            var prefabs = BuildAllPrefabs();

            GameObject existing = GameObject.Find(EnemiesRootName);
            if (existing != null) Object.DestroyImmediate(existing);
            var root = new GameObject(EnemiesRootName);

            int placed = 0;
            foreach (Placement pl in GetPlacements())
            {
                if (!prefabs.TryGetValue(pl.DummyId, out GameObject prefab) || prefab == null) continue;

                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
                instance.name = pl.Name;
                Vector3 toPlayer = PlayerSpawn - pl.Position;
                toPlayer.y = 0f;
                instance.transform.SetPositionAndRotation(pl.Position, Quaternion.LookRotation(toPlayer.normalized, Vector3.up));

                var dummy = instance.GetComponent<HumanoidTargetDummy>();
                dummy.SetScoreboard(scoreboard);
                DummySpec spec = FindSpec(pl.DummyId);
                dummy.ConfigurePatrol(pl.Patrol, pl.PatrolAxis, pl.PatrolDistance, pl.PatrolSpeed, spec.WalkAnimSpeed > 0f ? spec.WalkAnimSpeed : 1.4f);
                EditorUtility.SetDirty(dummy);
                placed++;
            }
            return placed;
        }

        private static DummySpec FindSpec(string id)
        {
            foreach (DummySpec s in GetSpecs())
            {
                if (s.Id == id) return s;
            }
            return default;
        }

        private static Dictionary<string, GameObject> BuildAllPrefabs()
        {
            EnsureFolder(PrefabFolder);
            EnsureFolder(DataFolder);

            var result = new Dictionary<string, GameObject>();
            foreach (DummySpec spec in GetSpecs())
            {
                string sourcePath = spec.SourcePrefab;
                GameObject source = string.IsNullOrEmpty(sourcePath) ? null : AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
                if (source == null)
                {
                    Debug.LogWarning($"[EnemyDummySetup] Skipping {spec.Id}: source prefab not found.");
                    continue;
                }

                GameObject prefab = BuildDummyPrefab(spec, source);
                if (prefab != null) result[spec.Id] = prefab;
            }
            return result;
        }

        private static GameObject BuildDummyPrefab(DummySpec spec, GameObject source)
        {
            var root = new GameObject($"Dummy_{spec.Id}");
            try
            {
                var model = (GameObject)PrefabUtility.InstantiatePrefab(source, root.transform);
                PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                model.name = "Model";
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;

                // Remove gameplay components that shipped with demo prefabs (controllers, colliders, rigidbodies)
                foreach (MonoBehaviour mb in model.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (mb != null) Object.DestroyImmediate(mb);
                }
                foreach (Component c in model.GetComponentsInChildren<Component>(true))
                {
                    if (c is Collider || c is Rigidbody || c is CharacterController || c is Camera || c is AudioListener)
                    {
                        Object.DestroyImmediate(c);
                    }
                }

                Renderer[] renderers = model.GetComponentsInChildren<Renderer>(true);
                foreach (Renderer r in renderers)
                {
                    if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;
                }

                Bounds bounds = ComputeBounds(root.transform, renderers);
                // Stand the model on the floor
                model.transform.localPosition = new Vector3(0f, -bounds.min.y, 0f);
                bounds.center += new Vector3(0f, -bounds.min.y, 0f);

                Animator animator = model.GetComponent<Animator>();
                Avatar avatar = animator != null && animator.avatar != null ? animator.avatar : FindAvatar(renderers);
                bool humanoid = avatar != null && avatar.isHuman;

                Transform flinchBone = null;
                var hitboxes = new List<Collider>();

                if (humanoid)
                {
                    if (animator == null) animator = model.AddComponent<Animator>();
                    animator.avatar = avatar;
                    animator.applyRootMotion = false;
                    animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                    animator.runtimeAnimatorController = CreateLocomotionController(spec);
                    animator.Rebind();

                    Transform head = animator.GetBoneTransform(HumanBodyBones.Head);
                    Transform neck = animator.GetBoneTransform(HumanBodyBones.Neck);
                    flinchBone = FirstBone(animator, HumanBodyBones.UpperChest, HumanBodyBones.Chest, HumanBodyBones.Spine);

                    float height = bounds.size.y;
                    float s = height / 1.75f;
                    float neckY = neck != null ? root.transform.InverseTransformPoint(neck.position).y
                                               : (head != null ? root.transform.InverseTransformPoint(head.position).y - 0.08f * s : height * 0.84f);

                    hitboxes.Add(AddBodyCapsule(root.transform, neckY, 0.2f * s));
                    if (head != null)
                    {
                        hitboxes.Add(AddHeadSphere(head, head.position + Vector3.up * 0.09f * s, 0.12f * s));
                    }
                }
                else
                {
                    if (animator != null) Object.DestroyImmediate(animator);
                    animator = null;

                    float h = bounds.size.y;
                    hitboxes.Add(AddBodyCapsule(root.transform, h * 0.85f, Mathf.Max(0.12f, Mathf.Min(bounds.extents.x, bounds.extents.z) * 0.9f)));
                    var headAnchor = new GameObject("HeadAnchor").transform;
                    headAnchor.SetParent(root.transform, false);
                    hitboxes.Add(AddHeadSphere(headAnchor, root.transform.TransformPoint(new Vector3(bounds.center.x, h * 0.925f, bounds.center.z)), h * 0.075f));
                }

                var audio = root.AddComponent<AudioSource>();
                audio.spatialBlend = 0.9f;
                audio.playOnAwake = false;

                var dummy = root.AddComponent<HumanoidTargetDummy>();
                dummy.Configure(animator, renderers, flinchBone, hitboxes.ToArray(), spec.Health);

                string path = $"{PrefabFolder}/Dummy_{spec.Id}.prefab";
                return PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static Transform FirstBone(Animator animator, params HumanBodyBones[] bones)
        {
            foreach (HumanBodyBones bone in bones)
            {
                Transform t = animator.GetBoneTransform(bone);
                if (t != null) return t;
            }
            return null;
        }

        private static CapsuleCollider AddBodyCapsule(Transform root, float topY, float radius)
        {
            var go = new GameObject("Hitbox_Body");
            go.transform.SetParent(root, false);
            var capsule = go.AddComponent<CapsuleCollider>();
            capsule.direction = 1;
            capsule.radius = radius;
            capsule.height = Mathf.Max(topY, radius * 2f);
            capsule.center = new Vector3(0f, capsule.height * 0.5f, 0f);
            return capsule;
        }

        private static SphereCollider AddHeadSphere(Transform parent, Vector3 worldCenter, float worldRadius)
        {
            var go = new GameObject("Hitbox_Head");
            go.transform.SetParent(parent, false);
            go.transform.position = worldCenter;
            go.transform.rotation = Quaternion.identity;
            // Cancel inherited bone scale so radius is in world meters
            Vector3 ls = parent.lossyScale;
            float inv = Mathf.Abs(ls.x) > 0.0001f ? 1f / Mathf.Abs(ls.x) : 1f;
            go.transform.localScale = Vector3.one * inv;

            var sphere = go.AddComponent<SphereCollider>();
            sphere.radius = worldRadius;
            go.AddComponent<CriticalHitZone>().Configure(2f);
            return sphere;
        }

        private static RuntimeAnimatorController CreateLocomotionController(DummySpec spec)
        {
            AnimationClip idle = null;
            if (spec.IdleClipSources != null)
            {
                foreach (string src in spec.IdleClipSources)
                {
                    idle = LoadFirstClip(src, 0.5f);
                    if (idle != null) break;
                }
            }
            AnimationClip walk = LoadFirstClip(spec.WalkClipSource, 0.2f);
            if (idle == null && walk == null) return null;

            // Setting loopTime may reimport the source FBX, which replaces its clip objects: reload afterwards
            idle = EnsureLoopAndReload(idle);
            walk = EnsureLoopAndReload(walk);
            if (idle == null && walk == null) return null;

            string path = $"{DataFolder}/Dummy_{spec.Id}_Animator.controller";
            AnimatorController controller = GetOrResetController(path);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);

            if (idle != null && walk != null)
            {
                AnimatorState state = controller.CreateBlendTreeInController("Locomotion", out BlendTree tree, 0);
                tree.blendType = BlendTreeType.Simple1D;
                tree.blendParameter = "Speed";
                tree.useAutomaticThresholds = false;
                tree.AddChild(idle, 0f);
                tree.AddChild(walk, 1f);
                controller.layers[0].stateMachine.defaultState = state;
            }
            else
            {
                AnimatorState state = controller.layers[0].stateMachine.AddState("Idle");
                state.motion = idle != null ? idle : walk;
                controller.layers[0].stateMachine.defaultState = state;
            }

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }

        /// <summary>
        /// Reuses an existing controller asset (keeping its GUID, so prefabs/scenes never hold a dangling reference)
        /// and clears its states, parameters and blend trees; creates it on first run.
        /// </summary>
        internal static AnimatorController GetOrResetController(string path)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (controller == null)
            {
                return AnimatorController.CreateAnimatorControllerAtPath(path);
            }

            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            foreach (ChildAnimatorState s in sm.states) sm.RemoveState(s.state);
            foreach (AnimatorControllerParameter p in controller.parameters) controller.RemoveParameter(p);
            foreach (Object sub in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (sub is BlendTree) Object.DestroyImmediate(sub, true);
            }
            return controller;
        }

        private static AnimationClip LoadFirstClip(string path, float minLength)
        {
            if (string.IsNullOrEmpty(path)) return null;
            foreach (Object obj in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (obj is AnimationClip clip && !clip.name.StartsWith("__preview__") && clip.length >= minLength)
                {
                    return clip;
                }
            }
            return null;
        }

        private static AnimationClip EnsureLoopAndReload(AnimationClip clip)
        {
            if (clip == null) return null;
            string path = AssetDatabase.GetAssetPath(clip);
            string name = clip.name;
            EnsureLoop(clip, path);

            foreach (Object obj in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (obj is AnimationClip c && c.name == name) return c;
            }
            return null;
        }

        private static void EnsureLoop(AnimationClip clip, string path)
        {
            if (AssetImporter.GetAtPath(path) is ModelImporter importer)
            {
                ModelImporterClipAnimation[] clips = importer.clipAnimations;
                if (clips == null || clips.Length == 0) clips = importer.defaultClipAnimations;
                bool dirty = false;
                for (int i = 0; i < clips.Length; i++)
                {
                    if (!clips[i].loopTime) { clips[i].loopTime = true; dirty = true; }
                }
                if (dirty)
                {
                    importer.clipAnimations = clips;
                    importer.SaveAndReimport();
                }
                return;
            }

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            if (!settings.loopTime)
            {
                settings.loopTime = true;
                AnimationUtility.SetAnimationClipSettings(clip, settings);
                EditorUtility.SetDirty(clip);
            }
        }

        private static Avatar FindAvatar(Renderer[] renderers)
        {
            foreach (Renderer r in renderers)
            {
                if (r is SkinnedMeshRenderer smr && smr.sharedMesh != null)
                {
                    string path = AssetDatabase.GetAssetPath(smr.sharedMesh);
                    foreach (Object obj in AssetDatabase.LoadAllAssetsAtPath(path))
                    {
                        if (obj is Avatar a && a.isValid) return a;
                    }
                }
            }
            return null;
        }

        private static Bounds ComputeBounds(Transform reference, Renderer[] renderers)
        {
            bool has = false;
            var b = new Bounds();
            foreach (Renderer r in renderers)
            {
                if (r == null) continue;
                Bounds wb = r.bounds;
                for (int c = 0; c < 8; c++)
                {
                    Vector3 corner = new Vector3(
                        (c & 1) == 0 ? wb.min.x : wb.max.x,
                        (c & 2) == 0 ? wb.min.y : wb.max.y,
                        (c & 4) == 0 ? wb.min.z : wb.max.z);
                    Vector3 local = reference.InverseTransformPoint(corner);
                    if (!has) { b = new Bounds(local, Vector3.zero); has = true; }
                    else b.Encapsulate(local);
                }
            }
            return b;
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
