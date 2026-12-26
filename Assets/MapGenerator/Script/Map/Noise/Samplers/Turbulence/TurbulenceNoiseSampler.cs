using UnityEngine;

namespace Benoitlagrange.MapGeneratorFramework.Map.Noise.Samplers.Turbulence
{
    [CreateAssetMenu(fileName = "TurbulenceNoise", menuName = "Noise/Turbulence")]
    public class TurbulenceNoiseSampler : BaseNoiseSampler
    {
        [SerializeField] public BaseNoiseSampler baseNoise;
        [Range(1, 8)]
        [SerializeField] private int octaves = 4;
        [Range(0.1f, 4f)]
        [SerializeField] private float lacunarity = 2f;
        [Range(0.1f, 1f)]
        [SerializeField] private float persistence = 0.5f;

        public override float Sample(float x, float y)
        {
            if (baseNoise == null) return 0f;

            float value = 0f;
            float amplitude = 1f;
            float freq = frequency;

            for (int i = 0; i < octaves; i++)
            {
                float n = baseNoise.Sample(x * freq, y * freq);
                value += Mathf.Abs(n * 2f - 1f) * amplitude; // Absolute value creates turbulence
                freq *= lacunarity;
                amplitude *= persistence;
            }

            return Mathf.Clamp01(value);
        }
    }
}