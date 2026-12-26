using UnityEngine;
using Benoitlagrange.MapGeneratorFramework.Map.Palette;
using Benoitlagrange.MapGeneratorFramework.Map.MeshCore;
using Benoitlagrange.MapGeneratorFramework.Map.Biomes;

namespace Benoitlagrange.MapGeneratorFramework.Map.Core
{
    public class GenerationContext
    {
        public Terrain terrain;
        public TerrainData terrainData;
        public int heightmapResolution;
        public BiomePalette biomePalette;
        public BiomeEvaluator biomeEvaluator;
        public TerrainPalette palette;
        public int[,] biomeMap;
        public Vector3 terrainSize;
        public IMeshTerrainProvider meshProvider;
        //Need to implemante Seed
        public int seed;
        public bool randomizeSeed = true;
        public float[,] heightMap;
        public float terrainNoiseScale;
        public bool IsUsingMesh => meshProvider != null;
    }
}