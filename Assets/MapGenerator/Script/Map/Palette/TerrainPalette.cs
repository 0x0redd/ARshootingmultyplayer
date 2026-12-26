using UnityEngine;
using System.Collections.Generic;
using Benoitlagrange.MapGeneratorFramework.Map.Noise.Samplers;
namespace Benoitlagrange.MapGeneratorFramework.Map.Palette
{
    [CreateAssetMenu(fileName = "NewTerrainPalette", menuName = "Palette/Terrain Palette")]
    public class TerrainPalette : ScriptableObject
    {
        [System.Serializable]
        public class SamplerEntry
        {
            public BaseNoiseSampler heightSampler;
            public string name = "Layer";
            public float weight = 1f;
            public bool enabled = true;


        }

        public List<SamplerEntry> layers = new List<SamplerEntry>();

        public float Evaluate(float x, float y)
        {
            float total = 0f;
            float weightSum = 0f;

            foreach (var entry in layers)
            {
                if (entry.enabled && entry.heightSampler != null)
                {
                    float value = entry.heightSampler.Sample(x, y);
                    total += value * entry.weight;
                    weightSum += entry.weight;
                }
            }

            return weightSum > 0f ? total / weightSum : 0f;
        }
    }
}