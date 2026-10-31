# 第一人稱身體 計畫 2：全身模型（第一階段）Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Each player is one full human body: they see their own chest, hands and feet when looking down (head hidden), the teammate sees the whole person, motion uses the mocap clips, and the held item / flashlight / aim / grab push are hand IK on top.

**Architecture:** A Runtime `PlayerBodyView` (an `ICharacterView`) instantiates the Humanoid model under each player, drives an Animator from what the rules already expose (gait, speed, posture, slide, grab, knockdown) and adds hand IK in `OnAnimatorIK`. Two renderer copies share one skeleton: a headless mesh only the owner's camera draws, a full mesh only the other cameras draw. Plan 1's throw rules, arc, viewmodel layers and overlay camera stay; its separate arm model and procedural arm poses are removed.

**Tech Stack:** Unity 6000.3.10f1 Built-in RP, Mecanim Humanoid, C#, NUnit, Blender (asset prep by the coordinator).

**Spec:** `docs/design/2026-10-29-first-person-body-design.md` (version 2: §2, §3, §5, §6 decisions 1–5, §7). Phase 2 (later plan): inject / lockpick / keycard / button animations (Mixamo first, else Blender keyframes).

## Global Constraints

- Rules never read the body (D-039): no colliders on the body, no rule reads a bone or the Animator; body only reads rule state.
- Camera stays where it is today (controller eye height, `PostureState`, `PlayerCameraBob`); the body is aligned under it, never the other way round.
- Realistic (§6.1): walking and running do not lift the hands into view. Exception: while holding an item, right-hand IK brings it to the lower right of the view; flashlight raised forward; aim pulls the right hand back; grab = both hands forward (push distance from `ArmPoses.PushDistance` logic, `0.05 + 0.15 × Struggle.Progress` m), pulled back toward the oni when `Struggle.ProgressRate <= 0`.
- Layers: own headless body = layer 17 + player index (only that player's main camera draws it); full body = existing body-marker layer 8 + index (`GrayboxLayers.FirstBody`, already hidden from its owner's camera). Held item stays on the viewmodel layer 15 + index (overlay, never clips walls). Spectate / god view: show the teammate's full body, never the own headless one.
- Player 2 uses the same model with a blue-grey tinted material (§6.3).
- Items still take effect on use (D-054); no use time.
- Assets: `Assets/Art/Characters/Survivor/` (FBX via Git LFS). Delete `Assets/Art/Characters/FPArms.fbx`, `FPArms.mat`, `Textures/FPArms_Albedo.png`, `FirstPersonArms.cs`, `ArmPoses.cs` and their tests (§6.4).
- Don't hand-edit `Graybox.unity`; the scene builder assigns models. Docs Traditional Chinese. The implementer does not commit.

## Review Focus

1. Own camera shows no head / hair / inside of the neck at any pitch (−80…80°) or posture. Test: Task 4 `TheOwnCameraNeverSeesTheHead`.
2. Teammate (and spectate) sees a full body, never the headless copy. Test: Task 4 `TheTeammateSeesTheWholeBody`.
3. Body falls behind the controller when sliding / crouching (posture height changes) → body hips follow `CurrentHeight`, feet stay on the floor. Test: Task 3 `CrouchAndSlideLowerTheBody`.
4. Model not assigned (tests) → game runs as today with the capsule look. Test: Task 4 `NoBodyModelKeepsTheCapsule`.
5. Holding an item while sprinting → item still in view (lower right), no clipping into the camera. Test: Task 5 `AHeldItemStaysInView`.

---

### Task 1: Asset prep (coordinator, in Blender, before dispatch)

- [ ] From the Mixamo FBX: metres, decimate to ~16,000 faces keeping weights, reattach the texture, split head + hair vertices into a second mesh `Body_Head` (same armature); export `Survivor.fbx` (armature + `Body` + `Body_Head`). Export a blue-grey texture variant `Survivor_P2.png`.
- [ ] Copy the 8 clips to `Assets/Art/Characters/Survivor/Animations/` (Idle, Walking, Running, FastRun, CrouchedWalking, CrouchIdle, RunningSlide, StumbleBackwards).

### Task 2: Import settings and Animator controller

**Files:** Create `Assets/Editor/SurvivorImport.cs` (AssetPostprocessor or menu step: model and clips Humanoid, clips share the model's Avatar; Loop on Idle/Walking/Running/FastRun/CrouchedWalking/CrouchIdle; Root Transform Position XZ and Y "Bake Into Pose", root rotation baked), `Assets/Editor/SurvivorAnimatorBuilder.cs` (creates `Assets/Art/Characters/Survivor/Survivor.controller`); Modify `GrayboxSceneBuilder.cs` (assign `GrayboxBootstrap.PlayerBodyModel`, `PlayerBodyController`, `PlayerBodyMaterialP2`; remove `FirstPersonArmsModel`); Test `Assets/Tests/EditMode/SurvivorAssetTests.cs`.

**Interfaces (Produces):** Animator parameters `Speed` (float, m/s), `Crouched` (bool), `Sliding` (bool), `KnockedDown` (trigger), `Held` (bool, grabbed). States: Locomotion blend tree on `Speed` (0 Idle, 1.4 Walking, 3.5 Running, 6.0 FastRun), Crouch blend tree (0 CrouchIdle, 1.4 CrouchedWalking), Slide, Stumble.

- [ ] Failing tests: `TheModelIsHumanoid`, `LoopClipsLoop`, `ClipsDoNotMoveTheRoot` (bake flags set), `TheControllerHasTheParameters`. Run, fail; implement; pass.

### Task 3: PlayerBodyView — animation from rule state

**Files:** Create `Assets/Scripts/Runtime/PlayerBodyView.cs` (`ICharacterView`); Modify `GrayboxBootstrap.cs` (instantiate per player when `PlayerBodyModel` set; disable the capsule look for that player); Test `Assets/Tests/PlayMode/PlayerBodyPlayTests.cs`.

**Interfaces (Produces):** `PlayerBodyView.Animator`, `PlayerBodyView.Hips` (Transform), `PlayerBodyView.SetLayers(int selfLayer, int othersLayer)`.

- [ ] Body placed so its eyes sit at the camera (offset computed once from the head bone vs `Body.EyeHeight`), follows player yaw; hips scale down with `CurrentHeight / Body.Height` only through the Animator posture states (no rule change).
- [ ] Failing tests: `WalkingSetsSpeed`, `SprintPlaysFastRun`, `CrouchAndSlideLowerTheBody` (hips world y lower than standing), `AKnockdownPlaysTheStumble`, `TheBodyHasNoColliders`. Run, fail; implement; pass.

### Task 4: Two looks — headless for self, full for others; teammate replaces the capsule

**Files:** Modify `PlayerBodyView.cs`, `GrayboxBootstrap.cs` (layer masks: own main camera draws 17+index, skips 8+index; other cameras draw 8+index, skip 17+index; spectate / map cameras skip 17–18), `GrayboxLayers.cs` (`SelfBody = 17`), `SplitScreen.cs` if needed; P2 material; Test `PlayerBodyPlayTests.cs`.

- [ ] Failing tests: `TheOwnCameraNeverSeesTheHead` (head renderer not in own camera mask; sample pitches −80/0/80 and crouch/slide: no head bounds inside the view frustum of the own camera's mask), `TheTeammateSeesTheWholeBody` (2 players), `SpectateSeesTheFullBody`, `PlayerTwoHasItsOwnColour`, `NoBodyModelKeepsTheCapsule`, `LookingDownShowsTheFeet` (pitch 70°: a foot bone projects inside the own viewport). Run, fail; implement; pass, plus `SplitScreenTests`, `CoopPlayersTests`, `GrayboxViewTests`.

### Task 5: Hand IK — item, flashlight, aim, grab push; remove the plan-1 arms

**Files:** Modify `PlayerBodyView.cs` (`OnAnimatorIK`: right hand to a hold point in camera space when an item is held; flashlight raised; `ThrowAim.IsAiming` pull-back by `HeldSeconds`; grab push/pull; weights blend over 0.2 s); held-item placeholder (grey box ≈ 0.08 m, cylinder for the flashlight) parented to the right hand bone, on the viewmodel layer; Delete plan-1 arm files and tests listed in Global Constraints; Modify `GrayboxBootstrap.cs`, `CLAUDE.md`, `SKILL.md`; Test `PlayerBodyPlayTests.cs`.

- [ ] Failing tests: `AHeldItemStaysInView` (holding, sprinting: item renderer bounds inside the own viewport, lower-right quadrant), `TheFlashlightIsRaised`, `AimingPullsTheHandBack`, `GrabbedHandsPushForward` (right hand in front of the chest, farther with progress via the pure distance helper). Run, fail; implement; pass, plus `ThrowAimPlayTests`, `GrabPlayTests`.

### Task 6: Docs, verification, builds

- [ ] `CLAUDE.md`, `SKILL.md`, `decisions.md` (D-054 note: full body replaces the separate arms; layers 17/18), spec status.
- [ ] Full EditMode, full PlayMode (background; known flakes rerun alone), scene rebuild, Mac build. Report totals, deviations, and editor screenshots of: own view standing / looking down / sliding / holding an item / grabbed, and the teammate's view.
