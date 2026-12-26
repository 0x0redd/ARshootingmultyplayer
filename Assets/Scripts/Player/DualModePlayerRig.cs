using System;
using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR;
using VRFps.Core;

namespace VRFps.Player
{
    /// <summary>
    /// Automatically detects an active XR headset (Meta Quest 3S via Link/Air Link or Standalone APK)
    /// and seamlessly configures the rig for VR, or falls back to standard PC FPS controls when no headset is active.
    /// </summary>
    public class DualModePlayerRig : MonoBehaviour
    {
        [Header("Mode Selection")]
        [SerializeField] private ControlModePreference modePreference = ControlModePreference.Auto;

        [Header("Rig References")]
        [SerializeField] private XROrigin xrOrigin;
        [SerializeField] private Transform cameraOffset;
        [SerializeField] private Camera playerCamera;
        [SerializeField] private TrackedPoseDriver headPoseDriver;
        [SerializeField] private Transform leftHandAnchor;
        [SerializeField] private TrackedPoseDriver leftHandPoseDriver;
        [SerializeField] private GameObject leftHandVisual;
        [SerializeField] private Transform rightHandAnchor;
        [SerializeField] private TrackedPoseDriver rightHandPoseDriver;
        [SerializeField] private GameObject rightHandVisual;

        [Header("Weapon & HUD Mounts")]
        [SerializeField] private Transform desktopWeaponAnchor;
        [SerializeField] private Transform vrWeaponAnchor;
        [SerializeField] private Transform weaponMountRoot;
        [SerializeField] private Transform vrWristHudAnchor;

        [Header("Components")]
        [SerializeField] private PlayerInputRouter inputRouter;

        [Header("Camera Defaults")]
        [SerializeField] private float desktopFieldOfView = 75f;
        [SerializeField] private float vrDefaultCameraOffsetY = 0f;

        private readonly List<XRDisplaySubsystem> _displaySubsystems = new List<XRDisplaySubsystem>();
        private ActiveControlMode _activeMode = ActiveControlMode.Desktop;
        private bool _initialized;

        public event Action<ActiveControlMode> OnControlModeChanged;

        public ActiveControlMode ActiveMode => _activeMode;
        public ControlModePreference ModePreference => modePreference;
        public Transform CameraOffset => cameraOffset;
        public Camera PlayerCamera => playerCamera;
        public Transform LeftHandAnchor => leftHandAnchor;
        public Transform RightHandAnchor => rightHandAnchor;
        public Transform DesktopWeaponAnchor => desktopWeaponAnchor;
        public Transform VRWeaponAnchor => vrWeaponAnchor;
        public Transform WeaponMountRoot => weaponMountRoot;
        public Transform VRWristHudAnchor => vrWristHudAnchor;
        public float DesktopFieldOfView => desktopFieldOfView;

        public void ConfigureReferences(
            Transform camOffset,
            Camera cam,
            TrackedPoseDriver headDriver,
            Transform leftHand,
            TrackedPoseDriver leftDriver,
            GameObject leftVisual,
            Transform rightHand,
            TrackedPoseDriver rightDriver,
            GameObject rightVisual,
            Transform desktopWeapon,
            Transform vrWeapon,
            Transform weaponRoot,
            Transform wristHud,
            PlayerInputRouter router)
        {
            cameraOffset = camOffset;
            playerCamera = cam;
            headPoseDriver = headDriver;
            leftHandAnchor = leftHand;
            leftHandPoseDriver = leftDriver;
            leftHandVisual = leftVisual;
            rightHandAnchor = rightHand;
            rightHandPoseDriver = rightDriver;
            rightHandVisual = rightVisual;
            desktopWeaponAnchor = desktopWeapon;
            vrWeaponAnchor = vrWeapon;
            weaponMountRoot = weaponRoot;
            vrWristHudAnchor = wristHud;
            inputRouter = router;
        }

        private void Awake()
        {
            if (xrOrigin == null)
            {
                xrOrigin = GetComponent<XROrigin>();
            }
            if (inputRouter == null)
            {
                inputRouter = GetComponent<PlayerInputRouter>();
            }
        }

        private void Start()
        {
            ApplyControlMode(DetermineTargetMode(), forceNotify: true);
        }

        private void Update()
        {
            if (modePreference != ControlModePreference.Auto)
            {
                return;
            }

            ActiveControlMode detected = IsXRDeviceRunning() ? ActiveControlMode.VR : ActiveControlMode.Desktop;
            if (detected != _activeMode)
            {
                ApplyControlMode(detected, forceNotify: false);
            }
        }

        public void SetModePreference(ControlModePreference preference)
        {
            modePreference = preference;
            ApplyControlMode(DetermineTargetMode(), forceNotify: true);
        }

        private ActiveControlMode DetermineTargetMode()
        {
            switch (modePreference)
            {
                case ControlModePreference.ForceDesktop:
                    return ActiveControlMode.Desktop;
                case ControlModePreference.ForceVR:
                    return ActiveControlMode.VR;
                default:
                    return IsXRDeviceRunning() ? ActiveControlMode.VR : ActiveControlMode.Desktop;
            }
        }

        private bool IsXRDeviceRunning()
        {
            if (XRSettings.isDeviceActive)
            {
                return true;
            }

            _displaySubsystems.Clear();
            SubsystemManager.GetSubsystems(_displaySubsystems);
            for (int i = 0; i < _displaySubsystems.Count; i++)
            {
                if (_displaySubsystems[i] != null && _displaySubsystems[i].running)
                {
                    return true;
                }
            }

            return false;
        }

        private void ApplyControlMode(ActiveControlMode newMode, bool forceNotify)
        {
            if (_initialized && newMode == _activeMode && !forceNotify)
            {
                return;
            }

            _initialized = true;
            _activeMode = newMode;
            bool isVR = _activeMode == ActiveControlMode.VR;

            if (xrOrigin != null) xrOrigin.enabled = isVR;
            if (headPoseDriver != null) headPoseDriver.enabled = isVR;
            if (leftHandPoseDriver != null) leftHandPoseDriver.enabled = isVR;
            if (rightHandPoseDriver != null) rightHandPoseDriver.enabled = isVR;

            if (leftHandVisual != null) leftHandVisual.SetActive(isVR);
            if (rightHandVisual != null) rightHandVisual.SetActive(isVR);

            if (playerCamera != null)
            {
                playerCamera.nearClipPlane = isVR ? 0.05f : 0.015f;
                if (!isVR)
                {
                    playerCamera.transform.localPosition = Vector3.zero;
                    playerCamera.transform.localRotation = Quaternion.identity;
                    playerCamera.fieldOfView = desktopFieldOfView;
                }
            }

            if (cameraOffset != null && isVR)
            {
                cameraOffset.localPosition = new Vector3(0f, vrDefaultCameraOffsetY, 0f);
                cameraOffset.localRotation = Quaternion.identity;
            }

            AttachWeaponMount(isVR);

            if (inputRouter != null)
            {
                inputRouter.SetActiveControlMode(_activeMode);
            }

            Debug.Log($"[DualModePlayerRig] Active control mode: {_activeMode}", this);
            OnControlModeChanged?.Invoke(_activeMode);
        }

        private void AttachWeaponMount(bool isVR)
        {
            if (weaponMountRoot == null)
            {
                return;
            }

            Transform targetParent = isVR ? vrWeaponAnchor : desktopWeaponAnchor;
            if (targetParent == null)
            {
                return;
            }

            weaponMountRoot.SetParent(targetParent, worldPositionStays: false);
            weaponMountRoot.localPosition = Vector3.zero;
            weaponMountRoot.localRotation = Quaternion.identity;
            weaponMountRoot.localScale = Vector3.one;
        }
    }
}
