using UnityEngine;

namespace VRFps.Weapons
{
    [CreateAssetMenu(fileName = "NewWeaponConfig", menuName = "VR FPS/Weapon Config")]
    public class WeaponConfig : ScriptableObject
    {
        [Header("Identity")]
        public string weaponName = "Tactical Pistol";

        [Header("Firing")]
        public bool isAutomatic = false;
        [Tooltip("Shots per second.")]
        public float fireRate = 5.5f;
        public float damage = 35f;
        public float maxRange = 120f;
        public float hipSpreadDegrees = 0.8f;
        public float adsSpreadDegrees = 0.15f;

        [Header("Ammo & Reload")]
        public int magazineSize = 15;
        public float reloadDuration = 1.35f;

        [Header("Procedural Recoil & Feel")]
        public float recoilKickBack = 0.055f;
        public float recoilKickUpDegrees = 4.5f;
        public float recoilReturnSpeed = 14f;

        [Header("Visuals & Audio")]
        public Color tracerColor = new Color(1f, 0.85f, 0.35f, 1f);
        public float tracerDuration = 0.055f;
        public float fireSoundPitch = 1.0f;
        public AudioClip fireClipOverride;
        public AudioClip reloadClipOverride;
        public AudioClip emptyClipOverride;

        [Header("Dual-Mode Mount Offsets")]
        public Vector3 desktopHipPosition = new Vector3(0.22f, -0.20f, 0.46f);
        public Vector3 desktopAdsPosition = new Vector3(0.0f, -0.115f, 0.34f);
        public Vector3 vrGripPositionOffset = new Vector3(0.0f, -0.02f, 0.04f);
        public Vector3 vrGripRotationOffset = new Vector3(12f, 0f, 0f);
    }
}
