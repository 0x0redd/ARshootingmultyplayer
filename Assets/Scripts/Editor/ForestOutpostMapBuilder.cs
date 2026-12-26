using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using VRFps.Combat;
using VRFps.Core;

namespace VRFps.Editor
{
    /// <summary>
    /// Builds the "Forest Outpost" map (Assets/Scenes/ForestOutpost.unity): a 120 x 120 m Book of the Dead forest
    /// terrain with raised edge berms, a central outpost (box colliders dressed with the Blender meshes, see ForestOutpostArt),
    /// three concrete-barrier cover lanes and two team spawn sides. Fully deterministic (fixed seed), safe to re-run.
    /// Layout (world space, map centre at the origin): Team A spawns at z = -42 facing +z, Team B at z = +42 facing -z,
    /// lanes at x = -28 / 0 / +28, outpost square of +-13 m on a plateau 1 m above the surrounding ground.
    /// </summary>
    public static class ForestOutpostMapBuilder
    {
        public const string ScenePath = "Assets/Scenes/ForestOutpost.unity";
        private const string DataFolder = "Assets/Scenes/ForestOutpost";
        private const string TerrainDataPath = DataFolder + "/ForestOutpost_TerrainData.asset";
        private const string MaterialFolder = "Assets/Materials/ForestOutpost";
        private const string RigPrefabPath = "Assets/Prefabs/DualModePlayerRig.prefab";
        private const string BarrierPrefabFormat = "Assets/Sector Warzone/Concrete Barriers/Prefabs/PRE_Concrete Barrier_{0}.prefab";

        private const int Seed = 1207;
        private const float Half = 60f;
        private const float TerrainHeight = 24f;
        private const int HeightmapResolution = 257;
        private const int AlphamapResolution = 256;

        private const float BaseHeight = 1f;          // ground level of the open play area
        private const float PlateauRise = 1f;         // outpost plateau sits this much higher
        private const float PlateauFlat = 15f;        // Chebyshev half-size of the flat outpost plateau
        private const float PlateauFalloff = 26f;
        private const float BermStart = 17f;          // distance from the map edge where the boundary berm starts
        private const float LaneHalfLength = 44f;

        private const float WallHalfSize = 13f;
        private const float TowerPlatformHeight = 4.5f;

        private static readonly Vector2 SpawnCentreA = new Vector2(0f, -42f);
        private static readonly Vector2 SpawnCentreB = new Vector2(0f, 42f);

        private static float OutpostGroundY => BaseHeight + PlateauRise;

        // Book of the Dead prefabs (resolved from the AssetLibrary scene)
        private const string Pines = "Assets/Art/Environment/Vegetation/Trees/Pines/";
        private static readonly string[] TallPines =
        {
            Pines + "Pine_004_new/pine_004_1_baked_hierarchy.prefab",
            Pines + "Pine_004_new/pine_004_2_baked_hierarchy.prefab",
            Pines + "Pine_004_new/pine_004_4_baked_hierarchy.prefab",
            Pines + "Pine_004_new/pine_004_5.prefab",
            Pines + "Pine_004_new/pine_004_6_baked_hierarchy.prefab",
            Pines + "Pine_007/pine_007_01_baked_hierarchy.prefab",
            Pines + "Pine_005/Pine_005_01_baked_hierarchy.prefab",
            Pines + "Pine_005/Pine_005_02_baked_hierarchy.prefab",
            Pines + "Pine_002_new/Pine_002_L_baked_hierarchy.prefab",
            Pines + "Pine_002_new/Pine_002_XXL_baked_hierarchy.prefab",
            Pines + "Pine_004_new/pine_004_clump01_baked_hierarchy.prefab",
            Pines + "Pine_004_new/pine_004_clump02_baked_hierarchy.prefab",
        };
        private static readonly string[] MediumPines =
        {
            Pines + "Pine_004_new/pine_004_1_baked_hierarchy.prefab",
            Pines + "Pine_004_new/pine_004_2_baked_hierarchy.prefab",
            Pines + "Pine_004_new/pine_004_3_0_baked_hierarchy.prefab",
            Pines + "Pine_006/pine_006_01_baked_hierarchy.prefab",
            Pines + "Pine_006/pine_006_02_baked_hierarchy.prefab",
            Pines + "Pine_006/pine_006_03_baked_hierarchy.prefab",
            Pines + "Pine_006/pine_006_04_baked_hierarchy.prefab",
            // Pine_002_M is left out: its LOD1/LOD2 renderers have no material (render magenta at distance)
            Pines + "Pine_002_new/Pine_002_M2_baked_hierarchy.prefab",
            Pines + "PineDead_001/PineDead_02.prefab",
            Pines + "PineDead_001/PineDead_03.prefab",
        };
        private const string Cliffs = "Assets/Art/Environment/Cliffs/";
        private static readonly string[] EdgeCliffs =
        {
            Cliffs + "Rock_06/Rock_06.prefab",
            Cliffs + "RockSlussen_01/RockSlussen_01.prefab",
            Cliffs + "Rock_31/Rock_31_B.prefab",
            Cliffs + "SmallCliff_01/SmallCliff_A.prefab",
            Cliffs + "SmallCliff_01/SmallCliff_A_Brown.prefab",
        };
        private const string Mega = "Assets/Art/Environment/_ExternalContent/Quixel/Megascans/";
        private const string Quixel = "Assets/Art/Environment/_ExternalContent/Quixel/Forest-quixel/";
        private static readonly string[] CoverRocks =
        {
            Mega + "Rocks/Rock_Granite_rgAsy/Aset_rock_granite_M_rgAsy.prefab",
            Mega + "Rocks/Rock_Granite_rgAsy/Aset_rock_granite_M_rgAsy.prefab",
            Mega + "Rocks/Rock_Granite_rcCwC/Rock_Granite_rcCwC_Prefab.prefab",
            Mega + "Rocks/Rock_Sandstone_plras/Rock_Sandstone_plras.prefab",
            Cliffs + "FlatRock_01/FlatRock_01.prefab",
            Cliffs + "Cave/Rock_Passagecave_A.prefab",
        };
        private static readonly string[] LogsAndStumps =
        {
            Mega + "Wood/Wood_Log_M_qdtdP/Wood_log_M_qdtdP_Prefab.prefab",
            Mega + "Wood/Wood_Log_rhfdj/Wood_Log_rhfdj.prefab",
            Mega + "Wood/Wood_Log_rfgxx/wood_log_M_rfgxx_Prefab.prefab",
            Mega + "Wood/Wood_Log_rfixH/Aset_wood_log_M_rfixH_prefab.prefab",
            "Assets/Art/Environment/Vegetation/Trees/Generic_Stump/Stump_04/Stump_04.prefab",
            "Assets/Art/Environment/Vegetation/Trees/Tree_Dead_001/tree_dead_001.prefab",
            "Assets/Art/Environment/Ground/Roots/Roots_System_01_Prefab.prefab",
        };
        private static readonly string[] Bushes =
        {
            Mega + "Plants/Bush_b/Bush_b1_4x4x4_PF_baked_single.prefab",
            Mega + "Plants/Bush_qilgP2/Bush_qilgP2_6x6x4_PF.prefab",
            Quixel + "GreenBush/GreenBush_Var01_Prefab_baked_single.prefab",
            Quixel + "Juniper_Bush_01/Juniper_Bush_01_Var1_baked_hierarchy.prefab",
            Quixel + "Juniper_Bush_01/Juniper_Bush_01_Var2_baked_hierarchy.prefab",
            Quixel + "Juniper_Bush_01/Juniper_Bush_01_Var3_baked_hierarchy.prefab",
        };
        private static readonly string[] GroundCover =
        {
            Quixel + "MeadowGrass_01/Meadow_Grass_01_Var1_Prefab_baked_single.prefab",
            Quixel + "MeadowGrass_01/Meadow_Grass_01_Var2_Prefab_baked_single.prefab",
            Quixel + "MeadowGrass_01/Meadow_Grass_01_Var3_Prefab_baked_single.prefab",
            Quixel + "MeadowGrass_01/Meadow_Grass_01_Var4_Prefab_baked_single.prefab",
            Quixel + "Dead_Grass_02/Dead_Grass_02_Var1_Prefab_baked_single.prefab",
            Quixel + "Dead_Grass_02/Dead_Grass_02_Var2_Prefab_baked_single.prefab",
            Quixel + "Dead_Grass_02/Dead_Grass_02_Var6_Prefab_baked_single.prefab",
            Quixel + "Dead_Grass_02/Dead_Grass_02_Var7_Prefab_baked_single.prefab",
            Quixel + "Dead_Grass_02/Dead_Grass_02_Var11_Prefab_baked_single.prefab",
            Mega + "Plants/GrassGreen_qheqG2/GrassGreen_qheqG2_01_baked_single.prefab",
            Mega + "Plants/GrassGreen_qheqG2/GrassGreen_qheqG2_03_baked_single.prefab",
            Mega + "Plants/GrassGreen_qheqG2/GrassGreen_qheqG2_04_baked_single.prefab",
            Quixel + "Ferns/Fern_var01_Prefab_baked_single.prefab",
            Quixel + "Ferns/Fern_var02_Prefab_baked_single.prefab",
            Quixel + "Ferns/Fern_var03_Prefab_baked_single.prefab",
            Quixel + "Clover_01/Clover_01_Var1_Prefab_baked_single.prefab",
            Quixel + "Clover_01/Clover_01_Var3_Prefab_baked_single.prefab",
            Quixel + "BroadleafShrub_01/Broadleaf_Shrub_01_Var2_Prefab.prefab",
            Quixel + "BroadleafShrub_01/Broadleaf_Shrub_01_Var4_Prefab.prefab",
            Quixel + "BushTwig_01/Bush_Twig_01_Var3_Prefab_baked_single.prefab",
            Quixel + "RedBush/RedBush_Var1_Prefab_baked_single.prefab",
            Quixel + "Dead_Plant_03/Dead_Plant3_03_Var6_Prefab_baked_single.prefab",
        };
        private const string BackdropPrefab = "Assets/Art/Environment/Vegetation/Trees/Backdrop/ForestBackdrop_A_Prefab.prefab";

        // Ground textures: key fragment of the Book of the Dead terrain layer file name (Assets/_TerrainAutoUpgrade)
        private static readonly string[] TerrainLayerKeys = { "Grass_pe1jvwp0", "Grass_Dried_omgra0", "FloorSticks_olsgr", "ScatteredStones_rmsih0p" };

        private struct Footprint
        {
            public Vector2 Position;
            public float Radius;
        }

        private static Terrain _terrain;
        private static System.Random _rng;
        private static readonly List<Footprint> Occupied = new List<Footprint>();
        private static readonly Dictionary<string, int> Counts = new Dictionary<string, int>();
        private static readonly Dictionary<string, GameObject> PrefabCache = new Dictionary<string, GameObject>();

        [MenuItem("Tools/VR FPS Setup/7. Build Forest Outpost Map", priority = 7)]
        public static void BuildMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }
            Build();
        }

        /// <summary>(Re)creates the Forest Outpost scene, saves it and adds it to Build Settings. Returns a summary.</summary>
        public static string Build()
        {
            _rng = new System.Random(Seed);
            Occupied.Clear();
            Counts.Clear();
            PrefabCache.Clear();

            EnsureFolder(DataFolder);
            EnsureFolder(MaterialFolder);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            CreateLighting();
            _terrain = CreateTerrain();

            Material concrete = PipelineMaterialUtility.CreateOrUpdateLit($"{MaterialFolder}/Mat_OutpostConcrete.mat", new Color(0.47f, 0.46f, 0.43f), 0f, 0.15f);
            Material wood = PipelineMaterialUtility.CreateOrUpdateLit($"{MaterialFolder}/Mat_OutpostWood.mat", new Color(0.33f, 0.23f, 0.14f), 0f, 0.2f);
            Material sandbag = PipelineMaterialUtility.CreateOrUpdateLit($"{MaterialFolder}/Mat_Sandbag.mat", new Color(0.50f, 0.45f, 0.33f), 0f, 0.05f);

            Transform outpost = BuildOutpost(concrete, wood, sandbag);
            Debug.Log(ForestOutpostArt.DressOutpost(outpost)); // Blender meshes over the collider boxes, if present
            BuildCoverLanes();
            Transform spawns = BuildSpawnPoints();
            BuildForest();
            BuildBoundary();
            PlaceEnemies();
            PlacePlayerRig(spawns.Find("Team_A_1"));

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuildSettings(ScenePath);
            AssetDatabase.SaveAssets();

            var summary = new System.Text.StringBuilder($"[ForestOutpost] Built '{ScenePath}'.");
            foreach (var kv in Counts) summary.Append($" {kv.Key}={kv.Value}");
            Debug.Log(summary.ToString());
            return summary.ToString();
        }

        // ------------------------------------------------------------------ terrain

        private static float Smooth(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        private static float EdgeDistance(float x, float z) => Mathf.Min(Half - Mathf.Abs(x), Half - Mathf.Abs(z));

        private static float Chebyshev(float x, float z) => Mathf.Max(Mathf.Abs(x), Mathf.Abs(z));

        private static float LaneX(int lane, float z)
        {
            if (lane == 0) return 0f;
            return lane < 0 ? -28f + 3f * Mathf.Sin(z * 0.07f) : 28f + 3f * Mathf.Sin(z * 0.07f + 1.3f);
        }

        /// <summary>Horizontal distance to the nearest lane centre line (infinite outside the lanes' z range).</summary>
        private static float LaneDistance(float x, float z)
        {
            if (Mathf.Abs(z) > LaneHalfLength) return float.MaxValue;
            float d = float.MaxValue;
            for (int lane = -1; lane <= 1; lane++) d = Mathf.Min(d, Mathf.Abs(x - LaneX(lane, z)));
            return d;
        }

        private static float SpawnDistance(float x, float z)
        {
            var p = new Vector2(x, z);
            return Mathf.Min(Vector2.Distance(p, SpawnCentreA), Vector2.Distance(p, SpawnCentreB));
        }

        private static float HeightAt(float x, float z)
        {
            float rolling = (Mathf.PerlinNoise(x * 0.035f + 11.3f, z * 0.035f + 7.7f) - 0.5f) * 1.2f
                          + (Mathf.PerlinNoise(x * 0.11f + 3.1f, z * 0.11f + 5.9f) - 0.5f) * 0.35f;

            float plateau = 1f - Smooth(PlateauFlat, PlateauFalloff, Chebyshev(x, z));
            float spawn = 1f - Smooth(7f, 13f, SpawnDistance(x, z));
            float flat = Mathf.Max(plateau, spawn);

            float h = BaseHeight + rolling * (1f - flat);
            h = Mathf.Lerp(h, BaseHeight + PlateauRise, plateau);

            float t = Mathf.Clamp01((BermStart - EdgeDistance(x, z)) / BermStart);
            float berm = t * t * (3f - 2f * t) * (7f + 5f * Mathf.PerlinNoise(x * 0.05f + 40f, z * 0.05f + 40f));
            return h + berm;
        }

        private static Terrain CreateTerrain()
        {
            var data = AssetDatabase.LoadAssetAtPath<TerrainData>(TerrainDataPath);
            if (data == null)
            {
                data = new TerrainData();
                AssetDatabase.CreateAsset(data, TerrainDataPath);
            }

            data.heightmapResolution = HeightmapResolution;
            data.alphamapResolution = AlphamapResolution;
            data.baseMapResolution = 512;
            data.SetDetailResolution(256, 16);
            data.size = new Vector3(Half * 2f, TerrainHeight, Half * 2f);

            var heights = new float[HeightmapResolution, HeightmapResolution];
            for (int iz = 0; iz < HeightmapResolution; iz++)
            {
                float z = -Half + iz / (float)(HeightmapResolution - 1) * Half * 2f;
                for (int ix = 0; ix < HeightmapResolution; ix++)
                {
                    float x = -Half + ix / (float)(HeightmapResolution - 1) * Half * 2f;
                    heights[iz, ix] = HeightAt(x, z) / TerrainHeight;
                }
            }
            data.SetHeights(0, 0, heights);

            data.terrainLayers = LoadTerrainLayers();
            PaintSplat(data);
            EditorUtility.SetDirty(data);

            GameObject go = Terrain.CreateTerrainGameObject(data);
            go.name = "Terrain";
            go.transform.position = new Vector3(-Half, 0f, -Half);
            go.isStatic = true;
            var terrain = go.GetComponent<Terrain>();
            terrain.drawInstanced = true;
            terrain.heightmapPixelError = 4f;
            terrain.materialTemplate = GetTerrainMaterial();
            Counts["TerrainLayers"] = data.terrainLayers.Length;
            return terrain;
        }

        private static TerrainLayer[] LoadTerrainLayers()
        {
            var layers = new List<TerrainLayer>();
            string[] guids = AssetDatabase.FindAssets("t:TerrainLayer", new[] { "Assets/_TerrainAutoUpgrade" });
            foreach (string key in TerrainLayerKeys)
            {
                TerrainLayer found = null;
                foreach (string guid in guids)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (!Path.GetFileName(path).Contains(key)) continue;
                    var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
                    if (layer != null && layer.diffuseTexture != null)
                    {
                        found = layer;
                        break;
                    }
                }
                if (found != null) layers.Add(found);
                else Debug.LogWarning($"[ForestOutpost] Terrain layer '{key}' not found; the ground will use fewer textures.");
            }
            return layers.ToArray();
        }

        private static void PaintSplat(TerrainData data)
        {
            int layerCount = data.terrainLayers.Length;
            if (layerCount == 0) return;

            int res = data.alphamapResolution;
            var maps = new float[res, res, layerCount];
            for (int iz = 0; iz < res; iz++)
            {
                float z = -Half + (iz + 0.5f) / res * Half * 2f;
                for (int ix = 0; ix < res; ix++)
                {
                    float x = -Half + (ix + 0.5f) / res * Half * 2f;

                    float forest = 1f - Smooth(10f, 21f, EdgeDistance(x, z));
                    float dried = Smooth(0.52f, 0.68f, Mathf.PerlinNoise(x * 0.045f + 70f, z * 0.045f + 70f)) * 0.8f;
                    float path = (1f - Smooth(1.0f, 2.4f, LaneDistance(x, z))) * (1f - Smooth(40f, 45f, Mathf.Abs(z)));
                    float yard = 1f - Smooth(11f, 15.5f, Chebyshev(x, z));
                    float stones = Mathf.Max(path * 0.85f, yard * 0.9f);

                    float rest = 1f - stones;
                    float wForest = forest * rest;
                    float rest2 = rest - wForest;
                    float wDried = dried * rest2;
                    float wGrass = rest2 - wDried;

                    float[] w = { wGrass, wDried, wForest, stones };
                    for (int l = 0; l < layerCount; l++) maps[iz, ix, l] = w[Mathf.Min(l, 3)];
                }
            }
            data.SetAlphamaps(0, 0, maps);
        }

        private static Material GetTerrainMaterial()
        {
            string shaderName = RenderPipelineShaders.IsHdrp ? "HDRP/TerrainLit" : "Universal Render Pipeline/Terrain/Lit";
            Shader shader = Shader.Find(shaderName);
            if (shader == null) return null;

            string path = $"{MaterialFolder}/Mat_Terrain.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static float GroundY(float x, float z)
        {
            return _terrain.SampleHeight(new Vector3(x, 0f, z)) + _terrain.transform.position.y;
        }

        private static float SlopeDegrees(float x, float z)
        {
            return _terrain.terrainData.GetSteepness((x + Half) / (Half * 2f), (z + Half) / (Half * 2f));
        }

        // ------------------------------------------------------------------ lighting

        private static void CreateLighting()
        {
            var lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            PipelineLighting.Configure(light, 1.85f, 100000f, LightUnit.Lux);
            light.color = new Color(1f, 0.95f, 0.88f);
            light.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(44f, -35f, 0f);

            // One volume per pipeline: URP post-processing + HDRP sky/exposure (each pipeline ignores the other's)
            PipelineLighting.EnsureVolumes(lightGo.scene);
        }

        // ------------------------------------------------------------------ outpost

        private static Transform NewRoot(string name, Transform parent, Vector3 position, float yaw = 0f)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.isStatic = true;
            return go.transform;
        }

        private static GameObject Box(Transform parent, string name, Vector3 localCentre, Vector3 size, Material mat, float yaw = 0f, bool collider = true)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localCentre;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            go.isStatic = true;
            return go;
        }

        private static void Occupy(Vector3 world, float radius)
        {
            Occupied.Add(new Footprint { Position = new Vector2(world.x, world.z), Radius = radius });
        }

        private static Transform BuildOutpost(Material concrete, Material wood, Material sandbag)
        {
            float g = OutpostGroundY;
            Transform outpost = NewRoot("Outpost", null, new Vector3(0f, g, 0f));

            BuildBunker(outpost, concrete);
            BuildWatchtower(outpost, wood);

            // Perimeter walls with a 4 m gate in the middle of each side. N/S walls are full height,
            // E/W walls are chest-high so they can be shot over.
            BuildPerimeterWall(outpost, "PerimeterWall_N", new Vector3(0f, 0f, WallHalfSize), 0f, 2.4f, concrete);
            BuildPerimeterWall(outpost, "PerimeterWall_S", new Vector3(0f, 0f, -WallHalfSize), 0f, 2.4f, concrete);
            BuildPerimeterWall(outpost, "PerimeterWall_E", new Vector3(WallHalfSize, 0f, 0f), 90f, 1.3f, concrete);
            BuildPerimeterWall(outpost, "PerimeterWall_W", new Vector3(-WallHalfSize, 0f, 0f), 90f, 1.3f, concrete);

            // Sandbag arcs in front of each gate (outside the walls, on the plateau slope)
            BuildSandbagLine(outpost, "SandbagLine_N", 0f, 18f, 0f, sandbag);
            BuildSandbagLine(outpost, "SandbagLine_S", 0f, -18f, 180f, sandbag);
            BuildSandbagLine(outpost, "SandbagLine_E", 18f, 0f, 90f, sandbag);
            BuildSandbagLine(outpost, "SandbagLine_W", -18f, 0f, -90f, sandbag);

            // A few supply crates in the courtyard for close cover
            Transform crates = NewRoot("SupplyCrates", outpost, new Vector3(0f, g, 0f));
            Vector2[] cratePos = { new Vector2(9f, 9f), new Vector2(10.2f, 7.6f), new Vector2(-10f, -9f), new Vector2(-10.6f, -7.6f), new Vector2(3f, -10.5f) };
            for (int i = 0; i < cratePos.Length; i++)
            {
                Box(crates, $"Crate_{i + 1}", new Vector3(cratePos[i].x, 0.55f, cratePos[i].y), Vector3.one * 1.1f, wood, i * 17f);
            }
            Counts["Crates"] = cratePos.Length;
            return outpost;
        }

        private static void BuildBunker(Transform outpost, Material mat)
        {
            Transform b = NewRoot("Bunker", outpost, outpost.position + new Vector3(-5.5f, 0f, 4.5f));
            const float h = 2.6f, t = 0.4f;

            Box(b, "Floor", new Vector3(0f, 0.05f, 0f), new Vector3(8f, 0.3f, 6f), mat);
            Box(b, "Roof", new Vector3(0f, h + 0.175f, 0f), new Vector3(8.6f, 0.35f, 6.6f), mat);

            // South wall (door at x = +1.5) and north wall (door at x = -1.5): doors 1.4 m wide, 2.2 m high
            Box(b, "Wall_S_A", new Vector3(-1.6f, h / 2f, -2.8f), new Vector3(4.8f, h, t), mat);
            Box(b, "Wall_S_B", new Vector3(3.1f, h / 2f, -2.8f), new Vector3(1.8f, h, t), mat);
            Box(b, "Wall_S_Lintel", new Vector3(1.5f, 2.4f, -2.8f), new Vector3(1.4f, 0.4f, t), mat);
            Box(b, "Wall_N_A", new Vector3(-3.1f, h / 2f, 2.8f), new Vector3(1.8f, h, t), mat);
            Box(b, "Wall_N_B", new Vector3(1.6f, h / 2f, 2.8f), new Vector3(4.8f, h, t), mat);
            Box(b, "Wall_N_Lintel", new Vector3(-1.5f, 2.4f, 2.8f), new Vector3(1.4f, 0.4f, t), mat);

            // East / west walls with two firing slits each (between 1.2 m and 1.65 m)
            foreach (float side in new[] { 1f, -1f })
            {
                string s = side > 0 ? "E" : "W";
                float x = 3.8f * side;
                Box(b, $"Wall_{s}_Lower", new Vector3(x, 0.6f, 0f), new Vector3(t, 1.2f, 5.2f), mat);
                Box(b, $"Wall_{s}_Upper", new Vector3(x, 2.125f, 0f), new Vector3(t, 0.95f, 5.2f), mat);
                Box(b, $"Wall_{s}_Pillar_A", new Vector3(x, 1.425f, -2.4f), new Vector3(t, 0.45f, 0.4f), mat);
                Box(b, $"Wall_{s}_Pillar_B", new Vector3(x, 1.425f, 0f), new Vector3(t, 0.45f, 0.6f), mat);
                Box(b, $"Wall_{s}_Pillar_C", new Vector3(x, 1.425f, 2.4f), new Vector3(t, 0.45f, 0.4f), mat);
            }
        }

        private static void BuildWatchtower(Transform outpost, Material mat)
        {
            Transform w = NewRoot("Watchtower", outpost, outpost.position + new Vector3(7f, 0f, -7f));
            const float p = TowerPlatformHeight;

            foreach (float sx in new[] { -1f, 1f })
            foreach (float sz in new[] { -1f, 1f })
            {
                Box(w, $"Leg_{(sx > 0 ? "E" : "W")}{(sz > 0 ? "N" : "S")}", new Vector3(1.45f * sx, p / 2f, 1.45f * sz), new Vector3(0.25f, p, 0.25f), mat);
                Box(w, $"RoofPost_{(sx > 0 ? "E" : "W")}{(sz > 0 ? "N" : "S")}", new Vector3(1.5f * sx, p + 1.2f, 1.5f * sz), new Vector3(0.15f, 2.4f, 0.15f), mat);
            }

            Box(w, "Platform", new Vector3(0f, p - 0.1f, 0f), new Vector3(3.2f, 0.2f, 3.2f), mat);
            Box(w, "Roof", new Vector3(0f, p + 2.475f, 0f), new Vector3(3.8f, 0.15f, 3.8f), mat);

            // Railings 1 m high; the west side has a gap where the stairs arrive
            Box(w, "Railing_N", new Vector3(0f, p + 0.5f, 1.56f), new Vector3(3.2f, 1f, 0.08f), mat);
            Box(w, "Railing_S", new Vector3(0f, p + 0.5f, -1.56f), new Vector3(3.2f, 1f, 0.08f), mat);
            Box(w, "Railing_E", new Vector3(1.56f, p + 0.5f, 0f), new Vector3(0.08f, 1f, 3.2f), mat);
            Box(w, "Railing_W_A", new Vector3(-1.56f, p + 0.5f, -1.125f), new Vector3(0.08f, 1f, 0.95f), mat);
            Box(w, "Railing_W_B", new Vector3(-1.56f, p + 0.5f, 1.125f), new Vector3(0.08f, 1f, 0.95f), mat);

            // Stairs: 18 visual steps (0.25 m rise, 0.35 m run) with one smooth ramp collider (35.5 deg < 45 deg slope limit)
            Transform stairs = NewRoot("Stairs", w, w.position);
            stairs.localRotation = Quaternion.identity;
            const int steps = 18;
            const float run = 0.35f, width = 1.2f;
            float rise = p / steps;
            for (int i = 0; i < steps; i++)
            {
                float top = (i + 1) * rise;
                float xLow = -1.6f - (steps - i) * run;
                Box(stairs, $"Step_{i + 1:00}", new Vector3(xLow + run / 2f, top / 2f, 0f), new Vector3(run, top, width), mat, 0f, collider: false);
            }

            float dx = steps * run, angle = Mathf.Atan2(p, dx);
            float length = Mathf.Sqrt(dx * dx + p * p);
            var ramp = new GameObject("StairsRamp");
            ramp.transform.SetParent(stairs, false);
            Vector2 mid = new Vector2(-1.6f - dx / 2f, p / 2f) + new Vector2(Mathf.Sin(angle), -Mathf.Cos(angle)) * 0.05f;
            ramp.transform.localPosition = new Vector3(mid.x, mid.y, 0f);
            ramp.transform.localRotation = Quaternion.Euler(0f, 0f, angle * Mathf.Rad2Deg);
            ramp.AddComponent<BoxCollider>().size = new Vector3(length, 0.1f, width);
            ramp.isStatic = true;
        }

        private static void BuildPerimeterWall(Transform outpost, string name, Vector3 localPos, float yaw, float height, Material mat)
        {
            Transform wall = NewRoot(name, outpost, outpost.position + localPos, yaw);
            const float sink = 0.4f, gateHalf = 2f, extent = WallHalfSize + 0.2f;
            float segLength = extent - gateHalf;
            float segCentre = gateHalf + segLength / 2f;
            Vector3 segSize = new Vector3(segLength, height + sink, 0.4f);
            float segY = (height - sink) / 2f;
            Box(wall, "Segment_A", new Vector3(-segCentre, segY, 0f), segSize, mat);
            Box(wall, "Segment_B", new Vector3(segCentre, segY, 0f), segSize, mat);

            float postHeight = height + 0.2f + sink;
            Box(wall, "GatePost_A", new Vector3(-gateHalf - 0.2f, (height + 0.2f - sink) / 2f, 0f), new Vector3(0.5f, postHeight, 0.55f), mat);
            Box(wall, "GatePost_B", new Vector3(gateHalf + 0.2f, (height + 0.2f - sink) / 2f, 0f), new Vector3(0.5f, postHeight, 0.55f), mat);
        }

        private static void BuildSandbagLine(Transform outpost, string name, float x, float z, float yaw, Material mat)
        {
            Transform line = NewRoot(name, outpost, new Vector3(x, GroundY(x, z), z), yaw);
            const float y = 0.425f - 0.15f;
            var size = new Vector3(2.6f, 0.85f, 0.75f);
            Box(line, "Bags_Centre", new Vector3(0f, y, 0f), size, mat);
            // wings meet the centre section and sweep back towards the outpost (local -z), closing the arc
            Box(line, "Bags_Left", new Vector3(-2.45f, y, -0.5f), size, mat, -25f);
            Box(line, "Bags_Right", new Vector3(2.45f, y, -0.5f), size, mat, 25f);
            Occupy(line.position, 3.8f);
            Counts["SandbagLines"] = Counts.TryGetValue("SandbagLines", out int n) ? n + 1 : 1;
        }

        // ------------------------------------------------------------------ lanes, spawns, boundary

        private static void BuildCoverLanes()
        {
            Transform root = NewRoot("CoverLanes", null, Vector3.zero);
            Transform[] lanes = { NewRoot("Lane_Left", root, Vector3.zero), NewRoot("Lane_Centre", root, Vector3.zero), NewRoot("Lane_Right", root, Vector3.zero) };

            int type = 0, placed = 0;
            float[] sideZ = { -30f, -18f, -6f, 6f, 18f, 30f };
            for (int laneIndex = -1; laneIndex <= 1; laneIndex += 2)
            {
                Transform parent = lanes[laneIndex + 1];
                for (int i = 0; i < sideZ.Length; i++)
                {
                    float z = sideZ[i];
                    float offset = (i % 2 == 0 ? 1.8f : -1.8f) * laneIndex;
                    placed += PlaceBarrier(parent, ref type, LaneX(laneIndex, z) + offset, z, Jitter(12f)) ? 1 : 0;
                }
            }

            // Centre lane: staggered barriers between the spawns and the sandbag lines
            float[,] centre = { { 1.8f, -31f }, { -1.8f, -23f }, { -1.8f, 23f }, { 1.8f, 31f } };
            for (int i = 0; i < centre.GetLength(0); i++)
            {
                placed += PlaceBarrier(lanes[1], ref type, centre[i, 0], centre[i, 1], Jitter(10f)) ? 1 : 0;
            }

            // Spawn cover: a barrier on each side in front of both spawns
            Transform spawnCover = NewRoot("SpawnCover", root, Vector3.zero);
            foreach (float z in new[] { -35f, 35f })
            {
                placed += PlaceBarrier(spawnCover, ref type, -5.5f, z, Jitter(8f)) ? 1 : 0;
                placed += PlaceBarrier(spawnCover, ref type, 5.5f, z, Jitter(8f)) ? 1 : 0;
            }
            Counts["ConcreteBarriers"] = placed;
        }

        private static float Jitter(float range) => (float)(_rng.NextDouble() * 2.0 - 1.0) * range;

        private static bool PlaceBarrier(Transform parent, ref int type, float x, float z, float yaw)
        {
            GameObject prefab = LoadPrefab(string.Format(BarrierPrefabFormat, type % 3 + 1));
            type++;
            if (prefab == null) return false;

            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.SetPositionAndRotation(new Vector3(x, GroundY(x, z) - 0.08f, z), Quaternion.Euler(0f, yaw, 0f));
            if (go.GetComponentInChildren<Collider>() == null)
            {
                var box = go.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, 0.6f, 0f);
                box.size = new Vector3(3.67f, 1.21f, 0.6f);
            }
            Occupy(go.transform.position, 2.4f);
            return true;
        }

        private static Transform BuildSpawnPoints()
        {
            Transform root = NewRoot("SpawnPoints", null, Vector3.zero);
            float[] xs = { -6f, -2f, 2f, 6f };
            for (int i = 0; i < xs.Length; i++)
            {
                CreateSpawn(root, $"Team_A_{i + 1}", xs[i], SpawnCentreA.y, 0f);
                CreateSpawn(root, $"Team_B_{i + 1}", xs[i], SpawnCentreB.y, 180f);
            }
            Occupy(new Vector3(SpawnCentreA.x, 0f, SpawnCentreA.y), 8f);
            Occupy(new Vector3(SpawnCentreB.x, 0f, SpawnCentreB.y), 8f);
            Counts["SpawnPoints"] = xs.Length * 2;
            return root;
        }

        private static void CreateSpawn(Transform root, string name, float x, float z, float yaw)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(new Vector3(x, GroundY(x, z) + 0.05f, z), Quaternion.Euler(0f, yaw, 0f));
        }

        private static void BuildBoundary()
        {
            Transform root = NewRoot("MapBoundary", null, Vector3.zero);
            const float thickness = 1f, height = 60f, inner = Half - 1f;
            float c = inner + thickness / 2f;
            CreateBoundaryWall(root, "Boundary_N", new Vector3(0f, height / 2f, c), new Vector3(Half * 2f + 4f, height, thickness));
            CreateBoundaryWall(root, "Boundary_S", new Vector3(0f, height / 2f, -c), new Vector3(Half * 2f + 4f, height, thickness));
            CreateBoundaryWall(root, "Boundary_E", new Vector3(c, height / 2f, 0f), new Vector3(thickness, height, Half * 2f + 4f));
            CreateBoundaryWall(root, "Boundary_W", new Vector3(-c, height / 2f, 0f), new Vector3(thickness, height, Half * 2f + 4f));
        }

        private static void CreateBoundaryWall(Transform root, string name, Vector3 centre, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.position = centre;
            go.AddComponent<BoxCollider>().size = size;
            go.isStatic = true;
        }

        // ------------------------------------------------------------------ forest

        private static GameObject LoadPrefab(string path)
        {
            if (PrefabCache.TryGetValue(path, out GameObject cached)) return cached;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) Debug.LogWarning($"[ForestOutpost] Prefab not found: {path}");
            PrefabCache[path] = prefab;
            return prefab;
        }

        private static string Pick(string[] list) => list[_rng.Next(list.Length)];

        private static float Range(float min, float max) => min + (float)_rng.NextDouble() * (max - min);

        private static bool Fits(Vector2 p, float radius)
        {
            foreach (Footprint f in Occupied)
            {
                if (Vector2.Distance(p, f.Position) < radius + f.Radius) return false;
            }
            return true;
        }

        private static GameObject Place(Transform parent, string path, float x, float z, float yaw, float scale, float sink,
                                        float occupyRadius, float trunkRadius = 0f, float trunkHeight = 0f)
        {
            GameObject prefab = LoadPrefab(path);
            if (prefab == null) return null;

            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.SetPositionAndRotation(new Vector3(x, GroundY(x, z) - sink, z), Quaternion.Euler(0f, yaw, 0f));
            go.transform.localScale = prefab.transform.localScale * scale;

            // Trees without colliders get a trunk capsule so they block players and bullets
            if (trunkRadius > 0f && go.GetComponentInChildren<Collider>() == null)
            {
                var capsule = go.AddComponent<CapsuleCollider>();
                capsule.radius = trunkRadius / scale;
                capsule.height = trunkHeight / scale;
                capsule.center = new Vector3(0f, trunkHeight / scale / 2f, 0f);
            }

            if (occupyRadius > 0f) Occupy(go.transform.position, occupyRadius);
            return go;
        }

        private static void Count(string key) => Counts[key] = Counts.TryGetValue(key, out int n) ? n + 1 : 1;

        private static bool InteriorOk(float x, float z, float laneClear, float spawnClear)
        {
            return EdgeDistance(x, z) > BermStart
                && Chebyshev(x, z) > 21f
                && LaneDistance(x, z) > laneClear
                && SpawnDistance(x, z) > spawnClear;
        }

        private static void BuildForest()
        {
            Transform forest = NewRoot("Forest", null, Vector3.zero);

            // Large cliffs along the edges (placed first, they are the biggest footprints)
            Transform cliffs = NewRoot("EdgeCliffs", forest, Vector3.zero);
            int cliffTries = 0, cliffCount = 0;
            while (cliffCount < 12 && cliffTries++ < 200)
            {
                int side = _rng.Next(4);
                float u = Range(-46f, 46f), inset = Range(7.5f, 10.5f); // cliffs are ~9 m deep: keep them inside the terrain
                float x, z, yaw;
                switch (side)
                {
                    case 0: x = -Half + inset; z = u; yaw = 0f; break;
                    case 1: x = Half - inset; z = u; yaw = 180f; break;
                    case 2: x = u; z = Half - inset; yaw = 90f; break;
                    default: x = u; z = -Half + inset; yaw = 270f; break;
                }
                if (!Fits(new Vector2(x, z), 7f)) continue;
                GameObject cliff = Place(cliffs, Pick(EdgeCliffs), x, z, yaw + Jitter(12f), Range(0.9f, 1.15f), 0.6f, 0f);
                if (cliff == null) continue;
                KeepInsideTerrain(cliff.transform, 0.6f);
                Occupy(cliff.transform.position, 7f);
                cliffCount++;
                Count("EdgeCliffs");
            }

            // Dense ring of pines on the berms (jittered grid)
            Transform edgeTrees = NewRoot("EdgeTrees", forest, Vector3.zero);
            const float cell = 4.2f;
            for (float gz = -Half + cell / 2f; gz < Half; gz += cell)
            for (float gx = -Half + cell / 2f; gx < Half; gx += cell)
            {
                float x = gx + Jitter(1.6f), z = gz + Jitter(1.6f);
                float d = EdgeDistance(x, z);
                if (d < 0.5f || d > 15f) continue;
                if (_rng.NextDouble() > (d < 10f ? 0.95 : 0.6)) continue;
                if (SpawnDistance(x, z) < 7f) continue;

                bool tall = d < 8f;
                float r = tall ? 1.7f : 1.4f;
                if (!Fits(new Vector2(x, z), r)) continue;
                if (Place(edgeTrees, Pick(tall ? TallPines : MediumPines), x, z, Range(0f, 360f), Range(0.85f, 1.2f), 0.15f, r, 0.4f, 8f) != null)
                {
                    Count("EdgeTrees");
                }
            }

            // Sparse trees, rocks, logs and bushes inside the play area for cover / sightline breaks
            ScatterInterior(NewRoot("InteriorTrees", forest, Vector3.zero), MediumPines, "InteriorTrees", 22, 3.4f, 3.5f, 0.15f, 0.35f, 7f);
            ScatterInterior(NewRoot("Rocks", forest, Vector3.zero), CoverRocks, "Rocks", 14, 5f, 3f, 0.3f, 0f, 0f);
            ScatterInterior(NewRoot("LogsAndStumps", forest, Vector3.zero), LogsAndStumps, "LogsAndStumps", 10, 3.6f, 3f, 0.1f, 0f, 0f);
            ScatterInterior(NewRoot("Bushes", forest, Vector3.zero), Bushes, "Bushes", 14, 3f, 2f, 0.1f, 0f, 0f);

            // Ground cover (no colliders): inside the play area and some on the berms
            Transform cover = NewRoot("GroundCover", forest, Vector3.zero);
            int coverCount = 0, coverTries = 0;
            while (coverCount < 300 && coverTries++ < 3000)
            {
                float x = Range(-Half + 1.5f, Half - 1.5f), z = Range(-Half + 1.5f, Half - 1.5f);
                if (Chebyshev(x, z) < 14.6f) continue;               // nothing inside the outpost walls
                if (LaneDistance(x, z) < 1.4f) continue;             // keep the paths readable
                if (SpawnDistance(x, z) < 4f) continue;
                if (!Fits(new Vector2(x, z), 0.2f)) continue;        // not on top of rocks / barriers / sandbags
                if (SlopeDegrees(x, z) > 9f) continue;               // flat grass cards would float on the berm slopes
                if (Place(cover, Pick(GroundCover), x, z, Range(0f, 360f), Range(0.8f, 1.2f), 0.05f, 0f) != null)
                {
                    coverCount++;
                }
            }
            Counts["GroundCover"] = coverCount;

            // Forest backdrop cards just outside the terrain edge, so no sky shows through the tree ring at ground level
            Transform backdrop = NewRoot("Backdrop", forest, Vector3.zero);
            for (int side = 0; side < 4; side++)
            for (int k = -1; k <= 1; k++)
            {
                float u = k * 42f;
                float x, z, yaw;
                switch (side)
                {
                    case 0: x = -Half - 1.5f; z = u; yaw = 0f; break;
                    case 1: x = Half + 1.5f; z = u; yaw = 180f; break;
                    case 2: x = u; z = Half + 1.5f; yaw = 90f; break;
                    default: x = u; z = -Half - 1.5f; yaw = 270f; break;
                }
                float y = GroundY(Mathf.Clamp(x, -Half, Half), Mathf.Clamp(z, -Half, Half)) - 2f;
                GameObject prefab = LoadPrefab(BackdropPrefab);
                if (prefab == null) continue;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, backdrop);
                go.transform.SetPositionAndRotation(new Vector3(x, y, z), Quaternion.Euler(0f, yaw, 0f));
                Count("Backdrop");
            }
        }

        private static float Overhang(Transform t)
        {
            Bounds b = new Bounds(t.position, Vector3.zero);
            foreach (Renderer r in t.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
            return Mathf.Max(Mathf.Abs(b.min.x), Mathf.Abs(b.max.x), Mathf.Abs(b.min.z), Mathf.Abs(b.max.z)) - (Half - 0.5f);
        }

        /// <summary>
        /// Cliff meshes are not all authored along the same axis: if one sticks out past the terrain edge, turn it 90 deg,
        /// and if it still does, slide it towards the map centre until it fits.
        /// </summary>
        private static void KeepInsideTerrain(Transform t, float sink)
        {
            if (Overhang(t) <= 0f) return;

            Quaternion original = t.rotation;
            float before = Overhang(t);
            t.rotation = Quaternion.Euler(0f, 90f, 0f) * original;
            if (Overhang(t) > before) t.rotation = original;

            for (int i = 0; i < 40 && Overhang(t) > 0f; i++)
            {
                Vector3 p = t.position;
                Vector3 toCentre = new Vector3(-p.x, 0f, -p.z).normalized;
                p += toCentre * 0.5f;
                p.y = GroundY(p.x, p.z) - sink;
                t.position = p;
            }
        }

        private static void ScatterInterior(Transform parent, string[] prefabs, string key, int target, float laneClear,
                                            float radius, float sink, float trunkRadius, float trunkHeight)
        {
            int placed = 0, tries = 0;
            while (placed < target && tries++ < target * 60)
            {
                float x = Range(-Half + BermStart, Half - BermStart), z = Range(-Half + BermStart, Half - BermStart);
                if (!InteriorOk(x, z, laneClear, 11f)) continue;
                if (!Fits(new Vector2(x, z), radius)) continue;
                if (Place(parent, Pick(prefabs), x, z, Range(0f, 360f), Range(0.85f, 1.15f), sink, radius, trunkRadius, trunkHeight) != null)
                {
                    placed++;
                }
            }
            Counts[key] = placed;
        }

        // ------------------------------------------------------------------ enemies & player

        private static void PlaceEnemies()
        {
            Transform root = NewRoot("Enemies", null, Vector3.zero);
            root.gameObject.isStatic = false;
            float g = OutpostGroundY;
            var target = new Vector3(SpawnCentreA.x, 0f, SpawnCentreA.y);

            PlaceDummy(root, "Dummy_Survivalist", "Soldier_Courtyard_Patrol", new Vector3(3f, g, 4f), target, patrol: true, 3f, 1.2f);
            PlaceDummy(root, "Dummy_Survivalist", "Soldier_Bunker", new Vector3(-5.5f, g + 0.2f, 4.5f), target, patrol: false, 0f, 0f);
            PlaceDummy(root, "Dummy_SurvivalistB", "Soldier_Watchtower", new Vector3(7.4f, g + TowerPlatformHeight, -7.3f), target, patrol: false, 0f, 0f);
            PlaceDummy(root, "Dummy_FemaleZombie", "Zombie_WestWoods", new Vector3(-20f, GroundY(-20f, 6f), 6f), target, patrol: false, 0f, 0f);
            PlaceDummy(root, "Dummy_FemaleZombie", "Zombie_EastWoods", new Vector3(21f, GroundY(21f, -8f), -8f), target, patrol: false, 0f, 0f);
        }

        private static void PlaceDummy(Transform root, string prefabName, string name, Vector3 position, Vector3 lookAt,
                                       bool patrol, float distance, float speed)
        {
            GameObject prefab = LoadPrefab($"Assets/Prefabs/Enemies/{prefabName}.prefab");
            if (prefab == null) return;

            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root);
            go.name = name;
            Vector3 dir = lookAt - position;
            dir.y = 0f;
            go.transform.SetPositionAndRotation(position, Quaternion.LookRotation(dir.normalized, Vector3.up));

            var dummy = go.GetComponent<HumanoidTargetDummy>();
            if (dummy != null)
            {
                dummy.ConfigurePatrol(patrol, Vector3.right, distance, speed, 1.6f);
                EditorUtility.SetDirty(dummy);
            }
            Count("Enemies");
        }

        private static void PlacePlayerRig(Transform spawn)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RigPrefabPath);
            if (prefab == null || spawn == null)
            {
                Debug.LogWarning("[ForestOutpost] DualModePlayerRig prefab or Team_A_1 spawn missing; no player placed.");
                return;
            }
            var rig = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            rig.transform.SetPositionAndRotation(spawn.position, spawn.rotation);
            Counts["PlayerRig"] = 1;
        }

        // ------------------------------------------------------------------ utilities

        private static void AddSceneToBuildSettings(string scenePath)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            foreach (EditorBuildSettingsScene s in scenes)
            {
                if (s.path == scenePath) return;
            }
            scenes.Add(new EditorBuildSettingsScene(scenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
