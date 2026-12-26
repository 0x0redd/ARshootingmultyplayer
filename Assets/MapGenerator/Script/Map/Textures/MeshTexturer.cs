using UnityEngine;
using System.Linq;
using System.Collections.Generic;
using Benoitlagrange.MapGeneratorFramework.Map.Core;
using Benoitlagrange.MapGeneratorFramework.Map.Palette;

namespace Benoitlagrange.MapGeneratorFramework.Map.Texturer
{
    public class MeshTexturer : MonoBehaviour, IMapModule
    {
        public Material meshMaterial;
        
        [Header("Shader Limitations")]
        [Tooltip("Maximum number of textures (limited by shader sampler count)")]
        public int maxTextures = 8;
        
        [Header("Debug")]
        public bool debugMode = true;

        public void Process(GenerationContext context)
        {
            if(meshMaterial == null)
            {
                Debug.LogError("[MeshTexturer] meshMaterial is null! Please assign a material with the TerrainMeshShader.");
                return;
            }
            
            if(debugMode)
                Debug.Log($"[MeshTexturer] Starting texture process. Material: {meshMaterial.name}, Shader: {meshMaterial.shader.name}");

            int width = context.heightmapResolution;
            int height = context.heightmapResolution;

            // --- Récupère toutes les textures actives dans tous les biomes ---
            var defaultTextures = context.biomePalette.defaultBiome.texturesPalette.textures;
            var allTextures = defaultTextures
                .Concat(context.biomePalette.biomes
                    .SelectMany(b => b.texturesPalette?.textures ?? new List<TexturePalette.TextureEntry>()))
                .Where(t => t.enabled && t.terrainLayer != null)
                .Distinct()
                .ToList();

            if(allTextures.Count == 0)
            {
                Debug.LogWarning("[MeshTexturer] No active texture layers in biomes.");
                return;
            }
            
            if(debugMode)
                Debug.Log($"[MeshTexturer] Found {allTextures.Count} active textures");

            // LIMITATION: Ne garde que les N premières textures
            if(allTextures.Count > maxTextures)
            {
                Debug.LogWarning($"[MeshTexturer] Too many textures ({allTextures.Count}). Limiting to {maxTextures} due to shader sampler limitations.");
                allTextures = allTextures.Take(maxTextures).ToList();
            }

            // --- Mapping des textures sur indices globaux ---
            var layerToIndex = new Dictionary<TexturePalette.TextureEntry, int>();
            for(int i = 0; i < allTextures.Count; i++)
                layerToIndex[allTextures[i]] = i;

            int numTextures = allTextures.Count;

            // --- Calcul du nombre de splatmaps nécessaires (4 textures par RGBA) ---
            int numSplatMaps = Mathf.CeilToInt(numTextures / 4f);
            Texture2D[] splatMaps = new Texture2D[numSplatMaps];

            for(int m = 0; m < numSplatMaps; m++)
            {
                splatMaps[m] = new Texture2D(width, height, TextureFormat.RGBA32, false);
                splatMaps[m].wrapMode = TextureWrapMode.Clamp;
                splatMaps[m].filterMode = FilterMode.Bilinear;
            }

            // --- Initialiser tous les pixels à Color.clear ---
            for(int m = 0; m < numSplatMaps; m++)
            {
                Color[] clearColors = new Color[width * height];
                for(int i = 0; i < clearColors.Length; i++)
                    clearColors[i] = Color.clear;
                splatMaps[m].SetPixels(clearColors);
            }

            // --- Remplissage des splatmaps ---
            int pixelsProcessed = 0;
            for(int y = 0; y < height; y++)
            {
                for(int x = 0; x < width; x++)
                {
                    float normX = (float)x / (width - 1);
                    float normY = (float)y / (height - 1);

                    float worldHeight = SampleHeight(context, normX, normY);
                    float slope = SampleSlope(context, normX, normY);

                    var biome = context.biomePalette.GetBiomeAt(normX, normY);
                    var palette = biome?.texturesPalette;

                    // poids pour toutes les textures
                    float[] weights = new float[numTextures];
                    float weightSum = 0f;

                    if(palette != null)
                    {
                        foreach(var texEntry in palette.textures)
                        {
                            if(!texEntry.enabled || texEntry.terrainLayer == null) continue;

                            if(!layerToIndex.TryGetValue(texEntry, out int idx)) continue;

                            float falloff = Falloff(worldHeight, texEntry.minHeight, texEntry.maxHeight, 2f);

                            if(falloff > 0f && texEntry.useSlope)
                            {
                                if(slope < texEntry.minSlope || slope > texEntry.maxSlope)
                                    falloff = 0f;
                            }

                            weights[idx] += falloff;
                            weightSum += falloff;
                        }
                    }

                    // fallback si aucun poids
                    if(weightSum == 0f && numTextures > 0)
                    {
                        weights[0] = 1f;
                        weightSum = 1f;
                    }

                    // normalisation
                    for(int i = 0; i < numTextures; i++)
                        weights[i] /= weightSum;

                    // Construire complètement chaque couleur avant de l'assigner
                    Dictionary<int, Color> pixelColors = new Dictionary<int, Color>();
                    
                    for(int i = 0; i < numTextures; i++)
                    {
                        int mapIndex = i / 4;
                        int channel = i % 4;
                        
                        if(!pixelColors.ContainsKey(mapIndex))
                            pixelColors[mapIndex] = Color.clear;
                        
                        Color c = pixelColors[mapIndex];
                        float w = weights[i];

                        switch(channel)
                        {
                            case 0: c.r = w; break;
                            case 1: c.g = w; break;
                            case 2: c.b = w; break;
                            case 3: c.a = w; break;
                        }

                        pixelColors[mapIndex] = c;
                    }
                    
                    // Assignation des pixels
                    foreach(var kvp in pixelColors)
                    {
                        splatMaps[kvp.Key].SetPixel(x, y, kvp.Value);
                    }
                    
                    pixelsProcessed++;
                }
            }
            
            if(debugMode)
                Debug.Log($"[MeshTexturer] Processed {pixelsProcessed} pixels");

            // --- Applique les splatmaps au matériau et assigne les textures ---
            for(int m = 0; m < numSplatMaps; m++)
            {
                splatMaps[m].Apply();
                meshMaterial.SetTexture($"_SplatMap{m}", splatMaps[m]);
                
                if(debugMode)
                {
                    Debug.Log($"[MeshTexturer] Set _SplatMap{m}: {splatMaps[m].width}x{splatMaps[m].height}");
                    // Vérifier un pixel central pour debug
                    Color testPixel = splatMaps[m].GetPixel(width/2, height/2);
                    Debug.Log($"[MeshTexturer] SplatMap{m} center pixel: R={testPixel.r:F3} G={testPixel.g:F3} B={testPixel.b:F3} A={testPixel.a:F3}");
                }
            }

            for(int i = 0; i < numTextures; i++)
            {
                var tex = allTextures[i];
                
                if(tex.terrainLayer == null)
                {
                    Debug.LogWarning($"[MeshTexturer] Texture {i} has null terrainLayer!");
                    continue;
                }
                
                if(tex.terrainLayer.diffuseTexture == null)
                {
                    Debug.LogWarning($"[MeshTexturer] Texture {i} has null diffuseTexture!");
                    continue;
                }
                
                meshMaterial.SetTexture($"_Tex{i}", tex.terrainLayer.diffuseTexture);

                Vector2 tiling = new Vector2(
                    1f / tex.terrainLayer.tileSize.x,
                    1f / tex.terrainLayer.tileSize.y
                );

                meshMaterial.SetVector($"_Tiling{i}", tiling);
                
                if(debugMode)
                    Debug.Log($"[MeshTexturer] Set _Tex{i}: {tex.terrainLayer.diffuseTexture.name}, Tiling: {tiling}");
            }

            // --- Assigne le matériau au MeshRenderer ---
            var renderer = GetComponent<MeshRenderer>();
            if(renderer != null)
            {
                renderer.sharedMaterial = meshMaterial;
                if(debugMode)
                    Debug.Log($"[MeshTexturer] Material assigned to MeshRenderer");
            }
            else
            {
                Debug.LogError("[MeshTexturer] No MeshRenderer found on this GameObject!");
            }
        }

        // --- Fonctions utilitaires ---
        private float Falloff(float value, float min, float max, float softness)
        {
            if(value < min - softness || value > max + softness)
                return 0f;
            if(value < min)
                return Mathf.InverseLerp(min - softness, min, value);
            if(value > max)
                return Mathf.InverseLerp(max + softness, max, value);
            return 1f;
        }

        private float SampleHeight(GenerationContext context, float normX, float normY)
        {
            var hm = context.heightMap;
            int hmHeight = hm.GetLength(0);
            int hmWidth = hm.GetLength(1);

            float x = Mathf.Clamp01(normX) * (hmWidth - 1);
            float y = Mathf.Clamp01(normY) * (hmHeight - 1);

            int x0 = Mathf.Clamp(Mathf.FloorToInt(x), 0, hmWidth - 1);
            int y0 = Mathf.Clamp(Mathf.FloorToInt(y), 0, hmHeight - 1);
            int x1 = Mathf.Min(x0 + 1, hmWidth - 1);
            int y1 = Mathf.Min(y0 + 1, hmHeight - 1);

            float fx = x - x0;
            float fy = y - y0;

            float h00 = hm[y0, x0];
            float h10 = hm[y0, x1];
            float h01 = hm[y1, x0];
            float h11 = hm[y1, x1];

            float h0 = Mathf.Lerp(h00, h10, fx);
            float h1 = Mathf.Lerp(h01, h11, fx);

            return Mathf.Lerp(h0, h1, fy) * context.terrainSize.y;
        }

        private float SampleSlope(GenerationContext context, float normX, float normY)
        {
            float stepX = 1f / (context.heightmapResolution - 1);
            float stepY = 1f / (context.heightmapResolution - 1);

            float hL = SampleHeight(context, normX - stepX, normY);
            float hR = SampleHeight(context, normX + stepX, normY);
            float hD = SampleHeight(context, normX, normY - stepY);
            float hU = SampleHeight(context, normX, normY + stepY);

            float dx = (hR - hL) / (2f * stepX * context.terrainSize.x);
            float dy = (hU - hD) / (2f * stepY * context.terrainSize.z);

            float slopeRad = Mathf.Atan(Mathf.Sqrt(dx * dx + dy * dy));
            return slopeRad * Mathf.Rad2Deg;
        }

        public string GetModuleName() => "MeshTexturer";
    }
}