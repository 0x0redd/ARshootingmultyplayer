using UnityEditor;
using UnityEngine;
namespace Benoitlagrange.MapGeneratorFramework.editor
{
    public class TerrainTextureResetWindow : EditorWindow
    {
        [MenuItem("Tools/Terrain/Reset Textures")]
        public static void ShowWindow()
        {
            GetWindow<TerrainTextureResetWindow>("Reset Terrain Textures");
        }

        private Terrain targetTerrain;

        private void OnGUI()
        {
            GUILayout.Label("Reset Terrain Textures", EditorStyles.boldLabel);

            targetTerrain = (Terrain)EditorGUILayout.ObjectField("Target Terrain", targetTerrain, typeof(Terrain), true);

            if (targetTerrain == null)
            {
                EditorGUILayout.HelpBox("Please assign a Terrain object.", MessageType.Warning);
                return;
            }

            if (GUILayout.Button("Reset Textures"))
            {
                ResetTextures(targetTerrain);
            }
        }

        private void ResetTextures(Terrain terrain)
        {
            TerrainData terrainData = terrain.terrainData;

            int w = terrainData.alphamapWidth;
            int h = terrainData.alphamapHeight;
            int layers = terrainData.alphamapLayers;

            float[,,] splatmap = new float[w, h, layers];

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    for (int i = 0; i < layers; i++)
                    {
                        splatmap[x, y, i] = (i == 0) ? 1f : 0f;
                    }
                }
            }

            terrainData.SetAlphamaps(0, 0, splatmap);
            Debug.Log("Terrain textures reset on " + terrain.name);
        }
    }
}