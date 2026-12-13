# prop-forge

Standalone 3D facility prop authoring, Cycles PBR baking (AO, sand-cast micro-bump, vertical rust streaks), studio preview rendering, and Unity-ready FBX export pipeline.

## Installation

Editable install (exposes `prop-forge` CLI):

```bash
pip install -e tools/prop_forge
```

Or run with zero installation:

```bash
PYTHONPATH=tools/prop_forge python3 -m prop_forge --help
```

## Requirements

- Python `>=3.9` with `pillow` and `numpy`
- Blender `5.2+` (auto-detected via `--blender`, `BLENDER_BIN`, `PATH`, or `/Applications/Blender.app/Contents/MacOS/Blender` on macOS)

## Quick Commands

List registered prop builders:

```bash
PYTHONPATH=tools/prop_forge python3 -m prop_forge list
```

Build, bake PBR maps, render studio previews, and export `.fbx` models:

```bash
PYTHONPATH=tools/prop_forge python3 -m prop_forge build \
  --props wall_breaker seismograph explosion_lamp \
  --out-models Assets/Resources/Terrain/Models \
  --out-textures Assets/Resources/Terrain/Textures/Props \
  --out-previews /tmp/prop_previews \
  --bake-res 1024 \
  --render-res 768 \
  --samples 64
```

Generate only procedural base PBR texture sets (`Prop_CastIron`, `Prop_OliveSteel`, `Prop_CastAluminum`, `Prop_RibbedGlass`):

```bash
PYTHONPATH=tools/prop_forge python3 -m prop_forge pbr \
  --out-textures Assets/Resources/Terrain/Textures/Props
```

Generate only stencil decal textures (`Prop_SeismicHeader_Albedo.png`, `Prop_LampTag_Albedo.png`):

```bash
PYTHONPATH=tools/prop_forge python3 -m prop_forge decals \
  --out-textures Assets/Resources/Terrain/Textures/Props
```

Generate a 3D mesh from a reference image using a remote Hunyuan3D-2.1 Colab API (`--api-url` or `HUNYUAN3D_URL`), floor-align, scale, decimate, extract PBR maps, render preview, and export `.fbx`:

```bash
PYTHONPATH=tools/prop_forge python3 -m prop_forge hunyuan \
  --api-url https://<your-tunnel>.trycloudflare.com/generate \
  --image /path/to/ref.png \
  --name OldRadiator \
  --height 0.85 \
  --max-tris 10000 \
  --out-models Assets/Resources/Terrain/Models \
  --out-textures Assets/Resources/Terrain/Textures/Props \
  --out-previews /tmp/prop_previews
```

Or upload an image to the Google Drive `Hunyuan3D_Queue/inbox`, automatically poll `outbox` until `.glb` is ready, and export `.fbx`:

```bash
PYTHONPATH=tools/prop_forge python3 -m prop_forge drive-generate \
  --image /path/to/ref.png \
  --name RustedToolbox \
  --height 0.28 \
  --max-tris 8000 \
  --out-models Assets/Resources/Terrain/Models \
  --out-textures Assets/Resources/Terrain/Textures/Props \
  --out-previews /tmp/prop_previews
```

Or import a local `.glb`/`.obj` (for example, synced from Google Drive `Hunyuan3D_Queue/outbox`):

```bash
PYTHONPATH=tools/prop_forge python3 -m prop_forge import-glb \
  --mesh /tmp/WallBreakerHunyuan.glb \
  --name WallBreakerHunyuan \
  --height 0.55 \
  --max-tris 10000 \
  --out-models Assets/Resources/Terrain/Models \
  --out-textures Assets/Resources/Terrain/Textures/Props \
  --out-previews /tmp/prop_previews
```

## Architecture

- `prop_forge/` (Host Python): CLI (`cli.py`), PIL/NumPy decal & PBR synthesis (`decals.py`, `pbr_maps.py`), and Blender subprocess launcher (`blender_runner.py`).
- `prop_forge/blender_core/` (Blender Bundled Python, zero `PIL` dependency): `bmesh`/curve geometry helpers (`geometry.py`), Cycles weathered shader & multi-pass PBR baker (`shader_bake.py`), studio renderer & FBX exporter (`render_export.py`), and individual prop builders under `props/`.

## Adding a New Prop

1. Create `prop_forge/blender_core/props/<my_prop>.py` exposing `build(ctx: dict) -> None`.
2. Register `"<my_prop>": (my_prop.build, "Prop_<MyPropBody>")` in `prop_forge/blender_core/props/__init__.py`.
3. Add `"<my_prop>": "Prop_<MyPropBody>"` to `PROP_BAKE_PREFIXES` in `prop_forge/blender_runner.py` (or share a registry constant).
4. Run `prop-forge build --props <my_prop> ...` and visually inspect the rendered preview before committing.
