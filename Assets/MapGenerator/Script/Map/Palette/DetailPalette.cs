using UnityEngine;
using System.Collections.Generic;
namespace Benoitlagrange.MapGeneratorFramework.Map.Palette
{
    [CreateAssetMenu(fileName = "NewObjectPalette", menuName = "Palette/Details Palette")]
    public class DetailPalette : ScriptableObject
    {
        public List<DetailEntry> entries = new();

        [System.Serializable]
        public class DetailEntry
        {
            public string name;
            public DetailRenderMode renderMode = DetailRenderMode.GrassBillboard;
            [System.Obsolete]
            public Texture2D texture;

            public GameObject meshPrefab;
            public Color healthyColor = Color.green;
            public Color dryColor = Color.yellow;
            public float minWidth = 0.5f;
            public float maxWidth = 1f;
            public float minHeightScale = 0.5f;

            public float maxHeightScale = 1f;
            [Range(0, 2000)]
            public float density = 1f;

            public float minHeightWorld = 0f;
            public float maxHeightWorld = 100f;

            public bool useSlope = false;
            public float minSlope = 0f;
            public float maxSlope = 30f;
        }
        public enum DetailRenderMode
        {
            GrassBillboard,
            InstancedMesh
        }
    }
}