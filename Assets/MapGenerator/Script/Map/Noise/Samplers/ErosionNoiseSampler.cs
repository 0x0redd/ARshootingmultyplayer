using UnityEngine;
namespace Benoitlagrange.MapGeneratorFramework.Map.Noise.Samplers
{
    [CreateAssetMenu(fileName = "ErosionNoise", menuName = "Noise/Erosion Noise")]
    public class ErosionNoiseSampler : BaseNoiseSampler
    {
        [SerializeField] public BaseNoiseSampler heightNoise;
        [SerializeField] public BaseNoiseSampler erosionNoise;
        [Range(0f, 1f)]
        [SerializeField] private float erosionStrength = 0.3f;
        [Range(0.001f, 0.1f)]
        [SerializeField] private float erosionScale = 0.01f;

        public override float Sample(float x, float y)
        {
            if (heightNoise == null) return 0f;

            float height = heightNoise.Sample(x * frequency, y * frequency);

            if (erosionNoise != null)
            {
                // Calculate slope (approximation using finite differences)
                float dx = heightNoise.Sample(x * frequency + erosionScale, y * frequency) - height;
                float dy = heightNoise.Sample(x * frequency, y * frequency + erosionScale) - height;
                float slope = Mathf.Sqrt(dx * dx + dy * dy);

                // Apply erosion based on slope and erosion noise
                float erosion = erosionNoise.Sample(x * frequency, y * frequency) * slope * erosionStrength;
                height -= erosion;
            }

            return Mathf.Clamp01(height);
        }
    }
}