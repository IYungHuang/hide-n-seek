# 第一人稱身體 計畫 1：雙手、瞄準丟擲與持握姿勢 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** The player sees their own two hands: they swing when running, hold the flashlight and the selected item, raise to aim a throw with a visible arc (hold F, release to throw, tap to throw at once), and push against the oni while grabbed.

**Architecture:** Throw strength is a rule (Core `ThrowRules`); everything else is a look. Runtime `FirstPersonArms` hangs the rigged arms under the player's camera pivot on that player's own viewmodel layer, drawn by a per-player near camera, and poses the bones procedurally every `LateUpdate` from what the rules already expose (gait, speed, held slot, `PlayerGrab.Struggle`). Rules never read the arms (D-039).

**Tech Stack:** Unity 6000.3.10f1, Built-in RP, C#, NUnit EditMode/PlayMode, Blender (asset export only).

**Spec:** `docs/design/2026-10-29-first-person-body-design.md` (§2 goals 1, 3, 5, 7; §3; §5 decisions 1, 2, 3, 4, 6, 7; §6). Plan 2 (later): legs and slide, Blender clips for inject / keycard / lockpick / unlock, brace on throw-off and knockdown, door push.

## Global Constraints

- Core has no `UnityEngine`. Rules never read a look (D-039): no collider on any arm object, no rule reads a bone.
- Items still take effect the moment they are used (§5.7): no use time; animation only follows.
- Throw (§5.1, §5.6): hold F (gamepad: hold the same use button) raises the hand and shows the arc; release throws; held < 0.2 s is a tap = today's fixed throw (`camFwd * 13 + up * 3.2`). Held ≥ 0.2 s: speed grows linearly from 7 to 16 m/s over 1.0 s, direction = camera forward, upward component scales with speed (3.2 × speed / 13). Arc only while held.
- Smoke grenade becomes throwable with the same rules; the cloud starts where the canister settles (§5.2). Decoy beacon unchanged apart from aiming.
- Each player has their own viewmodel layer (player 1 = layer 15, player 2 = layer 16) and their own near camera; no other camera draws those layers. Out / escaped / god view / spectate: own arms hidden.
- Reduce motion (V) scales arm sway like the camera bob (`PlayerCameraBob.ReducedScale`).
- Fingers are posed individually (bones `thumb_1..3`, `index_1..3`, `middle_1..3`, `ring_1..3`, `pinky_1..3` with `.L` / `.R`; plus `upper_arm`, `forearm`, `hand`).
- Art: FBX into `Assets/Art/Characters/FPArms.fbx` (Git LFS); source stays `~/Downloads/3d準備/FP_Body.blend`. Original look only (D-008).
- Don't hand-edit `Assets/Scenes/Graybox.unity`; assign the model through `GrayboxSceneBuilder` like `CoolingTowerModel`. Docs/in-game text Traditional Chinese. The implementer does not commit.

## Review Focus

1. Releasing F while the item was swapped, used up or the player got grabbed mid-aim → no throw, no item spent, arc gone. Test: Task 3 `ReleasingAfterTheItemChangedThrowsNothing`.
2. Two players: player 2's arms never in player 1's half. Test: Task 4 `EachPlayerSeesOnlyTheirOwnArms`.
3. Arms missing (model not assigned, e.g. tests) → game runs as today. Test: Task 4 `NoArmsModelChangesNothing`.
4. Aim held at the 1 s cap and beyond → speed stays 16, never NaN. Test: Task 2 `ChargeCapsAtFullSpeed`.
5. Arms poking through a wall when standing nose to it → near camera draws them over the world. Test: Task 4 `ArmsDrawOnTheirOwnCamera` (layer and camera mask check).

---

### Task 1: Export and wire the arms model (coordinator does this in Blender before dispatch)

**Files:** Create `Assets/Art/Characters/FPArms.fbx` (+ texture in `Assets/Art/Characters/Textures/`); Modify `Assets/Editor/GrayboxSceneBuilder.cs` (`FPArmsPath`, assign `graybox.FirstPersonArmsModel`), `Assets/Scripts/Runtime/GrayboxBootstrap.cs` (`public GameObject FirstPersonArmsModel;`).

- [ ] Export `FP_Arms_Rig` + `Arm_L` + `Arm_R` (rest pose, −Z forward, Y up, scale 1, no animation) to the FBX; import as Generic rig, materials from the embedded texture.
- [ ] Builder assigns it; rebuild scene; `GrayboxBootstrap.FirstPersonArmsModel` is non-null in `Graybox.unity`.

### Task 2: Core throw rules and held input

**Files:** Create `Assets/Scripts/Core/Items/ThrowRules.cs`; Modify `Assets/Scripts/Core/Input/IPlayerInput.cs` (`PlayerInputFrame.UseItemHeld`), `KeyboardMouseInput.cs` (`Input.GetKey(KeyCode.F)`), `GamepadInput.cs` (`rightTrigger.isPressed || buttonNorth.isPressed`), `ScriptedPlayerInput` if it copies fields; Test `Assets/Tests/EditMode/ThrowRulesTests.cs`.

**Interfaces (Produces):**
- `public sealed class ThrowTuning { public float TapSeconds = 0.2f; public float MinSpeed = 7f; public float MaxSpeed = 16f; public float ChargeSeconds = 1f; public float TapSpeed = 13f; public float TapLift = 3.2f; }`
- `public static class ThrowRules { public static bool IsTap(float heldSeconds, ThrowTuning t); public static float Speed(float heldSeconds, ThrowTuning t); public static float Lift(float speed, ThrowTuning t); }` — `Speed` returns `TapSpeed` for a tap, else `MinSpeed + (MaxSpeed − MinSpeed) × clamp01((held − TapSeconds) / ChargeSeconds)`; `Lift = TapLift × speed / TapSpeed`. NaN / negative held → tap.
- `PlayerInputFrame.UseItemHeld` (bool, level not edge).

- [ ] Failing tests: `ATapUsesTheOldThrow` (0.1 s → 13, lift 3.2), `HoldingBuildsSpeed` (0.7 s → 11.5), `ChargeCapsAtFullSpeed` (1.2 s and 9 s → 16), `BadTimesAreTaps` (NaN, −1 → tap). Run, fail; implement; pass.

### Task 3: Aim, arc and release in play (decoy and smoke)

**Files:** Create `Assets/Scripts/Runtime/ThrowAim.cs` (per player: tracks hold, draws arc with a `LineRenderer` on that player's viewmodel layer, 30 points, Unity gravity, stops at first hit); Modify `PlayerRig.cs` (decoy and smoke no longer fire on the `UseItem` edge; `ThrowAim` calls `PlayerRig.Throw(Vector3 velocity)` on release, which spends the item and launches), `ThrowableCanister.cs` (`Launch(origin, velocity, map, ThrownPayload payload)`; `public enum ThrownPayload { Decoy, Smoke }`; smoke payload spawns `SmokeCloud.Create` where it settles instead of the decoy noise); Test `Assets/Tests/PlayMode/ThrowAimPlayTests.cs`.

**Interfaces (Produces):** `ThrowAim.IsAiming` (bool), `ThrowAim.HeldSeconds` (float), `ThrowAim.ArcPoints` (IReadOnlyList<Vector3>), `PlayerRig.IsThrowable(PickupType)` (decoy, smoke).

- [ ] Failing tests (scripted input sets `UseItemHeld`): `ATapThrowsAtOnce` (press+release in one frame → canister exists, item spent, same velocity as before), `HoldingShowsAnArcAndThrowsFarther` (hold 1 s → `IsAiming`, ≥ 10 arc points, release → landing farther than a tap's), `SmokeIsThrownAndBloomsWhereItLands` (cloud position within 1 m of canister rest point, > 3 m from the player), `ReleasingAfterTheItemChangedThrowsNothing` (hold, swap slot / get grabbed, release → nothing launched, item not spent), `AimingWhileGrabbedIsImpossible`. Non-throwable items still fire on the edge as today (`AnInjectorStillWorksOnPress`). Run, fail; implement; pass, plus `PlayerInventoryTests`, `GrabPlayTests`.

### Task 4: Arms viewmodel and procedural poses

**Files:** Create `Assets/Scripts/Runtime/FirstPersonArms.cs`, `Assets/Scripts/Runtime/ArmPoses.cs` (pure pose math on Unity types, one method per pose returning per-bone local rotations); Modify `GrayboxLayers.cs` (`FirstViewmodel = 15`), `GrayboxBootstrap.cs` (instantiate under `PlayerCameraPivot` per player when the model is set; add a near camera child of the player camera: `clearFlags = Depth`, `depth = main + 1`, `nearClipPlane = 0.01`, `cullingMask = 1 << (15 + index)`, same viewport rect; main and other cameras exclude layers 15–16), `SplitScreen.cs` if it sets rects; Test `Assets/Tests/PlayMode/FirstPersonArmsPlayTests.cs`.

**Interfaces (Produces):** `FirstPersonArms.Pose` (enum `ArmPose { Idle, Run, Hold, Flashlight, Aim, Push }`), `FirstPersonArms.Bone(string name)` (Transform or null).

Pose rules (values are starting points, tune by eye):
- Placement: arms offset so the hands sit ~0.35 m ahead, ~0.25 m below the eyes, elbows out of frame.
- Idle: slight breathing sway (reuse `CameraBob` breathing phase). Run / sprint: opposite arm swing, amplitude by speed (sprint full), fingers loosely curled.
- Hold (any held item that is not the flashlight): right hand closed around a placeholder box parented to `hand.R` (one grey cube per item, sized ~0.08 m); left hand rests lower.
- Flashlight: right hand raised forward holding a cylinder; the existing flashlight light follows the camera as today (no rule change).
- Aim (`ThrowAim.IsAiming`): right arm raised back by `HeldSeconds` (wind-up), left hand forward pointing; on release a 0.2 s forward snap.
- Push (`PlayerGrab.IsHolding`): both hands forward, fingers open and spread; push distance = `0.05 + 0.15 × Struggle.Progress` m, a pull back toward the oni when `Struggle.ProgressRate <= 0`.
- Hidden when the rig is not active, in god view or spectate.

- [ ] Failing tests: `ArmsHangUnderTheCameraPivot`, `ArmsDrawOnTheirOwnCamera` (every arm renderer on layer 15+index; near camera mask only that layer; main camera mask excludes 15 and 16), `EachPlayerSeesOnlyTheirOwnArms` (2 players), `ArmsHaveNoColliders`, `RunningSwingsTheArms` (hand.R local rotation range over 1 s of sprint > idle range), `GrabbedHandsPushHarderWithProgress`, `OutPlayersHideTheirArms`, `NoArmsModelChangesNothing` (model null → no `FirstPersonArms`, `GrabPlayTests` scenario still escapes). Run, fail; implement; pass, plus `CameraBobPlayTests`, `SplitScreenTests`.

### Task 5: Docs, verification, builds

- [ ] `CLAUDE.md` (new bullet: first-person arms, viewmodel layers 15/16, near camera, `ThrowRules` hold-to-aim), `.opencode/skills/unity-graybox/SKILL.md`, `docs/design/decisions.md` (new D-056 confirmed: the §5 decisions), spec status 「計畫 1 已實作」.
- [ ] Full EditMode, full PlayMode (background, ~15 min; known flakes rerun alone), regenerate scene, Mac build (`macOS build result: Succeeded`). Report totals and every deviation.
