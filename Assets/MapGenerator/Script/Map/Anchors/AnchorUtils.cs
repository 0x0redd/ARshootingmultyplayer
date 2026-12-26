using Benoitlagrange.MapGeneratorFramework.Map.Core;
using Benoitlagrange.MapGeneratorFramework.Map.Palette;
using UnityEngine;
namespace Benoitlagrange.MapGeneratorFramework.Map.Anchor
{
    public static class AnchorUtils
    {
   

        public static float GetAverageRadius(ObjectPalette palette)
        {
            if (palette == null || palette.entries.Count == 0) return 1f;

            float sum = 0f;
            int count = 0;

            foreach (var entry in palette.entries)
            {
                sum += entry.computedRadius;
                count++;
            }

            return count > 0 ? sum / count : 1f;
        }

        public static float GetAverageHeightInRadius(GenerationContext context, Vector3 center, float radius)
        {
            float sum = 0f;
            int count = 0;

            Vector3 terrainSize = context.terrainSize;
            float[,] heightMap = context.IsUsingMesh ? context.meshProvider.GetHeightMap() : context.terrainData.GetHeights(0, 0, context.heightmapResolution, context.heightmapResolution);
            int height = heightMap.GetLength(0);
            int width = heightMap.GetLength(1);

            for (float x = -radius; x <= radius; x += 1f)
            {
                for (float z = -radius; z <= radius; z += 1f)
                {
                    Vector3 worldPos = center + new Vector3(x, 0, z);

                    float normalizedX = Mathf.Clamp01(worldPos.x / terrainSize.x);
                    float normalizedZ = Mathf.Clamp01(worldPos.z / terrainSize.z);

                    float gridX = normalizedX * (width - 1);
                    float gridZ = normalizedZ * (height - 1);

                    int x0 = Mathf.FloorToInt(gridX);
                    int z0 = Mathf.FloorToInt(gridZ);
                    int x1 = Mathf.Min(x0 + 1, width - 1);
                    int z1 = Mathf.Min(z0 + 1, height - 1);

                    float tx = gridX - x0;
                    float tz = gridZ - z0;

                    float h00 = heightMap[z0, x0];
                    float h10 = heightMap[z1, x0];
                    float h01 = heightMap[z0, x1];
                    float h11 = heightMap[z1, x1];

                    float h0 = Mathf.Lerp(h00, h10, tx);
                    float h1 = Mathf.Lerp(h01, h11, tx);
                    float interpolatedHeight = Mathf.Lerp(h0, h1, tz);

                    float worldHeight = interpolatedHeight * terrainSize.y;
                    sum += worldHeight;
                    count++;
                }
            }

            return count > 0 ? sum / count : center.y;
        }


        public static float GetMaxRadius(ObjectPalette palette)
        {
            if (palette == null || palette.entries.Count == 0) return 1f;

            float max = 0f;

            foreach (var entry in palette.entries)
            {
                max = entry.computedRadius > max ? entry.computedRadius : max;
            }

            return max;
        }

        public static float GetMaxHeight(ObjectPalette palette)
        {
            if (palette == null || palette.entries.Count == 0) return 1f;
            float max = 0f;
            foreach (var entry in palette.entries)
            {
                max = entry.maxHeight > max ? entry.maxHeight : max;
            }
            return max;
        }
    }
}