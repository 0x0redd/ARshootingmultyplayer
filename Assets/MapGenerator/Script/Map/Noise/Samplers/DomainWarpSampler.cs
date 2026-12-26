using UnityEngine;
namespace Benoitlagrange.MapGeneratorFramework.Map.Noise.Samplers
{
    [CreateAssetMenu(menuName = "Noise/DomainWarpSampler")]
    public class DomainWarpSampler : BaseNoiseSampler
    {
        public BaseNoiseSampler warpSource;
        public BaseNoiseSampler warpTarget;
        public float warpStrength = 0.1f;

        public override float Sample(float x, float y)
        {
            if (warpSource == null || warpTarget == null) return 0f;

            float dx = warpSource.Sample(x, y) * warpStrength;
            float dy = warpSource.Sample(x + 100f, y + 100f) * warpStrength;

            return warpTarget.Sample(x + dx, y + dy);
        }
    }
}