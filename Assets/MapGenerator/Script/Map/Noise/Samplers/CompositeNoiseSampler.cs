using UnityEngine;
namespace Benoitlagrange.MapGeneratorFramework.Map.Noise.Samplers
{
    [CreateAssetMenu(fileName = "CompositeNoise", menuName = "Noise/Composite Noise")]
    public class CompositeNoiseSampler : BaseNoiseSampler
    {
        [System.Serializable]
        public class NoiseLayer
        {
            public BaseNoiseSampler noiseSampler;
            [Range(0f, 2f)]
            public float weight = 1f;
            public BlendMode blendMode = BlendMode.Add;
            [Range(-1f, 1f)]
            public float offset = 0f;
            [Range(0.1f, 2f)]
            public float scale = 1f;
        }

        public enum BlendMode
        {
            Add, Multiply, Subtract, Min, Max, Average, Screen, Overlay, SoftLight, ColorBurn, ColorDodge
        }

        [SerializeField] private NoiseLayer[] noiseLayers;
        [Range(0f, 2f)]
        [SerializeField] private float globalScale = 1f;
        [Range(-1f, 1f)]
        [SerializeField] private float globalOffset = 0f;

        public override float Sample(float x, float y)
        {
            if (noiseLayers == null || noiseLayers.Length == 0) return 0f;

            float result = 0f;
            bool first = true;

            foreach (var layer in noiseLayers)
            {
                if (layer.noiseSampler == null) continue;

                float scaledX = x * frequency; 
                float scaledY = y * frequency;
                float value = layer.noiseSampler.Sample(scaledX, scaledY);
                value = (value * layer.scale + layer.offset) * layer.weight;

                if (first)
                {
                    result = value;
                    first = false;
                }
                else
                {
                    result = BlendValues(result, value, layer.blendMode);
                }
            }

            result = result * globalScale + globalOffset;
            return Mathf.Clamp01(result);
        }

        private float BlendValues(float baseFloat, float overlay, BlendMode mode)
        {
            switch (mode)
            {
                case BlendMode.Add: return baseFloat + overlay;
                case BlendMode.Multiply: return baseFloat * overlay;
                case BlendMode.Subtract: return baseFloat - overlay;
                case BlendMode.Min: return Mathf.Min(baseFloat, overlay);
                case BlendMode.Max: return Mathf.Max(baseFloat, overlay);
                case BlendMode.Average: return (baseFloat + overlay) * 0.5f;
                case BlendMode.Screen: return 1f - (1f - baseFloat) * (1f - overlay);
                case BlendMode.Overlay: return baseFloat < 0.5f ? 2f * baseFloat * overlay : 1f - 2f * (1f - baseFloat) * (1f - overlay);
                case BlendMode.SoftLight: return overlay < 0.5f ? 2f * baseFloat * overlay + baseFloat * baseFloat * (1f - 2f * overlay) : 2f * baseFloat * (1f - overlay) + Mathf.Sqrt(baseFloat) * (2f * overlay - 1f);
                case BlendMode.ColorBurn: return overlay == 0f ? 0f : 1f - (1f - baseFloat) / overlay;
                case BlendMode.ColorDodge: return overlay == 1f ? 1f : baseFloat / (1f - overlay);
                default: return baseFloat;
            }
        }
    }
}