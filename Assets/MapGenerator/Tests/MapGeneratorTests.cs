using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using System.Collections;
using Benoitlagrange.MapGeneratorFramework.Map.Core;
using Benoitlagrange.MapGeneratorFramework.Map.Palette;

namespace Benoitlagrange.MapGeneratorFramework.Tests
{
    public class MapGeneratorTests
    {
        private GameObject mapGenGO;
        private MapGenerator mapGenerator;

        [SetUp]
        public void Setup()
        {
            mapGenGO = new GameObject("MapGenerator");
            mapGenerator = mapGenGO.AddComponent<MapGenerator>();
            
            // Setup minimal dependencies
            var terrain = mapGenGO.AddComponent<Terrain>();
            var collider = mapGenGO.AddComponent<TerrainCollider>();
            mapGenerator.terrainSource = TerrainSourceType.UnityTerrain;
            
            // Create dummy Palette to avoid null ref
            var palette = ScriptableObject.CreateInstance<BiomePalette>();
            palette.biomes = new System.Collections.Generic.List<BiomePalette.BiomeEntry>();
            palette.defaultBiome = new BiomePalette.BiomeEntry { name = "Default" };
            mapGenerator.biomePalette = palette;
        }

        [TearDown]
        public void Teardown()
        {
            Object.DestroyImmediate(mapGenGO);
        }

        [Test]
        public void MapGenerator_GenerateMap_DoesNotThrow()
        {
            Assert.DoesNotThrow(() => mapGenerator.GenerateMap());
        }

        [Test]
        public void MapGenerator_GenerateMap_PopulatesTerrainData()
        {
            mapGenerator.GenerateMap();
            var terrain = mapGenGO.GetComponent<Terrain>();
            
            Assert.IsNotNull(terrain.terrainData);
            Assert.AreEqual((int)mapGenerator.heightmapResolution, terrain.terrainData.heightmapResolution);
        }
        
        [UnityTest]
        public IEnumerator MapGenerator_GenerateMap_Routine_WillComplete()
        {
            // This test is forward-looking for the Coroutine refactor.
            // Currently GenerateMap is synchronous so it finishes immediately.
            // When we refactor, this test should still pass (maybe needing Yield return null).
            
            mapGenerator.GenerateMap();
            yield return null; 

            var terrain = mapGenGO.GetComponent<Terrain>();
            Assert.IsNotNull(terrain.terrainData);
        }
    }
}
