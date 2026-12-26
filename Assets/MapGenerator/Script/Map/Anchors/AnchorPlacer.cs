using System.Collections.Generic;
using Benoitlagrange.MapGeneratorFramework.Map.Core;
using Benoitlagrange.MapGeneratorFramework.Map.Palette;
using Benoitlagrange.MapGeneratorFramework.Map.TerrainObject;
using UnityEngine;
namespace Benoitlagrange.MapGeneratorFramework.Map.Anchor
{
    [ExecuteAlways]
    public class AnchorPlacer : MonoBehaviour
    {
        [Header("Define the transition between anchor and terrain")]
        public float flattenSmoothness = 0.5f;

        [SerializeField]
        private AnimationCurve smoothingCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);

        [Header("Floating object detection")]
        [SerializeField]
        private float floatingThreshold = 0.5f;
        [SerializeField]
        private LayerMask objectsToCheck = -1;
        [SerializeField]
        private bool autoFixFloatingObjects = true;
 

        private List<AnchorPoint> allAnchors = new List<AnchorPoint>();
        [Header("Placement Settings")]
        [SerializeField]
        private int maxAttemptsMultiplier = 20; // 
        [SerializeField]
        private bool useAdaptiveMargin = true;
        [SerializeField]
        private bool allowPartialPlacement = true;
        [SerializeField]
        private bool debugPlacement = true;

        public List<AnchorPoint> PlaceAllAnchors(GenerationContext context)
        {
            // Clean l'existant
            allAnchors.Clear();
            
        
            var biomes = new List<BiomePalette.BiomeEntry>(context.biomePalette.biomes);
            biomes.Add(context.biomePalette.defaultBiome);
           
            for(var biomeIndex = 0; biomeIndex < biomes.Count; biomeIndex++)
            {
                var currentBiome = biomes[biomeIndex];
                if(currentBiome.objectPalettes == null)
                {
                    Debug.LogWarning($"No object palettes found for biome {currentBiome.name}");
                    continue;
                }

                for(var paletteIndex = 0; paletteIndex < currentBiome.objectPalettes.Count; paletteIndex++){
                    var currentPalette = currentBiome.objectPalettes[paletteIndex];
                    var maxRadius = AnchorUtils.GetMaxRadius(currentPalette);
                    var maxHeight = AnchorUtils.GetMaxHeight(currentPalette);
                    var objectMaxCount = currentPalette.objectCount;
                    GenerateAnchors(context, objectMaxCount, maxRadius, maxHeight, biomes[biomeIndex] , paletteIndex);
                }

                
            }

            if (autoFixFloatingObjects)
            {

                FixFloatingObjects(context);
            }

            return allAnchors;
        }

        private int GenerateAnchors(GenerationContext context, int count, float radius, float maxAllowedHeight, BiomePalette.BiomeEntry biome, int paletteIndex)
        {
            
            Vector3 terrainSize = context.IsUsingMesh ? context.meshProvider.Size : context.terrain.terrainData.size;
            if (count <= 0) return 0;

            // Vérifications de sécurité initiales
            if (context == null)
            {
                Debug.LogError("[AnchorPlacer] Generation Context is null");
                return 0;
            }

            if (debugPlacement)
            {
                Debug.Log($"[AnchorPlacer] start placement {biome.name}: {count} objects, radius {radius}, terrain {terrainSize.x}x{terrainSize.z}");
            }

            List<AnchorPoint> anchors = new List<AnchorPoint>();

            //adaptative margin
            float baseMargin = radius * 1.3f;
            float currentMargin = baseMargin;


            if (terrainSize.x < currentMargin * 2 || terrainSize.z < currentMargin * 2)
            {
                Debug.LogWarning($"[AnchorPlacer] Terrain is too small for {biome}! Size: {terrainSize.x}x{terrainSize.z}, Required margin: {currentMargin * 2}");
                currentMargin = Mathf.Min(terrainSize.x, terrainSize.z) * 0.1f; // emergency margin
            }

            int attempts = 0;
            int maxAttempts = count * maxAttemptsMultiplier;
            int failedAttempts = 0;
            string lastFailureReason = "";

            while (anchors.Count < count && attempts < maxAttempts)
            {
                attempts++;


                if (useAdaptiveMargin && failedAttempts > count * 3)
                {
                    currentMargin = Mathf.Max(radius * 0.5f, currentMargin * 0.85f);
                    failedAttempts = 0;

                    if (debugPlacement)
                    {
                        Debug.Log($"[AnchorPlacer] Marged reduced {biome}: {currentMargin:F2} (Attempts {attempts})");
                    }
                }

                // Génération de position avec vérification
                float availableX = terrainSize.x - (2 * currentMargin);
                float availableZ = terrainSize.z - (2 * currentMargin);

                if (availableX <= 0 || availableZ <= 0)
                {
                    lastFailureReason = $"Insufficient available space: {availableX}x{availableZ}";
                    failedAttempts++;
                    continue;
                }

                float x = Random.Range(currentMargin, terrainSize.x - currentMargin);
                float z = Random.Range(currentMargin, terrainSize.z - currentMargin);
            
                float normalizedX = x / terrainSize.x;
                float normalizedZ = z / terrainSize.z; 
                float worldX = (normalizedX * context.terrainSize.x) / context.terrainNoiseScale;
                float worldY = (normalizedZ * context.terrainSize.z) / context.terrainNoiseScale;

        
                BiomePalette.BiomeEntry biomeAtPos = context.biomePalette.GetBiomeAt(worldX,worldY);

                if (biomeAtPos != biome)
                {
                   
                    failedAttempts++;
                    lastFailureReason = "Wrong biome.";
                    continue;
                }

                Vector3 candidatePos = new Vector3(x, 0f, z);


                float averageHeight;
                try
                {
                    
                    averageHeight = AnchorUtils.GetAverageHeightInRadius(context, candidatePos, radius);
                    if (float.IsNaN(averageHeight) || float.IsInfinity(averageHeight))
                    {
                        lastFailureReason = "Invalid height returned by AnchorUtils";
                        failedAttempts++;
                        continue;
                    }
                    if (averageHeight > maxAllowedHeight)
                    {
                        lastFailureReason = $"Height too high: {averageHeight:F2} > max {maxAllowedHeight:F2}";
                        failedAttempts++;
                        continue;
                    }
                }
                catch (System.Exception e)
                {
                    lastFailureReason = $"Error AnchorUtils.GetAverageHeightInRadius: {e.Message}";
                    failedAttempts++;
                    continue;
                }

                Vector3 flattenedPos = new Vector3(x, averageHeight, z);


                bool tooClose = false;
                float minDistanceFound = float.MaxValue;
                string conflictDetails = "";

                foreach (var a in allAnchors)
                {
                    try
                    {
                        float combinedRadius = a.radius + radius;
                        float actualDistance = Vector3.Distance(a.position, flattenedPos);

                        minDistanceFound = Mathf.Min(minDistanceFound, actualDistance);

                        if (actualDistance < combinedRadius)
                        {
                            tooClose = true;
                            conflictDetails = $"Conflict with {a.biome.name} at distance {actualDistance:F2} (min required: {combinedRadius:F2})’;";
                            break;
                        }
                    }
                    catch (System.Exception e)
                    {
                        Debug.LogWarning($"[AnchorPlacer] Distance verification error: {e.Message}");
                        tooClose = true;
                        break;
                    }
                }

                if (tooClose)
                {
                    lastFailureReason = conflictDetails.Length > 0 ? conflictDetails : "Too close from other anchor";
                    failedAttempts++;
                    continue;
                }


                try
                {
                    TerrainUtils.FlattenAreaForContext(flattenedPos, radius, flattenSmoothness, smoothingCurve, context);


                    averageHeight = AnchorUtils.GetAverageHeightInRadius(context, candidatePos, radius);
                    if (float.IsNaN(averageHeight) || float.IsInfinity(averageHeight))
                    {
                        lastFailureReason = "Invalid height after flattening";
                        failedAttempts++;
                        continue;
                    }

                    flattenedPos = new Vector3(x, averageHeight, z);
                }
                catch (System.Exception e)
                {
                    lastFailureReason = $"Error TerrainUtils.FlattenArea: {e.Message}";
                    failedAttempts++;
                    continue;
                }

             
                try
                {
                    AnchorPoint newAnchor = new AnchorPoint(flattenedPos,radius, biome, paletteIndex);
                    anchors.Add(newAnchor);
                    allAnchors.Add(newAnchor);
                    failedAttempts = 0;

                    if (debugPlacement)
                    {
                        Debug.Log($"[AnchorPlacer]  #{anchors.Count} placed at ({x:F1}, {z:F1}, {averageHeight:F1}) after {attempts} attempts");
                    }
                }
                catch (System.Exception e)
                {
                    lastFailureReason = $"Error creating AnchorPoint: {e.Message}";
                    failedAttempts++;
                    continue;
                }
            }

            // Diagnostic final
            if (anchors.Count < count)
            {
                string warningMsg = $"[AnchorPlacer] Failed: only {anchors.Count}/{count} {biome.name} placed after {attempts} attempts.";
                warningMsg += $"\nLast fail reason: {lastFailureReason}";
                warningMsg += $"\nTerrain: {terrainSize.x}x{terrainSize.z}, Radius: {radius}, Current marge: {currentMargin:F2}";


                if (anchors.Count == 0)
                {
                    Debug.LogError(warningMsg);
                    Debug.LogError("NO anchors placed! Check AnchorUtils and TerrainUtils!");
                }
                else if (!allowPartialPlacement)
                {
                    Debug.LogWarning(warningMsg);
                }
                else if (debugPlacement)
                {
                    Debug.Log(warningMsg + " (Authorised partial placement)");
                }
            }

            return anchors.Count;
        }

        public void FixFloatingObjects(GenerationContext context)
        {
            List<GameObject> fixedObjects = new List<GameObject>();
            foreach (var anchor in allAnchors)
            {
                var floatingObject = DetectFloatingObjectsAroundAnchor(context, anchor);
                foreach (var obj in floatingObject)
                {
                    if (!fixedObjects.Contains(obj))
                    {
                        Debug.LogError("fix floating object");
                        RepositionObjectOnTerrain(context, obj);
                        fixedObjects.Add(obj);
                    }
                }
            }
        }

        private List<GameObject> DetectFloatingObjectsAroundAnchor(GenerationContext context, AnchorPoint anchor, LayerMask? layerMask = null)
        {
            List<GameObject> floatingObjects = new List<GameObject>();
            LayerMask maskToUse = layerMask ?? objectsToCheck;

            Vector3 center = anchor.position + Vector3.up * 1f;
            Vector3 halfExtents = new Vector3(anchor.radius, 1f, anchor.radius);
            Quaternion rotation = Quaternion.identity;

            Collider[] colliders = Physics.OverlapBox(center, halfExtents, rotation, maskToUse);

            foreach (var collider in colliders)
            {
                GameObject obj = collider.gameObject;

                // Ignore terrain-related objects
                if (context.terrain != null && obj == context.terrain.gameObject)
                    continue;


                if (IsObjectFloating(context, obj))
                {
                    floatingObjects.Add(obj);
                    Debug.Log($"[FloatingDetector] Floating object detected: {obj.name}");
                }
            }

            if (floatingObjects.Count == 0)
                Debug.Log("[FloatingDetector] No floating objects detected");

            return floatingObjects;
        }

        private bool IsObjectFloating(GenerationContext context, GameObject obj)
        {
            Vector3 pos = obj.transform.position;
            float terrainHeight = AnchorUtils.GetAverageHeightInRadius(context, pos, 0.5f); 
            float distance = pos.y - terrainHeight;
            return Mathf.Abs(distance) > floatingThreshold;
        }

        private void RepositionObjectOnTerrain(GenerationContext context, GameObject obj)
        {
            Vector3 currentPos = obj.transform.position;
             float terrainHeight = AnchorUtils.GetAverageHeightInRadius(context, currentPos, 0.5f);


            // Optional: adjust based on object size (pivot/bounds)
            Renderer renderer = obj.GetComponentInChildren<Renderer>();
            float yOffset = 0f;

            if (renderer != null)
            {
                float objectBottom = renderer.bounds.min.y;
                float pivotY = obj.transform.position.y;
                yOffset = pivotY - objectBottom;
            }
            Vector3 newPosition = new Vector3(currentPos.x, terrainHeight + yOffset, currentPos.z);
            obj.transform.position = newPosition;

            Debug.Log($"[AnchorPlacer] Object '{obj.name}' repositioned from Y:{currentPos.y:F2} to Y:{newPosition.y:F2}");
        }
    }
}