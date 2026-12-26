using UnityEngine;

namespace Benoitlagrange.MapGeneratorFramework.Map.MeshCore
{
    [RequireComponent(typeof(MeshFilter))]
    [RequireComponent(typeof(MeshRenderer))]
    [RequireComponent(typeof(MeshCollider))]
    public class MeshTerrainHandler : MonoBehaviour, IMeshTerrainProvider
    {
        [Header("Mesh settings")]
        public Vector3 size = new Vector3(512, 100, 512);
        public Vector3 Size => size;
        public float[,] heightMap;
        private Mesh mesh;
        private int resolution = 129;
        public int Resolution => resolution;

        public float[,] GetHeightMap()
        {
            return heightMap;
        }
        public void SetHeightMap(float[,] heights)
        {
            heightMap = heights;
            resolution = heights.GetLength(0);
            GenerateMesh();
        }

        public void Apply()
        {
            if (mesh != null)
            {
                MeshCollider collider = GetComponent<MeshCollider>();
                collider.sharedMesh = null;
                collider.sharedMesh = mesh;
            }
        }

        private void GenerateMesh()
        {
            if (heightMap == null) return;

            int vertsPerLine = resolution;
            float stepX = size.x / (vertsPerLine - 1);
            float stepZ = size.z / (vertsPerLine - 1);

            Vector3[] vertices = new Vector3[vertsPerLine * vertsPerLine];
            Vector2[] uvs = new Vector2[vertices.Length];
            int[] triangles = new int[(vertsPerLine - 1) * (vertsPerLine - 1) * 6];

            for (int z = 0; z < vertsPerLine; z++)
            {
                for (int x = 0; x < vertsPerLine; x++)
                {
                    int index = x + z * vertsPerLine;
                    float height = heightMap[z, x];
                    float posX = x * stepX;
                    float posZ = z * stepZ;
                    float posY = height * size.y;

                    vertices[index] = new Vector3(posX, posY, posZ);
                    uvs[index] = new Vector2((float)x / (vertsPerLine - 1), (float)z / (vertsPerLine - 1));
                }
            }

            int triIndex = 0;
            for (int z = 0; z < vertsPerLine -1; z++)
            {
                for (int x = 0; x < vertsPerLine -1; x++)
                {
                    int index = x + z * vertsPerLine;
                    triangles[triIndex++] = index;
                    triangles[triIndex++] = index + vertsPerLine;
                    triangles[triIndex++] = index + vertsPerLine + 1;

                    triangles[triIndex++] = index;
                    triangles[triIndex++] = index + vertsPerLine + 1;
                    triangles[triIndex++] = index + 1;
                }
            }
            mesh = new Mesh
            {
                name = "Generated Mesh Terrain"
            };
            mesh.vertices = vertices;
            mesh.uv = uvs;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();

            MeshFilter filter = GetComponent<MeshFilter>();
            filter.sharedMesh = mesh;
        }
        
        #if UNITY_EDITOR
            private void OnValidate()
            {
                if (heightMap != null)
                {
                    SetHeightMap(heightMap);
                }
            }

        #endif
    }
}