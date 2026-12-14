---
name: environment-craft-guardrails
description: Environment art, lighting, post-processing, room archetype composition, prop grounding, and live GPU screenshot verification guardrails for hide-n-seek. Load whenever modifying rooms, lighting, fog, CRT/post-processing, materials, prop placement, or player interaction UX.
---

# Environment Craft & Horror Atmosphere Guardrails (`hide-n-seek`)

This skill locks in the rendering pipeline, value hierarchy, spatial storytelling, prop orientation, and visual verification rules established for `hide-n-seek` (Unity `6000.3.10f1`, Built-in Render Pipeline).

## 1. Non-Negotiable Render Pipeline & Post-Processing Baseline
Never regress these project-level settings:
- **Color Space**: `Linear` (`ProjectSettings/ProjectSettings.asset` → `m_ActiveColorSpace: 1`). Never revert to Gamma (`0`).
- **Rendering Path**: `Deferred` (`ProjectSettings/GraphicsSettings.asset` → `m_DefaultRenderingPath: 3`, `m_LightsUseLinearIntensity: 1`) so multi-room lighting never hits Forward's 4-pixel-light cap or pops.
- **Camera**: Player main camera uses `fieldOfView = 72f` and `allowHDR = true`.
- **Tonemapping & Black Floor** (`Assets/Art/Shaders/RetroIndustrialPostProcess.shader`):
  - Keep **ACES Filmic Tonemapping** enabled.
  - **Never** add back a hard black-floor lift (e.g. `max(col, 0.014)`), which washes out dark horror corners into muddy grey-blue.
- **Balanced CRT Signature Sweet Spot** (`Assets/Scripts/Runtime/RetroIndustrialCameraEffect.cs`):
  - Preserve the vintage surveillance CRT identity without smearing 2K PBR details or blowing out in Linear space:
    - `Curvature ≈ 0.055`, `CornerRoundness ≈ 26`, `GlassThickness ≈ 0.016`, `GlassReflection ≈ 0.014`
    - `ScanlineCount ≈ 420`, `ScanlineDarkness ≈ 0.24`, `PhosphorMask ≈ 0.18`, `ChromaSmear ≈ 0.0012`
    - `TapeRollNoise <= 0.004` (higher values blow out into a harsh white horizontal bar in Linear space).

## 2. Value Hierarchy & Lighting Discipline
- **Floor is the darkest value anchor**: 3D hex floor tiles (`FloorHazardTileModel` / `FloorSafeTileModel`) must stay darkened (`~0.24–0.30` tint, `_EMISSION` disabled, `_Glossiness <= 0.36`) so bright white caps or yellow stripes never outshine doorways, props, or enemy silhouettes.
- **Ceiling & Vault Height**: Standard room ceiling sits at `CeilingHeight = 5.4f` while keeping doorways, `BunkerDoorFrame`, `RoomEdgePanels`, and `InteriorStructures` at `WallHeight = 4.0f`. `RoomArchitecturalTrim` closes `4.0–5.4 m` with an upper vault band on `GrayboxLayers.Ceiling` (auto-hidden from map/god cameras).
- **Short-Range Room Lights + ReflectionProbe**:
  - Keep `Directional Light` near-zero (`0.03`) when `LightingZonesEnabled` is active.
  - Keep shadowless `RoomLight` range compact (`~7.2–8.2 m`) so light does not flatten adjacent rooms through walls; drive focal contrast with `RoomShadowSpot` and archetype color temperatures (`D-6` warm candlelight, `D-7` sickly green fluorescent).
  - Mount physical `ExplosionProofLampFixture` flush with `CeilingHeight - 0.14f` on `GrayboxLayers.Ceiling` (never hardcode `y = 3.95f`).
  - Maintain a maze-wide cold industrial `ReflectionProbe` so metallic columns, door frames, and iron props catch specular edge highlights instead of turning `#050505` pitch black.

## 3. Spatial Composition, Prop Grounding & Collision Hygiene
- **Three-Layer Depth Composition**: Every themed room archetype must break straight sightlines using **Foreground** (doorway / hanging censer / cables) → **Midground** (grouped functional furniture like pews, staggered hospital beds, pleated curtains) → **Focal Point** (lit altar, medical cart, seismograph). Avoid dumping random crates in corners around an empty floor.
- **Neutral Parent Rule (Prevent Lying-Down Props)**:
  - Blender-exported FBX prefabs with `bakeAxisConversion: 0` rely on root `localRotation = (-90°, 0, 0)` to stand upright.
  - **Never** overwrite an instantiated prefab's `localRotation` directly! Always create a neutral parent `GameObject` to hold `localPosition`, `Euler(0, yawDeg, 0)`, and upright `BoxCollider`, then instantiate the prefab as a child keeping `prefab.transform.localRotation`.
- **Hero Room Isolation**: Exclude hero narrative rooms (`SubterraneanChapel`, `QuarantineWard`) from `PlanCoolingTowers()` and generic `CreateProps()` random clutter so industrial towers/crates never clip through altars or hospital beds.
- **No Flat Graybox Primitives**: Never leave untextured flat-colored cubes for doors, curtains, or prominent setpieces. Reuse `TerrainArtCatalog` PBR materials (e.g. `CorrugatedShutter` for door leaves) or procedural pleated/weathered textures.
- **Zero-Collider Visual Trim**: All `RoomArchitecturalTrim` parts must have **0 colliders**, stay clear of all 6 doorway/plug/breached openings, and live under `room.transform` for `B-029` room movement/rotation.

## 4. Wall Stencils & Player Interaction UX
- **Never use `TextMesh` (`GUI/Text Shader`) in 3D space**: Its `ZTest Always` bleeds through every wall in the maze. Use depth-tested `Standard` Cutout quads flush (`+8 mm`) on fixed wall panels (`RoomArchetypeTag.cs`).
- **Every Interactive Mechanic Needs Contextual HUD Prompts**: Any climbable, crawlable, or toggleable object (e.g., `LadderVolume`, `VentDuctVolume`) must surface clear keybind prompts in `GrayboxHUD.cs` and handle inputs outside movement-skipping guards (`PlayerController.cs`).

## 5. Mandatory Visual Verification Workflow
Before claiming any environment, lighting, shader, or prop change is complete:
1. Run EditMode regression tests (`FloorArchetypePlannerTests|RoomArchitecturalTrimTests`, or full suite on major changes).
2. Run the live Unity GPU screenshot capture (do **not** pass `-nographics` when rendering Metal/GPU frames, and never use `WaitForEndOfFrame()` in batchmode):
   ```bash
   /Applications/Unity/Hub/Editor/6000.3.10f1/Unity.app/Contents/MacOS/Unity -batchmode \
     -projectPath "/Users/appgongyong/hide-n-seek" \
     -runTests -testPlatform PlayMode -testFilter "VisualAuditCaptureTests" \
     -testResults /tmp/visual_capture_results.xml -logFile /tmp/visual_capture.log
   ```
3. Visually inspect the rendered PNGs with `read_file` to confirm: no lying-down props, no floating/wall-bleeding text, no blown-out CRT scan bars, grounded floor values, and readable silhouettes.
4. Rebuild `Builds/macOS/Hide-n-Seek.app` via `HideNSeek.EditorTools.GrayboxMacBuilder.Build` before handing off to the user for playtesting.
