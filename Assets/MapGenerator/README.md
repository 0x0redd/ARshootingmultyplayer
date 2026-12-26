# Map Generator Framework

**A powerful and flexible Unity framework for procedural map generation using a comprehensive Palette System.**

---

## Overview

Thank you for using the Map Generator Framework! 

This project was originally created for a horror video game when I realized I was too lazy to manually create maps... so I built an entire framework instead! 

The Map Generator Framework uses an innovative Palette System - like a painter's palette that offers various colors to create art, our system provides you with different "palettes" of generation tools. Each palette contains a specific set of parameters and options that work together to create one aspect of your map: terrain height, surface textures, vegetation details, object placement, and biome-based variations.

Whether you're creating horror landscapes, fantasy worlds, or any other type of environment, this framework provides the tools you need to generate diverse and compelling maps procedurally.

---

## Key Features

- **🎨 Palette System**: Five distinct palette types for complete environment control
- **🌍 Biome System**: Create diverse ecosystems with rule-based biome transitions
- **🎛️ Custom Editors**: Dedicated editors for each palette type with intuitive interfaces
- **📊 Noise Visualizer**: Real-time preview of your noise samplers
- **🔧 Modular Design**: Use any combination of palettes - enable or disable as needed
- **🎮 Ready-to-Use Demo**: Get started immediately with pre-configured examples
- **⚡ Unity Integration**: Seamlessly works with Unity's terrain system

---

## Known Issues & Limitations

⚠️ **ObjectPalette**: Object placement may not work as expected in certain configurations. This feature is currently being refined.

🔧 **Under Development**: Some features are still being optimized and may require manual tweaking.

---

## Palette System

### 🌍 TerrainPalette
Controls the base terrain height generation using noise sampling.

**Contains a list of SamplerEntry with properties:**
- `BaseNoiseSampler` - The noise generator
- `name` - Identifier for the sampler
- `weight` - Influence strength of this sampler
- `enabled` - Toggle sampler on/off

### 🎨 TexturePalette
Manages terrain texturing based on height and slope conditions.

**Contains a list of TextureEntry with properties:**
- `name` - Texture identifier
- `TerrainLayer` - Unity terrain layer reference
- `minHeight` / `maxHeight` - Height range for texture application
- `enabled` - Toggle texture on/off
- `useSlope` - Enable slope-based placement
- `minSlope` / `maxSlope` - Slope range when useSlope is enabled

### 🌿 DetailPalette
Handles grass, vegetation, and small detail placement.

**Contains a list of DetailEntry with properties:**
- `name` - Detail identifier
- `renderMode` - Rendering method
- `GameObject prefab` - Detail prefab reference
- `healthyColor` / `dryColor` - Color variation
- `minWidth` / `maxWidth` - Size variation range
- `minHeightScale` / `maxHeightScale` - Height scaling range
- `density` - Placement density
- `minHeightWorld` / `maxHeightWorld` - World height constraints
- `useSlope` - Enable slope-based placement
- `minSlope` / `maxSlope` - Slope range when useSlope is enabled

### 🏗️ ObjectPalette
Controls placement of larger objects like rocks, trees, and structures.

**Contains a list of ObjectEntry with properties:**
- `name` - Object identifier
- `minHeight` / `maxHeight` - Height placement range
- `useSlope` - Enable slope-based placement
- `minSlope` / `maxSlope` - Slope range when useSlope is enabled
- `density` - Object placement density
- `computedRadius` - Object influence radius

### 🗺️ BiomePalette
Orchestrates biome-based generation by combining multiple palettes based on spatial rules.

**Contains a list of BiomeEntry with properties:**
- `name` - Biome identifier
- `debugColor` - Visual color for biome debugging
- `terrainPalette` - TerrainPalette reference for this biome
- `texturesPalette` - TexturePalette reference for this biome
- `detailsPalette` - DetailPalette reference for this biome
- `objectPalettes` - List of ObjectPalette references for this biome
- `rule` - BiomeRule that determines where this biome appears
- `priority` - Priority value (0-100) for resolving overlapping biomes

**Special properties:**
- `defaultBiome` - Fallback biome when no rules match

The BiomePalette evaluates spatial conditions using BiomeRules to determine which biome applies at each location. When multiple biomes match, the one with the highest priority is selected. This allows you to create complex ecosystems with smooth transitions between different environmental zones.

---

## Getting Started

### Prerequisites
- Unity Terrain Tools (recommended)

### Quick Start
1. Import the Map Generator Framework into your Unity project
2. Navigate to the `Demo` folder
3. Add the Terrain to your scene
   - Pre-configured TerrainPalette with sample noise setups
   - Ready-to-use terrain GameObject
4. Hit Play or use the "Generate Map" button from the "Map Generator" on Terrain

### Creating Your First Map
1. Create a new TerrainPalette asset
2. Configure your noise samplers using the custom editor
3. (Optional) Set up TexturePalette for surface texturing
4. (Optional) Add DetailPalette for vegetation
5. (Optional) Configure ObjectPalette for props and structures
6. (Optional) Create BiomePalette to combine multiple environments
7. Generate your map!

---

## Workflow

The Map Generator Framework is designed for maximum flexibility:

1. **Configure Palettes**: Set up any combination of the five palette types
2. **Preview in Editor**: Use the built-in visualizer to preview noise patterns
3. **Iterate Quickly**: Enable/disable palettes and entries for rapid prototyping
4. **Generate**: Create your procedural maps with the click of a button

**Note**: Palettes can be configured in any order and combination. You have complete freedom to use only the features you need for your specific project.

### Working with Biomes
The BiomePalette adds a powerful layer of organization to your generation:

1. **Define Biomes**: Create BiomeEntry configurations with their own palettes
2. **Set Rules**: Use BiomeRules to define where each biome appears spatially
3. **Assign Priorities**: Control which biome wins when multiple rules match
4. **Set Default**: Define a fallback biome for areas that don't match any rules

This system allows you to create diverse landscapes with distinct regions: forests transitioning to plains, mountainous areas with different vegetation, coastal zones with unique features, and more.

---

## Use Cases

- **Horror Games**: Create eerie, unpredictable landscapes with dynamic terrain
- **Open World Games**: Generate vast, diverse environments efficiently with distinct biomes
- **Procedural Content**: Add infinite variety to your game worlds with ecosystem diversity
- **Multi-Biome Environments**: Seamlessly blend different environmental zones
- **Prototyping**: Quickly create test environments for gameplay mechanics
- **Level Design**: Use as a base for further manual refinement

---

## Support

This is a commercial Unity asset. For support, updates, and documentation:
- Check the included documentation
- Review the demo scenes and examples
- Contact support through Unity Asset Store

---

## License

This asset is distributed under the **Standard Unity Asset Store EULA** as an **Extension Asset**.

✅ Key permissions under the Unity Asset Store EULA:

- Use in commercial and non-commercial projects
- Modify the source code to fit your project needs
- Use in multiple projects created by the license holder
- Include in built game executables and distributed games

❌ Restrictions under the Unity Asset Store EULA:

- Cannot redistribute the asset files (original or modified)
- Cannot share with other developers or teams (each needs their own license)
- Cannot resell as a standalone asset or template
- Cannot extract and redistribute as part of another asset package

For complete license terms, please refer to the official Unity Asset Store End User License Agreement at: https://unity.com/legal/as-terms
---

## Version History

**Current Version**: 1.2.3
- Initial release with complete Palette System
- Custom editors for all palette types
- Noise visualizer
- Demo content and examples
- BiomePalette system for multi-biome generation
---