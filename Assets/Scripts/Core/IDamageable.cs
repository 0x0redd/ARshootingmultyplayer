using UnityEngine;

namespace VRFps.Core
{
    public struct HitInfo
    {
        public float Damage;
        public Vector3 HitPoint;
        public Vector3 HitNormal;
        public Vector3 HitDirection;
        public bool IsCritical;
        public ulong AttackerId;
    }

    /// <summary>
    /// Shared combat contract for targets, props, and future networked players.
    /// </summary>
    public interface IDamageable
    {
        bool ApplyHit(in HitInfo hit);
    }
}
