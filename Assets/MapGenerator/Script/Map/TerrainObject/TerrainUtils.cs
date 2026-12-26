using UnityEngine;
using Benoitlagrange.MapGeneratorFramework.Map.Core;
namespace Benoitlagrange.MapGeneratorFramework.Map.TerrainObject
{
    public static class TerrainUtils
    {

        public static void FlattenArea(Terrain terrain, Vector3 worldPos, float radius, float smoothZonePercent, AnimationCurve smoothingCurve)
        {


            TerrainData data = terrain.terrainData;
            int resolution = data.heightmapResolution;
            Vector3 terrainPos = terrain.transform.position;

            float unitPerPixel = data.size.x / (resolution - 1);
            float minWordlRadius = unitPerPixel * 1.5f;
            radius = Mathf.Max(radius, minWordlRadius);

            // Normalized coordinates
            float normX = (worldPos.x - terrainPos.x) / data.size.x;
            float normZ = (worldPos.z - terrainPos.z) / data.size.z;
            float normY = (worldPos.y - terrainPos.y) / data.size.y;

            int centerX = Mathf.RoundToInt(normX * (resolution - 1));
            int centerZ = Mathf.RoundToInt(normZ * (resolution - 1));

            float flatRadius = radius;
            int flatSize = Mathf.RoundToInt((flatRadius / data.size.x) * (resolution - 1));
            int smoothSize = Mathf.RoundToInt(flatSize * smoothZonePercent);
            int fullSize = flatSize + smoothSize * 2;

            int startX = Mathf.Clamp(centerX - fullSize / 2, 0, resolution - fullSize);
            int startZ = Mathf.Clamp(centerZ - fullSize / 2, 0, resolution - fullSize);

            float[,] heights = data.GetHeights(startX, startZ, fullSize, fullSize);

            int localCenterX = fullSize / 2;
            int localCenterZ = fullSize / 2;

            for (int z = 0; z < fullSize; z++)
            {
                for (int x = 0; x < fullSize; x++)
                {
                    float dx = x - localCenterX;
                    float dz = z - localCenterZ;
                    float dist = Mathf.Sqrt(dx * dx + dz * dz);

                    if (dist < flatRadius)
                    {
                        heights[z, x] = normY;
                    }
                    else
                    {
                        float t = (dist - flatRadius) / smoothSize;
                        float blend = smoothingCurve.Evaluate(1f - t);
                        float original = heights[z, x];
                        heights[z, x] = Mathf.Lerp(original, normY, blend);
                    }
                }
            }
            Debug.LogError("Has been flattened");
            data.SetHeights(startX, startZ, heights);
        }

        public static float CalculateSlope(GenerationContext context, Vector3 worldPos)
        {
            if (!context.IsUsingMesh)
            {
                var data = context.terrainData;
                Vector3 terrainPos = context.terrain.transform.position;

                float normX = (worldPos.x - terrainPos.x) / data.size.x;
                float normZ = (worldPos.z - terrainPos.z) / data.size.z;

                Vector3 normal = data.GetInterpolatedNormal(normX, normZ);
                return Vector3.Angle(normal, Vector3.up);
            }
            else
            {
                // Terrain mesh custom
                var meshProvider = context.meshProvider;
                float[,] heights = meshProvider.GetHeightMap();

                // Récupérer la résolution et la taille
                int resolution = meshProvider.Resolution;
                Vector3 size = meshProvider.Size;

                // Calculer les coordonnées normalisées dans la mesh
                float normX = Mathf.InverseLerp(0, size.x, worldPos.x);
                float normZ = Mathf.InverseLerp(0, size.z, worldPos.z);

                // Convertir en indices dans la heightmap
                float xPos = normX * (resolution - 1);
                float zPos = normZ * (resolution - 1);

                int x0 = Mathf.Clamp(Mathf.FloorToInt(xPos), 0, resolution - 1);
                int x1 = Mathf.Clamp(x0 + 1, 0, resolution - 1);

                int z0 = Mathf.Clamp(Mathf.FloorToInt(zPos), 0, resolution - 1);
                int z1 = Mathf.Clamp(z0 + 1, 0, resolution - 1);

                // Interpoler la hauteur au point (bilinéaire)
                float h00 = heights[x0, z0];
                float h10 = heights[x1, z0];
                float h01 = heights[x0, z1];
                float h11 = heights[x1, z1];

                float tx = xPos - x0;
                float tz = zPos - z0;

                float h0 = Mathf.Lerp(h00, h10, tx);
                float h1 = Mathf.Lerp(h01, h11, tx);
                float heightAtPos = Mathf.Lerp(h0, h1, tz);

              
                // Deltas en indices
                int dx = 1;
                int dz = 1;

                float hL = heights[Mathf.Clamp(x0 - dx, 0, resolution - 1), z0];
                float hR = heights[Mathf.Clamp(x0 + dx, 0, resolution - 1), z0];
                float hD = heights[x0, Mathf.Clamp(z0 - dz, 0, resolution - 1)];
                float hU = heights[x0, Mathf.Clamp(z0 + dz, 0, resolution - 1)];

                float deltaX = size.x / (resolution - 1);
                float deltaZ = size.z / (resolution - 1);

                float dhdx = (hR - hL) / (2 * deltaX);
                float dhdz = (hU - hD) / (2 * deltaZ);

                Vector3 normal = new Vector3(-dhdx, 1f, -dhdz).normalized;

                return Vector3.Angle(normal, Vector3.up);
            }

        }

        public static float GetHeight(Vector3 worldPos, GenerationContext context)
        {
            if (context.IsUsingMesh)
            {
                var hm = context.meshProvider.GetHeightMap();
                int x = Mathf.RoundToInt((worldPos.x / context.terrainSize.x) * (hm.GetLength(0) - 1));
                int y = Mathf.RoundToInt((worldPos.z / context.terrainSize.z) * (hm.GetLength(1) - 1));
                return hm[x, y] * context.terrainSize.y;
            }
            else
            {
                return context.terrain.SampleHeight(worldPos) + context.terrain.GetPosition().y;
            }
        }

        public static void FlattenAreaForContext(Vector3 center, float radius, float strength, AnimationCurve curve, GenerationContext context)
        {
            if (context.IsUsingMesh)
            {
                FlattenAreaMesh(center, radius, strength, curve, context);
            }
            else
            {
                FlattenArea(context.terrain, center, radius, strength, curve);
            }
        }

        public static void FlattenAreaMesh(Vector3 center, float radius, float strength, AnimationCurve curve, GenerationContext context)
        {
             var meshProvider = context.meshProvider;
            int resolution = meshProvider.Resolution;
            Vector3 size = meshProvider.Size;
            float[,] heights = meshProvider.GetHeightMap();

            // Convertir center en coordonnées normalisées sur la mesh
            float normX = Mathf.InverseLerp(0, size.x, center.x);
            float normZ = Mathf.InverseLerp(0, size.z, center.z);

            // Convertir en indices dans la heightmap
            int centerX = Mathf.RoundToInt(normX * (resolution - 1));
            int centerZ = Mathf.RoundToInt(normZ * (resolution - 1));

            // Calculer la taille en indices du rayon
            int flatRadius = Mathf.RoundToInt((radius / size.x) * (resolution - 1));
            int smoothSize = Mathf.RoundToInt(flatRadius * strength); // ici strength agit comme smoothZonePercent
            int fullSize = flatRadius + smoothSize * 2;

            // Clamp les limites pour ne pas sortir du tableau
            int startX = Mathf.Clamp(centerX - fullSize / 2, 0, resolution - fullSize);
            int startZ = Mathf.Clamp(centerZ - fullSize / 2, 0, resolution - fullSize);

            int localCenterX = fullSize / 2;
            int localCenterZ = fullSize / 2;

           
            float targetHeight = heights[centerX, centerZ];

            for (int z = 0; z < fullSize; z++)
            {
                for (int x = 0; x < fullSize; x++)
                {
                    float dx = x - localCenterX;
                    float dz = z - localCenterZ;
                    float dist = Mathf.Sqrt(dx * dx + dz * dz);

                    if (dist < flatRadius)
                    {
                        heights[startX + x, startZ + z] = targetHeight;
                    }
                    else if (dist < flatRadius + smoothSize)
                    {
                        float t = (dist - flatRadius) / smoothSize;
                        float blend = curve.Evaluate(1f - t);
                        float original = heights[startX + x, startZ + z];
                        heights[startX + x, startZ + z] = Mathf.Lerp(original, targetHeight, blend);
                    }
                    
                }
            }

            
            meshProvider.SetHeightMap(heights);
            meshProvider.Apply();
        }
    }
}