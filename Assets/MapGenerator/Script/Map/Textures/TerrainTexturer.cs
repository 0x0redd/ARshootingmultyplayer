using UnityEngine;
using System.Linq;
using Benoitlagrange.MapGeneratorFramework.Map.Core;
using Benoitlagrange.MapGeneratorFramework.Map.Palette;
namespace Benoitlagrange.MapGeneratorFramework.Map.Texturer
{
    [RequireComponent(typeof(MapGenerator))]
    public class TerrainTexturer : MonoBehaviour, IMapModule
    {
        public TexturePalette texturePalette;

        public void Process(GenerationContext context)
        {
            var terrainData = context.terrainData;
            int splatW = terrainData.alphamapWidth;
            int splatH = terrainData.alphamapHeight;
            float terrainHeight = terrainData.size.y;

        
            var biomeCount = context.biomePalette.biomes.Count;

            int biomeW = context.biomeMap.GetLength(1);
            int biomeH = context.biomeMap.GetLength(0);
          
            float biomeScaleX = (float)(biomeW - 1) / (splatW - 1);
            float biomeScaleY = (float)(biomeH - 1) / (splatH - 1);

            var defaultBiomeTexture = context.biomePalette.defaultBiome.texturesPalette.textures;
            var allTextureEntriesFromBiomePalette = context.biomePalette.biomes
                .SelectMany(b => b.texturesPalette?.textures)
                .Where(t => t.enabled && t.terrainLayer != null);

            var allTextureEntries = defaultBiomeTexture.Concat(allTextureEntriesFromBiomePalette).Distinct().ToList();

            if (allTextureEntries.Count == 0)
            {
                Debug.LogWarning("[TerrainTexturer] No active texture layers in any biome.");
                return;
            }

            var allLayers = allTextureEntries.Select(t => t.terrainLayer).Distinct().ToArray();
            terrainData.terrainLayers = allLayers;

            var layerToEntry = allTextureEntries.ToDictionary(t => t.terrainLayer);

            int numLayers = allLayers.Length;
            float[,,] splatmap = new float[splatH, splatW, numLayers];

            for (int y = 0; y < splatH; y++)
            {
                for (int x = 0; x < splatW; x++)
                {
                    float normX = (float)x / (splatW - 1);
                    float normY = (float)y / (splatH - 1);
                    float worldX = (normX * context.terrainSize.x) / context.terrainNoiseScale;
                    float worldY = (normY * context.terrainSize.z) / context.terrainNoiseScale;

                    float worldHeight = terrainData.GetInterpolatedHeight(normX, normY);
                    float slope = terrainData.GetSteepness(normX, normY);

                    var biome = context.biomePalette.GetBiomeAt(worldX,worldY);

                    var palette = biome?.texturesPalette;
                    if (palette == null)
                        continue;

                    var weights = new float[numLayers];
                    float weightSum = 0f;

                    foreach (var texEntry in palette.textures)
                    {
                        if (!texEntry.enabled || texEntry.terrainLayer == null)
                            continue;

                        int layerIndex = System.Array.IndexOf(allLayers, texEntry.terrainLayer);
                        if (layerIndex < 0)
                            continue;

                        float falloff = Falloff(worldHeight, texEntry.minHeight, texEntry.maxHeight, 2f);

                        if (falloff > 0f && texEntry.useSlope)
                        {
                            if (slope < texEntry.minSlope || slope > texEntry.maxSlope)
                                falloff = 0f;
                        }

                        weights[layerIndex] = falloff;
                        weightSum += falloff;
                    }

                    if (weightSum == 0f && numLayers > 0)
                    {
                        weights[0] = 1f;
                        weightSum = 1f;
                    }

                    for (int i = 0; i < numLayers; i++)
                    {
                        splatmap[y, x, i] = weights[i] / weightSum;
                    }
                }
            }

            terrainData.SetAlphamaps(0, 0, splatmap);
            context.terrain.Flush();
        }

        private float Falloff(float value, float min, float max, float softness)
        {
            if (value < min - softness || value > max + softness)
                return 0f;
            if (value < min)
                return Mathf.InverseLerp(min - softness, min, value);
            if (value > max)
                return Mathf.InverseLerp(max + softness, max, value);
            return 1f;
        }

        public string GetModuleName() => "TerrainTexturer";
    }
}