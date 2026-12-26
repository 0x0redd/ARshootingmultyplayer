using UnityEngine;
using System.Collections.Generic;
using Benoitlagrange.MapGeneratorFramework.Map.Core;
using Benoitlagrange.MapGeneratorFramework.Map.Palette;
using Benoitlagrange.MapGeneratorFramework.Map.Anchor;





#if UNITY_EDITOR
using UnityEditor;
#endif
namespace Benoitlagrange.MapGeneratorFramework.Map.TerrainObject
{
    [ExecuteAlways]
    public class ObjectPlacementSystem : MonoBehaviour, IMapModule
    {


        private AnchorPlacer anchorPlacer;
        private List<GameObject> spawnedObjects = new List<GameObject>();

        private void Awake()
        {
            anchorPlacer = GetComponent<AnchorPlacer>() ?? gameObject.AddComponent<AnchorPlacer>();
        }



        public void Process(GenerationContext context)
        {
            ClearSpawnedObjects();

            if (context.terrain == null)
            {
                Debug.LogError("No terrain provided in context!");
                return;
            }

            Debug.Log($"[ObjectPlacementSystem] Processing on terrain: {context.terrain.name}");

            // Générer les ancres via AnchorPlacer
            List<AnchorPoint> anchors = anchorPlacer.PlaceAllAnchors(context);


            PlaceObjects(context, anchors);
        }

        public string GetModuleName() => "Advanced Object Placement System";

        private void PlaceObjects(GenerationContext context, List<AnchorPoint> anchors)
        {
            foreach (var anchor in anchors)
            {
                var palette = GetPaletteByBiome(anchor.biome, anchor.paletteIndex);
                if (palette == null || palette.entries.Count == 0) continue;

                float slope = TerrainUtils.CalculateSlope(context, anchor.position);
                var validEntries = FilterValidObjects(palette.entries, anchor.position.y, slope);

                if (validEntries.Count == 0) continue;

                var selected = SelectRandomEntry(validEntries);
                if (selected?.prefab == null) continue;

                float yOffset = GetBottomYOffset(selected.prefab);
                Vector3 spawnPos = anchor.position + new Vector3(0, yOffset, 0);
                var obj = Instantiate(selected.prefab, spawnPos, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), transform);
                obj.name = $"spawn_biome_{anchor.biome.name.ToString().ToLower()}_palette_{anchor.paletteIndex.ToString().ToLower()}_{selected.name}";
                spawnedObjects.Add(obj);
            }
        }


        private ObjectPalette GetPaletteByBiome(BiomePalette.BiomeEntry biome, int paletteIndex)
        {
            return biome.objectPalettes[paletteIndex];
        }


        private List<ObjectPalette.ObjectEntry> FilterValidObjects(List<ObjectPalette.ObjectEntry> entries, float height, float slope)
        {
            var valid = new List<ObjectPalette.ObjectEntry>();
            foreach (var entry in entries)
            {
                bool heightOK = height >= entry.minHeight && height <= entry.maxHeight;
                bool slopeOK = !entry.useSlope || (slope >= entry.minSlope && slope <= entry.maxSlope);

                if (heightOK && slopeOK)
                    valid.Add(entry);
            }

            return valid;
        }

        private ObjectPalette.ObjectEntry SelectRandomEntry(List<ObjectPalette.ObjectEntry> entries)
        {
            float totalWeight = 0f;
            foreach (var e in entries) totalWeight += e.density;

            float rand = Random.Range(0f, totalWeight);
            float current = 0f;

            foreach (var e in entries)
            {
                current += e.density;
                if (rand <= current) return e;
            }

            return null;
        }


        public void ClearSpawnedObjects()
        {
            foreach (var obj in spawnedObjects)
            {
                if (obj == null) continue;
                if (Application.isPlaying)
                    Destroy(obj);
                else
                    DestroyImmediate(obj);
            }

            spawnedObjects.Clear();
        }

        private static float GetBottomYOffset(GameObject prefab)
        {
#if UNITY_EDITOR
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            if (instance == null) return 0f;

            var renderers = instance.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
            {
                Object.DestroyImmediate(instance);
                return 0f;
            }

            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);

            float offset = instance.transform.position.y - bounds.min.y;

            Object.DestroyImmediate(instance);
            return offset;
#else
        return 0f;
#endif
        }

        private void OnDestroy()
        {
            ClearSpawnedObjects();
        }
    }
}