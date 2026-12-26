using UnityEngine;
namespace Benoitlagrange.MapGeneratorFramework.Map.Noise.Samplers
{
    [CreateAssetMenu(fileName = "FbmNoise", menuName = "Noise/Fractional Brownian Motion")]
    public class FbmNoiseSampler : BaseNoiseSampler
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
            float maxValue = 0f;

            for (int i = 0; i < octaves; i++)
            {
                value += baseNoise.Sample(x * freq, y * freq) * amplitude;
                maxValue += amplitude;
                freq *= lacunarity;
                amplitude *= persistence;
            }

            return value / maxValue; // Normalize
        }
    }
}