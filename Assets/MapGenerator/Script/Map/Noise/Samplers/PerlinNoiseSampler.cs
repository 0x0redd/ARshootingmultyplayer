using UnityEngine;
using Benoitlagrange.FastNoiseListe;
namespace Benoitlagrange.MapGeneratorFramework.Map.Noise.Samplers
{
    [CreateAssetMenu(menuName = "Noise/PerlinSampler")]
    public class PerlinSampler : BaseNoiseSampler
    {
        private FastNoiseLite noise;

        private void OnEnable()
        {
            InitializeNoise();
        }

        private void InitializeNoise()
        {
            noise = new FastNoiseLite();
            noise.SetNoiseType(FastNoiseLite.NoiseType.Perlin);
            noise.SetFrequency(frequency);
        }

        public override float Sample(float x, float y)
        {
            return (noise.GetNoise(x * frequency, y * frequency) + 1f) * 0.5f;
        }
    }
}