# VR FPS Prototype — Development Summary

**Project:** `ARshootingmultyplayer`  
**Engine:** Unity `6000.0.66f2` (Universal Render Pipeline `17.0.4`)  
**Target Platforms:** PC Desktop (Keyboard + Mouse), PCVR (Meta Quest 3S via Quest Link / Air Link), and Standalone Meta Quest 3S (Android ARM64 / IL2CPP)  
**Architecture Goal:** Playable dual-mode VR/Desktop FPS mechanics sandbox structured for future multiplayer integration.

---

## 1. XR & Package Setup

Added XR packages to `Packages/manifest.json`:
- `com.unity.xr.management` (`4.5.2`)
- `com.unity.xr.openxr` (`1.14.3`)
- `com.unity.xr.interaction.toolkit` (`3.1.2`)

Configured via `Tools -> VR FPS Setup -> 2. Configure OpenXR & Meta Quest 3S Settings`:
- **OpenXR Loader** enabled for both **Standalone (PC Link / Air Link)** and **Android (Quest 3S Standalone)**.
- **Controller Profiles:** `Meta Quest Touch Plus Controller Profile` and `Oculus Touch Controller Profile` enabled on both targets.
- **Meta Quest Support** feature enabled on Android (targeting Quest 3S).
- **Rendering & Build Settings:** `SinglePassInstanced` stereo rendering, Linear color space, Android ARM64, IL2CPP, minimum Android API Level 29, Vulkan + OpenGLES3.
- Generated XR settings assets under `Assets/XR/` and `Assets/XRI/`.

---

## 2. Controls (PC Desktop & Meta Quest 3S)

Configured in `Assets/InputSystem_Actions.inputactions` (`Player` action map):

| Action | PC Desktop | Meta Quest 3S (Touch Plus) |
| :--- | :--- | :--- |
| **Move / Navigate** | `W / A / S / D` or Arrow Keys | **Left Thumbstick** |
| **Look / Turn** | `Mouse` | HMD Head Tracking + **Right Thumbstick** (45° Snap or Smooth Turn) |
| **Shoot** | `Left Click` | **Right Trigger** (aimed physically with Right Hand) |
| **Aim / ADS** | `Right Click` | Physical weapon sights + Aim Laser |
| **Reload** | `R` | **Right `B`** |
| **Jump** | `Space` | **Right `A`** |
| **Crouch** | `Left Ctrl` or `C` (hold) | **Right Thumbstick Click** (toggle) or physical ducking |
| **Sprint** | `Left Shift` | **Left Thumbstick Click** or **Left Grip** |
| **Switch Weapon** | `1`–`9`, `0` (slot 10), `Q`, or `Mouse Scroll` | **Left `X`** (Next) / **Left `Y`** (Previous) |
| **Toggle Laser** | `L` | **Left Trigger** |
| **Menu / Controls** | `Tab` or `Esc` | **Left Menu Button** (toggles Left-Wrist controls card) |

---

## 3. Code Architecture (Multiplayer-Ready)

Gameplay systems consume a serializable per-frame `PlayerInputFrame` struct and communicate hits through `IDamageable` / `HitInfo`, allowing future networking (e.g., Netcode for GameObjects) to synchronize input, firing, and damage without rewriting locomotion or weapons.

### Core (`Assets/Scripts/Core/`)
- `GameControlMode.cs` — `ControlModePreference` (`Auto`, `ForceDesktop`, `ForceVR`), `ActiveControlMode`, `VRTurnMode`, and `PlayerInputFrame`.
- `IDamageable.cs` — Shared combat interface and `HitInfo` damage payload.
- `CriticalHitZone.cs` — Marks a collider (e.g. an enemy head) as a critical zone; `WeaponController` multiplies damage by its `DamageMultiplier` (default 2x) and flags the hit as critical.

### Player (`Assets/Scripts/Player/`)
- `PlayerInputRouter.cs` — Reads Unity Input System actions for PC and Quest 3S, manages desktop cursor lock/unlock, VR toggle crouch, menu suppression, and builds `PlayerInputFrame` each frame.
- `DualModePlayerRig.cs` — Auto-detects active XR display subsystems (`Auto` mode with Inspector override). Toggles `XROrigin`, head/hand `TrackedPoseDriver`s, VR hand visuals, camera near-clip (`0.015m` Desktop / `0.05m` VR), and re-parents `WeaponMountRoot` between `DesktopWeaponAnchor` and `VRWeaponAnchor`.
- `FPSPlayerMotor.cs` — `CharacterController` locomotion with walk, sprint (with subtle Desktop FOV boost), crouch (smooth height + ceiling sphere-cast clearance check), jump (with coyote time and jump buffering), head-relative movement, Desktop mouse look, and VR snap/smooth turning.

### Weapons (`Assets/Scripts/Weapons/`)
- `WeaponConfig.cs` — `ScriptableObject` storing fire mode, fire rate, damage, magazine size, reload duration, recoil, spread, tracer/audio overrides, and separate Desktop hip/ADS and VR grip offsets.
- `WeaponController.cs` — Hitscan shooting (screen-center accurate in Desktop, physical muzzle-forward in VR), bullet tracers, impact sparks, muzzle flash light/mesh, toggleable laser sight, procedural recoil & walk bob, `Animator` state triggers (`Draw`, `Fire`, `Reload`, `ReloadEmpty`), and automatic hiding of embedded FPS arm meshes (`Hand_Mesh`) in VR mode.
- `WeaponLoadout.cs` — Multi-slot weapon manager forwarding inputs and events (`OnActiveWeaponChanged`, `OnAmmoChanged`, `OnReloadProgressChanged`, `OnHitConfirmed`).
- `ProceduralWeaponAudio.cs` — Runtime synthesized gunshot, reload, empty click, hit ding, and bullseye chime audio clips (replaceable per weapon via `WeaponConfig` overrides).

### Combat (`Assets/Scripts/Combat/`)
- `HumanoidTargetDummy.cs` — `IDamageable` character dummy: body + head hitboxes, hit flash, additive upper-body flinch, optional ping-pong patrol with walk animation, fall-over death and auto respawn; reports to the scoreboard (headshots count as bullseyes).
- `ReactiveTarget.cs` — `IDamageable` range target with hit flash, tilt/knockdown animation, automatic reset timer, bullseye 2x critical hit zone, and optional side-to-side moving patrol mode.
- `ShootingRangeScoreboard.cs` — World-space range display tracking Score, Hits, Bullseyes, and Targets Cleared.

### UI (`Assets/Scripts/UI/`)
- `PlayerHudController.cs` — Dual-mode HUD:
  - **Desktop:** Screen-space crosshair, hitmarker flash (white / orange crit), weapon & ammo counter, reload progress bar, and `Tab`/`Esc` controls overlay.
  - **VR:** World-space diegetic HUD mounted to the Left Wrist (`VRWristHudAnchor`) with weapon/ammo/reload readout and Menu-toggled controls quick-card.

### Editor Automation (`Assets/Scripts/Editor/`)
- `VRFpsProjectSetupTool.cs` — Configures OpenXR + Quest 3S settings and generates the playable `ShootingRangePrototype.unity` scene, URP prototype materials, and `DualModePlayerRig.prefab`.
- `ImportedWeaponsSetupTool.cs` — Imports and configures URP Lit materials, normal maps, `AnimatorController`s, `WeaponConfig`s, sampled `Idle`-pose alignment, ADS sight calibration, and `main_j` bone-tracked `MuzzlePoint`s for the animated FBX weapons, then appends the Asset Store weapons below.
- `ExtraWeaponsSetupTool.cs` — Adds the Asset Store weapon packs to the loadout. Each static model is analysed from its mesh vertices to find barrel direction (+Z), up axis (+Y), real-world scale, pistol-grip pivot, bore-line `MuzzlePoint` and ADS sight height, so packs authored in different units/axes all line up. Toggle `Enabled` per spec to add/remove weapons.
- `UrpMaterialConverterTool.cs` — Converts Built-in `Standard`/`Standard (Specular)`, HDRP `Lit` (mask map reused as URP metallic/smoothness + occlusion) and Built-in/HDRP `Autodesk Interactive` materials to URP. Reads serialized properties, so it also repairs materials whose shader is missing; fixes normal-map/linear texture importers. Safe to re-run.
- `EnemyDummySetupTool.cs` — Builds `Assets/Prefabs/Enemies/Dummy_*.prefab` from the Female Zombie and Survivalist packs (Humanoid Idle Motion / Starter Assets walk cycle, head + body hitboxes) and places them under `Enemies` in the prototype scene.

---

## 4. Imported Animated Weapons

Copied from `Downloaded assets/` into `Assets/Art/Weapons/` and configured with URP Lit materials, normal maps, and `AnimatorController`s:

| Slot | Weapon | Model & Animator | Config Asset | Role |
| :---: | :--- | :--- | :--- | :--- |
| **1** | **Mark 23** | `Assets/Art/Weapons/Mark23/Models/Mark23.fbx` | `Assets/Data/Weapons/Weapon_Mark23.asset` | Semi-auto tactical pistol (12 rds) |
| **2** | **KRISS Vector** | `Assets/Art/Weapons/KrissVector/Models/Vector.fbx` | `Assets/Data/Weapons/Weapon_KrissVector.asset` | High-RPM automatic SMG (25 rds) |
| **3** | **M4 Carbine** | `Assets/Art/Weapons/M4/Models/M4.fbx` | `Assets/Data/Weapons/Weapon_M4.asset` | Automatic rifle with normal maps (30 rds) |

Placement & rendering fixes applied:
- Enabled `SkinnedMeshRenderer.updateWhenOffscreen = true` on weapon rigs to prevent close-up viewmodel culling during animations.
- Sampled frame 0 of each weapon's `Idle` animation clip with `BakeMesh` so weapon centering, hip-fire framing, and Right-Click ADS sight alignment match the animated holding pose rather than the static bind pose.
- Parented `MuzzlePoint` to each weapon's animated `main_j` bone so muzzle flashes and VR lasers track barrel movement.
- Lowered Desktop camera `nearClipPlane` to `0.015m` to eliminate glove/sleeve clipping.

---

### Asset Store weapons (via `ExtraWeaponsSetupTool`, static models with auto-alignment)

| Slot | Weapon | Source | Role |
| :---: | :--- | :--- | :--- |
| **4** | **HK416** | `Assets/Gece Studio/Rifle HK416 - Free` | Automatic rifle (30 rds) |
| **5** | **AK-74M** | `Assets/Cold War Weapons/AK74M` | Automatic rifle (30 rds), pack's `AK74_Fire` bolt/trigger animation |
| **6** | **MP7** | `Assets/DelthorGames/MP7` | High-RPM PDW (40 rds) |
| **7** | **SIG MCX** | `Assets/DelthorGames/MP7` | Automatic rifle (30 rds) |
| **8** | **VSS Vintorez** | `Assets/Gece Studio/Rifle VSS - Free` | Semi-auto suppressed DMR (10 rds) |
| **9** | **AWM** | `Assets/VCR01/VCR_AWM` (Black URP) | Bolt-action sniper (5 rds, 120 dmg) |
| **0** | **SYNTax P40** | `Assets/Weapons_MassConfusion/SYNTax_P40` | Compact automatic carbine (32 rds) |

**Viewmodel arms & reload (2026-12-20):**
- **Reload = animation.** The setup tool sets `reloadDuration = max(design value, clip length / 1.4)` and drives the controllers' `ReloadSpeed` parameter, so ammo refills and firing/ADS unlock only when the reload animation ends (Mark 23 2.67 s, Vector 2.36 s, M4 2.60 s / empty 2.71 s, all at the 1.4x speed cap). Switching weapon mid-reload cancels it with ammo unchanged.
- **Animated guns** are framed from each pack's own authored camera (M4's embedded `FPS_Camera`); bounds ignore loose parts like the M4's spare magazine (it had turned the M4 and Vector ~30° left).
- **Static guns** get the Survivalist gloved arms + sleeves (`ViewmodelArmsBuilder.cs`) driven by a two-bone IK (`Assets/Scripts/Weapons/ViewmodelArmsIK.cs`) to per-gun `RightHandTarget` / `LeftHandTarget` / `LeftHandMagTarget` child transforms, with a procedural magazine-out/in reload (magazine mesh moves with the hand where it is a separate part: HK416, AK-74M, VSS, AWM, P40). Arms hide in VR like the embedded ones.
- Materials from the inactive pipeline on a gun are replaced by its main material (fixed the magenta AWM part).

Disabled by default (flip `Enabled` in `ExtraWeaponsSetupTool.GetSpecs()`): VZ 54 sniper, ChamferZone AKM, 4K Rifle 1, 4K Pistol 2. Every enabled slot stays loaded in memory, so keep the Quest budget in mind.

---

## 5. Render Pipelines: HDRP (PC, current) and URP (Quest / VR)

**Current configuration (since 2026-12-20): HDRP, Windows build target, PC / desktop testing.** Quest 3S cannot run HDRP, so VR-on-headset testing uses the URP configuration and must follow `Docs/Quest_URP_Rules.md`.

| | PC / desktop (now) | Quest / VR |
| :--- | :--- | :--- |
| Pipeline asset | `Assets/Shaders/HDRenderPipelineAsset-BotD.asset` (from Book of the Dead) | `Assets/Settings/PC_RPAsset` / `Mobile_RPAsset` |
| Build target | Windows (StandaloneWindows64) | Android |
| Scene volume | `Global Volume (HDRP)` → `Assets/Settings/HDRP/ShootingRange_HDRP_Profile.asset` (physically based sky, auto exposure, ACES) | `Global Volume` → `SampleSceneProfile` |
| Lights | Sun 100 000 lux, muzzle flash 6 000 lm | Sun 1.85, muzzle flash 3.2 |

Switching configuration: set the pipeline asset (Graphics + Quality settings) and build target, then run **Tools → VR FPS Setup → 5. Convert Materials to Active Pipeline**. It converts every material in the direction of the active pipeline (URP Lit ↔ HDRP Lit with packed mask maps, Unlit, Autodesk Interactive) and re-applies the light values and volumes in the prototype scene and player rig. Code that creates materials uses `VRFps.Core.RenderPipelineShaders` / `PipelineMaterialUtility` / `PipelineLighting`, which pick the active pipeline and never reference HDRP types (the project still compiles if HDRP is removed).

**Book of the Dead import (2026-12-20):** its "Import Settings Overrides" step replaced 13 ProjectSettings files. Restored afterwards: Active Input Handling = **Both** (Book of the Dead scripts use the old Input Manager), OpenXR config links, build scene list (`ShootingRangePrototype` first), application id `com.DefaultCompany.ARshootingmultyplayer`. Tags/layers, physics, quality levels and editor settings are now Book of the Dead's. The overwritten state is kept in `_RemovedAssets_Backup/ProjectSettings_after_BotD_import/`. When importing further Asset Store packages, click **None** on that overrides page.

---

## 5b. Earlier pipeline cleanup & asset packs (URP)

- Removed `com.unity.render-pipelines.high-definition` (pulled in by HDRP asset imports) plus the unused `com.unity.ads`, `com.unity.purchasing` and `com.unity.analytics` packages. URP (`Assets/Settings/PC_RPAsset` / `Mobile_RPAsset`) is the only pipeline.
- Moved HDRP/ads leftovers to `_RemovedAssets_Backup/` at the project root (git-ignored, outside `Assets/`): `HDRPDefaultResources`, `Survivalist/Settings/HDRPDefaultResources`, `Survivalist/Prefab/HDRP.prefab`, `MobileDependencyResolver`, the Ads-generated Android gradle templates (`Plugins/Android`), `Resources/BillingMode.json`, the original `manifest.json`/`packages-lock.json`, and `Survivalist/StarterAssets/Editor` (it referenced the Cinemachine 2 namespace and broke all editor-script compilation).
- Converted 115 third-party materials to URP (Standard → URP Lit, HDRP Lit → URP Lit, Autodesk Interactive → URP Autodesk Interactive) and cleared unused white emission on Autodesk materials. No Standard/HDRP/missing-shader materials remain.

---

## 6. Enemy Dummies

| Dummy | Prefab | Placement in `Enemies` | Health |
| :--- | :--- | :--- | :---: |
| Female Zombie | `Assets/Prefabs/Enemies/Dummy_FemaleZombie.prefab` | `Zombie_Patrol_20m` (patrols ±3 m), `Zombie_Static_29m` | 140 |
| Survivalist soldier | `Assets/Prefabs/Enemies/Dummy_Survivalist.prefab` | `Soldier_Static_24m`, `Soldier_Patrol_35m` (patrols ±4 m) | 100 |
| Survivalist soldier (alt outfit) | `Assets/Prefabs/Enemies/Dummy_SurvivalistB.prefab` | `Soldier_Static_21m` | 100 |

Headshots (`Hitbox_Head` + `CriticalHitZone`) deal 2x damage. Dummies fall away from the shot, respawn after 4 s, and score +10 per hit, +15 per headshot, +50 per kill.

---

## 7. Scene & Prefab Assets Built

- **Forest Outpost map (2026-12-20):** `Assets/Scenes/ForestOutpost.unity` (last Build Settings entry), rebuilt deterministically by `ForestOutpostMapBuilder.cs`.
  - 120 × 120 m terrain (`Assets/Scenes/ForestOutpost/ForestOutpost_TerrainData.asset`) with Book of the Dead ground layers, edge berms, a raised central plateau and three dirt lanes.
  - `Outpost/`: bunker, 4.5 m watchtower (stairs + ramp collider), perimeter walls with 4 m gates, sandbag arcs, crates. The builder's box primitives are the **gameplay colliders** (renderers off); each root has a `Visual` child with the Blender mesh, authored in that root's local space (`ForestOutpostArt.cs`). Crates swap their cube mesh for `SM_Crate`.
  - Outpost art: `Assets/Art/ForestOutpost/Models/SM_*.fbx` (bunker 5.2k tris, watchtower 5.0k, walls 1.2k each, sandbag line 21.6k, crate 0.7k), CC0 Poly Haven textures in `Assets/Art/ForestOutpost/Textures/` (concrete_wall_008, weathered_planks, hessian_230, corrugated_iron_02; HDRP mask maps packed from the ARM maps), materials `Assets/Materials/ForestOutpost/Mat_OP_*.mat`. Source: `ArtSource/build_outpost_meshes.py` (run in Blender; re-exports all FBX) and `ArtSource/ForestOutpost_Structures.blend`. Axis mapping verified: Unity (x, y, z) = Blender (−x, −z, y) with the script's FBX settings.
  - 20 Sector Warzone concrete barriers along the lanes and spawns; BotD trees, cliffs, rocks, logs and ground cover (`Pine_002_M` is excluded: its LOD1/LOD2 have no material).
  - `SpawnPoints/Team_A_1..4` (z = −42) and `Team_B_1..4` (z = +42), 84 m apart; `DualModePlayerRig` instance at Team_A_1; 5 dummies under `Enemies/`; invisible boundary walls at ±59 m.
- **Prototype Scene:** `Assets/Scenes/ShootingRangePrototype.unity` (set as scene index `0` in Build Settings)
  - 32m × 54m greybox shooting range with 10m / 20m / 30m distance strips.
  - Static and moving reactive targets (`Target_10m_*`, `Target_18m_Moving`, `Target_26m_*`, `Target_32m_Long`) + world-space `Scoreboard`.
  - Cover barriers (`CoverBarriers`), jump steps and low crouch tunnel (`MovementTestCourse`), and shootable physics crates (`PhysicsCrates`).
  - Character enemy dummies under `Enemies` (see section 6).
- **Player Prefab:** `Assets/Prefabs/DualModePlayerRig.prefab`
- **Prototype Materials:** `Assets/Materials/Prototype/`

---

## 8. Unity Editor Menu Reference

Available under **`Tools -> VR FPS Setup`**:
1. `1. One-Click Full Setup (XR + Prototype Scene)` — Runs OpenXR configuration + builds the full prototype scene with imported weapons.
2. `2. Configure OpenXR & Meta Quest 3S Settings` — Applies PCVR + Android Quest 3S OpenXR settings only.
3. `3. Build Shooting Range Prototype Scene` — Rebuilds `ShootingRangePrototype.unity` and `DualModePlayerRig.prefab`.
4. `4. Apply Imported Weapons (Full Loadout)` — Rebuilds all 10 weapon slots (animated Mark 23 / Vector / M4 + Asset Store weapons) on the rig and updates the scene + prefab.
   - `4b. Rebuild Weapons on Player Prefab (no scene change)` — Same weapon rebuild, applied to `DualModePlayerRig.prefab` only.
5. `5. Convert Materials to Active Pipeline (URP or HDRP)` — Converts all materials under `Assets/` to the active pipeline and re-applies scene lighting/volumes (run after importing new packs or switching pipeline).
6. `6. Build Enemy Dummies (Zombie, Soldier)` — Rebuilds the dummy prefabs and re-places them in the prototype scene.
7. `7. Build Forest Outpost Map` — Recreates `ForestOutpost.unity` from a fixed seed (terrain, forest, outpost + its Blender art, barriers, spawns, dummies, lighting).
   - `7b. Apply Outpost Art (open scene)` — Re-dresses the open scene's `Outpost/` with the current FBX meshes and materials (run after re-exporting from Blender).

---

## 9. Next Steps (Planned / Optional)

- **Scope view for AWM / VSS:** ADS currently places the eye just above the optic (the scope lenses are opaque). Add a scope overlay or render-texture lens + FOV zoom for `Sniper`/`Dmr` weapons.
- **Viewmodel polish:** the Survivalist shirt sleeve is bulky at ADS on the static rifles, the P40 left hand cups the slide, and the AWM magazine swap happens mostly below the frame. Tune per gun via its `RightHandTarget` / `LeftHandTarget` / `LeftHandMagTarget` transforms.
- **Outpost art polish:** bunker interior is bare; the sandbag lines are the heaviest mesh (21.6k tris each, consider an LOD for Quest); no lightmaps/probes are baked for the new meshes yet.
- **Quest texture budget:** many imported packs use 4K textures. Add Android max-size overrides (1024–2048) before on-device testing.
- **Unused imports:** `A3500X` (converted to URP, not in the loadout), `PolyOne` (individual bone props, not a full skeleton), `Low Poly Weapon Series`, `MAYHEM`, `MapGenerator`.
- **Fine-tune weapon feel:** Adjust `Desktop Hip Position`, `Desktop Ads Position`, `VR Grip Position/Rotation Offset`, fire rates, or audio clips directly on the `WeaponConfig` assets in `Assets/Data/Weapons/`.
- **Environment & Audio polish:** Import the downloaded Concrete Barriers Pack and replace greybox barriers in `Environment/CoverBarriers`; assign gunshot/reload audio clips on `WeaponConfig` (FPS Menu Music / Radio Soldier packs are still to download).
- **Quest 3S on-device verification:** Test via Quest Link / Air Link and build an Android APK (`File -> Build Profiles -> Android -> Build And Run`) to verify stereo framerate and grip angles in-headset.
- **Multiplayer integration:** Install **Netcode for GameObjects** (`com.unity.netcode.gameobjects`) and wrap `PlayerInputFrame`, weapon fire events, `IDamageable` hits, and player spawn/sync.
