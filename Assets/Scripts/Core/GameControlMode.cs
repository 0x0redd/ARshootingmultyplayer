using System;
using UnityEngine;

namespace VRFps.Core
{
    public enum ControlModePreference
    {
        Auto = 0,
        ForceDesktop = 1,
        ForceVR = 2
    }

    public enum ActiveControlMode
    {
        Desktop = 0,
        VR = 1
    }

    public enum VRTurnMode
    {
        Snap = 0,
        Smooth = 1
    }

    /// <summary>
    /// Platform-agnostic per-frame player input snapshot.
    /// Keeping inputs as a plain struct makes future multiplayer networking
    /// (client input RPCs / server reconciliation) straightforward without rewriting gameplay systems.
    /// </summary>
    [Serializable]
    public struct PlayerInputFrame
    {
        public Vector2 Move;
        public Vector2 LookDelta;
        public Vector2 TurnAxis;

        public bool JumpPressed;
        public bool SprintHeld;
        public bool CrouchHeld;

        public bool FireHeld;
        public bool FirePressed;
        public bool AimHeld;
        public bool ReloadPressed;

        public int SwitchWeaponDelta;
        public int DirectSlotIndex; // -1 = none, 0+ = specific slot

        public bool MenuPressed;
        public bool ToggleLaserPressed;
    }
}
