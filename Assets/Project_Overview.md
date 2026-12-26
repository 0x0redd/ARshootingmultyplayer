# ARshootingmultyplayer — Technical Project Overview

This document describes the inspected project state, based on source-code reads, asset inspection, scene-component queries, and project settings. Extension guidance is explicitly distinguished from implemented functionality.

## 1. Project Description

### Current Scope and Intended Experience

The project is currently a **Unity Universal Render Pipeline empty-template foundation**, configured to target Android. Its product name, **ARshootingmultyplayer**, suggests an intended AR multiplayer shooting experience, but that experience is **not implemented in the inspected project**.

- **Engine:** Unity `6000.0.66f2`.
- **Rendering:** Universal Render Pipeline `17.0.4`, with separate PC and mobile configurations.
- **Input:** Input System `1.17.0`, with predefined player and UI action maps.
- **Build target:** Android, ARM64, IL2CPP.
- **Current content:** One scene containing a camera, directional light, and global volume.
- **Audience:** Currently useful to developers establishing a rendering and input baseline; no player-facing experience exists yet.

The template origin is confirmed by the “URP Empty Template” title in `Assets/Readme.asset` and the template metadata in `ProjectSettings/ProjectSettings.asset`.

**Extension:** Establish the actual game requirements before treating AR, shooting, or multiplayer as existing project pillars.

Location: `Assets/Readme.asset`, `Assets/Scenes/`, `ProjectSettings/`

### Available Foundations

- `UniversalRenderPipelineAsset` — Stores platform-oriented rendering settings.
- `InputActionAsset` — Defines device-independent action names and bindings.
- `Readme` — Stores template onboarding information as a `ScriptableObject`.

There are no custom gameplay controllers, domain interfaces, prefabs, or game-content definitions. Installed navigation, inference, multiplayer-center, and visual-scripting packages do not establish implemented game systems.

**Extension:** Build gameplay on top of these foundations; the project currently provides no domain architecture to extend.

Location: `Assets/Settings/`, `Assets/InputSystem_Actions.inputactions`, `Assets/TutorialInfo/Scripts/`

## 2. Gameplay Flow / User Loop

### Application Lifecycle

- `SampleScene.unity` — The only enabled scene in the inspected build scene list.
- `Camera` — Renders the scene with skybox clearing and post-processing enabled.
- `Volume` — Supplies global visual overrides.
- `AudioListener` — Provides the scene’s audio-listening endpoint.

The configured application flow is:

1. Unity initializes the player and its configured splash screen.
2. `Assets/Scenes/SampleScene.unity` loads as the first build scene.
3. The camera renders the empty environment using the selected URP configuration.
4. The application remains in this scene until externally closed.

No menu, player spawning, match lifecycle, scoring, victory/defeat, restart, save, or custom shutdown handling exists. Input action names do not produce gameplay because there are no scene consumers.

**Extension:** Introduce an explicit bootstrap and gameplay-state lifecycle when adding interactive content. This would be new architecture, not an extension of an existing state machine.

Location: `Assets/Scenes/`, `ProjectSettings/EditorBuildSettings.asset`, `ProjectSettings/ProjectSettings.asset`

### Editor Onboarding Lifecycle

- `ReadmeEditor` — Registers delayed automatic readme selection through its static constructor.
- `Readme` — Holds onboarding sections and the persistent `loadedLayout` flag.
- `SessionState` — Tracks whether automatic selection has occurred during the current editor session.

The source implements a separate editor-only flow:

1. `[InitializeOnLoad]` causes `ReadmeEditor` initialization.
2. `EditorApplication.delayCall` schedules `SelectReadmeAutomatically()`.
3. A session flag prevents repeated automatic selection.
4. `SelectReadme()` selects the asset only when exactly one matching readme exists.
5. If `loadedLayout` is false, the editor loads the supplied layout and sets the flag to true.

The inspected readme already has `loadedLayout: 1`, so the layout-loading branch is normally skipped for that asset.

**Pattern:** Deferred editor initialization with session-level and asset-level guards.

**Extension:** Modify the readme sections for onboarding content; keep editor initialization separate from runtime startup.

Location: `Assets/TutorialInfo/Scripts/Editor/`, `Assets/TutorialInfo/Scripts/Readme.cs`, `Assets/Readme.asset`

## 3. Architecture

### Scene Composition and Runtime Entry Point

- `Camera` — Main scene-rendering component.
- `UniversalAdditionalCameraData` — Enables URP camera behavior, including post-processing.
- `Light` — Supplies directional illumination.
- `UniversalAdditionalLightData` — Supplies URP-specific light settings.
- `Volume` — References the scene’s shared `VolumeProfile`.

The runtime is composed entirely from serialized Unity components. No custom `MonoBehaviour` is attached to any inspected scene object.

There are no custom managers, singletons, service locators, dependency-injection containers, event buses, persistent objects, or scene-loading services.

**Pattern:** Unity component composition and serialized asset references, rather than a custom application framework.

**Extension:** Add runtime components with explicit references and lifecycle ownership. There is no existing manager convention to preserve.

Location: `Assets/Scenes/SampleScene.unity`

### Rendering Configuration Flow

- `UniversalRenderPipelineAsset` — Selects renderer data and pipeline-level capabilities.
- `UniversalRendererData` — Defines rendering mode and renderer features.
- `VolumeProfile` — Stores post-processing and rendering overrides.
- `QualitySettings` — Selects a quality-level pipeline override.

The configuration flow is:

1. Graphics settings provide the default pipeline.
2. Quality settings can override that pipeline.
3. The pipeline references its renderer data and default volume profile.
4. Scene camera and volume components supply scene-specific settings.

The inspected editor currently uses the **PC** quality level and `PC_RPAsset`. Android’s configured default is **Mobile**, and the PC quality level is excluded from Android builds.

Both pipeline assets currently reference `Assets/Settings/SampleSceneProfile.asset` as their default volume profile. The scene’s global volume references that same asset.

**Pattern:** Asset-driven configuration with platform-specific variants.

**Extension:** Change pipeline capabilities in the corresponding pipeline asset and renderer features in the corresponding renderer asset. Validate both variants independently.

Location: `Assets/Settings/`, `ProjectSettings/GraphicsSettings.asset`, `ProjectSettings/QualitySettings.asset`

### Editor Tooling and Dependencies

- `Readme` — Serializable onboarding data with nested `Readme.Section` records.
- `ReadmeEditor` — Custom inspector, automatic selection, layout loading, and tutorial-removal functionality.
- `InputActionAsset` — Imported input configuration; wrapper-code generation is disabled.

The only project-owned C# files found are `Readme.cs` and `ReadmeEditor.cs`. The editor script lives under an `Editor` folder and depends on `UnityEditor`; it is not a runtime game entry point.

Direct dependencies include URP, Input System, navigation, inference, Timeline, UGUI, Visual Scripting, and Multiplayer Center. No AR Foundation, ARCore XR provider, OpenXR, or Netcode for GameObjects dependency appears in the inspected manifest.

**Extension:** Add the required runtime packages and scene integration when implementing AR or networking. Package installation alone is insufficient.

Location: `Assets/TutorialInfo/Scripts/`, `Packages/manifest.json`

## 4. Game Systems & Domain Concepts

### Player Input Definitions

- `InputActionAsset` — Contains the `Player` map with nine actions.
- `InputActionMap` — Groups player actions separately from UI actions.
- `InputAction` — Defines action type, expected value type, interactions, and bindings.

The player map contains:

- `Move`, `Look` — `Vector2` value actions.
- `Attack`, `Crouch`, `Jump`, `Previous`, `Next`, `Sprint` — Button actions.
- `Interact` — Button action with a `Hold` interaction.

Representative bindings include WASD/arrow movement, pointer-delta looking, left mouse/touch-tap attack, Space jump, E interaction, C crouch, and Left Shift sprint. Control schemes cover keyboard/mouse, gamepad, touch, joystick, and XR controllers.

These are **input definitions only**. There is no `PlayerInput`, player controller, movement implementation, or attack handler in the scene.

**Pattern:** Input abstraction separates device bindings from intended actions.

**Extension:** Add a consumer that enables the appropriate map and processes its actions. If using callbacks, subscribe and unsubscribe with the component lifecycle. Generate a wrapper only if that becomes the chosen access strategy.

Location: `Assets/InputSystem_Actions.inputactions`

### Rendering and Visual Effects

- `UniversalRenderPipelineAsset` — Provides PC and mobile rendering variants.
- `UniversalRendererData` — Uses Forward+ on PC and Forward on mobile.
- `ScreenSpaceAmbientOcclusion` — Active renderer feature in the PC renderer only.
- `Tonemapping`, `Bloom`, `Vignette`, `MotionBlur` — Overrides stored in the scene profile.

Important differences:

- **PC:** Render scale `1.0`; depth and opaque textures enabled; four shadow cascades; main-light shadow map `2048`; soft and additional-light shadows supported.
- **Mobile:** Render scale `0.8`; depth and opaque textures disabled at pipeline level; one shadow cascade; main-light shadow map `1024`; soft and additional-light shadows unsupported.
- **Both:** HDR and SRP Batcher enabled; MSAA disabled.

The scene profile uses Neutral tonemapping, bloom intensity `0.25`, and vignette intensity `0.2`. Motion blur is stored with intensity `0.6` but its component is inactive. Camera post-processing is enabled; camera antialiasing is `None`.

**Pattern:** Platform-specific asset variants and volume-based visual configuration.

**Extension:** Add effects through volume overrides or renderer features. Check mobile compatibility and performance rather than assuming PC behavior carries over.

Location: `Assets/Settings/`, `Assets/Scenes/SampleScene.unity`

### Unimplemented Gameplay Domains

No implementations were found for:

- Movement, abilities, weapons, projectiles, damage, or combat.
- Inventory, health, stats, progression, or scoring.
- Enemy AI, navigation agents, or spawning.
- AR tracking, plane detection, anchors, or camera passthrough.
- Multiplayer transport, sessions, synchronization, or authority.
- Persistence, save/load, or custom gameplay telemetry.

There are no domain interfaces defining extension contracts. For example, `Attack` is an action name, not evidence of a weapon system.

**Extension:** Introduce domain contracts only alongside concrete requirements and implementations; no current gameplay pattern constrains their design.

Location: `Assets/` — no gameplay-system source folders currently exist

## 5. Scene Overview

### Sample Scene

- `Camera` — On `Main Camera`, positioned at `(0, 1, -10)` and tagged `MainCamera`.
- `AudioListener` — Attached to `Main Camera`.
- `UniversalAdditionalCameraData` — Uses post-processing and volume layer mask `1`.
- `Light` — On `Directional Light`, directional type, intensity `2`, with soft shadows selected.
- `Volume` — On `Global Volume`, global mode, weight `1`, priority `0`.

The camera uses a `60°` field of view, near clip `0.3`, far clip `1000`, and skybox clearing.

The scene has exactly three inspected root objects, with no child hierarchy, gameplay geometry, player rig, canvas, or event system.

The light requests soft shadows, but the mobile pipeline does not support them; pipeline capabilities constrain the effective result.

**Extension:** Add content while preserving a valid camera, appropriate volume-layer coverage, and a single intended audio listener.

Location: `Assets/Scenes/SampleScene.unity`

### Scene Loading Rules

- `EditorBuildSettings` — Contains only `SampleScene.unity`, enabled.
- `SceneManager` — No project-owned scene-transition code uses it.

There are no additive scenes, bootstrap scenes, loading screens, or persistent cross-scene services. No custom scene-flow rules exist beyond the build list.

**Extension:** Add new scenes to the relevant build configuration and implement explicit loading behavior. Define ownership of persistent services before introducing additive loading.

Location: `Assets/Scenes/`, `ProjectSettings/EditorBuildSettings.asset`

## 6. UI System

### Runtime UI Status

- `InputActionAsset` — Defines the `UI` input map.
- `InputAction` — Provides navigation, submission, pointer, scrolling, and tracked-device actions.

The UI map contains `Navigate`, `Submit`, `Cancel`, `Point`, `Click`, `RightClick`, `MiddleClick`, `ScrollWheel`, `TrackedDevicePosition`, and `TrackedDeviceOrientation`.

There is no runtime UI implementation:

- No UGUI `Canvas` or `EventSystem`.
- No UI Toolkit `UIDocument`, UXML, or USS assets.
- No screens, presenters, bindings, or screen-navigation logic.

UGUI and UI Toolkit availability should not be mistaken for an adopted UI framework.

**Extension:** For UGUI, add a canvas and an `EventSystem` with `InputSystemUIInputModule`, then assign the UI actions. For UI Toolkit, add a `UIDocument`, panel settings, layout/style assets, and explicit controller logic. These are proposed setup paths, not existing conventions.

Location: `Assets/InputSystem_Actions.inputactions`, `Assets/Scenes/`; no runtime UI folder exists

### Readme Inspector UI

- `ReadmeEditor` — Renders a custom IMGUI inspector.
- `Readme.Section` — Supplies heading, body, link text, and URL.
- `GUIStyle` — Provides lazily initialized title, body, link, heading, and button styles.

`OnHeaderGUI()` draws the icon and title. `OnInspectorGUI()` iterates the sections, omits empty fields, and opens URLs through `Application.OpenURL()` when links are clicked.

The inspector also exposes the “Remove Readme Assets” button.

**Pattern:** Data-driven custom editor: the asset supplies content and the editor supplies presentation and actions.

**Extension:** Edit `Assets/Readme.asset` for content changes; modify `ReadmeEditor.cs` for presentation or inspector behavior.

Location: `Assets/TutorialInfo/Scripts/Editor/`, `Assets/Readme.asset`

## 7. Asset & Data Model

### Serialized Configuration Assets

- `Readme` — Stores an icon, title, section array, and layout-loaded flag.
- `UniversalRenderPipelineAsset` — Stores rendering capabilities and renderer references.
- `UniversalRendererData` — Stores rendering mode and feature subassets.
- `VolumeProfile` — Stores rendering override components.
- `InputActionAsset` — Imports action maps, bindings, and control schemes from JSON.

The project stores configuration primarily as Unity serialized `.asset` files. The input configuration is JSON in `Assets/InputSystem_Actions.inputactions`.

`DefaultVolumeProfile.asset` exists with baseline overrides, but both inspected pipeline assets currently select `SampleSceneProfile.asset` as their default profile. Its filename alone does not indicate that it is active.

No gameplay `ScriptableObject` types, save schemas, remote-content formats, or custom JSON loaders exist.

**Extension:** Create dedicated content types and assets when adding gameplay data; do not repurpose rendering or tutorial assets as game databases.

Location: `Assets/Settings/`, `Assets/InputSystem_Actions.inputactions`, `Assets/Readme.asset`

### Organization and Content Loading

- `Assets/Scenes/` — Scene assets.
- `Assets/Settings/` — Pipeline, renderer, volume, and URP global settings.
- `Assets/TutorialInfo/` — Template scripts, icon, and editor layout.
- `Packages/manifest.json` — Direct package dependency declarations.

PC/mobile names identify configuration pairs, but no broader gameplay naming convention exists.

No prefabs, custom materials, models, audio content, Addressables setup, `Resources` content, or `StreamingAssets` content were found. Existing configuration is connected through serialized Unity references, not a custom content-loading layer.

**Extension:** Establish separate folders for runtime code, prefabs, UI, and gameplay data as those systems appear. Preserve `.meta` files when moving assets so references remain stable.

Location: `Assets/`, `Packages/`

## 8. Notes, Caveats & Gotchas

### Android and Rendering Validation

- `PlayerSettings` — Configures ARM64, IL2CPP, minimum Android API `23`, and automatic target SDK selection.
- `QualitySettings` — Defaults Android to Mobile while the inspected editor remains on PC.
- `UniversalRenderPipelineAsset` — Controls platform-dependent feature availability.

Key cautions:

- **Editor visuals are not the Android baseline:** Android selects a lower-cost pipeline with different shadows, textures, renderer mode, and features.
- **No antialiasing is currently enabled:** Both pipelines disable MSAA, and the camera uses no post-process antialiasing.
- **Post-processing is shared across platforms:** The mobile pipeline also uses the scene profile, including high-quality bloom filtering.
- **Depth/opaque-dependent effects require mobile review:** Those textures are disabled at mobile pipeline level.
- **Android graphics APIs are explicitly ordered:** Vulkan, then OpenGLES3.
- **Product identity is still template-like:** Company is `DefaultCompany`; Android identifier is `com.UnityTechnologies.com.unity.template.urpblank`.
- **AR readiness is not established:** Android targeting and XR input bindings do not provide tracking or camera passthrough.

**Extension:** Validate on target devices and finalize application identity, SDK policy, signing, permissions, and required runtime providers before release.

Location: `ProjectSettings/ProjectSettings.asset`, `ProjectSettings/QualitySettings.asset`, `Assets/Settings/`

### Input Integration Gaps

- `InputActionAsset` — Supplies bindings without gameplay consumers.
- `InputAction` — Uses `Hold` specifically for `Interact`.

Important integration details:

- Wrapper-code generation is disabled.
- Touch has look and attack bindings, but no touch movement binding or on-screen controls.
- XR bindings do not prove an XR loader or rig is configured.
- `Interact` handlers must account for hold semantics rather than assume immediate execution.
- `Player` and `UI` share physical controls, including mouse/touch clicks; future screen logic should prevent unintended simultaneous gameplay and UI responses.

**Extension:** Define map activation, device support, input ownership, and callback cleanup when implementing controllers.

Location: `Assets/InputSystem_Actions.inputactions`

### Template Editor Behavior

- `ReadmeEditor` — Performs automatic selection and optional layout loading.
- `Readme` — Stores `loadedLayout`.
- `SessionState` — Prevents repeated automatic selection in a session.

Source-level gotchas:

- `SelectReadme()` requires exactly one matching asset; zero or multiple matches cause selection to fail.
- Layout loading uses reflection against `UnityEditor.WindowLayout`, creating an editor-version compatibility risk.
- The layout path is hard-coded to `Assets/TutorialInfo/Layout.wlt`.
- The removal button deletes the entire tutorial directory, its metadata, and the selected readme asset after confirmation.
- `OnInspectorGUI()` assumes `sections` is non-null.
- The tutorial icon and editor layout are onboarding assets, not game content.

**Extension:** Update hard-coded paths if relocating the tutorial, and avoid placing valuable runtime content inside the removable tutorial directory.

Location: `Assets/TutorialInfo/Scripts/Editor/ReadmeEditor.cs`, `Assets/TutorialInfo/`, `Assets/Readme.asset`

### Documentation and Testing Boundary

- `Readme` and `ReadmeEditor` — The only project-owned C# sources found.
- `SampleScene.unity` — The only configured build scene found.

This overview documents inspected configuration and implementation, not a tested Android build. No project-owned tests were found despite test-framework packages being installed.

The principal limitation is the lack of gameplay implementation: future AR, combat, networking, UI, and persistence work will introduce new architecture and should trigger a documentation update.

**Extension:** Add tests and device-validation procedures alongside the first runtime systems.

Location: `Assets/`, `Packages/manifest.json`