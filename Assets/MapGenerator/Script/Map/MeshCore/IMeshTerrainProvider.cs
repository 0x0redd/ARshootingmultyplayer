using UnityEngine;

namespace Benoitlagrange.MapGeneratorFramework.Map.MeshCore
{
    public interface IMeshTerrainProvider
    {
        int Resolution { get; }
        Vector3 Size { get; } 
        float[,] GetHeightMap();
        void SetHeightMap(float[,] heights);
        void Apply();
    }
}