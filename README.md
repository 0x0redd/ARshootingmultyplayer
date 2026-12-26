# AR Shooting Multiplayer (`ARshootingmultyplayer`)

A dual-mode **VR & PC Desktop First-Person Shooter** prototype built in **Unity 6** (`6000.0.66f2`), designed around a multiplayer-ready input and combat architecture targeting **PC Desktop**, **PCVR (Meta Quest 3S via Link / Air Link)**, and **Standalone Meta Quest 3S (Android ARM64 / IL2CPP)**.

---

## Key Features

- **Dual-Mode Player Rig (`Auto` / `ForceDesktop` / `ForceVR`)**: Automatically detects an active OpenXR display and switches between Desktop FPS camera/controls and Meta Quest 3S tracked VR hands, weapon anchors, and wrist-mounted diegetic HUD.
- **10-Slot Weapon Loadout**:
  - **Animated viewmodel weapons**: Mark 23, KRISS Vector, M4 Carbine (sampled idle framing, bone-tracked muzzle points, animation-synced reloads).
  - **Auto-aligned Asset Store weapons with IK arms**: HK416, AK-74M, MP7, SIG MCX, VSS Vintorez, AWM, SYNTax P40.
  - Hitscan firing, tracers, impact sparks, toggleable laser sight, procedural recoil/walk bob, and synthesized fallback audio.
- **Playable Maps**:
  - **Shooting Range Prototype** (`Assets/Scenes/ShootingRangePrototype.unity`): 32m × 54m range with static/moving reactive targets, world-space scoreboard, cover barriers, movement test course, physics crates, and patrolling/static enemy dummies.
  - **Forest Outpost** (`Assets/Scenes/ForestOutpost.unity`): 120m × 120m deterministically generated forest terrain with a bunker, watchtower, perimeter walls, sandbags, team spawn points (`Team_A` / `Team_B`), and enemy dummies.
- **Multiplayer-Ready Core**: Gameplay consumes a serializable per-frame `PlayerInputFrame` struct and resolves combat through `IDamageable` / `HitInfo` with headshot `CriticalHitZone` multipliers, ready for future **Netcode for GameObjects** integration.
- **One-Click Editor Tooling**: Menu commands under **`Tools -> VR FPS Setup`** automate OpenXR configuration, scene building, weapon/dummy setup, and URP ↔ HDRP material conversion.

---

## Requirements

- **Unity**: `6000.0.66f2`
- **Git LFS**: Required for large binary assets (models, textures, audio) tracked via `.gitattributes`.
- **Optional (VR)**: Meta Quest 3S (PCVR via Quest Link / Air Link, or Android Build Support with ARM64 / IL2CPP for standalone builds).
- **Optional (Art)**: Blender (only needed if regenerating outpost meshes from `ArtSource/build_outpost_meshes.py`).

---

## Getting Started

1. **Clone with Git LFS**:
   ```bash
   git lfs install
   git clone <repository-url>
   ```
2. **Open in Unity**: Open the project folder in Unity Hub using editor version **`6000.0.66f2`**.
3. **Open a Scene**:
   - `Assets/Scenes/ShootingRangePrototype.unity` (default build scene `0`)
   - `Assets/Scenes/ForestOutpost.unity`
4. **Press Play**:
   - Without an XR headset active, the rig launches in **Desktop** mode automatically.
   - With a Quest 3S connected over Link / Air Link, it switches to **VR** mode automatically.
   - You can override the mode on `DualModePlayerRig` in the Inspector (`Auto`, `ForceDesktop`, `ForceVR`).

---

## Controls

| Action | PC Desktop | Meta Quest 3S (Touch Plus) |
| :--- | :--- | :--- |
| **Move** | `W / A / S / D` or Arrow Keys | Left Thumbstick |
| **Look / Turn** | Mouse | Head Tracking + Right Thumbstick (Snap / Smooth) |
| **Shoot** | Left Click | Right Trigger |
| **Aim / ADS** | Right Click | Physical Sights + Laser |
| **Reload** | `R` | Right `B` |
| **Jump** | `Space` | Right `A` |
| **Crouch** | `Left Ctrl` or `C` (hold) | Right Thumbstick Click (toggle) or physical crouch |
| **Sprint** | `Left Shift` | Left Thumbstick Click or Left Grip |
| **Switch Weapon** | `1`–`9`, `0` (slot 10), `Q`, Mouse Scroll | Left `X` (Next) / Left `Y` (Previous) |
| **Toggle Laser** | `L` | Left Trigger |
| **Menu / Controls** | `Tab` or `Esc` | Left Menu Button (wrist controls card) |

---

## Render Pipelines (HDRP vs. Quest URP)

- **PC / Desktop (Current Default)**: Uses **HDRP** (`Assets/Shaders/HDRenderPipelineAsset-BotD.asset`) targeting `StandaloneWindows64`.
- **Meta Quest 3S Standalone (VR)**: Quest requires **URP** (`Assets/Settings/PC_RPAsset` / `Mobile_RPAsset`) targeting `Android` with Vulkan and Single Pass Instanced rendering.

To switch pipelines, update the active render pipeline asset (Graphics & Quality Settings) and build target, then run:
**`Tools -> VR FPS Setup -> 5. Convert Materials to Active Pipeline (URP or HDRP)`**

See [Docs/Quest_URP_Rules.md](Docs/Quest_URP_Rules.md) for Quest performance and rendering constraints.

---

## Unity Editor Setup Menu (`Tools -> VR FPS Setup`)

| Menu Item | Description |
| :--- | :--- |
| `1. One-Click Full Setup (XR + Prototype Scene)` | Configures OpenXR/Quest 3S and builds the prototype scene with all weapons. |
| `2. Configure OpenXR & Meta Quest 3S Settings` | Applies PCVR and Android OpenXR loader & controller profiles. |
| `3. Build Shooting Range Prototype Scene` | Rebuilds `ShootingRangePrototype.unity` and `DualModePlayerRig.prefab`. |
| `4. Apply Imported Weapons (Full Loadout)` | Rebuilds all 10 weapon slots on the scene rig and prefab (`4b` updates prefab only). |
| `5. Convert Materials to Active Pipeline` | Converts materials between URP and HDRP and updates scene lighting/volumes. |
| `6. Build Enemy Dummies (Zombie, Soldier)` | Rebuilds dummy prefabs and places them in the prototype scene. |
| `7. Build Forest Outpost Map` | Deterministically rebuilds `ForestOutpost.unity` (`7b` re-applies outpost art only). |

---

## Project Structure

```text
ARshootingmultyplayer/
├── ArtSource/                 # Blender source files & mesh export script for Forest Outpost
├── Assets/
│   ├── Art/                   # Imported weapon & outpost models/textures
│   ├── Data/Weapons/          # WeaponConfig ScriptableObjects
│   ├── Materials/             # Prototype & Forest Outpost materials
│   ├── Prefabs/               # DualModePlayerRig & enemy dummy prefabs
│   ├── Scenes/                # ShootingRangePrototype.unity, ForestOutpost.unity
│   ├── Scripts/
│   │   ├── Combat/            # ReactiveTarget, HumanoidTargetDummy, Scoreboard
│   │   ├── Core/              # GameControlMode, IDamageable, CriticalHitZone, pipeline helpers
│   │   ├── Editor/            # Automated setup, weapon/map builders, material converters
│   │   ├── Player/            # DualModePlayerRig, FPSPlayerMotor, PlayerInputRouter
│   │   ├── UI/                # PlayerHudController (Desktop + VR wrist HUD)
│   │   └── Weapons/           # WeaponConfig, WeaponController, WeaponLoadout, IK & audio
│   ├── Settings/              # URP & HDRP pipeline assets and volume profiles
│   └── XR/ & XRI/             # OpenXR & XR Interaction Toolkit configuration
├── Docs/
│   └── Quest_URP_Rules.md     # Standalone Meta Quest URP visual/performance rules
├── Packages/                  # Unity Package Manager manifest & lockfile
├── ProjectSettings/           # Unity project, input, quality, and XR settings
└── DEVELOPMENT_SUMMARY.md     # Detailed architecture & changelog notes
```

---

## Additional Documentation

- [DEVELOPMENT_SUMMARY.md](DEVELOPMENT_SUMMARY.md) — Detailed architecture notes, weapon setup details, render pipeline notes, and planned next steps.
- [Docs/Quest_URP_Rules.md](Docs/Quest_URP_Rules.md) — Rendering, lighting, and performance rules for standalone Meta Quest (URP / Vulkan).
