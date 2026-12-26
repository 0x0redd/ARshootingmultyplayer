using UnityEngine;
namespace Benoitlagrange.MapGeneratorFramework.Map.Noise.Samplers
{
    [CreateAssetMenu(menuName = "Noise/GaborSampler")]
    public class GaborSampler : BaseNoiseSampler
    {
        [Range(1, 32)]
        public int kernelCount = 8;

        [Range(0f, 10f)]
        public float sharpness = 2.0f;

        [Range(0f, 10f)]
        public float wavelength = 1.0f;

        public int seed = 1337;

        private System.Random rng;

        private void OnEnable()
        {
            rng = new System.Random(seed);
        }

        public override float Sample(float x, float y)
        {
            float sum = 0f;
            float totalWeight = 0f;

            for (int i = 0; i < kernelCount; i++)
            {
                float angle = RandomAngle(i);
                float dx = Mathf.Cos(angle);
                float dy = Mathf.Sin(angle);

                float proj = x * dx + y * dy;
                float gauss = Mathf.Exp(-sharpness * (x * x + y * y));
                float wave = Mathf.Cos(proj * Mathf.PI * 2f / wavelength);

                float value = gauss * wave;

                sum += value;
                totalWeight += gauss;
            }

            return Mathf.Clamp01((sum / totalWeight + 1f) * 0.5f);
        }

        private float RandomAngle(int index)
        {
            // Consistent pseudo-random angle per kernel using index + seed
            int combined = index + seed;
            float noise = Mathf.Sin(combined * 12.9898f) * 43758.5453f;
            return (noise - Mathf.Floor(noise)) * Mathf.PI * 2f;
        }
    }
}