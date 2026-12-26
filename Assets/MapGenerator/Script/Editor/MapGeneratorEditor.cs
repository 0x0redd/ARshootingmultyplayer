using UnityEditor;
using UnityEngine;
using Benoitlagrange.MapGeneratorFramework.Map.Core;
namespace Benoitlagrange.MapGeneratorFramework.editor
{
    
    [CustomEditor(typeof(MapGenerator))]
    public class MapGeneratorEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            MapGenerator generator = (MapGenerator)target;

            if (GUILayout.Button("Generate Map"))
            {
                generator.GenerateMap();
            }
        }
    }
}