using UnityEditor;
using UnityEngine;

using Benoitlagrange.MapGeneratorFramework.Map.Noise.Samplers;

namespace Benoitlagrange.MapGeneratorFramework.Map.Noise.editor
{



    [CustomEditor(typeof(BaseNoiseSampler), true)]
    public class BaseNoiseSamplerEditor : Editor
    {
        private Texture2D previewTexture;
        private const int previewSize = 128;

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            DrawDefaultInspector();


            if (GUILayout.Button("Refresh Preview") || previewTexture == null)
            {
                GeneratePreview();
            }

            if (previewTexture != null)
            {
                GUILayout.Label(previewTexture, GUILayout.Width(previewSize), GUILayout.Height(previewSize));
            }

            serializedObject.ApplyModifiedProperties();
        }

        private void GeneratePreview()
        {
            BaseNoiseSampler sampler = (BaseNoiseSampler)target;
            previewTexture = new Texture2D(previewSize, previewSize, TextureFormat.RGB24, false);

            for (int y = 0; y < previewSize; y++)
            {
                for (int x = 0; x < previewSize; x++)
                {
                    float nx = (float)x / previewSize;
                    float ny = (float)y / previewSize;
                    float v = sampler.Sample(nx, ny);
                    Color c = new Color(v, v, v);
                    previewTexture.SetPixel(x, y, c);
                }
            }

            previewTexture.Apply();
        }
    }
}