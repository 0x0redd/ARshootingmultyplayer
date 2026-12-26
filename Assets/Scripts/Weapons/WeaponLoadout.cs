using System;
using System.Collections.Generic;
using UnityEngine;
using VRFps.Core;
using VRFps.Player;

namespace VRFps.Weapons
{
    /// <summary>
    /// Manages equipped weapons, switching (PC 1/2/Q/Scroll or VR Left X/Y),
    /// and forwards PlayerInputFrame to the active WeaponController.
    /// </summary>
    public class WeaponLoadout : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private DualModePlayerRig playerRig;
        [SerializeField] private PlayerInputRouter inputRouter;
        [SerializeField] private FPSPlayerMotor playerMotor;

        [Header("Weapons")]
        [SerializeField] private List<WeaponController> weapons = new List<WeaponController>();
        [SerializeField] private int startingWeaponIndex = 0;

        private int _activeIndex = -1;

        public event Action<WeaponController> OnActiveWeaponChanged;
        public event Action<int, int> OnAmmoChanged;
        public event Action<bool, float> OnReloadProgressChanged;
        public event Action<bool> OnHitConfirmed;

        public WeaponController ActiveWeapon =>
            (_activeIndex >= 0 && _activeIndex < weapons.Count) ? weapons[_activeIndex] : null;
        public int ActiveIndex => _activeIndex;
        public int WeaponCount => weapons.Count;

        public void Configure(
            DualModePlayerRig rig,
            PlayerInputRouter router,
            FPSPlayerMotor motor,
            List<WeaponController> weaponList)
        {
            playerRig = rig;
            inputRouter = router;
            playerMotor = motor;
            weapons = weaponList ?? new List<WeaponController>();
        }

        private void Awake()
        {
            if (playerRig == null) playerRig = GetComponent<DualModePlayerRig>();
            if (inputRouter == null) inputRouter = GetComponent<PlayerInputRouter>();
            if (playerMotor == null) playerMotor = GetComponent<FPSPlayerMotor>();
        }

        private void OnEnable()
        {
            if (playerRig != null)
            {
                playerRig.OnControlModeChanged += HandleControlModeChanged;
            }
        }

        private void OnDisable()
        {
            if (playerRig != null)
            {
                playerRig.OnControlModeChanged -= HandleControlModeChanged;
            }

            UnsubscribeActiveWeapon();
        }

        private void Start()
        {
            if (weapons.Count == 0 && playerRig != null && playerRig.WeaponMountRoot != null)
            {
                weapons.AddRange(playerRig.WeaponMountRoot.GetComponentsInChildren<WeaponController>(includeInactive: true));
            }

            for (int i = 0; i < weapons.Count; i++)
            {
                if (weapons[i] != null)
                {
                    weapons[i].gameObject.SetActive(false);
                }
            }

            if (weapons.Count > 0)
            {
                EquipWeapon(Mathf.Clamp(startingWeaponIndex, 0, weapons.Count - 1));
            }
        }

        private void Update()
        {
            if (inputRouter == null || playerRig == null || weapons.Count == 0)
            {
                return;
            }

            PlayerInputFrame input = inputRouter.CurrentFrame;

            if (input.DirectSlotIndex >= 0 && input.DirectSlotIndex < weapons.Count)
            {
                EquipWeapon(input.DirectSlotIndex);
            }
            else if (input.SwitchWeaponDelta != 0 && weapons.Count > 1)
            {
                int next = (_activeIndex + input.SwitchWeaponDelta) % weapons.Count;
                if (next < 0) next += weapons.Count;
                EquipWeapon(next);
            }

            WeaponController active = ActiveWeapon;
            if (active == null) return;

            if (input.ToggleLaserPressed)
            {
                active.ToggleLaser();
            }

            float moveNorm = playerMotor != null ? playerMotor.NormalizedMoveSpeed : 0f;
            bool grounded = playerMotor == null || playerMotor.IsGrounded;
            active.TickWeapon(in input, playerRig.PlayerCamera, moveNorm, grounded, transform);
        }

        public void EquipWeapon(int index)
        {
            if (index < 0 || index >= weapons.Count || index == _activeIndex)
            {
                return;
            }

            UnsubscribeActiveWeapon();

            if (ActiveWeapon != null)
            {
                ActiveWeapon.gameObject.SetActive(false);
            }

            _activeIndex = index;
            WeaponController newWeapon = ActiveWeapon;
            if (newWeapon == null) return;

            newWeapon.gameObject.SetActive(true);
            if (playerRig != null)
            {
                newWeapon.SetControlMode(playerRig.ActiveMode);
            }

            newWeapon.OnAmmoChanged += ForwardAmmoChanged;
            newWeapon.OnReloadProgressChanged += ForwardReloadChanged;
            newWeapon.OnHitConfirmed += ForwardHitConfirmed;

            OnActiveWeaponChanged?.Invoke(newWeapon);
            newWeapon.NotifyState();
        }

        private void HandleControlModeChanged(ActiveControlMode mode)
        {
            for (int i = 0; i < weapons.Count; i++)
            {
                if (weapons[i] != null)
                {
                    weapons[i].SetControlMode(mode);
                }
            }
        }

        private void UnsubscribeActiveWeapon()
        {
            WeaponController active = ActiveWeapon;
            if (active == null) return;

            active.OnAmmoChanged -= ForwardAmmoChanged;
            active.OnReloadProgressChanged -= ForwardReloadChanged;
            active.OnHitConfirmed -= ForwardHitConfirmed;
        }

        private void ForwardAmmoChanged(int current, int max) => OnAmmoChanged?.Invoke(current, max);
        private void ForwardReloadChanged(bool reloading, float progress) => OnReloadProgressChanged?.Invoke(reloading, progress);
        private void ForwardHitConfirmed(bool isCritical) => OnHitConfirmed?.Invoke(isCritical);
    }
}
