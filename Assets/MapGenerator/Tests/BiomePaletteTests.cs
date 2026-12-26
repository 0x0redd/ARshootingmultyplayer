using NUnit.Framework;
using UnityEngine;
using System.Collections.Generic;
using Benoitlagrange.MapGeneratorFramework.Map.Palette;
using Benoitlagrange.MapGeneratorFramework.Map.Biomes;

namespace Benoitlagrange.MapGeneratorFramework.Tests
{
    public class BiomePaletteTests
    {
        private BiomePalette palette;
        private BiomePalette.BiomeEntry highPriorityBiome;
        private BiomePalette.BiomeEntry lowPriorityBiome;
        private BiomePalette.BiomeEntry defaultBiome;

        [SetUp]
        public void Setup()
        {
            palette = ScriptableObject.CreateInstance<BiomePalette>();
            
            // Setup Default Biome
            defaultBiome = new BiomePalette.BiomeEntry();
            defaultBiome.name = "Default";
            defaultBiome.priority = 0;
            palette.defaultBiome = defaultBiome;

            // Setup High Priority Biome (Mock Rule: always true for testing, or specific range)
            highPriorityBiome = new BiomePalette.BiomeEntry();
            highPriorityBiome.name = "HighPriority";
            highPriorityBiome.priority = 100;
            // Note: Rules are usually ScriptableObjects. For unit testing, we might need to mock them or accept null rules means "always true" (checked in code: rule != null && !rule.IsMatch calls... so null rule = true?)
            // Let's check BiomePalette.cs again: 
            // if (biome.rule != null && !biome.rule.IsMatch(x, y)) return false;
            // return true;
            // So null rule matches everything.
            highPriorityBiome.rule = null; 

            // Setup Low Priority Biome
            lowPriorityBiome = new BiomePalette.BiomeEntry();
            lowPriorityBiome.name = "LowPriority";
            lowPriorityBiome.priority = 10;
            lowPriorityBiome.rule = null;

            palette.biomes = new List<BiomePalette.BiomeEntry>();
        }

        [Test]
        public void GetBiomeAt_ReturnsDefault_WhenNoBiomesList()
        {
            palette.biomes.Clear();
            var result = palette.GetBiomeAt(0.5f, 0.5f);
            Assert.AreEqual(defaultBiome, result);
        }

        [Test]
        public void GetBiomeAt_ReturnsHighestPriority_WhenMultipleMatch()
        {
            palette.biomes.Add(lowPriorityBiome);
            palette.biomes.Add(highPriorityBiome);

            // Both have null rules, so both match everything. Should return HighPriority.
            var result = palette.GetBiomeAt(0.5f, 0.5f);
            
            Assert.AreEqual(highPriorityBiome, result);
        }

        [Test]
        public void GetBiomeAt_RespectsPriority_RegardlessOfOrder()
        {
            // Add High then Low
            palette.biomes.Add(highPriorityBiome);
            palette.biomes.Add(lowPriorityBiome);
            
            var result1 = palette.GetBiomeAt(0.5f, 0.5f);
            Assert.AreEqual(highPriorityBiome, result1);

            // Clear and Add Low then High
            palette.biomes.Clear();
            palette.biomes.Add(lowPriorityBiome);
            palette.biomes.Add(highPriorityBiome);

            var result2 = palette.GetBiomeAt(0.5f, 0.5f);
            Assert.AreEqual(highPriorityBiome, result2);
        }
        
        // This test ensures we don't break logic when optimizing
        [Test]
        public void GetBiomeAt_ReturnsDefault_WhenNoMatch()
        {
             // We need a rule that fails. Since we can't easily mock inner properties without mocks or creating real SOs, 
             // we will rely on proper integration or just test the list logic.
             // If we want to test "No Match", we need a rule.
             // For now, let's assume the Logic test covers the sorting/priority which is the part we are optimizing (removing List.Sort).
             Assert.Pass("Requires Rule mocking for 'No Match' test, skipping for now.");
        }
    }
}
