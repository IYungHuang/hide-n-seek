# Character Art Final-Phase Polish Roadmap: Option 1 — Head-Body Split (頭身分離)

**Date**: 2026-12-14  
**Status**: Deferred to **Final Polish Phase** (keep current 5 Layer-1+2 characters during core gameplay development).

---

## 1. Current Baseline (Already Shipped to `main`)
All 5 4K characters (`DarkPriest_v1`, `HeavyFemalePatient_v1`, `HeavyMalePatient_v1`, `MaleSurvivorBase_v1`, `TallNun_v1`) currently ship with:
- `Hunyuan3D-2mv` (`octree_resolution=512`) + `Hunyuan3DPaint` body & garments (`Body` 2K PBR slot).
- **Layer 1**: 1K HD flat-lit portrait projection (`HeadHands` 2K Albedo + RNM micro-normal), zoned Smoothness (`HeadHands_MetallicGlossMap.png`), shared `512×512` tileable `SkinPore_DetailNormal.png` (`12×12` tiling) + `HeadHands_DetailMask.png`.
- **Layer 2**: Independent 3D eyeballs (`Eye_L`, `Eye_R` parented to `Head`), spherical eyelid `Blink_L/R`, and Unity runtime `EyeLookAtController.cs`.
- Native A-Pose `Canonical Humanoid v1` rig + 4 Mixamo locomotion clips (`breathing_idle`, `sad_walk`, `injured_walk`, `mutant_run`), all `overlap=0`.

This baseline is ready for core gameplay development and looks solid at gameplay distances (1.5–4 m in dark corridors).

---

## 2. Why Option 1 Is Needed for Final Polish (Close-Up / Jumpscare Ceiling)
`Hunyuan3D-2mv` is a single watertight SDF/voxel generator. Even at `octree_resolution=512`, the 512 voxels are distributed uniformly across ~1.8–2.15 m of body height (~3.5–4.0 mm per voxel):
1. **Insufficient facial geometric density**: Eyelid margins (~1.5 mm), nostril rims, philtrum, lip volume, and ear grooves span only 2–3 voxels, producing soft clay-like silhouettes at close-up (< 50 cm).
2. **No true anatomical openings or edge loops**: Eyelids, mouth interior, and nostrils are fused solid; blinks and mouth shapes must deform a closed mesh rather than sliding along clean concentric orbicularis oculi / oris edge loops.
3. **Solid hair volumes**: Hair strands are sculpted clay clumps rather than layered alpha-tested Hair Cards.

---

## 3. Target Architecture: Option 1 — Head-Body Split (頭身分離)
Keep `Hunyuan3D-2mv` for what it excels at (**body proportions, coats, robes, gowns, folds**) and replace the head with a **standard anatomical head mesh**:

1. **Standard Anatomical Head Base**:
   - Use a clean, game-ready humanoid head topology (e.g., FLAME / MakeHuman / MetaHuman-derived CC0/licensed base) featuring:
     - Separate upper/lower eyelid loops, true eye sockets, nostrils, inner mouth cavity + teeth/tongue, and clean facial edge flow.
     - Pre-authored ARKit-compatible facial BlendShapes (`Blink_L/R`, `Jaw_Open`, `Brow_Frown`, snarl/scream/fear expressions).
2. **Single-Image 3DMM Facial Fitting (Colab)**:
   - Run **MICA / DECA** (or FLAME landmark fitting) on each character's existing **1K HD flat-lit frontal portrait** (already generated under this pipeline) to reconstruct the exact facial bone structure, nose, jaw, and cheek volume onto the standard head topology.
3. **Head-Body Neck Seam Merge (Blender)**:
   - Slice the `Hunyuan3D` mesh cleanly at the collar / neck line (most characters already have high collars, wimples, or gown necklines that naturally hide the seam; for bare-neck `MaleSurvivorBase_v1`, blend skin albedo & vertex normals across the lower neck ring).
   - Transfer `Head` / `Neck_01` skin weights, keep the existing `Canonical Humanoid v1` 38-bone rig unchanged (zero animation re-retargeting required for existing Mixamo clips!).
4. **Hair Cards & Eyeballs**:
   - Seat existing independent `Eye_L` / `Eye_R` spheres inside the true anatomical eyelid openings (eliminating all blink pinching).
   - For close-up hero/boss characters (`TallNun_v1`, `DarkPriest_v1`), optionally replace exposed front clay bangs with lightweight alpha-cutout Hair Cards.

---

## 4. Rollout Priority (During Final Polish Phase)
1. **Priority 1 (Hero / Jumpscare Bosses)**: `TallNun_v1`, `DarkPriest_v1`
2. **Priority 2 (Player / Close-Up Survivors & Patients)**: `MaleSurvivorBase_v1`, `HeavyFemalePatient_v1`, `HeavyMalePatient_v1`

---

## 5. 2026-12-21 Production Verification (Colab Shoulder-Line Bust Split)
- Validated end-to-end on `PoseidonStatue_v3` + `PoseidonHead_v1` using tuned Colab v3 (`octree=512`, 90k painted mesh): dedicating 85% of the `1024×1024` 4-view canvas solely to the head/bust yielded **1.47M raw polys** and **90k / 2K painted** with true 3D eyelids, furrowed brow, nostrils, parted lips, and zero voxel stair-stepping (matching/surpassing paid Meshy AI facial sculpts at zero API cost).
- **Standardized Skill**: Full reusable SOP (4-view prep, **Shoulder-Line / 及肩切割**, Drive quota rhythm, Blender watertight inward-collapse splicing, dual-material 2K UV preservation, and studio render self-audit) is now codified at `.agents/skills/hunyuan3d-bust-splice-pipeline/SKILL.md`.
