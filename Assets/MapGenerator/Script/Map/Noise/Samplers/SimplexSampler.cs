using UnityEngine;
using Benoitlagrange.FastNoiseListe;
namespace Benoitlagrange.MapGeneratorFramework.Map.Noise.Samplers
{
    [CreateAssetMenu(menuName = "Noise/SimplexSampler")]
    public class SimplexSampler : BaseNoiseSampler
    {
        private FastNoiseLite noise;

        void OnEnable()
        {
            InitializeNoise();
        }


        private void InitializeNoise()
        {
            noise = new FastNoiseLite();
            noise.SetNoiseType(FastNoiseLite.NoiseType.OpenSimplex2);
            noise.SetFrequency(frequency);
        }

        public override float Sample(float x, float y)
        {
            return (noise.GetNoise(x * frequency, y * frequency) + 1f) * 0.5f;
        }
    }
}