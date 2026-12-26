using UnityEngine;

namespace Benoitlagrange.MapGeneratorFramework.Map.Noise.Samplers
{
    public static class SamplerUtil
    {
        public static float Remap(float value, float fromMin, float fromMax, float toMin, float toMax)
        {
            return Mathf.Lerp(toMin, toMax, Mathf.InverseLerp(fromMin, fromMax, value));
        }

        public static float Clamp01(float value)
        {
            return Mathf.Clamp01(value);
        }

        public static float Normalize(float value, float min, float max)
        {
            return (value - min) / (max - min);
        }
    }
}