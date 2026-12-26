using UnityEngine;
using Benoitlagrange.MapGeneratorFramework.Map.Core;

namespace Benoitlagrange.MapGeneratorFramework.Map.Biomes
{
    public abstract class BiomeRule : ScriptableObject
    {

        public abstract bool IsMatch(float x, float y);

        public abstract float ApplyBiomeRule(float height, float x, float y);
    }
}
