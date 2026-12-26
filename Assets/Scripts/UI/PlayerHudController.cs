using UnityEngine;
using UnityEngine.UI;
using VRFps.Core;
using VRFps.Player;
using VRFps.Weapons;

namespace VRFps.UI
{
    /// <summary>
    /// Dual-mode HUD controller:
    /// - Desktop: Screen-space crosshair, hitmarker, weapon/ammo readout, and Tab/Esc controls overlay.
    /// - VR (Meta Quest 3S): World-space Left-Wrist diegetic ammo display + Menu-toggled controls card.
    /// </summary>
    public class PlayerHudController : MonoBehaviour
    {
        [Header("Player Systems")]
        [SerializeField] private DualModePlayerRig playerRig;
        [SerializeField] private PlayerInputRouter inputRouter;
        [SerializeField] private WeaponLoadout weaponLoadout;

        [Header("Desktop HUD")]
        [SerializeField] private GameObject desktopCanvasRoot;
        [SerializeField] private Text desktopWeaponText;
        [SerializeField] private Text desktopAmmoText;
        [SerializeField] private Image desktopReloadFill;
        [SerializeField] private GameObject desktopReloadGroup;
        [SerializeField] private Image hitmarkerImage;
        [SerializeField] private GameObject desktopMenuPanel;

        [Header("VR Left-Wrist HUD")]
        [SerializeField] private GameObject vrWristCanvasRoot;
        [SerializeField] private Text vrWeaponText;
        [SerializeField] private Text vrAmmoText;
        [SerializeField] private Image vrReloadFill;
        [SerializeField] private GameObject vrReloadGroup;
        [SerializeField] private GameObject vrMenuPanel;

        private float _hitmarkerTimer;

        public void Configure(
            DualModePlayerRig rig,
            PlayerInputRouter router,
            WeaponLoadout loadout,
            GameObject desktopCanvas,
            Text dWeapon,
            Text dAmmo,
            Image dReloadFill,
            GameObject dReloadGroup,
            Image hitmarker,
            GameObject dMenu,
            GameObject vrCanvas,
            Text vWeapon,
            Text vAmmo,
            Image vReloadFill,
            GameObject vReloadGroup,
            GameObject vMenu)
        {
            playerRig = rig;
            inputRouter = router;
            weaponLoadout = loadout;
            desktopCanvasRoot = desktopCanvas;
            desktopWeaponText = dWeapon;
            desktopAmmoText = dAmmo;
            desktopReloadFill = dReloadFill;
            desktopReloadGroup = dReloadGroup;
            hitmarkerImage = hitmarker;
            desktopMenuPanel = dMenu;
            vrWristCanvasRoot = vrCanvas;
            vrWeaponText = vWeapon;
            vrAmmoText = vAmmo;
            vrReloadFill = vReloadFill;
            vrReloadGroup = vReloadGroup;
            vrMenuPanel = vMenu;
        }

        private void Awake()
        {
            if (playerRig == null) playerRig = GetComponentInParent<DualModePlayerRig>();
            if (inputRouter == null) inputRouter = GetComponentInParent<PlayerInputRouter>();
            if (weaponLoadout == null) weaponLoadout = GetComponentInParent<WeaponLoadout>();
        }

        private void OnEnable()
        {
            if (playerRig != null)
            {
                playerRig.OnControlModeChanged += HandleControlModeChanged;
            }

            if (weaponLoadout != null)
            {
                weaponLoadout.OnActiveWeaponChanged += HandleWeaponChanged;
                weaponLoadout.OnAmmoChanged += HandleAmmoChanged;
                weaponLoadout.OnReloadProgressChanged += HandleReloadChanged;
                weaponLoadout.OnHitConfirmed += HandleHitConfirmed;
            }
        }

        private void OnDisable()
        {
            if (playerRig != null)
            {
                playerRig.OnControlModeChanged -= HandleControlModeChanged;
            }

            if (weaponLoadout != null)
            {
                weaponLoadout.OnActiveWeaponChanged -= HandleWeaponChanged;
                weaponLoadout.OnAmmoChanged -= HandleAmmoChanged;
                weaponLoadout.OnReloadProgressChanged -= HandleReloadChanged;
                weaponLoadout.OnHitConfirmed -= HandleHitConfirmed;
            }
        }

        private void Start()
        {
            if (hitmarkerImage != null)
            {
                hitmarkerImage.enabled = false;
            }

            if (playerRig != null)
            {
                HandleControlModeChanged(playerRig.ActiveMode);
            }

            if (weaponLoadout != null && weaponLoadout.ActiveWeapon != null)
            {
                HandleWeaponChanged(weaponLoadout.ActiveWeapon);
                HandleAmmoChanged(weaponLoadout.ActiveWeapon.CurrentAmmo, weaponLoadout.ActiveWeapon.MagazineSize);
                HandleReloadChanged(weaponLoadout.ActiveWeapon.IsReloading, weaponLoadout.ActiveWeapon.ReloadProgress);
            }
        }

        private void Update()
        {
            if (inputRouter != null)
            {
                bool menuOpen = inputRouter.IsMenuOpen;
                if (desktopMenuPanel != null && desktopMenuPanel.activeSelf != menuOpen)
                {
                    desktopMenuPanel.SetActive(menuOpen);
                }
                if (vrMenuPanel != null && vrMenuPanel.activeSelf != menuOpen)
                {
                    vrMenuPanel.SetActive(menuOpen);
                }
            }

            if (_hitmarkerTimer > 0f)
            {
                _hitmarkerTimer -= Time.deltaTime;
                if (_hitmarkerTimer <= 0f && hitmarkerImage != null)
                {
                    hitmarkerImage.enabled = false;
                }
            }
        }

        private void HandleControlModeChanged(ActiveControlMode mode)
        {
            bool isVR = mode == ActiveControlMode.VR;
            if (desktopCanvasRoot != null) desktopCanvasRoot.SetActive(!isVR);
            if (vrWristCanvasRoot != null) vrWristCanvasRoot.SetActive(isVR);
        }

        private void HandleWeaponChanged(WeaponController weapon)
        {
            string label = weapon != null ? weapon.WeaponName.ToUpperInvariant() : "UNARMED";
            if (desktopWeaponText != null) desktopWeaponText.text = label;
            if (vrWeaponText != null) vrWeaponText.text = label;
        }

        private void HandleAmmoChanged(int current, int max)
        {
            string ammoLabel = $"{current:00} / {max:00}";
            if (desktopAmmoText != null) desktopAmmoText.text = ammoLabel;
            if (vrAmmoText != null) vrAmmoText.text = ammoLabel;
        }

        private void HandleReloadChanged(bool reloading, float progress)
        {
            float clamped = Mathf.Clamp01(progress);

            if (desktopReloadGroup != null) desktopReloadGroup.SetActive(reloading);
            if (desktopReloadFill != null)
            {
                desktopReloadFill.rectTransform.anchorMax = new Vector2(clamped, 1f);
            }

            if (vrReloadGroup != null) vrReloadGroup.SetActive(reloading);
            if (vrReloadFill != null)
            {
                vrReloadFill.rectTransform.anchorMax = new Vector2(clamped, 1f);
            }
        }

        private void HandleHitConfirmed(bool isCritical)
        {
            if (hitmarkerImage == null) return;
            hitmarkerImage.color = isCritical ? new Color(1f, 0.35f, 0.15f, 1f) : Color.white;
            hitmarkerImage.enabled = true;
            _hitmarkerTimer = 0.12f;
        }
    }
}
