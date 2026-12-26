using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using VRFps.Weapons;

namespace VRFps.Editor
{
    /// <summary>
    /// Builds desktop FPS arms for weapons that ship without arms, from the Survivalist pack's FPS arms rig:
    ///   1. instantiates the rig under the weapon (so it follows ADS / recoil / bob) and keeps only the gloved
    ///      arms + sleeves meshes,
    ///   2. poses the fingers into a grip through the humanoid avatar (trigger finger looser on the right hand),
    ///   3. measures each hand's palm frame (palm contact point, finger direction, palm normal) and elbow hinge,
    ///   4. places the rig so the character's eyes sit on the player camera at hip,
    ///   5. adds <see cref="ViewmodelArmsIK"/> with RightHandTarget / LeftHandTarget / LeftHandMagTarget and bakes
    ///      the solved pose into the prefab.
    /// </summary>
    public static class ViewmodelArmsBuilder
    {
        public const string ArmsPrefabPath = "Assets/Survivalist/Prefab/FPS_Survivalist (1).prefab";

        private static readonly string[] KeptRenderers =
        {
            "SK_Miliary_FPS_Arms_Gloves1",
            "SK_Miliary_Military_FPS_Shirt3"
        };

        /// <summary>Eye position relative to the head bone, in character space (up, forward).</summary>
        private static readonly Vector3 EyeFromHead = new Vector3(0f, 0.08f, 0.11f);

        /// <summary>
        /// Shoulders are brought this far forward of the anatomical pose (a hunched, shouldered stance) so the support
        /// hand reaches a rifle handguard without locking the elbow. They stay behind the camera, out of view.
        /// </summary>
        private const float ShoulderForward = 0.05f;

        public struct GripTargets
        {
            public Pose RightPalm;   // weapon-local palm frames (forward = wrist->knuckles, up = out of palm)
            public Pose LeftPalm;
            public Pose LeftMagPalm;
            public Transform[] MagazineParts;
        }

        public static ViewmodelArmsIK Build(WeaponController weapon, Vector3 hipPosition, GripTargets grips, out Renderer[] armRenderers)
        {
            armRenderers = new Renderer[0];
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(ArmsPrefabPath);
            if (source == null)
            {
                Debug.LogWarning($"[ViewmodelArms] '{ArmsPrefabPath}' not found: {weapon.name} gets no arms.");
                return null;
            }

            Transform weaponRoot = weapon.transform;
            var arms = (GameObject)PrefabUtility.InstantiatePrefab(source, weaponRoot);
            PrefabUtility.UnpackPrefabInstance(arms, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            arms.name = "ViewmodelArms";
            arms.transform.localPosition = Vector3.zero;
            arms.transform.localRotation = Quaternion.identity;
            arms.transform.localScale = Vector3.one;

            Animator animator = arms.GetComponent<Animator>();
            if (animator == null || animator.avatar == null || !animator.avatar.isHuman)
            {
                Debug.LogWarning($"[ViewmodelArms] {ArmsPrefabPath} has no humanoid avatar: {weapon.name} gets no arms.");
                Object.DestroyImmediate(arms);
                return null;
            }

            PoseFingers(animator);

            Transform head = animator.GetBoneTransform(HumanBodyBones.Head);
            var right = new ViewmodelArmsIK.ArmChain
            {
                upperArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm),
                lowerArm = animator.GetBoneTransform(HumanBodyBones.RightLowerArm),
                hand = animator.GetBoneTransform(HumanBodyBones.RightHand),
                elbowHint = new Vector3(0.7f, -1f, -0.35f)
            };
            var left = new ViewmodelArmsIK.ArmChain
            {
                upperArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm),
                lowerArm = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm),
                hand = animator.GetBoneTransform(HumanBodyBones.LeftHand),
                elbowHint = new Vector3(-1f, -0.75f, 0f)
            };

            // Face the character along the weapon (+Z) with its up on +Y, then put its eyes on the camera.
            Vector3 shoulderRight = (right.upperArm.position - left.upperArm.position).normalized;
            Vector3 charUp = (head.position - animator.GetBoneTransform(HumanBodyBones.Hips).position).normalized;
            Vector3 charForward = Vector3.Cross(shoulderRight, charUp).normalized;
            Quaternion toWeapon = Quaternion.LookRotation(weaponRoot.forward, weaponRoot.up) *
                                  Quaternion.Inverse(Quaternion.LookRotation(charForward, charUp));
            arms.transform.rotation = toWeapon * arms.transform.rotation;

            Vector3 eyeWorld = head.position + weaponRoot.TransformVector(EyeFromHead);
            Vector3 cameraWorld = weaponRoot.TransformPoint(-hipPosition);
            arms.transform.position += cameraWorld - eyeWorld + weaponRoot.forward * ShoulderForward;

            CalibrateHand(right, animator, isLeft: false);
            CalibrateHand(left, animator, isLeft: true);

            // Only the gloved FPS arms + sleeves are drawn; the rest of the body is removed.
            var kept = new List<Renderer>();
            foreach (Renderer r in arms.GetComponentsInChildren<Renderer>(true))
            {
                if (System.Array.IndexOf(KeptRenderers, r.gameObject.name) >= 0)
                {
                    // The pack ships the gloved FPS arms as an inactive variant: switch it (and its parents) on.
                    for (Transform t = r.transform; t != null && t != arms.transform.parent; t = t.parent)
                    {
                        t.gameObject.SetActive(true);
                    }
                    r.enabled = true;
                    kept.Add(r);
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;
                }
                else if (r.transform.childCount == 0)
                {
                    Object.DestroyImmediate(r.gameObject);
                }
                else
                {
                    Object.DestroyImmediate(r);
                }
            }
            Object.DestroyImmediate(animator);
            armRenderers = kept.ToArray();

            right.target = CreateTarget(weaponRoot, "RightHandTarget", grips.RightPalm);
            left.target = CreateTarget(weaponRoot, "LeftHandTarget", grips.LeftPalm);
            Transform magTarget = CreateTarget(weaponRoot, "LeftHandMagTarget", grips.LeftMagPalm);

            var ik = arms.AddComponent<ViewmodelArmsIK>();
            ik.Configure(weapon, armRenderers, right, left, magTarget, grips.MagazineParts ?? new Transform[0]);
            ik.Solve();
            return ik;
        }

        /// <summary>Grip pose through the avatar muscles (-1 = curled, +1 = stretched).</summary>
        private static void PoseFingers(Animator animator)
        {
            var handler = new HumanPoseHandler(animator.avatar, animator.transform);
            var pose = new HumanPose();
            handler.GetHumanPose(ref pose);

            string[] names = HumanTrait.MuscleName;
            for (int i = 0; i < names.Length; i++)
            {
                string n = names[i];
                bool isRight = n.StartsWith("Right ");
                bool isLeft = n.StartsWith("Left ");
                if (!isRight && !isLeft) continue;

                // Rest pose close to holding a gun: arms down/forward, elbows clearly bent. The IK starts from it
                // every frame, and the bend tells it which way the elbow hinge opens.
                if (n.EndsWith("Forearm Stretch")) { pose.muscles[i] = -0.55f; continue; }
                if (n.EndsWith("Arm Down-Up")) { pose.muscles[i] = -0.35f; continue; }
                if (n.EndsWith("Arm Front-Back")) { pose.muscles[i] = 0.6f; continue; }
                if (n.EndsWith("Forearm Twist In-Out")) { pose.muscles[i] = 0f; continue; }

                bool spread = n.EndsWith("Spread");
                if (n.Contains(" Thumb "))
                {
                    pose.muscles[i] = spread ? 0.2f : -0.35f;
                }
                else if (n.Contains(" Index ") && isRight)
                {
                    pose.muscles[i] = spread ? 0f : 0.25f; // trigger finger resting along the frame
                }
                else if (n.Contains(" Index ") || n.Contains(" Middle ") || n.Contains(" Ring ") || n.Contains(" Little "))
                {
                    pose.muscles[i] = spread ? 0f : (isRight ? -0.75f : -0.6f);
                }
            }

            handler.SetHumanPose(ref pose);
            handler.Dispose();
        }

        /// <summary>
        /// Palm frame in hand-bone space: forward = wrist -> middle knuckle, up = out of the palm (the side the
        /// curled fingers close towards), origin = palm surface centre. Also the elbow hinge axis and rest pose.
        /// </summary>
        private static void CalibrateHand(ViewmodelArmsIK.ArmChain chain, Animator animator, bool isLeft)
        {
            Transform hand = chain.hand;
            Transform middle1 = animator.GetBoneTransform(isLeft ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal);
            Transform middle3 = animator.GetBoneTransform(isLeft ? HumanBodyBones.LeftMiddleDistal : HumanBodyBones.RightMiddleDistal);
            Transform index1 = animator.GetBoneTransform(isLeft ? HumanBodyBones.LeftIndexProximal : HumanBodyBones.RightIndexProximal);
            Transform little1 = animator.GetBoneTransform(isLeft ? HumanBodyBones.LeftLittleProximal : HumanBodyBones.RightLittleProximal);

            Vector3 fingerDir = (middle1.position - hand.position).normalized;
            Vector3 palmNormal = middle3 != null ? Vector3.ProjectOnPlane(middle3.position - middle1.position, fingerDir) : Vector3.zero;
            if (palmNormal.sqrMagnitude < 1e-6f && index1 != null && little1 != null)
            {
                // Fallback for open hands: normal of the knuckle line (sign: thumb side is towards the body midline)
                palmNormal = Vector3.Cross(index1.position - little1.position, fingerDir) * (isLeft ? -1f : 1f);
            }
            palmNormal.Normalize();

            float palmDepth = Vector3.Distance(hand.position, middle1.position);
            Vector3 palmCentre = Vector3.Lerp(hand.position, middle1.position, 0.6f) + palmNormal * Mathf.Max(0.012f, palmDepth * 0.18f);

            Quaternion invHand = Quaternion.Inverse(hand.rotation);
            chain.palmLocalPosition = invHand * (palmCentre - hand.position);
            chain.palmLocalRotation = invHand * Quaternion.LookRotation(fingerDir, palmNormal);

            Vector3 a = chain.upperArm.position, b = chain.lowerArm.position, c = hand.position;
            Vector3 hinge = Vector3.Cross(b - a, c - b);
            chain.elbowAxisLocal = hinge.sqrMagnitude > 1e-8f
                ? chain.lowerArm.InverseTransformDirection(hinge.normalized)
                : Vector3.forward;

            chain.upperRest = chain.upperArm.localRotation;
            chain.lowerRest = chain.lowerArm.localRotation;
            chain.handRest = hand.localRotation;
        }

        private static Transform CreateTarget(Transform weaponRoot, string name, Pose localPose)
        {
            var t = new GameObject(name).transform;
            t.SetParent(weaponRoot, false);
            t.localPosition = localPose.position;
            t.localRotation = localPose.rotation;
            return t;
        }
    }
}
