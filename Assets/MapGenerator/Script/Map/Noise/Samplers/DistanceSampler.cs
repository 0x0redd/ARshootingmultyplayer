using UnityEngine;
namespace Benoitlagrange.MapGeneratorFramework.Map.Noise.Samplers
{
    [CreateAssetMenu(menuName = "Noise/DistanceSampler")]
    public class DistanceSampler : BaseNoiseSampler
    {
        public Vector3 vector = new Vector3(0, 0, 0);
        public Vector2 center = new Vector2(0.5f, 0.5f);

        public override float Sample(float x, float y)
        {
            float dx = x - center.x;
            float dy = y - center.y;
            return Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
        }
    }
}