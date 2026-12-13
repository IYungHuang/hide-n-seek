---
name: prop-forge-pipeline
description: Standalone Blender 3D prop authoring, Cycles AO/wear PBR texture baking, studio preview rendering, and Unity FBX export pipeline (tools/prop_forge). Use when creating, updating, or re-baking 3D facility props or textures.
---

# Prop Forge Pipeline

Use the standalone `tools/prop_forge/` package to author, bake Cycles PBR maps (AO + sand-cast micro-bump + vertical rust streaks), render studio previews, and export Unity-ready `.fbx` models for 3D facility props.

## Quick Commands

Run from `/Users/appgongyong/hide-n-seek` with zero installation (`PYTHONPATH=tools/prop_forge`) or after `pip install -e tools/prop_forge`:

- **List registered props**:
  ```bash
  PYTHONPATH=tools/prop_forge python3 -m prop_forge list
  ```
- **Build, bake PBR maps, render previews, and export FBXs** (output previews to a temp/scratch folder, never inside `Assets/`):
  ```bash
  PYTHONPATH=tools/prop_forge python3 -m prop_forge build \
    --props wall_breaker seismograph explosion_lamp \
    --out-models Assets/Resources/Terrain/Models \
    --out-textures Assets/Resources/Terrain/Textures/Props \
    --out-previews /tmp/prop_forge_previews \
    --bake-res 1024 \
    --render-res 768 \
    --samples 64
  ```
- **Generate procedural base PBR sets only** (`Prop_CastIron`, `Prop_OliveSteel`, `Prop_CastAluminum`, `Prop_RibbedGlass`):
  ```bash
  PYTHONPATH=tools/prop_forge python3 -m prop_forge pbr \
    --out-textures Assets/Resources/Terrain/Textures/Props
  ```
- **Generate stencil nameplate decals only**:
  ```bash
  PYTHONPATH=tools/prop_forge python3 -m prop_forge decals \
    --out-textures Assets/Resources/Terrain/Textures/Props
  ```
- **Build a 2048×2048 orthographic PBR atlas from Front/Side/Back views** (matching `BunkerDoor` & `Wall_IronArmor` style):
  ```bash
  PYTHONPATH=tools/prop_forge python3 -m prop_forge atlas \
    --front /path/to/front.png \
    --side /path/to/side.png \
    --name Prop_SteelCabinetAtlas \
    --out-textures Assets/Resources/Terrain/Textures/Props
  ```
- **Upload to Drive `Hunyuan3D_Queue/inbox`, auto-poll `outbox` for `.glb`, normalize, and export `.fbx`**:
  ```bash
  PYTHONPATH=tools/prop_forge python3 -m prop_forge drive-generate \
    --image /path/to/ref.png \
    --name RustedToolbox \
    --height 0.28 \
    --max-tris 8000 \
    --out-models Assets/Resources/Terrain/Models \
    --out-textures Assets/Resources/Terrain/Textures/Props \
    --out-previews /tmp/prop_forge_previews
  ```
- **Import a local `.glb`/`.obj` (e.g. synced from Google Drive `Hunyuan3D_Queue/outbox`)**:
  ```bash
  PYTHONPATH=tools/prop_forge python3 -m prop_forge import-glb \
    --mesh /tmp/WallBreakerHunyuan.glb \
    --name WallBreakerHunyuan \
    --height 0.55 \
    --max-tris 10000 \
    --out-models Assets/Resources/Terrain/Models \
    --out-textures Assets/Resources/Terrain/Textures/Props \
    --out-previews /tmp/prop_forge_previews
  ```
- **Generate a 3D prop via remote Hunyuan3D-2.1 Colab API** (uploads image, floor-aligns, scales, decimates, extracts PBR maps, renders preview, exports `.fbx`):
  ```bash
  PYTHONPATH=tools/prop_forge python3 -m prop_forge hunyuan \
    --api-url https://<tunnel>.trycloudflare.com/generate \
    --image /path/to/ref.png \
    --name OldRadiator \
    --height 0.85 \
    --max-tris 10000 \
    --out-models Assets/Resources/Terrain/Models \
    --out-textures Assets/Resources/Terrain/Textures/Props \
    --out-previews /tmp/prop_forge_previews
  ```

## Architecture

- **Host Python (`prop_forge/`)**: `cli.py` (argparse CLI), `decals.py` (PIL/NumPy stencil decals + RGBA `Metallic.png` channel packer), `pbr_maps.py` (procedural FBM/normal PBR maps), and `blender_runner.py` (discovers Blender and invokes `blender_core/entry.py` via `--config <json>`).
- **Blender Core (`prop_forge/blender_core/`)**: Runs inside Blender's bundled Python (must NOT import `PIL`).
  - `geometry.py`: `create_box`, `create_cyl`, `create_lathe`, `create_tube_along_points`, `apply_smooth`, `project_front_uv`, `project_drum_uv`.
  - `shader_bake.py`: `make_weathered_shader` and `bake_body_pbr` (disconnects `Metallic` during `DIFFUSE COLOR` bake so metallic parts keep true Albedo, then bakes `NORMAL`, `ROUGHNESS`, and `EMIT` Metallic).
  - `props/`: Individual prop builders (`wall_breaker.py`, `seismograph.py`, `explosion_lamp.py`) registered in `PROP_REGISTRY`.

## Adding a New Prop

1. Create `tools/prop_forge/prop_forge/blender_core/props/<new_prop>.py` with `def build(ctx): ...`.
2. Preserve any runtime pivot/part names expected by Unity C# scripts (e.g. `LeverPivot`, `LedLens`, `PaperDrum`, `StylusPivot`, `AlertLamp`, `BulbGlass`, `InnerFilament`).
3. Register `<new_prop>` in both `tools/prop_forge/prop_forge/blender_core/props/__init__.py` (`PROP_REGISTRY`) and `tools/prop_forge/prop_forge/blender_runner.py` (`PROP_BAKE_PREFIXES`).
4. Map the new material names in `Assets/Scripts/Runtime/TerrainArtCatalog.cs` (`ResolvePropMaterial`).

## Visual Verification Checklist

Before committing any rebuilt `.fbx` or baked `.png` textures:
1. Inspect the rendered `preview_*.png` images via `read_file`.
2. Verify UV orientation on decals/dials (no mirrored or upside-down text).
3. Verify smooth shading (no polygonal faceting on lathe domes, brass caps, or glass) and natural crevice AO without pitch-black rings.
4. Confirm `Assets/Scenes/Graybox.unity` is untouched and all `.png`/`.fbx` outputs are tracked by Git LFS.
