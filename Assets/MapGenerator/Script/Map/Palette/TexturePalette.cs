using UnityEngine;
using System.Collections.Generic;
using System.Linq;
namespace Benoitlagrange.MapGeneratorFramework.Map.Palette
{
    [CreateAssetMenu(fileName = "NewTexturePalette", menuName = "Palette/Texture Palette")]
    public class TexturePalette : ScriptableObject
    {
        [System.Serializable]
        public class TextureEntry
        {
            public TerrainLayer terrainLayer;
            public string name = "Texture";

            public float minHeight = 0f;      //Reel height (ex: 100m)
            public float maxHeight = 1000f;

            public bool enabled = true;

            // Pente en degrés
            public bool useSlope = false;
            public float minSlope = 0f;
            public float maxSlope = 90f;

            public bool IsActiveAt(float worldHeight, float slopeDeg = 0f)
            {
                if (!enabled) return false;

                bool inHeightRange = worldHeight >= minHeight && worldHeight <= maxHeight;
                bool inSlopeRange = !useSlope || (slopeDeg >= minSlope && slopeDeg <= maxSlope);

                return inHeightRange && inSlopeRange;
            }
        }

        public List<TextureEntry> textures = new List<TextureEntry>();

        public TerrainLayer[] GetAllEnabledTerrainLayers()
        {
            return textures
                .Where(t => t.enabled && t.terrainLayer != null)
                .Select(t => t.terrainLayer)
                .ToArray();
        }

        public TextureEntry GetTextureEntryForLayer(TerrainLayer layer)
        {
            return textures.FirstOrDefault(t => t.terrainLayer == layer);
        }
    }
}