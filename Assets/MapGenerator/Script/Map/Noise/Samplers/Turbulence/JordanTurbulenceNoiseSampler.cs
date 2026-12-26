using UnityEngine;

namespace Benoitlagrange.MapGeneratorFramework.Map.Noise.Samplers.Turbulence
{
    [CreateAssetMenu(fileName = "JordanTurbulence", menuName = "Noise/Jordan Turbulence")]
    public class JordanTurbulenceNoiseSampler : BaseNoiseSampler
    {
        [SerializeField] public BaseNoiseSampler baseNoise;
        [Range(1, 8)]
        [SerializeField] private int octaves = 4;
        [Range(0.1f, 4f)]
        [SerializeField] private float lacunarity = 2f;
        [Range(0.1f, 1f)]
        [SerializeField] private float persistence = 0.5f;
        [Range(0f, 2f)]
        [SerializeField] private float warp0 = 0.4f;
        [Range(0f, 2f)]
        [SerializeField] private float warp = 0.35f;
        [Range(0f, 2f)]
        [SerializeField] private float damp0 = 1f;
        [Range(0f, 2f)]
        [SerializeField] private float damp = 0.8f;

        public override float Sample(float x, float y)
        {
            if (baseNoise == null) return 0f;

            float n = baseNoise.Sample(x * frequency, y * frequency);
            float n2 = n * n;
            float sum = n;
            float amp = 1f;
            float freq = frequency * lacunarity;

            Vector2 dsum_warp = new Vector2(warp0 * n, warp0 * n);
            Vector2 dsum_damp = new Vector2(damp0 * n, damp0 * n);

            for (int i = 1; i < octaves; i++)
            {
                n = baseNoise.Sample(x * freq + dsum_warp.x, y * freq + dsum_warp.y);
                n2 = n * n;
                sum += amp * n2;

                dsum_warp += new Vector2(warp * n, warp * n);
                dsum_damp += new Vector2(damp * n, damp * n);

                freq *= lacunarity;
                amp *= persistence * Mathf.Clamp01(1f - dsum_damp.magnitude);
            }

            return Mathf.Clamp01(sum);
        }
    }
}