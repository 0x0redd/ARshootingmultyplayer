using Benoitlagrange.MapGeneratorFramework.Map.Palette;
using UnityEngine;
namespace Benoitlagrange.MapGeneratorFramework.Map.Anchor
{
    [System.Serializable]
    public class AnchorPoint
    {
        public Vector3 position;
        public BiomePalette.BiomeEntry biome;
        public int paletteIndex;

        public float radius;

        public AnchorPoint(Vector3 position, float radius, BiomePalette.BiomeEntry biome, int paletteIndex)
        {
            this.position = position;
            this.biome = biome;
            this.paletteIndex = paletteIndex;
            this.radius = radius;
        }
    }

}