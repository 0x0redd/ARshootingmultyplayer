---
description: Unity URP graphics, lighting, and shader rules for high-end visuals on standalone Meta Quest (Android/Vulkan).
globs: ["**/*.shader", "**/*.hlsl", "**/*.cs", "**/Settings/**/*.asset"]
---

# Meta Quest Standalone (URP) — Visual Quality & Performance Rules

> Applies when the project is switched to the **Quest / VR (URP)** configuration.
> Day-to-day PC/desktop development currently runs on **HDRP** (see DEVELOPMENT_SUMMARY.md).

Target hardware is standalone Meta Quest (mobile tile-based Adreno GPU running Horizon OS / Android). Every rendering decision must preserve a locked **72 Hz, 90 Hz, or 120 Hz** frame budget while maximizing visual fidelity.

## 1. Core Pipeline & XR Configuration
- **Graphics API:** Use **Vulkan** exclusively (disable OpenGL ES).
- **Stereo Rendering Mode:** Must be set to **Single Pass Instanced / Multiview**. Never use Multi-Pass.
- **Rendering Path:** Use **Forward** or **Forward+** (never Deferred—bandwidth cost on tile-based mobile GPUs is prohibitive).
- **HDR & Post-Processing:** Keep **HDR disabled** and full-screen **Post-Processing disabled** on the URP Asset/Renderer Data. Full-screen passes force off-chip tile resolves, break hardware MSAA, and interfere with SRP Foveated Rendering on Vulkan.
- **Anti-Aliasing:** Enable **4x MSAA** on the URP Asset (virtually free on tile-based GPUs when HDR and post-processing are off).
- **Foveated Rendering:** Enable **SRP Foveation** (Fixed or Eye-Tracked on Quest Pro) via OpenXR/Meta XR so peripheral pixels render at lower density while keeping the center sharp.

## 2. Lighting & Shadows (High-End Look at Low Cost)
- **Bake Everything Static:** Set static environment geometry to `Contribute GI`. Bake **Directional Lightmaps** and **Mixed Lighting** (Baked Indirect or Subtractive) instead of relying on real-time lights.
- **Reflection Probes:** Place **Box-Projected Reflection Probes** in rooms/corridors and bake them at high resolution so metallic and smooth surfaces look grounded without real-time planar reflections or SSR.
- **Light Probes:** Place dense **Light Probe Groups** throughout playable areas so dynamic objects and hands match baked environment lighting.
- **Real-Time Lights:** Limit to **1 directional light** (for dynamic character/hand shadows) plus minimal real-time point/spot lights only where strictly necessary. Keep shadow distance tight (e.g., `10m–15m`).

## 3. Materials, Textures & Shaders
- **Shader Selection:** Default to `Universal Render Pipeline/Simple Lit` or custom lightweight mobile shaders. Reserve `Universal Render Pipeline/Lit` (full PBR) only for hero assets and focal props.
- **Texture Budgets & Compression:**
  - Compress all textures with **ASTC** (`ASTC 6x6` for albedo/normal maps, `ASTC 4x4` for UI/hero details).
  - Cap texture dimensions at **2048x2048** (use 512x512 or 1024x1024 for most props) and always enable **Mipmaps** + **Trilinear/Anisotropic filtering** to prevent VR shimmering.
- **Channel Packing:** Pack Metallic, Smoothness, and Ambient Occlusion into a single RGBA texture map to reduce texture samples per fragment.
- **Custom Shader Rules:**
  - Avoid `discard` / alpha-clipping where possible (breaks Early-Z rejection on mobile GPUs).
  - Minimize transparent overdraw (particles, foliage, glass); keep alpha-blended layers small on screen.
  - If writing custom screen-space URP shaders, include `FoveatedRenderingKeywords.hlsl` and `FoveatedRendering.hlsl` so coordinates map properly under foveated rendering.

## 4. Geometry, Batching & UI
- **Draw Calls:** Target **< 500 draw calls** per frame. Enable **SRP Batcher**, **Static Batching**, and **GPU Instancing**.
- **Occlusion Culling:** Bake **Occlusion Culling** for all indoor or multi-room scenes so occluded geometry is never submitted.
- **Crisp XR UI:** Render critical text and HUD panels using **Meta XR Compositor Layers** (`OVROverlay`) rather than world-space canvases inside the main URP pass—this bypasses foveated blur and lens distortion resampling for razor-sharp text.

## 5. Forbidden Patterns (Do Not Use)
- Do **not** switch the project to HDRP or enable URP Deferred Rendering.
- Do **not** add Screen-Space Ambient Occlusion (SSAO), Screen-Space Reflections (SSR), Depth of Field, or Motion Blur renderer features.
- Do **not** use GrabPass or `CameraOpaqueTexture` / `CameraDepthTexture` unless strictly required for a single localized effect.
- Do **not** leave `Terrain Holes` enabled on the URP Asset if terrain is unused.
