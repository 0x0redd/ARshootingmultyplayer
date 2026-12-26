using UnityEngine;

namespace VRFps.Core
{
    /// <summary>
    /// Marks a collider as a critical hit zone (e.g. an enemy head hitbox).
    /// Weapons multiply damage by <see cref="DamageMultiplier"/> and flag the hit as critical.
    /// </summary>
    [DisallowMultipleComponent]
    public class CriticalHitZone : MonoBehaviour
    {
        [SerializeField] private float damageMultiplier = 2f;

        public float DamageMultiplier => damageMultiplier;

        public void Configure(float multiplier)
        {
            damageMultiplier = Mathf.Max(1f, multiplier);
        }
    }
}
