using UnityEngine;
namespace Benoitlagrange.MapGeneratorFramework.Map.Noise.Samplers.Turbulence
{
    [CreateAssetMenu(fileName = "SwissTurbulence", menuName = "Noise/Swiss Turbulence")]
    public class SwissTurbulenceNoiseSampler : BaseNoiseSampler
    {
        [SerializeField] public BaseNoiseSampler baseNoise;
        [Range(1, 8)]
        [SerializeField] private int octaves = 4;
        [Range(0.1f, 4f)]
        [SerializeField] private float lacunarity = 2f;
        [Range(0.1f, 1f)]
        [SerializeField] private float persistence = 0.5f;
        [Range(0f, 1f)]
        [SerializeField] private float warp = 0.15f;

        public override float Sample(float x, float y)
        {
            if (baseNoise == null) return 0f;

            float sum = 0f;
            float amp = 1f;
            float freq = frequency;
            Vector2 dsum = Vector2.zero;

            for (int i = 0; i < octaves; i++)
            {
                float n = baseNoise.Sample(x * freq + dsum.x * warp, y * freq + dsum.y * warp);

                // Calculate derivatives (approximation)
                float dx = baseNoise.Sample(x * freq + 0.01f, y * freq) - n;
                float dy = baseNoise.Sample(x * freq, y * freq + 0.01f) - n;

                dsum += new Vector2(dx, dy) * amp;
                sum += amp * n / (1f + dsum.sqrMagnitude);

                freq *= lacunarity;
                amp *= persistence;
            }

            return Mathf.Clamp01(sum);
        }
    }
}