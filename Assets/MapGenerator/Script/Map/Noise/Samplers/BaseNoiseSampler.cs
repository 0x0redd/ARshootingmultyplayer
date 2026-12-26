using UnityEngine;
namespace Benoitlagrange.MapGeneratorFramework.Map.Noise.Samplers
{
    public abstract class BaseNoiseSampler : ScriptableObject, INoiseSampler
    {
        [Range(0.001f, 10f)]
        public float frequency = 1f;

        public abstract float Sample(float x, float y);
    }
}