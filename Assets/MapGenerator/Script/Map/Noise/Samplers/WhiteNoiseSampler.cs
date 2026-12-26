using UnityEngine;
namespace Benoitlagrange.MapGeneratorFramework.Map.Noise.Samplers
{
    [CreateAssetMenu(fileName = "WhiteNoise", menuName = "Noise/White Noise")]
    public class WhiteNoiseSampler : BaseNoiseSampler
    {
        [SerializeField] private int seed = 0;

        public override float Sample(float x, float y)
        {
            x *= frequency;
            y *= frequency;

            int xi = Mathf.FloorToInt(x);
            int yi = Mathf.FloorToInt(y);

            return Random(xi, yi);
        }

        private float Random(int x, int y)
        {
            int n = (x + y * 57 + seed * 131) & 0x7fffffff;
            n = (n << 13) ^ n;
            return ((n * (n * n * 15731 + 789221) + 1376312589) & 0x7fffffff) / 2147483647.0f;
        }
    }
}