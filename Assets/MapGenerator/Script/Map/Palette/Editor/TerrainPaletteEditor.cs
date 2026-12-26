using UnityEditor;
using UnityEngine;
using System.Collections.Generic;

using Benoitlagrange.MapGeneratorFramework.Map.Noise.Samplers;
namespace Benoitlagrange.MapGeneratorFramework.Map.Palette
{
    [CustomEditor(typeof(TerrainPalette))]
    public class TerrainPaletteEditor : Editor
    {
        private Texture2D previewTexture;
        private const int previewSize = 128;


        private Dictionary<BaseNoiseSampler, Editor> samplerEditors = new();

        public override void OnInspectorGUI()
        {
            TerrainPalette palette = (TerrainPalette)target;

            serializedObject.Update();

            // --- Sampler Layers ---
            EditorGUILayout.LabelField("Sampler Layers", EditorStyles.boldLabel);

            for (int i = 0; i < palette.layers.Count; i++)
            {
                var entry = palette.layers[i];

                EditorGUILayout.BeginVertical("box");
                entry.enabled = EditorGUILayout.Toggle("Enabled", entry.enabled);
                entry.name = EditorGUILayout.TextField("Name", entry.name);

                BaseNoiseSampler oldSampler = entry.heightSampler;
                entry.heightSampler = (BaseNoiseSampler)EditorGUILayout.ObjectField("Sampler", entry.heightSampler, typeof(BaseNoiseSampler), false);

                if (entry.heightSampler != oldSampler)
                {
                    if (oldSampler != null) ClearSamplerEditor(oldSampler);
                    if (entry.heightSampler != null) CreateSamplerEditor(entry.heightSampler);
                }

                entry.weight = EditorGUILayout.Slider("Weight", entry.weight, 0f, 10f);



                // Show sampler editor if assigned
                if (entry.heightSampler != null && samplerEditors.TryGetValue(entry.heightSampler, out var samplerEditor))
                {
                    EditorGUILayout.Space();
                    EditorGUILayout.LabelField("Sampler Settings", EditorStyles.boldLabel);
                    samplerEditor.OnInspectorGUI();
                }

                if (GUILayout.Button("Remove Layer"))
                {
                    ClearSamplerEditor(entry.heightSampler);
                    palette.layers.RemoveAt(i);
                    break;
                }

                EditorGUILayout.EndVertical();
            }

            if (GUILayout.Button("Add Layer"))
            {
                palette.layers.Add(new TerrainPalette.SamplerEntry());
            }

            EditorGUILayout.Space();



            // --- Preview ---
            if (GUILayout.Button("Generate Preview") || previewTexture == null)
            {
                GeneratePreview(palette);
            }

            if (previewTexture != null)
            {
                GUILayout.Label(previewTexture, GUILayout.Width(previewSize), GUILayout.Height(previewSize));
            }

            serializedObject.ApplyModifiedProperties();
            EditorUtility.SetDirty(palette);
        }

        private void GeneratePreview(TerrainPalette palette)
        {
            if (previewTexture == null)
                previewTexture = new Texture2D(previewSize, previewSize);

            for (int y = 0; y < previewSize; y++)
            {
                for (int x = 0; x < previewSize; x++)
                {
                    float nx = (float)x / (previewSize - 1);
                    float ny = (float)y / (previewSize - 1);

                    // Call evaluate with normalized nx,ny
                    float value = palette.Evaluate(nx, ny);
                    Color col = new Color(value, value, value, 1f);
                    previewTexture.SetPixel(x, y, col);
                }
            }
            previewTexture.Apply();
        }

        private void CreateSamplerEditor(BaseNoiseSampler sampler)
        {
            if (sampler != null && !samplerEditors.ContainsKey(sampler))
            {
                var editor = Editor.CreateEditor(sampler);
                samplerEditors[sampler] = editor;
            }
        }

        private void ClearSamplerEditor(BaseNoiseSampler sampler)
        {
            if (sampler != null && samplerEditors.TryGetValue(sampler, out var editor))
            {
                DestroyImmediate(editor);
                samplerEditors.Remove(sampler);
            }
        }

        private void OnDisable()
        {
            foreach (var editor in samplerEditors.Values)
            {
                DestroyImmediate(editor);
            }
            samplerEditors.Clear();
        }
    }
}