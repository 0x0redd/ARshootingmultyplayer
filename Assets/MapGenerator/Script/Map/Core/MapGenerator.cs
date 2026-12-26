using Benoitlagrange.MapGeneratorFramework.Map.Palette;
using Benoitlagrange.MapGeneratorFramework.Map.MeshCore;
using UnityEngine;
using Benoitlagrange.MapGeneratorFramework.Map.Biomes;
using UnityEditor.EditorTools;

namespace Benoitlagrange.MapGeneratorFramework.Map.Core
{
    public enum TerrainSourceType {UnityTerrain, Mesh}

    [ExecuteAlways]
    public class MapGenerator : MonoBehaviour
    {
        public enum HeightmapResolution
        {
            Res129 = 129,
            Res257 = 257,
            Res513 = 513,
            Res1025 = 1025,
            Res2049 = 2049
        }
        [Header("Generation Setting")]
        [Tooltip("Palette containing all biome definitions and their noise configuration")]
        public BiomePalette biomePalette;
        [Tooltip("Legacy terrain palettes (used only if no BiomePalette is assigned)")]
        public TerrainPalette palette;

        [Header("Map Size")]
        [Tooltip("Number of height samples per axis. Higher = smoother terrain but more memory/processing")]
        public HeightmapResolution heightmapResolution = HeightmapResolution.Res513;
        [Tooltip("Physical dimensions of the terrain in world unit")]
        public Vector3 terrainSize = new Vector3(512, 100, 512);
        [Tooltip("Control noise terrain feature density. Higher = less noise feature (Biomes) but larger.")]
        public float terrainNoiseScale = 100f;

        [Header("Target")]
        [Tooltip("Choose between Unity's built-in Terrain component or a custom mesh-based terrain")]
        public TerrainSourceType terrainSource = TerrainSourceType.UnityTerrain;
        private Terrain terrain;
        private IMeshTerrainProvider meshProvider;
        private GenerationContext context;

        [Header("Biome Settings")]
        [Tooltip("Generate a biome map during terrain creation (required for biome-specific textures and objects)")]
        public bool generateBiomeMap = true;
        [Tooltip("Log biome generation information to console for debugging")]
        public bool logBiomeInfo = false;
        private BiomeEvaluator biomeEvaluator;

        [Header("Debug map")]
        [Tooltip("Enable if you want to recreate map on play")]
        public bool debugGenerateMap = false;

        private void Start()
        {
            if (debugGenerateMap)
            {
                GenerateMap();
            }
        }

        public void GenerateMap()
        {
            int resolution = (int)heightmapResolution;
           
            context = new GenerationContext
            {
                heightmapResolution = resolution,
                terrainSize = terrainSize,
                terrainNoiseScale = terrainNoiseScale,
                biomePalette = biomePalette,
                palette = palette
            };

            if (terrainSource == TerrainSourceType.UnityTerrain)
            {

                terrain = GetComponent<Terrain>();
                if (!terrain)
                {
                    Debug.LogError("[MapGenerator] Missing Terrain component.");
                    return;
                }

                TerrainData data = terrain.terrainData;
                if (data == null)
                {
                     data = new TerrainData();
    
                    // Create an asset file for the Terrain
                    #if UNITY_EDITOR
                    string scenePath = UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;
                    string sceneDir = System.IO.Path.GetDirectoryName(scenePath);
                    string assetPath = $"{sceneDir}/{terrain.gameObject.name}_TerrainData.asset";

                    if (!UnityEditor.AssetDatabase.IsValidFolder(sceneDir))
                    {
                        UnityEditor.AssetDatabase.CreateFolder(
                            System.IO.Path.GetDirectoryName(sceneDir),
                            System.IO.Path.GetFileName(sceneDir)
                        );
                    }

                    UnityEditor.AssetDatabase.CreateAsset(data, assetPath);
                    #endif
                    terrain.terrainData = data;
                    SyncTerrainCollider(terrain);
                }

                data.heightmapResolution = resolution;
                data.size = terrainSize;
    
                terrain.terrainData = data;
                SyncTerrainCollider(terrain);
                terrain.Flush();

                #if UNITY_EDITOR
                UnityEditor.EditorUtility.SetDirty(data);
                UnityEditor.AssetDatabase.SaveAssets();
                #endif
                

                context.terrain = terrain;
                context.terrainData = data;
            }
            else if (terrainSource == TerrainSourceType.Mesh)
            {
                meshProvider = GetComponent<IMeshTerrainProvider>();
                if (meshProvider == null)
                {
                    Debug.LogError("[MapGenerator] No IMeshTerrainProvider found");
                    return;
                }
                if (meshProvider.Resolution != resolution)
                {
                    Debug.LogWarning($"[MapGenerator] MeshTerrainProvider resolution ({meshProvider.Resolution}) does not match selected ({resolution})");
                }
                
                context.meshProvider = meshProvider;
            }


            Debug.Log($"[GenerationContext] Initialization : width = {context.heightmapResolution}, height = {context.heightmapResolution}");

            InitializeBiomeSystem(context);
            

            InitializeContextHeightMap(context);
            if (generateBiomeMap && context.biomePalette != null)
            {
                GenerateBiomeMap(context);
            }


            foreach (var module in GetComponents<IMapModule>())
            {
                if (module is MonoBehaviour behaviour && behaviour.enabled && behaviour.gameObject.activeInHierarchy)
                {
                    Debug.Log($"[MapGenerator] Start of module : {module.GetModuleName()}");
                    module.Process(context);
                    Debug.Log($"[MapGenerator] End of module : {module.GetModuleName()}");
                }
                else
                {
                    Debug.Log($"[MapGenerator] Module ignored (deactivated) : {module.GetModuleName()}");
                }
            }

            if (terrainSource == TerrainSourceType.UnityTerrain)
            {
                terrain.Flush();
            }
            else if (meshProvider != null)
            {
                meshProvider.Apply();
            }
       

           
        }

        private void SyncTerrainCollider(Terrain terrain)
        {
            TerrainCollider collider = terrain.GetComponent<TerrainCollider>();
            if (collider == null)
            {
                collider = terrain.gameObject.AddComponent<TerrainCollider>();
            }
            collider.terrainData = terrain.terrainData;
        }

        [ContextMenu("Fix Terrain Collider")]
        void FixCollider()
        {
            Terrain terrain = GetComponent<Terrain>();
            if (terrain != null)
            {
                SyncTerrainCollider(terrain);
            }
        }

        private void InitializeBiomeSystem(GenerationContext context)
        {
            if (context.biomeEvaluator == null)
                context.biomeEvaluator = new BiomeEvaluator();
                // Important de le garder pour éviter d'accumuler des règles en boucle
                context.biomeEvaluator.ClearRules();
                
            // Utilise le BiomePalette du context s'il existe
            if (context.biomePalette != null)
            {
                context.biomePalette.PopulateBiomeEvaluator(context.biomeEvaluator);
                
            }
        }

       private void GenerateBiomeMap(GenerationContext context)
        {
            context.biomeMap = new int[context.heightmapResolution, context.heightmapResolution];
            
            for (int y = 0; y < context.heightmapResolution; y++)
            {
                for (int x = 0; x < context.heightmapResolution; x++)
                {
                    // Coordonnées monde (cohérent avec HeightMapGenerator)
                    float worldX = (float)x / (context.heightmapResolution - 1) * context.terrainSize.x;
                    float worldY = (float)y / (context.heightmapResolution - 1) * context.terrainSize.z;
                    float nx = worldX / terrainNoiseScale;
                    float ny = worldY / terrainNoiseScale;

                    var biome = context.biomePalette.GetBiomeAt(nx, ny);
                    
                    int biomeIndex = biome != null ? context.biomePalette.biomes.IndexOf(biome) : -1;
                    
                    context.biomeMap[y, x] = biomeIndex;
                }
            }
            
            if (logBiomeInfo)
            {
                Debug.Log($"[MapGenerator] Generated biome map");
            }
        }
        private void InitializeContextHeightMap(GenerationContext context)
        {
            int width = context.heightmapResolution;
            int height = context.heightmapResolution;
            context.heightMap = new float[height, width];
       
            float maxHeight = context.terrainSize.y;
            float scale = context.terrainNoiseScale;


            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {


                    float worldX = (float) x / (width -1) * context.terrainSize.x;
                    float worldY = (float) y / (height -1) * context.terrainSize.z;

                    float nx = worldX / scale;
                    float ny = worldY / scale;

                    float heightValue = 0f;


                    // With BiomePalette
                    if (context.biomePalette)
                    {
                        var biome = context.biomePalette.GetBiomeAt(nx,ny);
                        if(biome != null && biome.terrainPalette != null){
                            float baseHeight =  biome.terrainPalette.Evaluate(nx, ny);
                            float worldHeight  = baseHeight * maxHeight;
                            heightValue = context.biomeEvaluator.Evaluate(worldHeight, nx, ny);
                        }
                    }

                    // With TerrainPalette (old version)
                    else if (context.palette)
                    {
                        float baseHeight = context.palette.Evaluate(nx, ny);
                        heightValue = baseHeight * maxHeight;
                    }
                    else
                    {
                        heightValue = 0f;
                    }

                    context.heightMap[y, x] = heightValue / maxHeight;
                }
            }
        }

    }
}