using UnityEngine;
using UnityEditor;
using System.Collections.Generic;
namespace Benoitlagrange.MapGeneratorFramework.Map.Palette
{
    [CustomEditor(typeof(TexturePalette))]
    public class TexturePaletteEditor : Editor
    {
        private TexturePalette palette;

        private void OnEnable()
        {
            palette = (TexturePalette)target;
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            EditorGUILayout.LabelField("Texture Layers", EditorStyles.boldLabel);

            for (int i = 0; i < palette.textures.Count; i++)
            {
                var entry = palette.textures[i];

                EditorGUILayout.BeginVertical("box");

                entry.enabled = EditorGUILayout.Toggle("Enabled", entry.enabled);
                entry.name = EditorGUILayout.TextField("Name", entry.name);

                entry.terrainLayer = (TerrainLayer)EditorGUILayout.ObjectField("Terrain Layer", entry.terrainLayer, typeof(TerrainLayer), false);

                EditorGUILayout.LabelField("Height Range not normalized");
                entry.minHeight = EditorGUILayout.FloatField("Min Height", entry.minHeight);
                entry.maxHeight = EditorGUILayout.FloatField("Max Height", entry.maxHeight);

                if (entry.maxHeight < entry.minHeight)
                    entry.maxHeight = entry.minHeight;

                EditorGUILayout.Space();

                entry.useSlope = EditorGUILayout.Toggle("Use Slope Range", entry.useSlope);
                if (entry.useSlope)
                {
                    entry.minSlope = EditorGUILayout.Slider("Min Slope (deg)", entry.minSlope, 0f, 90f);
                    entry.maxSlope = EditorGUILayout.Slider("Max Slope (deg)", entry.maxSlope, 0f, 90f);

                    if (entry.maxSlope < entry.minSlope)
                        entry.maxSlope = entry.minSlope;
                }

                if (GUILayout.Button("Remove Texture"))
                {
                    palette.textures.RemoveAt(i);
                    break;
                }

                EditorGUILayout.EndVertical();
            }

            EditorGUILayout.Space();

            if (GUILayout.Button("Add Texture"))
            {
                palette.textures.Add(new TexturePalette.TextureEntry());
            }

            serializedObject.ApplyModifiedProperties();
            EditorUtility.SetDirty(palette);
        }
    }
}