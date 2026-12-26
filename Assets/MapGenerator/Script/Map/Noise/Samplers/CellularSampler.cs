using UnityEngine;
using Benoitlagrange.FastNoiseListe;
namespace Benoitlagrange.MapGeneratorFramework.Map.Noise.Samplers
{
    [CreateAssetMenu(menuName = "Noise/CellularSampler")]
    public class CellularSampler : BaseNoiseSampler
    {
        private FastNoiseLite noise;
         private void OnEnable()
        {
            InitializeNoise();
        }
        
        private void InitializeNoise()
        {
            if (noise == null)
            {
                noise = new FastNoiseLite();
                noise.SetNoiseType(FastNoiseLite.NoiseType.Cellular);
                noise.SetFrequency(frequency);
            }
        }

        public override float Sample(float x, float y)
        {
            return (noise.GetNoise(x * frequency, y * frequency) + 1f) * 0.5f;
        }
    }
}