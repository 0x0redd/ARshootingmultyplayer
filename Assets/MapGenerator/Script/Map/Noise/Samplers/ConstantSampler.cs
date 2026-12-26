using UnityEngine;
namespace Benoitlagrange.MapGeneratorFramework.Map.Noise.Samplers
{
    [CreateAssetMenu(menuName = "Noise/ConstantSampler")]
    public class ConstantSampler : BaseNoiseSampler
    {
        public float constantValue = 0.5f;

        public override float Sample(float x, float y)
        {
            return constantValue;
        }
    }
}