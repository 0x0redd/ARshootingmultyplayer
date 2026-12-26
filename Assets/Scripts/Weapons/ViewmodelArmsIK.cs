using UnityEngine;

namespace VRFps.Weapons
{
    /// <summary>
    /// Two-hand IK for desktop viewmodel arms on weapons that ship without arms (the Asset Store guns).
    /// The arms rig is a child of the weapon, so it follows ADS, recoil and walk bob for free; every frame the
    /// arm bones are reset to their baked rest pose and each hand is solved onto its target:
    ///   - <see cref="ArmChain.target"/> is a palm frame on the gun: position = where the palm touches the gun,
    ///     blue axis (forward) = wrist-to-knuckles direction, green axis (up) = out of the palm.
    ///     Move/rotate RightHandTarget / LeftHandTarget in the inspector to hand-tune a grip.
    ///   - During a procedural reload (weapon without a Reload animation) the left hand travels to
    ///     LeftHandMagTarget, pulls the magazine down out of view, brings a fresh one back and returns.
    /// Hidden and skipped in VR (the arm renderers are registered as the weapon's embedded FPS arms).
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class ViewmodelArmsIK : MonoBehaviour
    {
        [System.Serializable]
        public class ArmChain
        {
            public Transform upperArm;
            public Transform lowerArm;
            public Transform hand;
            [Tooltip("Palm frame on the gun. Blue = wrist-to-knuckles, green = out of the palm.")]
            public Transform target;
            [Tooltip("Direction (arms-root space) the elbow should point towards, from the shoulder.")]
            public Vector3 elbowHint = new Vector3(0.6f, -1f, -0.3f);

            // Baked by the setup tool from the rig — not meant to be edited by hand.
            public Vector3 palmLocalPosition;
            public Quaternion palmLocalRotation = Quaternion.identity;
            public Vector3 elbowAxisLocal = Vector3.forward;
            public Quaternion upperRest = Quaternion.identity;
            public Quaternion lowerRest = Quaternion.identity;
            public Quaternion handRest = Quaternion.identity;

            /// <summary>Distance (m) between the wrist goal and the solved wrist after the last solve.</summary>
            [System.NonSerialized] public float lastError;
        }

        [SerializeField] private WeaponController weapon;
        [SerializeField] private Renderer[] armRenderers;
        [SerializeField] private ArmChain right = new ArmChain();
        [SerializeField] private ArmChain left = new ArmChain { elbowHint = new Vector3(-0.7f, -1f, -0.1f) };

        [Header("Procedural Reload (weapons without a Reload animation)")]
        [Tooltip("Palm frame where the left hand grabs the magazine.")]
        [SerializeField] private Transform leftHandMagTarget;
        [Tooltip("Magazine meshes that travel with the left hand during a reload (optional).")]
        [SerializeField] private Transform[] magazineParts;
        [Tooltip("How far (weapon space) the hand pulls the magazine down and back, out of view.")]
        [SerializeField] private Vector3 magazineDropOffset = new Vector3(-0.06f, -0.30f, -0.05f);

        private Pose[] _magRestLocal;
        private Pose[] _magOffsetFromHand;
        private bool _magDetached;

        public ArmChain Right => right;
        public ArmChain Left => left;

        public void Configure(WeaponController owner, Renderer[] renderers, ArmChain rightArm, ArmChain leftArm,
            Transform magTarget, Transform[] magParts)
        {
            weapon = owner;
            armRenderers = renderers;
            right = rightArm;
            left = leftArm;
            leftHandMagTarget = magTarget;
            magazineParts = magParts;
        }

        private void Awake()
        {
            if (weapon == null) weapon = GetComponentInParent<WeaponController>();
            CacheMagazineRest();
        }

        private void OnDisable()
        {
            RestoreMagazine();
        }

        private void LateUpdate()
        {
            if (!ArmsVisible()) return;
            Solve();
        }

        private bool ArmsVisible()
        {
            if (armRenderers == null || armRenderers.Length == 0) return true;
            foreach (Renderer r in armRenderers)
            {
                if (r != null && r.enabled) return true;
            }
            return false;
        }

        /// <summary>Solves both arms for the current weapon pose (also called by the setup tool to bake the pose).</summary>
        public void Solve()
        {
            if (right.target != null) SolveChain(right, new Pose(right.target.position, right.target.rotation));

            if (left.target != null)
            {
                Pose leftPose = new Pose(left.target.position, left.target.rotation);
                float progress = (weapon != null && weapon.IsReloading && weapon.UsesProceduralReload) ? weapon.ReloadProgress : -1f;
                if (progress >= 0f && leftHandMagTarget != null)
                {
                    leftPose = EvaluateReloadPose(progress, leftPose);
                }
                else if (_magDetached)
                {
                    RestoreMagazine();
                }

                SolveChain(left, leftPose);
            }
        }

        /// <summary>
        /// Reload timeline: 0-.18 hand to magazine, .18-.42 pull down out of view, .42-.56 swap (off screen),
        /// .56-.80 insert the fresh magazine, .80-1 hand back to the handguard. The magazine follows .18-.80.
        /// </summary>
        private Pose EvaluateReloadPose(float p, Pose handguard)
        {
            Transform w = weapon != null ? weapon.transform : transform.parent;
            Pose mag = new Pose(leftHandMagTarget.position, leftHandMagTarget.rotation);
            Vector3 dropWorld = w.TransformVector(magazineDropOffset);
            Pose down = new Pose(mag.position + dropWorld, mag.rotation * Quaternion.Euler(25f, -10f, 20f));

            Pose pose;
            if (p < 0.18f) pose = Lerp(handguard, mag, Smooth(p / 0.18f));
            else if (p < 0.42f) pose = Lerp(mag, down, Smooth((p - 0.18f) / 0.24f));
            else if (p < 0.56f) pose = down;
            else if (p < 0.80f) pose = Lerp(down, mag, Smooth((p - 0.56f) / 0.24f));
            else pose = Lerp(mag, handguard, Smooth((p - 0.80f) / 0.20f));

            bool carryMag = p >= 0.18f && p < 0.80f;
            if (carryMag) MoveMagazineWithHand(pose, mag);
            else if (_magDetached) RestoreMagazine();

            return pose;
        }

        private void MoveMagazineWithHand(Pose handPose, Pose magGrabPose)
        {
            if (magazineParts == null || magazineParts.Length == 0) return;
            if (_magRestLocal == null || _magRestLocal.Length != magazineParts.Length) CacheMagazineRest();

            if (!_magDetached)
            {
                // Offset of every magazine part from the grab frame, measured with the magazine seated.
                _magOffsetFromHand = new Pose[magazineParts.Length];
                for (int i = 0; i < magazineParts.Length; i++)
                {
                    Transform part = magazineParts[i];
                    if (part == null) continue;
                    Quaternion inv = Quaternion.Inverse(magGrabPose.rotation);
                    _magOffsetFromHand[i] = new Pose(inv * (part.position - magGrabPose.position), inv * part.rotation);
                }
                _magDetached = true;
            }

            for (int i = 0; i < magazineParts.Length; i++)
            {
                Transform part = magazineParts[i];
                if (part == null) continue;
                Pose o = _magOffsetFromHand[i];
                part.SetPositionAndRotation(handPose.position + handPose.rotation * o.position, handPose.rotation * o.rotation);
            }
        }

        private void CacheMagazineRest()
        {
            if (magazineParts == null) return;
            _magRestLocal = new Pose[magazineParts.Length];
            for (int i = 0; i < magazineParts.Length; i++)
            {
                if (magazineParts[i] != null)
                {
                    _magRestLocal[i] = new Pose(magazineParts[i].localPosition, magazineParts[i].localRotation);
                }
            }
        }

        private void RestoreMagazine()
        {
            if (magazineParts != null && _magRestLocal != null && _magRestLocal.Length == magazineParts.Length)
            {
                for (int i = 0; i < magazineParts.Length; i++)
                {
                    if (magazineParts[i] == null) continue;
                    magazineParts[i].localPosition = _magRestLocal[i].position;
                    magazineParts[i].localRotation = _magRestLocal[i].rotation;
                }
            }
            _magDetached = false;
        }

        private void SolveChain(ArmChain c, Pose palm)
        {
            if (c.upperArm == null || c.lowerArm == null || c.hand == null) return;

            c.upperArm.localRotation = c.upperRest;
            c.lowerArm.localRotation = c.lowerRest;
            c.hand.localRotation = c.handRest;

            Quaternion handRot = palm.rotation * Quaternion.Inverse(c.palmLocalRotation);
            Vector3 wristGoal = palm.position - handRot * c.palmLocalPosition;

            Vector3 a = c.upperArm.position;
            Vector3 b = c.lowerArm.position;
            Vector3 w = c.hand.position;
            float upperLen = (b - a).magnitude;
            float lowerLen = (w - b).magnitude;

            Vector3 toGoal = wristGoal - a;
            float dist = toGoal.magnitude;
            if (dist < 1e-5f || upperLen < 1e-5f || lowerLen < 1e-5f) return;
            Vector3 dir = toGoal / dist;
            float reach = Mathf.Clamp(dist, Mathf.Abs(upperLen - lowerLen) + 1e-4f, (upperLen + lowerLen) * 0.9995f);

            Vector3 hint = transform.TransformDirection(c.elbowHint);
            Vector3 pole = Vector3.ProjectOnPlane(hint, dir);
            if (pole.sqrMagnitude < 1e-8f) pole = Vector3.ProjectOnPlane(b - a, dir);
            pole.Normalize();

            float cosA = Mathf.Clamp((upperLen * upperLen + reach * reach - lowerLen * lowerLen) / (2f * upperLen * reach), -1f, 1f);
            float sinA = Mathf.Sqrt(1f - cosA * cosA);
            Vector3 elbow = a + dir * (upperLen * cosA) + pole * (upperLen * sinA);
            Vector3 wrist = a + dir * reach;

            // 1. Aim the upper arm at the new elbow position.
            c.upperArm.rotation = Quaternion.FromToRotation(b - a, elbow - a) * c.upperArm.rotation;

            // 2. Roll the upper arm so the elbow hinge lies across the bend plane (keeps the joint from twisting).
            Vector3 boneDir = (elbow - a).normalized;
            Vector3 desiredAxis = Vector3.ProjectOnPlane(Vector3.Cross(elbow - a, wrist - elbow), boneDir);
            Vector3 currentAxis = Vector3.ProjectOnPlane(c.lowerArm.TransformDirection(c.elbowAxisLocal), boneDir);
            if (desiredAxis.sqrMagnitude > 1e-8f && currentAxis.sqrMagnitude > 1e-8f)
            {
                float roll = Vector3.SignedAngle(currentAxis, desiredAxis, boneDir);
                c.upperArm.rotation = Quaternion.AngleAxis(roll, boneDir) * c.upperArm.rotation;
            }

            // 3. Aim the forearm at the wrist goal.
            Vector3 elbowNow = c.lowerArm.position;
            c.lowerArm.rotation = Quaternion.FromToRotation(c.hand.position - elbowNow, wrist - elbowNow) * c.lowerArm.rotation;

            // 4. Hand orientation from the palm frame.
            c.hand.rotation = handRot;
            c.lastError = Vector3.Distance(wristGoal, c.hand.position);
        }

        /// <summary>Distance between where the solved hand bone is and where its target asks it to be (metres).</summary>
        public float HandError(ArmChain c)
        {
            if (c == null || c.hand == null || c.target == null) return -1f;
            Quaternion handRot = c.target.rotation * Quaternion.Inverse(c.palmLocalRotation);
            Vector3 wristGoal = c.target.position - handRot * c.palmLocalPosition;
            return Vector3.Distance(wristGoal, c.hand.position);
        }

        private static float Smooth(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        private static Pose Lerp(Pose a, Pose b, float t)
        {
            return new Pose(Vector3.Lerp(a.position, b.position, t), Quaternion.Slerp(a.rotation, b.rotation, t));
        }
    }
}
