using UnityEngine;
using System.Collections.Generic;
#if UNITY_EDITOR
using UnityEditor;
#endif
namespace Benoitlagrange.MapGeneratorFramework.Map.Palette
{
    [CreateAssetMenu(fileName = "NewObjectPalette", menuName = "Palette/Object Palette")]
    public class ObjectPalette : ScriptableObject
    {

        [System.Serializable]
        public class ObjectEntry
        {
            public GameObject prefab;
            public string name = "Object";
            public float minHeight = 0f;
            public float maxHeight = 200f;
            [Header("Tag name should be created before using it here")]
            public string tag = "";

            [Header("One entry without slope or with high max slope value is required")]
            public bool useSlope = false;
            public float minSlope = 0f;
            public float maxSlope = 90f;
            [Range(0f, 1f)]
            public float density = 0.1f;
            public float computedRadius;
            public void UpdateRadius()
            {
                computedRadius = ComputePrefabRadius(prefab);
            }
        }
        [Header("Object Palette")]
        public int objectCount = 0;
        public List<ObjectEntry> entries = new List<ObjectEntry>();
        

        public static float ComputePrefabRadius(GameObject prefab)
        {
            if (prefab == null)
            {
                Debug.LogWarning("ComputePrefabRadius called with null prefab.");
                return 0f;
            }

#if UNITY_EDITOR
            // Temporary instantiate the prefab
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            if (instance == null)
            {
                Debug.LogWarning("Failed to instantiate prefab for radius computation.");
                return 1f;
            }

            // Calculate bounds via all Renderers
            Bounds combinedBounds = new Bounds(instance.transform.position, Vector3.zero);
            bool hasRenderer = false;

            foreach (var renderer in instance.GetComponentsInChildren<Renderer>())
            {
                if (!hasRenderer)
                {
                    combinedBounds = renderer.bounds;
                    hasRenderer = true;
                }
                else
                {
                    combinedBounds.Encapsulate(renderer.bounds);
                }
            }

            // immediately destroy the temporary instance
            Object.DestroyImmediate(instance);

            if (!hasRenderer)
            {
                Debug.LogWarning("No renderer found on prefab when computing radius.");
                return 1f;
            }
            Vector2 groundSize = new Vector2(combinedBounds.size.x, combinedBounds.size.z);
            return groundSize.magnitude;
#else
        return 1f;
#endif
        }
    }
}