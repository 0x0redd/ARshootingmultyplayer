using UnityEngine;
namespace Benoitlagrange.MapGeneratorFramework.Map.Noise.Samplers
{
    [CreateAssetMenu(fileName = "FlowNoise", menuName = "Noise/Flow Noise")]
    public class FlowNoiseSampler : BaseNoiseSampler
    {
        [SerializeField] public BaseNoiseSampler baseNoise;
        [Range(0.1f, 2f)]
        [SerializeField] private float flowStrength = 0.5f;
        [Range(1, 10)]
        [SerializeField] private int flowSteps = 3;

        public override float Sample(float x, float y)
        {
            if (baseNoise == null) return 0f;

            Vector2 pos = new Vector2(x, y);

            for (int i = 0; i < flowSteps; i++)
            {
                // Get flow direction from noise derivatives
                float n = baseNoise.Sample(pos.x * frequency, pos.y * frequency);
                float dx = baseNoise.Sample(pos.x * frequency + 0.01f, pos.y * frequency) - n;
                float dy = baseNoise.Sample(pos.x * frequency, pos.y * frequency + 0.01f) - n;

                Vector2 flow = new Vector2(dx, dy) * flowStrength;
                pos += flow;
            }

            return baseNoise.Sample(pos.x * frequency, pos.y * frequency);
        }
    }
}