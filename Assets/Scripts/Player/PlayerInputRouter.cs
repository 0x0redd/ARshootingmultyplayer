using UnityEngine;
using UnityEngine.InputSystem;
using VRFps.Core;

namespace VRFps.Player
{
    /// <summary>
    /// Unified input consumer for both Desktop (WASD + Mouse + Space/Ctrl/Shift)
    /// and Meta Quest 3S VR (Left hand navigation/menus/weapon switch, Right hand shoot/turn/reload/jump/crouch).
    /// Produces a clean PlayerInputFrame each Update for the motor, weapon loadout, and UI.
    /// </summary>
    public class PlayerInputRouter : MonoBehaviour
    {
        [Header("Input Asset")]
        [SerializeField] private InputActionAsset inputActions;
        [SerializeField] private string playerActionMapName = "Player";

        [Header("Desktop Settings")]
        [SerializeField] private bool lockCursorOnStartInDesktop = true;
        [SerializeField] private float scrollThreshold = 0.1f;

        private InputActionMap _playerMap;
        private InputAction _moveAction;
        private InputAction _lookAction;
        private InputAction _turnAction;
        private InputAction _attackAction;
        private InputAction _aimAction;
        private InputAction _reloadAction;
        private InputAction _jumpAction;
        private InputAction _crouchAction;
        private InputAction _sprintAction;
        private InputAction _nextAction;
        private InputAction _previousAction;
        private InputAction _weaponScrollAction;
        private InputAction _menuAction;
        private InputAction _toggleLaserAction;

        private static readonly Key[] SlotKeys =
        {
            Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5,
            Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9, Key.Digit0
        };

        private ActiveControlMode _activeMode = ActiveControlMode.Desktop;
        private bool _isMenuOpen;
        private bool _crouchToggled;

        [Header("Crouch Behavior")]
        [Tooltip("Desktop Ctrl is hold-to-crouch; in VR pressing right stick click toggles crouch.")]
        [SerializeField] private bool toggleCrouchInVR = true;

        public PlayerInputFrame CurrentFrame { get; private set; }
        public bool IsMenuOpen => _isMenuOpen;
        public InputActionAsset InputActionsAsset => inputActions;

        public void SetInputActionAsset(InputActionAsset asset)
        {
            inputActions = asset;
        }

        public void SetActiveControlMode(ActiveControlMode mode)
        {
            _activeMode = mode;
            if (_activeMode == ActiveControlMode.Desktop)
            {
                SetCursorLocked(!_isMenuOpen && lockCursorOnStartInDesktop);
            }
            else
            {
                SetCursorLocked(false);
            }
        }

        public void SetMenuOpen(bool open)
        {
            _isMenuOpen = open;
            if (_activeMode == ActiveControlMode.Desktop)
            {
                SetCursorLocked(!_isMenuOpen);
            }
        }

        private void OnEnable()
        {
            BindActions();
            _playerMap?.Enable();
        }

        private void OnDisable()
        {
            _playerMap?.Disable();
        }

        private void Start()
        {
            if (_activeMode == ActiveControlMode.Desktop && lockCursorOnStartInDesktop)
            {
                SetCursorLocked(true);
            }
        }

        private void BindActions()
        {
            if (inputActions == null)
            {
                return;
            }

            _playerMap = inputActions.FindActionMap(playerActionMapName, throwIfNotFound: false);
            if (_playerMap == null)
            {
                Debug.LogError($"[PlayerInputRouter] Action map '{playerActionMapName}' not found on {inputActions.name}.", this);
                return;
            }

            _moveAction = _playerMap.FindAction("Move", false);
            _lookAction = _playerMap.FindAction("Look", false);
            _turnAction = _playerMap.FindAction("Turn", false);
            _attackAction = _playerMap.FindAction("Attack", false);
            _aimAction = _playerMap.FindAction("Aim", false);
            _reloadAction = _playerMap.FindAction("Reload", false);
            _jumpAction = _playerMap.FindAction("Jump", false);
            _crouchAction = _playerMap.FindAction("Crouch", false);
            _sprintAction = _playerMap.FindAction("Sprint", false);
            _nextAction = _playerMap.FindAction("Next", false);
            _previousAction = _playerMap.FindAction("Previous", false);
            _weaponScrollAction = _playerMap.FindAction("WeaponScroll", false);
            _menuAction = _playerMap.FindAction("Menu", false);
            _toggleLaserAction = _playerMap.FindAction("ToggleLaser", false);
        }

        private void Update()
        {
            if (_playerMap == null)
            {
                CurrentFrame = default;
                return;
            }

            var frame = new PlayerInputFrame
            {
                DirectSlotIndex = -1
            };

            frame.MenuPressed = _menuAction != null && _menuAction.WasPressedThisFrame();
            if (frame.MenuPressed)
            {
                SetMenuOpen(!_isMenuOpen);
            }

            // Re-lock cursor when clicking back into the Game view in Desktop mode while menu is closed.
            if (_activeMode == ActiveControlMode.Desktop && !_isMenuOpen && Cursor.lockState != CursorLockMode.Locked)
            {
                if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                {
                    SetCursorLocked(true);
                    CurrentFrame = frame;
                    return;
                }
            }

            // Suppress gameplay input while desktop pause/controls menu is open.
            if (_isMenuOpen && _activeMode == ActiveControlMode.Desktop)
            {
                CurrentFrame = frame;
                return;
            }

            frame.Move = _moveAction != null ? _moveAction.ReadValue<Vector2>() : Vector2.zero;
            frame.LookDelta = (_activeMode == ActiveControlMode.Desktop && _lookAction != null)
                ? _lookAction.ReadValue<Vector2>()
                : Vector2.zero;
            frame.TurnAxis = (_activeMode == ActiveControlMode.VR && _turnAction != null)
                ? _turnAction.ReadValue<Vector2>()
                : Vector2.zero;

            frame.JumpPressed = _jumpAction != null && _jumpAction.WasPressedThisFrame();
            frame.SprintHeld = _sprintAction != null && _sprintAction.IsPressed();

            if (_activeMode == ActiveControlMode.VR && toggleCrouchInVR)
            {
                if (_crouchAction != null && _crouchAction.WasPressedThisFrame())
                {
                    _crouchToggled = !_crouchToggled;
                }
                frame.CrouchHeld = _crouchToggled;
            }
            else
            {
                frame.CrouchHeld = _crouchAction != null && _crouchAction.IsPressed();
            }

            frame.FireHeld = _attackAction != null && _attackAction.IsPressed();
            frame.FirePressed = _attackAction != null && _attackAction.WasPressedThisFrame();
            frame.AimHeld = _aimAction != null && _aimAction.IsPressed();
            frame.ReloadPressed = _reloadAction != null && _reloadAction.WasPressedThisFrame();
            frame.ToggleLaserPressed = _toggleLaserAction != null && _toggleLaserAction.WasPressedThisFrame();

            int switchDelta = 0;
            if (_nextAction != null && _nextAction.WasPressedThisFrame())
            {
                switchDelta += 1;
            }

            if (_previousAction != null && _previousAction.WasPressedThisFrame())
            {
                switchDelta -= 1;
            }

            if (_activeMode == ActiveControlMode.Desktop && _weaponScrollAction != null)
            {
                float scrollY = _weaponScrollAction.ReadValue<Vector2>().y;
                if (scrollY > scrollThreshold)
                {
                    switchDelta += 1;
                }
                else if (scrollY < -scrollThreshold)
                {
                    switchDelta -= 1;
                }
            }

            if (_activeMode == ActiveControlMode.Desktop && Keyboard.current != null)
            {
                // Keys 1-9 select slots 1-9, key 0 selects slot 10
                for (int i = 0; i < SlotKeys.Length; i++)
                {
                    if (Keyboard.current[SlotKeys[i]].wasPressedThisFrame)
                    {
                        frame.DirectSlotIndex = i;
                        break;
                    }
                }
            }

            frame.SwitchWeaponDelta = switchDelta;
            CurrentFrame = frame;
        }

        private static void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
