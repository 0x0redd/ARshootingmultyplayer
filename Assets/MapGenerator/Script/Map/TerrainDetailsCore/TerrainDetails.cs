using System.Collections.Generic;
using System.Collections;
using UnityEngine;
using Benoitlagrange.MapGeneratorFramework.Map.Core;
using Benoitlagrange.MapGeneratorFramework.Map.Palette;
using Benoitlagrange.MapGeneratorFramework.Map.MeshCore;
using System.Linq;
using Unity.VisualScripting;

namespace Benoitlagrange.MapGeneratorFramework.Map.TerrainDetailCore
{
    public class TerrainDetails : MonoBehaviour, IMapModule
    {
        [Header("Details palette")]
        public DetailPalette detailPalette;

        [Header("Details distance view")]
        [Range(5, 100)]
        public int distanceView = 20;

        [Header("Details resolution")]
        public int detailResolution = 1024;
        public int resolutionPerPatch = 8;

        [Header("Detail Objects Management")]
        public Transform detailParent;

        // Stockage des objets de détail générés
        private List<List<GameObject>> detailObjects = new List<List<GameObject>>();
        private Camera playerCamera;

        private void Start()
        {
            // Trouver la caméra principale pour le culling par distance
            playerCamera = Camera.main;
            if (playerCamera == null)
                playerCamera = FindFirstObjectByType<Camera>();
        }

        public void Process(GenerationContext context)
        {
            

            // Vérifier si on a un terrain classique ou un mesh terrain
            if (context.terrain != null)
            {
                StartCoroutine(ApplyDetailPaletteAsync(context.terrain, context));
            }
            else if (context.meshProvider != null)
            {
                
                StartCoroutine(ApplyDetailPaletteToMeshAsync(context.meshProvider, detailPalette));
            }
            else
            {
                Debug.LogWarning("TerrainDetails: No terrain or mesh terrain provider found.");
            }
        }

        public IEnumerator ApplyDetailPaletteAsync(Terrain terrain, GenerationContext context)
        {
            terrain.detailObjectDistance = distanceView;
            TerrainData terrainData = terrain.terrainData;
            terrainData.SetDetailResolution(detailResolution, resolutionPerPatch);
            

            List<DetailPrototype> prototypes = new();
            List<int[,]> layers = new();

            var biomePalette = context.biomePalette;
            var localBiomes = new List<BiomePalette.BiomeEntry>(biomePalette.biomes);
            localBiomes.Add(biomePalette.defaultBiome);

            foreach(var biome in localBiomes)
            {
                if(biome.detailsPalette == null) continue;
                
                foreach(var entry in biome.detailsPalette.entries)
                {
                    DetailPrototype proto = new DetailPrototype
                    {
                        minHeight = entry.minHeightScale,
                        maxHeight = entry.maxHeightScale,
                        minWidth = entry.minWidth,
                        maxWidth = entry.maxWidth,
                        healthyColor = entry.healthyColor,
                        dryColor = entry.dryColor,
                        noiseSpread = 0.1f
                    };

                    if (entry.renderMode == DetailPalette.DetailRenderMode.GrassBillboard)
                    {
                        proto.prototypeTexture = entry.texture;
                        proto.renderMode = DetailRenderMode.GrassBillboard;
                    }
                    else if (entry.renderMode == DetailPalette.DetailRenderMode.InstancedMesh)
                    {
                        proto.prototype = entry.meshPrefab;
                        proto.renderMode = DetailRenderMode.VertexLit;
                        proto.usePrototypeMesh = true;
                        proto.useInstancing = true;
                    }

                    prototypes.Add(proto);
                    layers.Add(new int[terrainData.detailHeight,terrainData.detailWidth]);
                }
            }
            
            
            int globalEntryIndex = 0;
            for(int biomeIndex =0; biomeIndex < localBiomes.Count; biomeIndex++)
            {
                var biome = localBiomes[biomeIndex];
             
                if(biome.detailsPalette == null) continue;  

                for(int localEntry = 0; localEntry < biome.detailsPalette.entries.Count; localEntry++)
                {
                   
                    var entry = biome.detailsPalette.entries[localEntry];
                    var layer = layers[globalEntryIndex];
                    
                    int step = Mathf.Max(1, terrainData.detailHeight / 10);
                    for(int z=0; z < terrainData.detailHeight; z++)
                    {
                        for(int x=0; x< terrainData.detailWidth; x++)
                        {

                            float normZ = (float)z / (terrainData.detailHeight -1);
                            float normX = (float) x / (terrainData.detailWidth -1);
                            float worldX = (normX * context.terrainSize.x) / context.terrainNoiseScale;
                            float worldY = (normZ * context.terrainSize.z) / context.terrainNoiseScale;
                      

                            if (context.biomePalette.GetBiomeAt(worldX, worldY) != biome){
                                continue;
                            }


                            float posZ = normZ * terrainData.size.z;
                            float posX = normX * terrainData.size.x;
                            float posY = terrain.SampleHeight(new Vector3(posX,0f,posZ));

                            float slope = terrainData.GetSteepness(normX,normZ);
                            bool heightOk = posY >= entry.minHeightWorld && posY <= entry.maxHeightWorld;
                            bool slopeOk = true;//!entry.useSlope || (slope >= entry.minSlope && slope <= entry.maxSlope);

                            if(heightOk && slopeOk && Random.value < (entry.density / 100f))
                            {
                                layer[z,x] = Mathf.RoundToInt(entry.density);
                            }
                        }
                        if(z % step == 0)
                            yield return null;
                    }
                    globalEntryIndex++;
                }
                terrainData.detailPrototypes = prototypes.ToArray();
                for(int i =0; i < layers.Count; i++)
                {
                    terrainData.SetDetailLayer(0,0,i,layers[i]);
                }
            }

            Debug.Log("[TerrainDetails] Generation async completed for Unity Terrain");
        }

        public IEnumerator ApplyDetailPaletteToMeshAsync(IMeshTerrainProvider meshProvider, DetailPalette detailPalette)
        {
            // Nettoyer les objets existants
            ClearDetailObjects();

            // Créer le parent si nécessaire
            if (detailParent == null)
            {
                GameObject parentObj = new GameObject("Detail Objects");
                parentObj.transform.SetParent(transform);
                detailParent = parentObj.transform;
            }

            float[,] heightMap = meshProvider.GetHeightMap();
            Vector3 size = meshProvider.Size;

            // Calculer la résolution des détails
            int detailWidth = detailResolution;
            int detailHeight = detailResolution;

            for (int entryIndex = 0; entryIndex < detailPalette.entries.Count; entryIndex++)
            {
                var entry = detailPalette.entries[entryIndex];
                List<GameObject> layerObjects = new List<GameObject>();

                int step = Mathf.Max(1, detailHeight / 20); // Plus petit step pour éviter les lags
                int processedCount = 0;

                for (int z = 0; z < detailHeight; z++)
                {
                    for (int x = 0; x < detailWidth; x++)
                    {
                        float normX = (float)x / (detailWidth - 1);
                        float normZ = (float)z / (detailHeight - 1);

                        // Calculer la position dans le monde
                        float posX = normX * size.x;
                        float posZ = normZ * size.z;

                        // Échantillonner la hauteur depuis la heightmap
                        float worldY = SampleHeightFromMap(heightMap, normX, normZ, size.y);
                        
                        // Calculer la pente
                        float slope = CalculateSlope(heightMap, x, z, detailWidth, detailHeight, size);

                        // Vérifier les conditions
                        bool heightOk = worldY >= entry.minHeightWorld && worldY <= entry.maxHeightWorld;
                        bool slopeOk = !entry.useSlope || (slope >= entry.minSlope && slope <= entry.maxSlope);

                        if (heightOk && slopeOk && Random.value < (entry.density / 100f))
                        {
                            // Créer l'objet de détail
                            GameObject detailObj = CreateDetailObject(entry, new Vector3(posX, worldY, posZ));
                            if (detailObj != null)
                            {
                                layerObjects.Add(detailObj);
                            }
                        }

                        processedCount++;
                    }

                    // Pause pour éviter les blocages
                    if (z % step == 0)
                    {
                        yield return null;
                    }
                }

                detailObjects.Add(layerObjects);
                Debug.Log($"[TerrainDetails] Generated {layerObjects.Count} objects for entry {entryIndex}");
            }

            // Démarrer le système de culling par distance
            StartCoroutine(UpdateDetailVisibility());

            Debug.Log("[TerrainDetails] Generation async completed for Mesh Terrain");
        }

        private GameObject CreateDetailObject(DetailPalette.DetailEntry entry, Vector3 position)
        {
            GameObject detailObj = null;

            if (entry.renderMode == DetailPalette.DetailRenderMode.GrassBillboard)
            {
                // Créer un billboard pour l'herbe (texture obsolète, on peut créer un quad coloré)
                detailObj = CreateBillboardObject(entry, position);
            }
            else if (entry.renderMode == DetailPalette.DetailRenderMode.InstancedMesh && entry.meshPrefab != null)
            {
                // Instancier le prefab mesh
                detailObj = Instantiate(entry.meshPrefab, position, Quaternion.identity, detailParent);
                
                // Appliquer les variations d'échelle
                float scaleX = Random.Range(entry.minWidth, entry.maxWidth);
                float scaleY = Random.Range(entry.minHeightScale, entry.maxHeightScale);
                float scaleZ = Random.Range(entry.minWidth, entry.maxWidth);
                detailObj.transform.localScale = new Vector3(scaleX, scaleY, scaleZ);

                // Rotation aléatoire pour plus de naturel
                detailObj.transform.rotation = Quaternion.Euler(0, Random.Range(0f, 360f), 0);
                
                // Appliquer une variation de couleur si possible
                ApplyColorVariation(detailObj, entry);
            }

            return detailObj;
        }

        private GameObject CreateBillboardObject(DetailPalette.DetailEntry entry, Vector3 position)
        {
            GameObject billboard = new GameObject($"Grass Billboard - {entry.name}");
            billboard.transform.SetParent(detailParent);
            billboard.transform.position = position;

            // Créer un quad avec le material approprié
            MeshFilter meshFilter = billboard.AddComponent<MeshFilter>();
            MeshRenderer meshRenderer = billboard.AddComponent<MeshRenderer>();

            // Créer un quad simple
            meshFilter.mesh = CreateQuadMesh();
            
            // Créer un material simple coloré (puisque texture est obsolète)
            Material mat = new Material(Shader.Find("Standard"));
            
            // Mélanger les couleurs healthy et dry pour la variation
            Color finalColor = Color.Lerp(entry.dryColor, entry.healthyColor, Random.Range(0.3f, 1f));
            mat.color = finalColor;
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Glossiness", 0.1f);
            
            meshRenderer.material = mat;

            // Appliquer l'échelle
            float scaleX = Random.Range(entry.minWidth, entry.maxWidth);
            float scaleY = Random.Range(entry.minHeightScale, entry.maxHeightScale);
            billboard.transform.localScale = new Vector3(scaleX, scaleY, 1f);

            // Rotation aléatoire
            billboard.transform.rotation = Quaternion.Euler(0, Random.Range(0f, 360f), 0);

            return billboard;
        }

        private Mesh CreateQuadMesh()
        {
            Mesh mesh = new Mesh();
            
            Vector3[] vertices = new Vector3[4]
            {
                new Vector3(-0.5f, 0f, 0f),
                new Vector3(0.5f, 0f, 0f),
                new Vector3(-0.5f, 1f, 0f),
                new Vector3(0.5f, 1f, 0f)
            };

            Vector2[] uv = new Vector2[4]
            {
                new Vector2(0, 0),
                new Vector2(1, 0),
                new Vector2(0, 1),
                new Vector2(1, 1)
            };

            int[] triangles = new int[6] { 0, 2, 1, 2, 3, 1 };

            mesh.vertices = vertices;
            mesh.uv = uv;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();

            return mesh;
        }

        private void ApplyColorVariation(GameObject detailObj, DetailPalette.DetailEntry entry)
        {
            // Essayer d'appliquer une variation de couleur aux renderers de l'objet
            MeshRenderer[] renderers = detailObj.GetComponentsInChildren<MeshRenderer>();
            
            foreach (MeshRenderer renderer in renderers)
            {
                if (renderer.material != null)
                {
                    // Créer une instance du material pour éviter de modifier l'original
                    Material instanceMat = new Material(renderer.material);
                    
                    // Mélanger avec les couleurs de santé
                    Color baseColor = instanceMat.color;
                    Color healthVariation = Color.Lerp(entry.dryColor, entry.healthyColor, Random.Range(0.2f, 0.8f));
                    
                    // Appliquer une variation subtile
                    instanceMat.color = Color.Lerp(baseColor, healthVariation, 0.3f);
                    
                    renderer.material = instanceMat;
                }
            }
        }

        private float SampleHeightFromMap(float[,] heightMap, float normX, float normZ, float maxHeight)
        {
            int width = heightMap.GetLength(0);
            int height = heightMap.GetLength(1);

            int x = Mathf.Clamp(Mathf.FloorToInt(normX * (width - 1)), 0, width - 1);
            int z = Mathf.Clamp(Mathf.FloorToInt(normZ * (height - 1)), 0, height - 1);

            return heightMap[x, z] * maxHeight;
        }

        private float CalculateSlope(float[,] heightMap, int x, int z, int width, int height, Vector3 size)
        {
            if (x <= 0 || x >= width - 1 || z <= 0 || z >= height - 1)
                return 0f;

            float heightD = heightMap[z - 1, x] * size.y;
            float heightU = heightMap[z + 1, x] * size.y;
            float heightL = heightMap[z, x - 1] * size.y;
            float heightR = heightMap[z, x + 1] * size.y;

            float dz = (heightU - heightD) / (2f * size.x / width);
            float dx = (heightR - heightL) / (2f * size.z / height);

            return Mathf.Atan(Mathf.Sqrt(dx * dx + dz * dz)) * Mathf.Rad2Deg;
        }

        private IEnumerator UpdateDetailVisibility()
        {
            while (true)
            {
                if (playerCamera != null)
                {
                    Vector3 cameraPos = playerCamera.transform.position;

                    foreach (var layer in detailObjects)
                    {
                        foreach (var obj in layer)
                        {
                            if (obj != null)
                            {
                                float distance = Vector3.Distance(cameraPos, obj.transform.position);
                                obj.SetActive(distance <= distanceView);
                            }
                        }
                    }
                }

                yield return new WaitForSeconds(0.5f); // Mise à jour toutes les 0.5 secondes
            }
        }

        private void ClearDetailObjects()
        {
            foreach (var layer in detailObjects)
            {
                foreach (var obj in layer)
                {
                    if (obj != null)
                        DestroyImmediate(obj);
                }
            }
            detailObjects.Clear();
        }

        private void OnDestroy()
        {
            ClearDetailObjects();
        }

        public string GetModuleName() => "Terrain Details";
    }
}