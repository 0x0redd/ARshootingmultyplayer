using UnityEngine;
using Benoitlagrange.MapGeneratorFramework.Map.Core;
namespace Benoitlagrange.MapGeneratorFramework.Map.TerrainGenerationCore
{

    [RequireComponent(typeof(MapGenerator))]
    public class EdgeSteepener : MonoBehaviour, IMapModule
    {
        [Range(0f, 1f)] public float innerFade = 0.15f;
        public float edgeHeight = 1f;

        public void Process(GenerationContext context)
        {
            if (context.heightMap == null)
            {
                Debug.LogWarning("No heightmap for edge steepening.");
                return;
            }

            int w = context.heightmapResolution;
            int h = context.heightmapResolution;
            float[,] heights = context.heightMap;

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float nx = (float)x / (w - 1);
                    float ny = (float)y / (h - 1);
                    float edgeDist = Mathf.Min(nx, ny, 1f - nx, 1f - ny);

                    if (edgeDist < innerFade)
                    {
                        heights[y, x] = edgeHeight;
                    }
                }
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
            return "EdgeSteepener";
        }
    }
}