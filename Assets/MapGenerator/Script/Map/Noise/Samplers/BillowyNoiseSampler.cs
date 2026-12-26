using UnityEngine;
namespace Benoitlagrange.MapGeneratorFramework.Map.Noise.Samplers
{


    [CreateAssetMenu(fileName = "BillowyNoise", menuName = "Noise/Billowy Noise")]
    public class BillowyNoiseSampler : BaseNoiseSampler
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
                n = 2f * Mathf.Abs(n - 0.5f); // Create billowy effect
                value += n * amplitude;
                freq *= lacunarity;
                amplitude *= persistence;
            }

            return Mathf.Clamp01(value);
        }
    }
}