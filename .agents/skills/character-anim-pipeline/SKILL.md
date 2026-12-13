---
name: character-anim-pipeline
description: >-
  Production-line workflow for authoring, retargeting, visually verifying, and
  exporting character animations and arm poses in Blender (via BlenderMCP or
  headless blender -b) into Unity for hide-n-seek. Use when creating or editing
  animations or poses for Survivor, HeavyOni, StalkerOni, or onboarding any new
  character rig.
---

# Character Animation Pipeline

A character-agnostic, manifest-driven production line for authoring character animations and poses in Blender and integrating them into `hide-n-seek`'s Unity pipelines.

## Core Assets

- **Single Source of Truth**: [tools/blender/rig_manifest.json](../../../tools/blender/rig_manifest.json)
- **Blender Helper Library**: [tools/blender/anim_pipeline_lib.py](../../../tools/blender/anim_pipeline_lib.py)
- **Finger Wrapping Helper** (for item grips / flat-palm contacts): [tools/blender/grip_lib.py](../../../tools/blender/grip_lib.py)
- **Combat & Delayed Attack ("慢刀") Guide**: [references/combat_delayed_attack_guide.md](./references/combat_delayed_attack_guide.md)
- **Handoff Schema**: [references/handoff_schema.json](./references/handoff_schema.json)

## Animation Input Brief (Source of Truth)

Never invent organic motion or arbitrary poses from scratch. Before starting Step 1, confirm the **basis source** for the requested animation or pose:

| Action Category | Required Basis Source | Rule When Missing |
| :--- | :--- | :--- |
| **Full-body locomotion / fall / climb / attack** | Mixamo / Mocap FBX or reference video | Ask the user for the source clip/video before authoring; do not hand-key full-body locomotion |
| **Held-item / world-interact / FPV pose** | Real prop FBX (`Assets/Resources/Items/*.fbx` or scene proxy) + target dimensions | Load or build an accurate proxy mesh first; solve wrist/elbow via IK and fingers via `grip_lib.py` |
| **Gameplay-coupled timing & reach** | `BodyMeasure` / `BodySpec` extents and `HideNSeek.Core` rules (e.g., `LiftRules`, `FlingRules`, `GrabGeometry`) | Read the C# rule constants first so duration, height, and reach match gameplay physics |
| **Stylized / monster / expressive pose** | Reference image / silhouette brief (e.g., `~/Downloads/3d準備/reference_grips/`) | Render 2–3 distinct candidate drafts (`A`, `B`, `C`) via `capture_validation_views` for user selection before locking final keyframes |

### Step 0: Proactive Resource Discovery & Converging Proposal

When the user provides a high-level intent (e.g., *"add a heavy door bash for Breaker"* or *"create a crouched peek pose"*) **without** supplying a source clip or reference image, do **not** ask open-ended questions. Converge quickly with this 3-step pre-research flow before Step 1:

1. **Check Local Context First**: Scan `~/Downloads/3d準備/` (and `~/Downloads/*.fbx` if provided by the user) and inspect candidate FBXs with `analyze_reference_fbx()` in headless `blender -b` to read rig family, root travel, knee height, and peak hand velocity; also check `Assets/Resources/Items/` for prop geometry and `HideNSeek.Core` rules + `BodySpec` extents for exact timing and reach.
2. **Proactively Search Online (`search_web`)**: Search for 2–3 concrete external candidates matching the rig (`humanoid_mixamo` or custom), such as:
   - Exact **Mixamo** clip names / search keywords (for full-body locomotion, attacks, falls, reactions).
   - **CC0 / open-license mocap** packs or **anatomy/biomechanics visual & video references** (with direct URLs).
3. **Present a Structured Option A / B / C Proposal**: Come back to the user with 2–3 concrete, ready-to-pick options—each listing source URL or Mixamo clip name, target duration/reach from Core rules, and adaptation plan—plus a recommended pick so the user can confirm in one reply.

> **Guardrails**:
> - Keep final character/art names and silhouettes original per **D-008** (use references for biomechanics and timing only).
> - Never bypass login walls, anti-bot gates, or CAPTCHAs (e.g., Adobe Mixamo downloads). When a Mixamo clip is selected, give the user the exact clip name, search query, and export settings (`FBX for Unity`, `In Place` if physics-driven, `30 fps`) to download into `~/Downloads/3d準備/`, or ask if they want local Blender A/B/C drafts instead for partial/IK poses.

```yaml
# Input Brief Checklist (confirm before Step 1)
character_id: <survivor | heavy_oni | stalker_oni | new_id>
action_type: <full_body_retarget | partial_ik_pose | prop_grip | fpv_pose>
basis_source:
  mocap_or_video: <path or none>
  prop_proxy: <FBX path or exact dimensions>
  gameplay_rules: <Core rule / timing / reach reference, or none>
  reference_visual: <image path / description, or "generate A/B/C drafts">
```

## 6-Step Production SOP

### 1. Read the Manifest (or Onboard First)
Read `tools/blender/rig_manifest.json` and look up the target `character_id` (`survivor`, `heavy_oni`, `stalker_oni`, or a newly onboarded character).
- If the character is not yet in `rig_manifest.json`, complete **Onboarding a New Character Model** below before authoring any animation.
- Respect any `notes` on the character (for example, `survivor`'s `ArmPoses.fbx` vs `GelPoses.fbx` rule).

### 2. Scope & Method Selection
- **Same-rig Mixamo skin-less FBX (Direct-Import Fast Path)**: When the source clip uses the same Mixamo skeleton (`rig_family == "mixamo"`), **copy the raw `.fbx` directly** into `<unity.anim_dir>/<Clip>.fbx` and trim/lock root motion natively in `SurvivorImport.cs` (`ModelImporterClipAnimation.firstFrame` / `lastFrame`, `UseModelRestPose(authoredOnTheRig: false)`, `InPlaceOneShots`). **Never re-export skin-less Mixamo clips through Blender**, as re-exporting alters bone rest poses/roll and causes shoulder/arm clipping in Unity.
- **Cross-rig mocap (e.g., UE Mannequin) or original full/partial-body interactions** (one-knee kneels, wall shimmy, custom grips): Author procedurally in Blender using the reference's biomechanical timings/heights from `analyze_reference_fbx()`, world-space IK (`aim_bone_chain_two_bone` and `set_pose_bone_world` in `anim_pipeline_lib.py`), and `grip_lib.py`.

### 3. Mandatory Pre-Flight Inspection & Blender 5.2 / MCP Guardrails
Before setting any keyframe, run `inspect_scene_rig()` from `anim_pipeline_lib.py` to inspect:
- Real armature world transform (verify `transform_warnings` is empty: scale `(1, 1, 1)`, rotation `(0, 0, 0)`).
- Actual bone names, world positions, and local X/Y/Z axes.
- Any scene target sockets (`target_sockets=[...]`).

Guardrails:
- Never guess bone names or local Euler axes without inspecting first.
- `find_armature()` raises `ValueError` on an empty scene—catch `ValueError` before importing `Survivor.fbx`.
- In Blender 5.2+, bind actions with `bind_action_compat(arm, act)` so `action_slot` is assigned (otherwise the rig stays in rest pose).
- **Never** call `bpy.ops.wm.read_factory_settings(use_empty=True)` inside a live **BlenderMCP** session (it resets the MCP addon and drops the connection); use headless `/Applications/Blender.app/Contents/MacOS/Blender -b --python <script.py>` for clean-scene or multi-FBX batch jobs.

### 4. Author Keyframes
Use `tools/blender/anim_pipeline_lib.py`:
- For FK Mixamo/custom rigs without IK constraints, call `aim_bone_chain_two_bone(armature_name, upper_bone, lower_bone, end_bone, target_world, pole_world, frame=..., soft_limit=0.96, clavicle_bone=...)`. Always pass `clavicle_bone` for arms (scapulohumeral rhythm) and use `compute_anatomical_pole(...)` instead of hand-guessing world pole coordinates (which can invert elbows).
- For individual bone world-space placement/orientation, call `set_pose_bone_world(...)` or `orient_bone_two_axis_world(...)` (when twist/roll matters).
- **Hands & Fists**: Always call `orient_hand_from_forearm(...)` (which shares 72% of axial twist with `ForeArm`, clamps wrist bend `<= 50°`, and locks palm normal) and `pose_hand_fist(...)` (rest-pose-invariant `data.bones` palm/flexion measurement + finger adduction + deterministic local-space 3-segment thumb opposition with zero frame-to-frame wobble) instead of single-vector `rotation_difference` or hardcoded thumb Eulers. For prop/door wrapping, reuse `tools/blender/grip_lib.py`.
- **Feet & Grounded Locomotion / Jumps**: Use `sample_ballistic_arc(...)` for airborne CoM trajectories (constant horizontal velocity + gravity parabola), `solve_leg_ik_with_foot(..., mode="flat"|"ball"|"pointed"|"preland")` for ball-pinned ground contacts and smooth pre-landing toe readiness, and `bake_grounded_leg_contacts(...)` to bake per-frame foot locks across grounded intervals (preventing underground penetration and sliding).
- **Quaternion Continuity**: Call `fix_quaternion_continuity(action)` after keying so consecutive keyframes never flip 360°.
- **Combat & Delayed Attack ("慢刀") Authoring**: Follow [references/combat_delayed_attack_guide.md](./references/combat_delayed_attack_guide.md) whenever authoring heavy melee or Boss attacks:
  - Use **4-stage non-linear timing** (`ease_out` fast windup + inertia sag → shallow `linear` Moving Hold creep → `ease_in` micro-anticipation recoil & 1–2 frame hip/spine kinetic-chain lead → `strike` 3–4 frame explosive downswing with zero ease-out + punish recovery).
  - Keep Moving Holds **alive** with an elevated looming CoG, slow stalking steps / lock-on foot shuffle, locked head/gaze tracking, breathing heave, subtle weapon sag/tremor, and off-hand counterbalance.
  - Align the weapon's flat striking face/blade edge along the swing plane via PCA, and route overhead two-handed arms on either side of the head (`min_arm_head_dist_m >= 0.14 m`, `min_arm_helm_dist_m >= 0.11 m`).

### 5. Automated 3-Layer Quality Gate & Visual Self-Eval Loop (Max 3 Rounds)
1. **Run `run_animation_quality_gate()` across ALL interpolated frames**: Before any Unity FBX export or user preview delivery, call `run_animation_quality_gate(armature_name, frame_start, frame_end, output_dir, key_frames=..., grounded_feet=..., constant_hands=..., profile=...)` (supporting `profile="upright" | "locomotion" | "weight_bearing" | "prone"`) and require `"passed": true` (`0` warnings):
   - **Layer 1 (`audit_pose_anatomy`)**: Full-frame skeletal checks (wrist bend `> 60°`, wrist twist `> 38°`, elbow/knee straight-lock `< 6°`, elbow-above-shoulder flip, thumb tuck gap `> 0.085 m`, finger dorsal hyper-extension, local finger snap `> 48°/f`, ankle angle out of `[5°, 98°]`, ankle twist `> 38°`, ground penetration, floating grounded ball `> 0.030 m`, foot slide `> 0.015 m`, or single-frame angular snap `> 38°/f`).
   - **Layer 2 (`audit_mesh_deformation`)**: Evaluates real `depsgraph` deformed meshes across all frames for severe edge tears, hand-local rubber vertex jumps (`> 0.045 m`), constant-fist mesh drift (`> 0.015 m`), hand volume span collapse, and hand-into-torso core clipping.
   - **Layer 3 (`render_diagnostic_suite` + `audit_rendered_image`)**: Auto-expands midpoint frames and renders bilateral 4-row full-body views (`front`, `right_side`, `left_side`, `three_quarter`) + 3-row macro close-ups (`right_hand`, `left_hand`, `feet_contact`) to `multiview_sheet.png` and `macro_hands_feet_sheet.png`, checking every cell for blankness, flat renders, or silhouette border clipping.
2. **Inspect the generated sheets** (`multiview_sheet.png`, `macro_hands_feet_sheet.png`, plus `fpv` via `capture_validation_views` when `has_fpv=true`) against the 4-point visual rubric.
3. **Mandatory Independent Reviewer Subagent Gate**: Before delivering any newly authored animation from a reference sheet to the user, invoke an independent read-only Reviewer subagent (`TypeName="research"`) to compare `multiview_sheet.png`, `macro_hands_feet_sheet.png`, and any side-by-side comparison sheet directly against the reference blueprint and require an explicit **`PASS`** verdict (fix any flagged visual or biomechanical defect before final delivery):

| Check | Views | Pass Criteria | Fix on Fail |
| :--- | :--- | :--- | :--- |
| **Joint Naturalness** | `front`, `side`, `three_quarter` | Elbows, wrists, knees have no 180° flip or unnatural twist | Adjust `pole_world` or intermediate bone rotation |
| **Clipping / Interpenetration** | All | Hands/limbs do not clip into torso, props, or door leaves | Offset target along surface normal by 2–5 cm |
| **Overhead Arm-to-Head/Helmet Clearance** | `front`, `side`, `back` | Arms go up either side of head (`min_arm_head_dist_m >= 0.14 m`, `min_arm_helm_dist_m >= 0.11 m`) | Center hands high above helmet and avoid pulling one arm behind the ear |
| **Weapon Striking-Face Alignment** | `side`, `three_quarter` | Flat striking face / blade edge aligns along the swing plane and lands cleanly on target | PCA-align weapon's striking-face axis to the swing plane (`Y-Z` or `X-Y`) |
| **Target Alignment** | `side`, `three_quarter`, `fpv` | Palm/contact joint within 3 cm of target socket/surface | Re-inspect socket world pos and re-solve IK |
| **FPV Sightline Clearance** | `fpv` (`has_fpv=true` only) | Arms/props do not block the center 15% crosshair zone | Lower or shift hand target outward |
| **Event Timing Sync** | Unity `T-1`, `T0`, `T+1` | For instant actions (throw, jump), projectile spawn / takeoff aligns on `T0` with peak limb whip/extension | Align `firstFrame` to `right_hand_peak_fwd_vel` and snap via `animator.Play(..., 0f); animator.Update(0f);` |

- **Stop-loss rule**: Allow at most **3 repair rounds**. If any check still fails after round 3, stop, attach the eval images, and escalate to the user.

### 6. Non-Destructive Bake, Export & Unity Verification
1. For Blender-authored clips, call `bake_and_export_unity_fbx()` to duplicate the armature, run `nla.bake` with `visual_keying=True` and `clear_constraints=True`, and export Unity-oriented FBX (`-Z` forward, `Y` up, `FBX_SCALE_ALL`, `add_leaf_bones=False`).
2. **Unity Integration 3-Point Checklist**:
   - **Move-while-acting clips** (e.g., `Throw` while sprinting): Put the state on an **UpperBody `AvatarMask` layer** (`Body`, `Head`, `LeftArm`, `RightArm`, `LeftFingers`, `RightFingers`) so legs keep running.
   - **HandMode override yield**: In `PlayerBodyView.cs`, return `HandMode.None` while clip-driven actions (`Throw`, `Jump`, `JamDoor`, `Lockpick`) are playing so `ApplyArmPose` (`AimRelease` / `Sprint`) does not overwrite the clip's arms.
   - **Zero-latency event sync & 3P visibility**: Use `animator.Play(state, layer, 0f); animator.Update(0f);` for frame-exact projectile/takeoff sync, and temporarily restore `Body_Arms` to `Body`'s layer during third-person recording cameras.
3. Write `handoff_payload.json` matching [references/handoff_schema.json](./references/handoff_schema.json) (e.g., to a scratch or task folder, never as an untracked stray file inside `Assets/`).
4. **Run Unity Import & Verification**:
   - **When Unity Editor + `unityMCP` is running (preferred)**: `refresh_unity` → `execute_menu_item` (`<unity.importer_method>` e.g. `Hide-N-Seek/Configure Survivor Assets`) → `run_tests` (`PlayMode`/`EditMode`). Use `FindFirstObjectByType`/`FindObjectsByType` in new tests (avoid `FindObjectOfType` which triggers the ApiUpdater modal), and **never** execute a build menu item containing `EditorApplication.Exit` via MCP (use `BuildPipeline.BuildPlayer` in `execute_code`).
   - **Headless CLI fallback**:
     ```bash
     /Applications/Unity/Hub/Editor/6000.3.10f1/Unity.app/Contents/MacOS/Unity \
       -batchmode -nographics -quit -projectPath "$(pwd)" \
       -executeMethod <unity.importer_method> -logFile /tmp/hide-n-seek-anim-import.log
     ```

## Subagent Delegation Template (`anim-pipeline-worker`)

When running inside a multi-step task, isolate the noisy BlenderMCP / multi-round image eval loop inside a dedicated worker subagent (`define_subagent` with `EnableMCPTools: true`, `EnableWriteTools: true`) so the main conversation stays clean:

- **Role**: `Animation Pipeline Worker`
- **Instructions to pass**:
  1. Read `.agents/skills/character-anim-pipeline/SKILL.md` and `tools/blender/rig_manifest.json`.
  2. Work on `<character_id>` in `<source_blend>` to produce `<clip_or_pose_name>`.
  3. Run `inspect_scene_rig`, author keyframes via `anim_pipeline_lib.py`, and loop `capture_validation_views` + 4-point rubric up to 3 rounds.
  4. Export FBX via `bake_and_export_unity_fbx` to `<unity.anim_dir>/<clip>.fbx` and write `handoff_payload.json`.
  5. Return **only** the `handoff_payload.json` path/contents and final PASS eval image paths (do not dump intermediate failed logs).

## Onboarding a New Character Model

To add any new character (humanoid or non-humanoid) to the production line:
1. **Prepare `.blend` outside `Assets/`**: Place the rigged `.blend` under `~/Downloads/3d準備/<character>/` with Scale `(1, 1, 1)` and Rotation `(0, 0, 0)` applied.
2. **Register in `tools/blender/rig_manifest.json`**: Copy `character_template` under `characters.<new_id>`, filling in `rig_type`, `bone_prefix`, `armature_name`, `has_fpv`, optional `ik_controls`, `source_blends`, and `unity` paths/importer method.
3. **Register Unity import**: Add the character's model/clip configuration in `Assets/Editor/CharacterPipeline.cs` (or its dedicated importer) and run `inspect_scene_rig("<new_id>")` + a 1-frame `capture_validation_views` smoke check.

## Git LFS & Repository Hygiene

- Per `AGENTS.md`, `.fbx` files in `Assets/` are tracked by Git LFS.
- Source `.blend` files and reference renders must stay **outside** `Assets/` (e.g., `~/Downloads/3d準備/` or `/tmp/` for temporary eval PNGs) so Unity does not import them.

## Automated Pipeline Regression Tests

Run after any edit to `tools/blender/anim_pipeline_lib.py`:
```bash
/Applications/Blender.app/Contents/MacOS/Blender -b --python tools/blender/tests/test_anim_pipeline.py
```
