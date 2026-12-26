using UnityEngine;
using UnityEditor;
using System;
using System.Reflection;
using System.Collections.Generic;
using Benoitlagrange.MapGeneratorFramework.Map.Noise.Samplers;

namespace Benoitlagrange.MapGeneratorFramework.editor
{
    public class NoiseVisualizerWindow : EditorWindow
    {
        private BaseNoiseSampler sampler;
        private Texture2D previewTexture;
        public int resolution = 128;

        private MonoScript selectedSamplerScript;

        private List<FieldInfo> editableFields = new List<FieldInfo>();

        [MenuItem("Tools/Noise Visualizer")]
        public static void ShowWindow()
        {
            GetWindow<NoiseVisualizerWindow>("Noise Visualizer");
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("Select Noise Sampler Script", EditorStyles.boldLabel);

            MonoScript newSelected = (MonoScript)EditorGUILayout.ObjectField("Sampler Script", selectedSamplerScript, typeof(MonoScript), false);
            if (newSelected != selectedSamplerScript)
            {
                selectedSamplerScript = newSelected;
                CreateSamplerInstance(selectedSamplerScript);
            }

            if (sampler == null)
            {
                EditorGUILayout.HelpBox("Select a Noise Sampler script derived from BaseNoiseSampler.", MessageType.Info);
                return;
            }

            DrawSamplerParameters();

            if (GUILayout.Button("Generate Preview") || previewTexture == null)
            {
                GeneratePreview();
            }

            if (previewTexture != null)
            {
                GUILayout.Label(previewTexture, GUILayout.Width(resolution), GUILayout.Height(resolution));
            }
        }

        private void CreateSamplerInstance(MonoScript script)
        {
            if (sampler != null)
                DestroyImmediate(sampler, true);

            editableFields.Clear();

            if (script == null)
            {
                sampler = null;
                return;
            }

            Type type = script.GetClass();
            if (type == null || !typeof(BaseNoiseSampler).IsAssignableFrom(type))
            {
                sampler = null;
                return;
            }

            sampler = CreateInstance(type) as BaseNoiseSampler;


            FieldInfo[] fields = type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            foreach (var f in fields)
            {
                bool isPublic = f.IsPublic;
                bool isSerialized = Attribute.IsDefined(f, typeof(SerializeField));
                bool isSupportedType = (f.FieldType == typeof(float) || f.FieldType == typeof(int) || f.FieldType == typeof(bool) || f.FieldType.IsEnum);

                if ((isPublic || isSerialized) && isSupportedType)
                {
                    editableFields.Add(f);
                }
            }
        }

        private void DrawSamplerParameters()
        {
            if (editableFields.Count == 0)
            {
                EditorGUILayout.LabelField("No editable parameters found.");
                return;
            }

            EditorGUILayout.LabelField("Parameters", EditorStyles.boldLabel);

            bool changed = false;

            foreach (var field in editableFields)
            {
                object val = field.GetValue(sampler);

                EditorGUI.BeginChangeCheck();

                if (field.FieldType == typeof(float))
                {
                    float fVal = (float)val;
                    float newVal = EditorGUILayout.FloatField(ObjectNames.NicifyVariableName(field.Name), fVal);
                    if (EditorGUI.EndChangeCheck())
                    {
                        field.SetValue(sampler, newVal);
                        changed = true;
                    }
                }
                else if (field.FieldType == typeof(int))
                {
                    int iVal = (int)val;
                    int newVal = EditorGUILayout.IntField(ObjectNames.NicifyVariableName(field.Name), iVal);
                    if (EditorGUI.EndChangeCheck())
                    {
                        field.SetValue(sampler, newVal);
                        changed = true;
                    }
                }
                else if (field.FieldType == typeof(bool))
                {
                    bool bVal = (bool)val;
                    bool newVal = EditorGUILayout.Toggle(ObjectNames.NicifyVariableName(field.Name), bVal);
                    if (EditorGUI.EndChangeCheck())
                    {
                        field.SetValue(sampler, newVal);
                        changed = true;
                    }
                }
                else if (field.FieldType.IsEnum)
                {
                    Enum enumVal = (Enum)val;
                    Enum newVal = EditorGUILayout.EnumPopup(ObjectNames.NicifyVariableName(field.Name), enumVal);
                    if (EditorGUI.EndChangeCheck())
                    {
                        field.SetValue(sampler, newVal);
                        changed = true;
                    }
                }
                else if (typeof(BaseNoiseSampler).IsAssignableFrom(field.FieldType))
                {
                    BaseNoiseSampler samplerVal = (BaseNoiseSampler)val;
                    BaseNoiseSampler newVal = (BaseNoiseSampler)EditorGUILayout.ObjectField(ObjectNames.NicifyVariableName(field.Name), samplerVal, typeof(BaseNoiseSampler), false);
                    if (EditorGUI.EndChangeCheck())
                    {
                        field.SetValue(sampler, newVal);
                        changed = true;
                    }
                }
            }

            if (changed)
            {
                GeneratePreview();
                Repaint();
            }
        }

        private void GeneratePreview()
        {
            previewTexture = new Texture2D(resolution, resolution, TextureFormat.RGB24, false);

            for (int y = 0; y < resolution; y++)
            {
                for (int x = 0; x < resolution; x++)
                {
                    float nx = (float)x / (resolution - 1);
                    float ny = (float)y / (resolution - 1);

                    float value = sampler.Sample(nx, ny);
                    value = Mathf.Clamp01(value);

                    Color col = new Color(value, value, value);
                    previewTexture.SetPixel(x, y, col);
                }
            }
            previewTexture.Apply();
        }

        private void OnDestroy()
        {
            if (sampler != null)
                DestroyImmediate(sampler, true);
        }
    }
}