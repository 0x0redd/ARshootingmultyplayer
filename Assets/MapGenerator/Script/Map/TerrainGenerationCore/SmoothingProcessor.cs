using UnityEngine;
using Benoitlagrange.MapGeneratorFramework.Map.Core;
namespace Benoitlagrange.MapGeneratorFramework.Map.TerrainGenerationCore
{
    [RequireComponent(typeof(MapGenerator))]
    public class SmoothingProcessor : MonoBehaviour, IMapModule
    {
        [Range(1, 10)] public int blurPasses = 2;

        public void Process(GenerationContext context)
        {
            if (context.heightMap == null)
            {
                Debug.LogWarning("No heightmap to smooth.");
                return;
            }

            int w = context.heightmapResolution;
            int h = context.heightmapResolution;
            float[,] heights = context.heightMap;
            float[,] temp = new float[h, w];
            System.Array.Copy(heights, temp, heights.Length);

            for (int pass = 0; pass < blurPasses; pass++)
            {
                for (int y = 1; y < h - 1; y++)
                {
                    for (int x = 1; x < w - 1; x++)
                    {
                        float sum =
                            temp[y - 1, x - 1] + temp[y, x - 1] + temp[y + 1, x - 1] +
                            temp[y - 1, x] + temp[y, x] * 4f + temp[y + 1, x] +
                            temp[y - 1, x + 1] + temp[y, x + 1] + temp[y + 1, x + 1];
                        heights[y, x] = sum / 12f;
                    }
                }
                System.Array.Copy(heights, temp, heights.Length);
            }

            if (context.IsUsingMesh && context.meshProvider != null)
            {
                context.meshProvider.SetHeightMap(context.heightMap);
            }
            else if (context.terrainData != null)
            {
                context.terrainData.SetHeights(0, 0, context.heightMap);
            }
        }

        public string GetModuleName()
        {
            return "SmoothingProcessor";
        }
    }
}