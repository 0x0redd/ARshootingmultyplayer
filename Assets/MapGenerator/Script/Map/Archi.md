/Scripts
│
├── Core/
│   ├── MapGenerator.cs                  
│   ├── GenerationContext.cs          
│   └── IMapModule.cs                  
│
├── Terrain/
│   ├── HeightMapGenerator.cs           
│   ├── SmoothingProcessor.cs           
│   └── EdgeSteepener.cs                
│
├── Noise/
│   ├── Samplers/
│   │   ├── INoiseSampler.cs            
│   │   ├── BaseNoiseSampler.cs         
│   │   ├── OtherNoiseSampler.cs 
│   │   └── SubFolder for sampler     
│   │
│   ├── Editor/
│   │   ├── BaseNoiseSamplerEditor.cs   
│   │   └── DomainWarpSamplerEditor.cs  
│
├── Palettes/
│   ├── Editor/
│   │   ├── ObjectPaletteEditor.cs
│   │   └── DomainWarpSamplerEditor.cs  
│   ├── TerrainPalette.cs              
│   └── TerrainPaletteEditor.cs         
│
├── Anchors/
│   ├── AnchorPlacer.cs
│   ├── AnchorPoint.cs
│   └── AnchorUtils.cs
│
├── Biomes/
│   ├── BiomeRule.cs
│   ├── Rules/
│   │   ├── NoiseBiomeRule.cs
│   │   └── PerlinBuimeRule.cs  
│   └── BiomeEvaluator.cs              
├── Textures/
│   └── TerrainTexturer.cs
│
├── Water/
│   └── WaterGenerator.cs
│
└──  Grass/
    └── GrassDetailPlacer.cs