using UnityEditor;
using UnityEngine;
using Benoitlagrange.MapGeneratorFramework.Map.Noise.Samplers;

namespace Benoitlagrange.MapGeneratorFramework.Map.Noise.editor
{
    [CustomEditor(typeof(DomainWarpSampler))]
    public class DomainWarpSamplerEditor : BaseNoiseSamplerEditor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            DomainWarpSampler sampler = (DomainWarpSampler)target;

            EditorGUILayout.LabelField("Warp Sampler", EditorStyles.boldLabel);
            sampler.warpSource = (BaseNoiseSampler)EditorGUILayout.ObjectField("Warp Source", sampler.warpSource, typeof(BaseNoiseSampler), false);
            sampler.warpTarget = (BaseNoiseSampler)EditorGUILayout.ObjectField("Warp Target", sampler.warpTarget, typeof(BaseNoiseSampler), false);
            sampler.warpStrength = EditorGUILayout.FloatField("Warp Strength", sampler.warpStrength);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("General", EditorStyles.boldLabel);
            DrawDefaultInspector();

            if (GUILayout.Button("Refresh Preview"))
            {
                var previewField = typeof(BaseNoiseSamplerEditor).GetField("previewTexture", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                previewField?.SetValue(this, null); // Reset texture
            }

            serializedObject.ApplyModifiedProperties();

            base.OnInspectorGUI();
        }
    }
}