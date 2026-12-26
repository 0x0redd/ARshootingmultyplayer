using UnityEngine;
using System.Collections.Generic;
using Benoitlagrange.MapGeneratorFramework.Map.Biomes;
using Benoitlagrange.MapGeneratorFramework.Map.Core;
namespace Benoitlagrange.MapGeneratorFramework.Map.Palette
{
    [CreateAssetMenu(fileName = "NewBiomePalette", menuName = "Palette/Biome Palette")]
    public class BiomePalette : ScriptableObject
    {
        [System.Serializable]
        public class BiomeEntry
        {
            [Header("Biome Info")]
            public string name = "New Biome";
            public Color debugColor = Color.white;

            [Header("Palettes")]
            public TerrainPalette terrainPalette;
            public TexturePalette texturesPalette;
            public DetailPalette detailsPalette;
            public List<ObjectPalette> objectPalettes = new List<ObjectPalette>();

            [Header("Rules")]
            public BiomeRule rule;

            [Header("Priority")]
            [Range(0, 100)]
            public int priority = 50;
        }

        [Header("Biomes")]
        public List<BiomeEntry> biomes = new List<BiomeEntry>();
        public BiomeEntry defaultBiome;

        public BiomeEntry GetBiomeAt(float normalizedX, float normalizedY)
        {
            var applicableBiomes = new List<BiomeEntry>();
            
            foreach (var biome in biomes)
            {
                if (IsApplicable(biome, normalizedX, normalizedY))
                {
                    applicableBiomes.Add(biome);
                }
            }
            
            if (applicableBiomes.Count == 0)
                return defaultBiome;
            
            // Retourne le biome avec la plus haute priorité
            applicableBiomes.Sort((a, b) => b.priority.CompareTo(a.priority));
            return applicableBiomes[0];
        }
        
        private bool IsApplicable(BiomeEntry biome, float x, float y)
        {
            
            if (biome.rule != null && !biome.rule.IsMatch(x, y))
                return false;
            return true;
        }
        
        public void PopulateBiomeEvaluator(BiomeEvaluator evaluator)
        {
            if (evaluator == null) return;
            
            foreach (var biome in biomes)
            {
                if (biome.rule != null)
                {
                    evaluator.AddRule(biome.rule);
                }
            }
        }
    }
}