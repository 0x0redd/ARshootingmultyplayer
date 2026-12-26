using UnityEngine;
namespace Benoitlagrange.MapGeneratorFramework.Map.Noise.Samplers
{
    [CreateAssetMenu(fileName = "RidgedNoise", menuName = "Noise/Ridged Noise")]
    public class RidgedNoiseSampler : BaseNoiseSampler
    {
        [SerializeField] public BaseNoiseSampler baseNoise;
        [Range(1, 8)]
        [SerializeField] private int octaves = 4;
        [Range(0.1f, 4f)]
        [SerializeField] private float lacunarity = 2f;
        [Range(0.1f, 1f)]
        [SerializeField] private float persistence = 0.5f;
        [Range(0f, 2f)]
        [SerializeField] private float ridgeOffset = 1f;

        public override float Sample(float x, float y)
        {
            if (baseNoise == null) return 0f;

            float value = 0f;
            float amplitude = 1f;
            float freq = frequency;
            float weight = 1f;

            for (int i = 0; i < octaves; i++)
            {
                float n = baseNoise.Sample(x * freq, y * freq);
                n = ridgeOffset - Mathf.Abs(n * 2f - 1f); // Create ridges
                n = n * n * weight; // Square and apply weight

                value += n * amplitude;
                weight = Mathf.Clamp01(n * 2f); // Weight for next octave
                freq *= lacunarity;
                amplitude *= persistence;
            }

            return Mathf.Clamp01(value);
        }
    }
}