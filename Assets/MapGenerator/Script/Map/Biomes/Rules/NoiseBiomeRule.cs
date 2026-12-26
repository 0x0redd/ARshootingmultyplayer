using UnityEngine;
using Benoitlagrange.MapGeneratorFramework.Map.Noise.Samplers;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System;

namespace Benoitlagrange.MapGeneratorFramework.Map.Biomes.Rule
{
    
    [CreateAssetMenu(fileName ="NoiseRule", menuName ="Biomes/Rules/Noise rule")]
    public class NoiseBiomeRule: BiomeRule
    {
        [Header("Noise configuration")]
        public BaseNoiseSampler noiseSampler;
        public Vector2 offset= Vector2Int.zero;

        [Header("Matching")]
        [Range(0f,1f)]
        public float minTreshold = 0.5f;
        [Range(0f,1f)]
        public float maxTreshold = 1f;

        [Header("Height Modification")]
        public bool modifyHeight = false;
        public float heightInfluence = 1f;

        [Header("Performance (Cache)")]
        [Tooltip("Enable automatic cache initialization for better performance")]
        public bool enableCache = true;

        // Optimization 
        [ThreadStatic]
        private static Dictionary<(float x, float y), float> localCache;
        
        public override bool IsMatch(float x, float y)
        {
            
            if(noiseSampler == null) return false;
              
         
            float noiseValue = GetNoiseValue(x,y);
            return noiseValue >= minTreshold && noiseValue <= maxTreshold;
        }

        public override float ApplyBiomeRule(float height, float x, float y)
        {
            if (!modifyHeight) return height;
            return height * heightInfluence;
        }

        protected float GetNoiseValue(float x, float y)
        {
            if (noiseSampler == null) return 0f;

            if (enableCache)
            {
                if (localCache == null) localCache = new Dictionary<(float x, float y), float>();

                if (localCache.TryGetValue((x, y), out float val))
                    return val;
            }

            float sample = noiseSampler.Sample(x + offset.x, y + offset.y);
            float value = Mathf.Clamp01((sample + 1f) * 0.5f);

            if (enableCache)
            {
                localCache[(x, y)] = value;
            }

            return value;
        }
       
    }
}