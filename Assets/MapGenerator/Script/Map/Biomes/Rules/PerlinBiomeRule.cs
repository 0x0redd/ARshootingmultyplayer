using UnityEngine;
using Benoitlagrange.MapGeneratorFramework.Map.Core;

namespace Benoitlagrange.MapGeneratorFramework.Map.Biomes.Rule
{ 
    [CreateAssetMenu(fileName = "PerlinRule", menuName = "Biomes/Rules/Perlin Rule")]
    public class PerlinBiomeRule :  BiomeRule
    {
        
        [Header("Noise Settings")]
        public float scale = 10f;
        [Range(0f, 1f)]
        public float threshold = 0.5f;
        public Vector2 offset = Vector2.zero;
        
        [Header("Height Modification")]
        public bool modifyHeight = false;
        public float heightInfluence = 1f;
        
        public override bool  IsMatch(float x, float y)
        {
            float noiseValue = getNoiseValue(x,y);
            
            return noiseValue > threshold;
        }
        
        public override float ApplyBiomeRule(float height, float x, float y)
        {
            if (!modifyHeight) return height;
          
            return height * heightInfluence;
        }

        private float getNoiseValue(float x, float y)
        {
            return Mathf.PerlinNoise(
                (x + offset.x) * scale, 
                (y + offset.y) * scale
            );     
        }
    }
}