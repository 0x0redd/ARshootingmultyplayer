using UnityEngine;
using Benoitlagrange.MapGeneratorFramework.Map.Core;
using Benoitlagrange.MapGeneratorFramework.Map.Biomes;
namespace Benoitlagrange.MapGeneratorFramework.Map.TerrainGenerationCore
{
    [RequireComponent(typeof(MapGenerator))]
    public class HeightMapGenerator : MonoBehaviour, IMapModule
    {
       
        public void Process(GenerationContext context)
        {
           

            if (context.IsUsingMesh && context.meshProvider != null)
            {
                context.meshProvider.SetHeightMap(context.heightMap);
            }
            else if (context.terrainData != null)
            {
                context.terrainData.SetHeights(0, 0, context.heightMap);
            }
        }


        public string GetModuleName() => "HeightMapGenerator";
    }
}