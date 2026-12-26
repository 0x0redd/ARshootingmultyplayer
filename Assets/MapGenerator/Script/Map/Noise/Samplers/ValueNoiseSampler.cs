using UnityEngine;
namespace Benoitlagrange.MapGeneratorFramework.Map.Noise.Samplers
{
    [CreateAssetMenu(fileName = "ValueNoise", menuName = "Noise/Value Noise")]
    public class ValueNoiseSampler : BaseNoiseSampler
    {
        [SerializeField] private int seed = 0;

        public override float Sample(float x, float y)
        {
            x *= frequency;
            y *= frequency;

            int xi = Mathf.FloorToInt(x);
            int yi = Mathf.FloorToInt(y);

            float xf = x - xi;
            float yf = y - yi;

            float a = Random(xi, yi);
            float b = Random(xi + 1, yi);
            float c = Random(xi, yi + 1);
            float d = Random(xi + 1, yi + 1);

            float i1 = Mathf.Lerp(a, b, SmoothStep(xf));
            float i2 = Mathf.Lerp(c, d, SmoothStep(xf));

            return Mathf.Lerp(i1, i2, SmoothStep(yf));
        }

        private float Random(int x, int y)
        {
            int n = (x + y * 57 + seed * 131) & 0x7fffffff;
            n = (n << 13) ^ n;
            return ((n * (n * n * 15731 + 789221) + 1376312589) & 0x7fffffff) / 2147483647.0f;
        }

        private float SmoothStep(float t)
        {
            return t * t * (3f - 2f * t);
        }
    }
}