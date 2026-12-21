---
name: hunyuan3d-bust-splice-pipeline
description: End-to-end production pipeline for preparing 4-view turnarounds for Colab Hunyuan3D-2mv, executing Shoulder-Line Bust Split (及肩頭身分離) for museum-grade close-up faces, welding/smoothing and baking High-to-Low 2K Normal Maps in Blender, and splicing high-detail heads onto full bodies without mesh holes or UV loss. Use when generating new characters, hero statues, or detailed 3D props via Colab Hunyuan3D-2mv / Google Drive queue.
---

# Hunyuan3D Multi-View & Bust-Split Pipeline (及肩頭身分離管線)

Battle-tested workflow established during `hide-n-seek` character onboarding and `PoseidonStatue` v1–v3 + `PoseidonHead_v1` production runs.

---

## 1. Multi-View Prep Rules (`inbox_mv`)

Before uploading any 4-view folder (`front.png`, `left.png`, `back.png`, `right.png`) to Google Drive `Hunyuan3D_Queue/inbox_mv/`:

1. **Format & Background**: `1024×1024` PNG, solid uniform off-white background (`#EDEDED`), zero text labels or watermarks.
2. **True Orthogonal Angles**: `left.png` and `right.png` must be true side profiles (never feed a 3/4 angle as a side view — Hunyuan3D will blur/twist the nose and face).
3. **Pixel-Level Alignment**: Align subject top (crown / weapon tip) and bottom baseline identically across all 4 views.
4. **Strip Non-Organic Pedestals & Modular Accessories**:
   - Remove tall rectangular pedestals/bases from all 4 views before Colab (re-attach crisp beveled geometry in Blender afterward) — frees ~25% of the `octree` voxel budget.
   - For characters: keep 100% clean base body + clothing only (**zero baked straps, pouches, or weapons**).
5. **Mandatory Contact-Sheet Gate**: Build a `2048×512` 4-panel horizontal strip and visually inspect it via `read_file` **before** uploading.

---

## 2. Shoulder-Line Bust Split (及肩頭身分離 — Close-Up Hero Standard)

Even with tuned Colab v3 (`octree=512`, 90k painted mesh), full-body generations allocate only ~10% of voxel height and `<100×100 px` of paint UV to the face, causing soft/blurry facial features at close-up.

**Solution — Dedicated Shoulder-Line Bust (`<AssetName>_Bust`)**:
1. **Cut at the Shoulder / Clavicle / Collar Line (及肩切割)**, NOT chin-only:
   - Include **Head + Full Neck + Trapezius + Clavicle / Collar Top** so the head-to-neck proportion is locked anatomically during generation **and** Colab has full 360° anatomical context (eliminates the smooth/bald back-of-head spot that head-only crops suffer from).
   - Align to the full body using 3 anatomical anchors: **left acromion, right acromion, sternal notch** (prevents "floating head / elongated neck" errors).
   - Natural seam hiding: collars, robes, hospital gown necklines, cloaks, or beards hide the boundary cleanly.
2. **Clean Silhouette Masking**: On `left.png` and `right.png`, cleanly erase any raised arms, weapons, or props entering the bust frame onto `#EDEDED` so the bust occupies ~85% of the `1024×1024` canvas (~6× voxel density, ~36× facial texture pixels).
3. **Verify Contact Sheet**: Inspect all 4 bust views via `read_file` before uploading to `inbox_mv/`.

---

## 3. Google Drive Queue (`gdrive` CLI)

- **`Hunyuan3D_Queue/inbox_mv`**: `1AoronmcTskhJemKJr75qb1pFEBYuuYIt`
- **`Hunyuan3D_Queue/outbox`**: `19OYCL9ZCG-lQNfscatXfDHFTvFqVZImK`

### Verified Commands
```bash
# Create task folder & parallel upload (note: no --name flag on upload)
gdrive mutate mkdir "<AssetName>" --parent 1AoronmcTskhJemKJr75qb1pFEBYuuYIt
gdrive mutate upload front.png --parent <FOLDER_ID> &
gdrive mutate upload left.png  --parent <FOLDER_ID> &
gdrive mutate upload back.png  --parent <FOLDER_ID> &
gdrive mutate upload right.png --parent <FOLDER_ID> &
wait
gdrive readonly ls <FOLDER_ID>

# Search outbox & download
gdrive readonly search --parent-id 19OYCL9ZCG-lQNfscatXfDHFTvFqVZImK --name-contains "<AssetName>" --json
gdrive readonly download <FILE_ID> -o "<LOCAL_PATH>"
```

- **Quota Handling**: The shared OAuth project resets its per-minute quota at **`:54` of each minute**. If `403 RATE_LIMIT_EXCEEDED` occurs, use `schedule` (never shell `sleep`) to retry right after `:55`.

---

## 4. Blender Post-Processing & Watertight Splicing

### A. Fixing Flat-Shaded `painted.glb` (Mandatory for Every Colab Output)
Colab `painted.glb` exports with Flat Shading and split UV-seam vertices:
1. **Weld UV-Seam Doubles** (`bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=0.0001)` — preserves per-loop UVs!) and enable **Smooth Shading** (`use_smooth=True`).
2. **High-to-Low 2K Normal Map Bake** (when using decimated meshes): Bake a `2048×2048` OpenGL (`+X, +Y, +Z`) tangent-space Normal Map in Cycles from raw high-poly `.glb` onto the welded `painted.glb` (`cage_extrusion=0.008`, `max_ray_distance=0.035`, `margin=16`, `samples=4`–`16`).

### B. Watertight Head-Body Splice (Zero-Hole Collapse Method)
1. **Dual Material Slots (Never Dilute Facial UVs)**:
   - Keep `Mat_<Asset>Head` (dedicated 2K PBR) and `Mat_<Asset>Body` (dedicated 2K PBR) as two material slots on the joined mesh so the face retains 100% of its 2K texture budget.
   - Only merge into a single 4K atlas if a target engine strictly requires 1 draw call (scale head UV islands to ~35% atlas area before re-baking).
2. **Collapse Old Head Inward Instead of Deleting Below Collar**:
   - Deleting body vertices below the collar line punches visible jagged holes into the chest and shoulders.
   - Instead, **collapse old-head vertices above the collar line smoothly inward into the neck core** (`v.co = v.co.lerp(core, 0.96–0.98 * wz)`), and gently flatten any protruding old chin/beard surface onto the sternum plane + run ~10–12 passes of `bmesh.ops.smooth_vert` (do NOT push >10 cm inward or it creates a dark concave shadow pit). Chest and shoulders stay 100% watertight.
3. **Clothed vs. Bare-Shouldered Trim Rule (Critical)**:
   - **Clothed characters** (`hide-n-seek` Priest, Nun, Patients, Survivors): keep the bust's full neck + upper collar rim and tuck the seam directly inside the garment neckline.
   - **Bare-shouldered/bare-chested meshes**: NEVER leave paper-thin horizontal shoulder flaps from the bust resting on bare collarbones (creates visible step lines). Trim below the jawline strictly to the compact neck cylinder + front beard/chin envelope, and **NEVER apply narrow `|x|` cuts above the jawline** (protects slightly turned cheeks, ears, and mustache from accidental vertical clipping).
4. **Relax Distorted Shoulder Drapery (If Any)**: Apply a localized Gaussian `-Z` adjustment + 3–4 passes of `bmesh.ops.smooth_vert` on any overly sharp shoulder cloth peak.
5. **Mandatory Visual Verification Gate (Cache-Safe)**: Render 4 studio views (`front34`, `back34`, `side`, `face_closeup`) in headless Blender EEVEE — **bump filenames (`_v2`, `_v3`) on iterative fixes** so Markdown preview panes never display stale cached PNGs — and inspect every angle via `read_file` to verify:
   - Zero floating slivers, clipped cheeks/beards, or torn mesh holes.
   - Anatomical head height & neck length (chin/beard/collar properly seated).
   - Seamless marble/skin color temperature across the boundary.

---

## 5. Character Rigging Integration (`hide-n-seek`)

When applying this pipeline to playable or AI characters in `hide-n-seek`:
- Keep the existing `Canonical Humanoid v1` 38-bone rig unchanged so all Mixamo locomotion clips remain valid without re-retargeting.
- Always run `tools/character_factory/onboard_hunyuan_character.py` after splicing to enforce:
  1. Seam welding before Bone Heat (`ARMATURE_AUTO` required; hard-fail on `ENVELOPE_FALLBACK`).
  2. Arm-leg cross-bleed barrier.
  3. Exact auto-measured `arm_angle_deg` written to `manifest_v2.json`.
  4. Automatic extreme-pose visual gate render.
