# Crouch, Lean and Slide Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Players can crouch, lean and slide; body height follows posture; the oni's catch checks height; the oni steers around props, crouches through low passages its body fits, and graybox rooms get a few test props.

**Architecture:** Rules live in Core: posture heights and transitions, slide physics, the catch-height test, and a per-room navigation grid built from axis-aligned prop boxes. Runtime applies them. `PlayerController` sizes its `CharacterController` from the current posture height. `OniController` follows grid waypoints only when a straight line is blocked, so empty rooms move exactly as today. Props are ordinary colliders that `GrayboxBootstrap` places from a seeded plan and registers in `RoomMap`.

**Tech Stack:** Unity 6000.3.10f1, C#, NUnit (EditMode + PlayMode), old Input Manager for keyboard/mouse, `com.unity.inputsystem` for pads.

**Spec:** `docs/superpowers/specs/2026-10-24-crouch-lean-slide-design.md`

## Global Constraints

- Core (`Assets/Scripts/Core`, asmdef `noEngineReferences`) must not reference `UnityEngine`. Randomness goes through `IRandom`.
- Rules never read a look (D-039). Views get posture through `CharacterPose` only.
- No "invisible while crouched" or "untouchable while sliding" flags. Sight and catch follow body heights only.
- Crouch dodges sight, not the catch. A standing oni must catch a crouched player within reach. Only the slide height is below the standing grab band.
- In an empty room the oni moves exactly as it does today. Existing chase and inertia tests must pass unchanged.
- Bindings:
  - Keyboard: `C` crouch toggle, `C` while sprinting slides, `Q`/`E` lean (held).
  - `E` facing a door within `PlayerPeek` range is still the door peek.
  - Pad: `buttonEast` crouch toggle (and slide while sprinting), d-pad left/right lean, `buttonWest` door peek.
- Starting numbers (all tunable fields, provisional):

  | Number | Value |
  |---|---|
  | Player height: stand / crouch / slide | 1.8 / 1.1 / 0.6 m |
  | Oni height: stand / crouch | 2.2 / 1.1 m |
  | Oni standing grab band | 0.8–2.0 m above its feet |
  | Oni posture change | 0.5 s |
  | Player stand↔crouch | 0.25 s |
  | Crate | 1.2 m high |
  | Low passage roof underside | 1.2 m |
  | Low passage inner width | 1.2 m |
- Run Unity one instance at a time (EditMode, PlayMode, build), never two in parallel.
- Unity binary: `U=/Applications/Unity/Hub/Editor/6000.3.10f1/Unity.app/Contents/MacOS/Unity`. Tests:

  ```bash
  $U -batchmode -nographics -projectPath "$(pwd)" -runTests -testPlatform <EditMode|PlayMode> -testFilter <name> -testResults /tmp/r.xml -logFile /tmp/t.log
  ```

  Pass means `failed="0"` on the `<test-run>` line of the results file.

## Review Focus

1. **A slide that ends under a low roof:** the player must stay crouched and never pop up through the roof. Test in Task 5.
2. **Oni posture oscillation:** at a passage mouth the oni must not flicker between stand and crouch every frame. Use a 0.3 m stand-up margin, and only stand when grid clearance and the overhead check both allow it. Test in Task 9.
3. **Round reset mid-crouch or mid-slide:** `GrayboxGame.ResetRound` / `Teleport` must leave the player standing, not sliding, and at full height. Test in Task 5.
4. **Props overlapping spawn or exit:** the planner never places props in the player spawn room, the exit room, or oni start rooms. Test in Task 7.
5. **Two players:** player 2 on a pad crouches independently, and each player's marker shrinks only for others' cameras. Test in Task 10.

---

### Task 1: Core posture heights and transitions

**Files:**
- Modify: `Assets/Scripts/Core/Character/BodySpec.cs`
- Create: `Assets/Scripts/Core/Character/Posture.cs`
- Test: `Assets/Tests/EditMode/PostureTests.cs`

**Interfaces:**
- Produces:
  - `enum Posture { Stand, Crouch, Slide }`.
  - New `BodySpec` fields:
    - `CrouchHeight` (player 1.1, oni 1.1).
    - `SlideHeight` (player 0.6, oni = CrouchHeight).
    - `GrabLow`, `GrabHigh`: oni 0.8 / 2.0, player 0 / 0. These are measured from the feet while standing.
    - `PostureSeconds`: player 0.25, oni 0.5. The time for a full stand↔crouch change.
  - `float BodySpec.HeightOf(Posture p)`.
  - `float BodySpec.Scale(float height)`: returns `height / Height`. Every posed height is the standing value times this ratio: `EyeHeight`, `SightTargetHeight`, `ChestHeight`, `CameraHeight`, `GrabLow`, `GrabHigh`.
  - `sealed class PostureState`:
    - `PostureState(BodySpec body)`.
    - `Posture Target { get; }`, `float Height { get; }`.
    - `void Set(Posture target)`.
    - `void Snap(Posture p)`: an instant change for reset or teleport.
    - `void Tick(float dt, float maxHeight)`: moves `Height` toward `HeightOf(Target)` at `(Height - CrouchHeight) / PostureSeconds` m/s, never above `maxHeight`, which is the free headroom.
    - `bool IsLow => Height < body.Height - 0.01f`.

- [ ] **Step 1: Write failing tests** in `PostureTests`:

  ```csharp
  [Test] public void StartsStandingAtFullHeight() { var s = new PostureState(BodySpec.Player()); Assert.AreEqual(1.8f, s.Height, 1e-4f); Assert.AreEqual(Posture.Stand, s.Target); }
  [Test] public void CrouchTakesPostureSeconds() { var s = new PostureState(BodySpec.Player()); s.Set(Posture.Crouch); s.Tick(0.125f, 10f); Assert.AreEqual(1.45f, s.Height, 1e-3f); s.Tick(0.2f, 10f); Assert.AreEqual(1.1f, s.Height, 1e-4f); }
  [Test] public void CannotRiseAboveHeadroom() { var s = new PostureState(BodySpec.Player()); s.Snap(Posture.Crouch); s.Set(Posture.Stand); s.Tick(1f, 1.2f); Assert.AreEqual(1.2f, s.Height, 1e-4f); }
  [Test] public void PosedHeightsScaleWithHeight() { var b = BodySpec.Player(); Assert.AreEqual(1.65f * 1.1f / 1.8f, b.EyeHeight * b.Scale(1.1f), 1e-4f); }
  [Test] public void OniGrabBandDropsWhenCrouched() { var b = BodySpec.Oni(); float s = b.Scale(b.CrouchHeight); Assert.Less(b.GrabLow * s, 0.6f); }
  ```

- [ ] **Step 2: Run them and see them fail**

  Run: EditMode with `-testFilter PostureTests`.
  Expected: compile error (`PostureState` not defined).

- [ ] **Step 3: Implement the `BodySpec` fields and `Posture.cs`**

  Add the new fields to both `Player()` and `Oni()`. Keep the existing defaults unchanged.

- [ ] **Step 4: Run them and see them pass**

  Run: EditMode `-testFilter PostureTests`, then the whole EditMode suite (`BodySpecTests` must still pass).

- [ ] **Step 5: Commit** with message `Add posture heights to the body spec`.

---

### Task 2: Core catch height, crouch gait and slide rules

**Files:**
- Create: `Assets/Scripts/Core/Rules/CatchRules.cs`, `Assets/Scripts/Core/Rules/SlideRules.cs`
- Modify: `Assets/Scripts/Core/Rules/Stamina.cs` (add `Gait.Crouch`, an overload of `GaitRules.Resolve`, a tick case, `SlideCost`)
- Test: `Assets/Tests/EditMode/CatchRulesTests.cs`, `Assets/Tests/EditMode/SlideRulesTests.cs`, add cases to `StaminaTests.cs`

**Interfaces:**
- Consumes: `BodySpec.Scale`, `HeightOf` (Task 1).
- Produces:
  - `static bool CatchRules.InReach(float flatDistance, float reach, float grabBottom, float grabTop, float targetBottom, float targetTop)`.
    - Returns true when `flatDistance <= reach` and the intervals `[grabBottom, grabTop]` and `[targetBottom, targetTop]` overlap.
    - All four heights are world heights.
  - `Gait.Crouch`, appended last so existing int values stay unchanged.
  - `GaitRules.Resolve(bool moving, bool walkHeld, bool sprintHeldForward, bool canSprint, bool crouched)`:
    - `crouched` returns `Crouch` when moving, `Idle` otherwise.
    - The old 4-argument overload calls it with `false`.
  - Stamina:
    - `Stamina.Tick` treats `Crouch` like `Walk` (regen).
    - `StaminaTuning.SlideCost = 20f`.
    - `bool Stamina.TrySpendSlide()` works like `TrySpendJump`.
  - `sealed class SlideTuning`:

    | Field | Default |
    |---|---|
    | `MinStartSpeed` | 5f |
    | `Kick` | 1.0f m/s |
    | `Friction` | 4f m/s² |
    | `EndSpeed` | 1.4f |
    | `MaxSeconds` | 1.2f |
    | `NoiseSeconds` | 0.6f |
  - `static class SlideRules`:
    - `bool CanStart(float speed, Gait gait, SlideTuning t)`: requires `gait == Sprint && speed >= MinStartSpeed`.
    - `Planar Start(Planar velocity, SlideTuning t)`: adds `Kick` along the velocity.
    - `Planar Step(Planar velocity, float dt, SlideTuning t)`: removes `Friction*dt` from the speed and keeps the direction.
    - `bool Ended(Planar velocity, float elapsed, SlideTuning t)`.
  - Crouch top speed is a runtime field, `PlayerController.CrouchSpeed = 1.4f`.

- [ ] **Step 1: Write failing tests**
  - `CatchRulesTests`:
    - `StandingOniCatchesCrouchedPlayer`: `InReach(1f, 1.4f, 0.8f, 2.0f, 0f, 1.1f)` is true.
    - `StandingOniMissesSlidingPlayer`: `InReach(1f, 1.4f, 0.8f, 2.0f, 0f, 0.6f)` is false.
    - `CrouchedOniCatchesSlidingPlayer`: the band is scaled by `Oni().Scale(1.1f)`, so true.
    - `OutOfReachIsNeverCaught`: `InReach(1.5f, 1.4f, 0f, 3f, 0f, 1.8f)` is false.
  - `SlideRulesTests`:
    - `CannotSlideBelowStartSpeed`: speed 4.9 with `Sprint` is false.
    - `CannotSlideWithoutSprint`: speed 6 with `Run` is false.
    - `StartAddsKick`: (6,0) becomes length 7.
    - `FrictionSlowsAlongDirection`: (7,0), dt 0.5, gives (5,0).
    - `EndsBelowEndSpeedOrAfterMaxSeconds`.
  - `StaminaTests`:
    - `CrouchedMovingResolvesToCrouch`.
    - `CrouchRegensLikeWalk`.
    - `SlideCostsTwenty`.
    - `SlideRefusedWhenEmpty`.

- [ ] **Step 2: Run them and see them fail** (compile error).

- [ ] **Step 3: Implement**

- [ ] **Step 4: Run them and see them pass**

  Run the EditMode suite. All existing `StaminaTests` must still pass.

- [ ] **Step 5: Commit** with message `Add catch height, crouch gait and slide rules`.

---

### Task 3: Input frame and bindings

**Files:**
- Modify:
  - `Assets/Scripts/Core/Input/IPlayerInput.cs`
  - `Assets/Scripts/Runtime/KeyboardMouseInput.cs`
  - `Assets/Scripts/Runtime/GamepadInput.cs`
  - `Assets/Tests/PlayMode/ScriptedPlayerInput.cs`
- Test: `Assets/Tests/PlayMode/GamepadInputTests.cs` (add cases)

**Interfaces:**
- Produces new `PlayerInputFrame` fields:
  - `bool Crouch`: the toggle edge, pressed this frame.
  - `bool LeanLeft`, `bool LeanRight`: held.
- Bindings:
  - Keyboard: `Crouch = GetKeyDown(C)`, `LeanLeft = GetKey(Q)`, `LeanRight = GetKey(E)`. `Peek = GetKey(E)` stays.
  - Pad: `Crouch = buttonEast.wasPressedThisFrame`, `LeanLeft = dpad.left.isPressed`, `LeanRight = dpad.right.isPressed`.
- `ScriptedPlayerInput.Read` clears `Current.Crouch` after one read, like `Jump`.

- [ ] **Step 1: Write a failing test**

  Add `PadEastTogglesCrouchAndDpadLeans` to `GamepadInputTests`. Follow the existing virtual-pad pattern in that file: press `buttonEast` and `dpad/right`. Assert `Crouch` is true on the first frame and false on the next, and `LeanRight` is true while held.

- [ ] **Step 2: Run it and see it fail**

  Run: PlayMode `-testFilter GamepadInputTests`.

- [ ] **Step 3: Implement** the bindings above.

- [ ] **Step 4: Run it and see it pass**

- [ ] **Step 5: Commit** with message `Read crouch and lean input`.

---

### Task 4: Player crouch, headroom and posed sight points

**Files:**
- Modify:
  - `Assets/Scripts/Runtime/PlayerController.cs`
  - `Assets/Scripts/Runtime/OniController.cs` (`IsWalledOff`, `EvaluateSight` read the new points)
- Test: `Assets/Tests/PlayMode/PostureTests.cs` (new; class name `PostureTests` lives in the PlayMode assembly, so no clash)

**Interfaces:**
- Consumes:
  - `PostureState`, `BodySpec.Scale` (Task 1).
  - `GaitRules.Resolve(..., crouched)` (Task 2).
  - `frame.Crouch` (Task 3).
- Produces on `PlayerController`:
  - `PostureState PostureState { get; }`, `Posture Posture => PostureState.Target`.
  - `float CurrentHeight => PostureState.Height`.
  - `Vector3 SightPoint`: world point = feet + up × `SightTargetHeight*Scale(CurrentHeight)` + lean offset (zero until Task 6).
  - `Vector3 ChestPoint`: feet + up × `ChestHeight*Scale(CurrentHeight)`.
  - `float Headroom()`: free height above the feet, capped at `Body.Height`. Measure it with an overlap or capsule check from the feet that ignores this player's own colliders and triggers.
  - `public float CrouchSpeed = 1.4f`.
- Behavior:
  - `frame.Crouch` toggles `Stand`↔`Crouch`.
  - Each frame:
    1. `PostureState.Tick(dt, Headroom())`.
    2. Resize the `CharacterController` (`height`, `center`) and the camera local y to the current posed values. Keep the feet planted: the bottom of the capsule stays at the same world y.
  - Crouched:
    - Gait resolves to `Crouch` or `Idle`.
    - Top speed is `CrouchSpeed`. Sprint and run are ignored.
    - `NoiseLevel` is 0.05 while moving, like walking.
  - `Teleport` calls `PostureState.Snap(Stand)` and re-sizes immediately.
  - `ApplyBody` keeps working and sizes to `CurrentHeight`.
  - `OniController`:
    - `IsWalledOff` uses `target.Controller.ChestPoint`.
    - `EvaluateSight` uses `target.Controller.SightPoint`.

- [ ] **Step 1: Write failing PlayMode tests** (load the scene like `PeekTests.Setup`, disable onis, use `ScriptedPlayerInput`, `Time.captureFramerate = 60`):
  - `CrouchToggleLowersAndRaisesBody`: send `Crouch` once, wait 30 frames, and assert the `CharacterController.height` is 1.1 (±0.02) and the camera local y is about 1.65×1.1/1.8. Send it again, wait 30 frames, and assert 1.8.
  - `CrouchedPlayerMovesSlowly`: crouch, then hold forward with `Sprint` held for 90 frames. Assert the planar speed is ≤ 1.45 and `CurrentGait == Gait.Crouch`.
  - `CannotStandUnderLowRoof`:
    1. Spawn a test roof cube (collider, bottom at 1.2 m) over the player while crouched.
    2. Toggle stand and wait 60 frames.
    3. Assert the height is ≤ 1.2.
    4. Remove the roof, call `Physics.SyncTransforms()`, wait 60 frames, and assert the height is 1.8.
  - `OniCannotSeeCrouchedPlayerBehindCrate`:
    1. Put a 1.2 m box between the oni's eye and the player.
    2. Standing: assert `oni.EvaluateSight(rig)` is true.
    3. Crouched (after 30 frames and `SyncTransforms`): assert it is false.

- [ ] **Step 2: Run them and see them fail**

  Run: PlayMode `-testFilter HideNSeek.Tests.PostureTests`.

- [ ] **Step 3: Implement**

- [ ] **Step 4: Run them and see them pass**, then run the whole PlayMode suite. Peek, door, inertia and stamina tests must stay unchanged.

- [ ] **Step 5: Commit** with message `Let the player crouch`.

---

### Task 5: Player slide

**Files:**
- Modify:
  - `Assets/Scripts/Runtime/PlayerController.cs`
  - `Assets/Scripts/Runtime/GrayboxAudio.cs` (`PlaySlide()`, procedurally synthesized like `PlayLand`)
- Test: `Assets/Tests/PlayMode/SlideTests.cs`

**Interfaces:**
- Consumes: `SlideRules`, `SlideTuning`, `Stamina.TrySpendSlide` (Task 2), and `PostureState` (Task 4).
- Produces on `PlayerController`:
  - `public SlideTuning Slide = new SlideTuning()`.
  - `bool IsSliding`.
  - `bool IsSlideNoisy`: true for `NoiseSeconds` after the start.
  - `NoiseLevel` returns 1 while `IsSlideNoisy`.
  - `WasMovingRecently` is set during the slide.
- Behavior:
  - Start condition: `frame.Crouch` while `SlideRules.CanStart(planar speed, CurrentGait)` and `TrySpendSlide()`. Otherwise `Crouch` is a plain toggle.
  - While sliding:
    - Posture is `Slide`, with a fast height change of 0.1 s.
    - Each frame: `planar = SlideRules.Step(...)`. There is no drive and no steering.
    - Walls still take carried speed via `KeepOnlyWhatMoved`.
  - On `Ended`: posture goes to `Crouch`, and the stand toggle obeys headroom.
  - `Teleport` and the frozen/paused branch clear the slide and snap to `Stand`.

- [ ] **Step 1: Write failing tests**
  - `SlideNeedsSprintSpeed`: crouch pressed while walking gives no slide and just crouches.
  - `SlideCarriesSpeedThenEndsCrouched`:
    1. Sprint 90 frames, then press `Crouch`.
    2. Assert `IsSliding` and height ≤ 0.65 within 10 frames.
    3. Within 1.3 s, assert `!IsSliding`, `Posture == Crouch` and height ≈ 1.1.
  - `SlideCostsStaminaAndMakesNoise`: the pool drops by 20 at the start (± regen of one frame), and `NoiseLevel == 1` right after.
  - `SlideEndingUnderRoofStaysCrouched` (Review Focus 1): slide into a roofed gap (roof bottom 1.2). After the slide, toggle stand, wait 60 frames, and assert the height is ≤ 1.2.
  - `ResetMidSlideStandsUp` (Review Focus 3): call `Teleport` mid-slide. Next frame assert `!IsSliding`, height 1.8, and planar speed 0.

- [ ] **Step 2: Run them and see them fail**

  Run: PlayMode `-testFilter SlideTests`.

- [ ] **Step 3: Implement**

- [ ] **Step 4: Run them and see them pass**

- [ ] **Step 5: Commit** with message `Let the player slide`.

---

### Task 6: Lean, merged with the door peek

**Files:**
- Modify: `Assets/Scripts/Runtime/PlayerController.cs`
- Create: `Assets/Scripts/Runtime/PlayerLean.cs` (a component added in `GrayboxBootstrap.CreatePlayer` next to `PlayerPeek`)
- Test: `Assets/Tests/PlayMode/LeanTests.cs`

**Interfaces:**
- Consumes:
  - `frame.LeanLeft`/`LeanRight` (Task 3).
  - `PlayerPeek.Tick` return value: true means a door is held. In that case `LeanRight` is ignored that frame.
- Produces:
  - `PlayerLean` fields:

    | Field | Default |
    |---|---|
    | `Distance` | 0.45f |
    | `RollDegrees` | 12f |
    | `Seconds` | 0.15f |
  - `float PlayerLean.Amount`: −1 to 1.
  - `Vector3 PlayerLean.HeadOffset`: world offset applied to the camera and to `PlayerController.SightPoint`.
  - `bool PlayerLean.IsLeaning`.
- Behavior:
  - While leaning, movement input is zeroed and the body brakes under inertia.
  - The head offset is limited by a sphere cast (radius 0.15) from the unleaned head sideways, stopping 0.05 m before a hit. Ignore the player's own colliders.
  - Release returns to centre over `Seconds`.

- [ ] **Step 1: Write failing tests**
  - `LeanMovesCameraSideways`:
    1. Hold `LeanRight` 30 frames.
    2. Assert the camera has moved about 0.45 m along `transform.right`, and `SightPoint` has moved the same way.
    3. Release, wait 30 frames, and assert it is back.
  - `LeanStopsAtWall`: stand 0.5 m from a wall on the right and hold `LeanRight`. Assert the camera stays ≥ 0.1 m from the wall surface.
  - `LeaningBlocksMovement`: hold forward + `LeanLeft` for 60 frames. Assert the moved distance is < 0.1 m.
  - `EFacingDoorStillPeeks`: use the `PeekTests.StandBeforeDoor` setup and hold both `Peek` and `LeanRight` (what `E` sends). Assert `PlayerPeek.IsPeeking` and `!PlayerLean.IsLeaning`.
  - `OniSeesLeaningHeadPastCorner`: the player's body is hidden behind a pillar from the oni and the head leans out. Assert `EvaluateSight` is false before the lean and true while leaning.

- [ ] **Step 2: Run them and see them fail**

  Run: PlayMode `-testFilter LeanTests`.

- [ ] **Step 3: Implement**

- [ ] **Step 4: Run them and see them pass**, plus `PeekTests`.

- [ ] **Step 5: Commit** with message `Let the player lean around corners`.

---

### Task 7: Props: plan, spawn, register

**Files:**
- Create:
  - `Assets/Scripts/Core/Map/PropBox.cs`
  - `Assets/Scripts/Core/Map/PropPlanner.cs`
  - `Assets/Scripts/Runtime/GrayboxProps.cs`
- Modify:
  - `Assets/Scripts/Runtime/RoomMap.cs`
  - `Assets/Scripts/Runtime/GrayboxBootstrap.cs`
  - `Assets/Scripts/Runtime/OniController.cs` (`ResolveScenery` also pushes out of colliders named `Prop*`)
  - `Assets/Tests/PlayMode/SetUpFixture.cs`
- Test: `Assets/Tests/EditMode/PropPlannerTests.cs`, `Assets/Tests/PlayMode/PropTests.cs`

**Interfaces:**
- Produces:
  - `struct PropBox { float CenterX, CenterZ, HalfX, HalfZ, Bottom, Top; }`: world space, axis-aligned.
  - `enum PropKind { Crate, Pillar, LowPassage }`.
  - `static IReadOnlyList<PropBox> PropShapes.Boxes(PropKind kind, float x, float z, bool alongX)`. The shapes:

    | Kind | Boxes |
    |---|---|
    | Crate | 1.2×1.2 footprint, 0–1.2 m |
    | Pillar | 0.8×0.8, 0–4 m |
    | LowPassage | 2.4 m long, two side walls 0.3 m thick (0–1.5 m) leaving 1.2 m inner width, roof 0.3 m thick spanning both walls (1.2–1.5 m) |
  - `struct PlannedProp { RoomId Room; PropKind Kind; float OffsetX, OffsetZ; bool AlongX; }`.
  - `static List<PlannedProp> PropPlanner.Plan(IMapLayout layout, IEnumerable<RoomId> keepEmpty, IRandom random, float spotRadius)`:
    - Each room not in `keepEmpty` gets 0–2 props.
    - Spots are toward hex corners at `spotRadius` (3.5) from the centre, so centre-to-door lines stay clear. Derive the corner directions from `HoneycombLayout.EdgeOffsets` (a corner lies between two adjacent edge directions).
    - At least one `LowPassage` and one `Crate` appear somewhere on the map.
  - `RoomMap`:
    - `IReadOnlyList<PropBox> PropsIn(RoomId room)`.
    - `void AddProp(RoomId room, PropBox box)`.
    - `int PropVersion`: incremented on every add.
  - `static GameObject GrayboxProps.Spawn(PropKind kind, Vector3 position, bool alongX, RoomMap map, Material material)`:
    - Creates one `BoxCollider` cube per box, named `Prop_<Kind>`, on layer `GrayboxLayers.TallWall`, plus `MapWall` low copies.
    - Registers the boxes with the room `map.Nearest(position)`.
  - `public static bool GrayboxBootstrap.PropsEnabled = true`:
    - When true, `Build` plans with a seed derived from the run seed and spawns the props.
    - `keepEmpty` = the player spawn room, the exit room, and the oni start rooms.
    - `PlayModeSetUp.SkipTheMenu` sets it to false, and `RestoreTheMenu` sets it back to true, so existing tests see empty rooms.

- [ ] **Step 1: Write failing tests**
  - EditMode `PropPlannerTests`:
    - `SameSeedSamePlan`.
    - `KeepEmptyRoomsGetNoProps` (Review Focus 4).
    - `PlanHasAPassageAndACrate`: over 20 seeds.
    - `PropsStayOffCentreToDoorLines`: for every planned box and every room edge direction, the segment from the room centre to the edge midpoint does not intersect the box footprint inflated by 0.45.
    - `LowPassageShape`: the inner gap is 1.2, and the roof bottom is 1.2.
  - PlayMode `PropTests`:
    - `PropsSpawnWhenEnabled`: set `PropsEnabled = true` before loading, assert `Prop_*` colliders exist and that `map.PropsIn` totals match. Reset the flag in `TearDown`.
    - `OniIsPushedOutOfCrate`: place the oni overlapping a spawned crate and wait 2 frames. Assert there is no overlap.

- [ ] **Step 2: Run them and see them fail**

  Run: EditMode `-testFilter PropPlannerTests`, PlayMode `-testFilter PropTests`.

- [ ] **Step 3: Implement**

- [ ] **Step 4: Run them and see them pass**, plus the whole PlayMode suite (props are off there, so nothing changes).

- [ ] **Step 5: Commit** with message `Place crates, pillars and low passages in rooms`.

---

### Task 8: Core room navigation grid

**Files:**
- Create: `Assets/Scripts/Core/Map/RoomNavGrid.cs`
- Test: `Assets/Tests/EditMode/RoomNavGridTests.cs`

**Interfaces:**
- Consumes: `PropBox` (Task 7).
- Produces `sealed class RoomNavGrid`:
  - `RoomNavGrid(float centerX, float centerZ, float halfExtent, IReadOnlyList<PropBox> props, float bodyRadius, float standHeight, float crouchHeight, float cellSize = 0.25f)`. The grid covers the square `centre ± halfExtent`. Points outside it are free.
  - Per cell:
    - `clearance` = the lowest `Bottom` among boxes whose footprint, inflated by `bodyRadius`, covers the cell centre. A box with `Bottom <= 0.3` makes clearance 0.
    - The cell is blocked if `clearance < crouchHeight`.
    - The cell needs a crouch if `clearance < standHeight`.
  - `bool StraightClear(float ax, float az, float bx, float bz)`: true when no blocked or crouch cell lies on the segment (sampled every half cell).
  - `bool NextWaypoint(float fromX, float fromZ, float toX, float toZ, out float wx, out float wz)`:
    1. If `StraightClear`, returns the target.
    2. Otherwise runs 8-neighbour A* (crouch cells cost ×2) to the target cell, or, if it is blocked or unreachable, to the reachable cell nearest the target.
    3. Returns the furthest path point that is `StraightClear` from the start.
    4. Returns false only if the start cell itself is blocked and no free neighbour exists.
  - `bool NeedsCrouch(float x, float z, float lookAhead)`: true if any crouch cell lies within `lookAhead` of the point.
  - `float ClearanceAt(float x, float z)`.

  A path cost hook for later route choices is not needed now (YAGNI). The next design will add one.

- [ ] **Step 1: Write failing tests**
  - `EmptyRoomGoesStraight`: no props, so the waypoint equals the target.
  - `RoutesAroundCrate`: a crate on the line, so the waypoint differs from the target, and both legs avoid the inflated crate.
  - `PassageNeedsCrouchForOniFits`: radius 0.45, stand 2.2, crouch 1.1, a passage on the line. The route goes through the passage (the waypoint sits inside its mouth) and `NeedsCrouch` is true at the mouth.
  - `TooBigBodyRoutesAround`: radius 0.7, the same passage. The waypoint avoids the passage interior. If the target is inside the passage, the waypoint stops at the nearest reachable cell outside.
  - `TooTallCrouchCannotEnter`: crouch height 1.3 treats the passage cells as blocked.
  - `TargetOutsideGridIsFree`.

- [ ] **Step 2: Run them and see them fail**

  Run: EditMode `-testFilter RoomNavGridTests`.

- [ ] **Step 3: Implement**

- [ ] **Step 4: Run them and see them pass**

- [ ] **Step 5: Commit** with message `Add a per-room navigation grid`.

---

### Task 9: Oni steering, crouching and height catch

**Files:**
- Modify: `Assets/Scripts/Runtime/OniController.cs`
- Test: `Assets/Tests/PlayMode/OniPostureTests.cs`

**Interfaces:**
- Consumes:
  - `RoomNavGrid` (Task 8), `RoomMap.PropsIn`/`PropVersion` (Task 7).
  - `PostureState`, `BodySpec.Scale` (Task 1), `CatchRules.InReach` (Task 2).
  - `PlayerController.CurrentHeight` (Task 4).
- Produces on `OniController`:
  - `PostureState PostureState`, `float CurrentHeight`.
  - `public float CrouchSpeedFactor = 0.4f`.
  - Waypoint replan every 0.2 s.
- Behavior:
  - **Grid cache:** a grid per room, built lazily and rebuilt when `PropVersion` changes. Built with `Body.Radius`, `Body.Height`, `Body.CrouchHeight` and `halfExtent = room.Size + 1`.
  - **Waypoints:** in `MoveToward`, the target passes through `grid.NextWaypoint` for the current room. With no props, `StraightClear` returns the target, so behavior is identical to today.
  - **Feet stay planted:** the pivot y becomes feet + `CurrentHeight/2`, where feet = start y − `Body.Height/2`, captured in `ResetOni`.
    - `EyePosition` uses `EyeHeight*Scale(CurrentHeight)`.
    - The `bodyShape` capsule and `ResolveScenery` use `CurrentHeight`.
  - **Crouch target** is `Crouch` if any of these hold:
    - (a) `grid.NeedsCrouch(pos, Body.Radius + 0.3)` on the way to the waypoint;
    - (b) the overhead clearance at the position is below `Body.Height`;
    - (c) the pursued player is within `CatchReach + 0.5`, not walled off, and the player's top (`feet + CurrentHeight`) is below the standing grab bottom.
  - **Standing up:** only when none apply and the clearance is ≥ `Body.Height + 0.3` (Review Focus 2).
  - **Crouched speed:** multiplied by `CrouchSpeedFactor`.
  - **`TryCatch`:** uses `CatchRules.InReach` with grab band = feet + `GrabLow/High*Scale(CurrentHeight)`, and target = the player's feet to feet + `CurrentHeight`.
  - **`ResetOni`:** `PostureState.Snap(Stand)`.

- [ ] **Step 1: Write failing PlayMode tests** (props off globally; each test spawns its own with `GrayboxProps.Spawn`; one oni enabled):
  - `StandingOniCatchesCrouchedPlayer`: crouched player 1.0 m in front of a standing oni, which pursues. Assert `Health` drops within 1 s.
  - `SlidingPastStandingOniIsNotCaught`: the player sprints, then slides past the oni at 0.9 m lateral distance, with the oni held `enabled = false` until the slide starts. Assert no damage during the slide.
  - `OniCrouchesIntoPassageAndCatches`: the player is crouched in the middle of a passage, and the oni starts 4 m from its mouth, pursuing. Within 6 s assert:
    - `oni.CurrentHeight <= 1.15` at some frame;
    - damage taken;
    - the oni never overlaps a `Prop_*` collider (check each frame with `OverlapCapsule`).
  - `OniSteersAroundCrate`: a crate between the oni and a standing player across the room. Within 6 s the oni gets within 1.4 m, and its position is never inside the inflated crate.
  - `TooBigOniStaysOutOfPassage`: `oni.Body.Radius = 0.7` before `Setup` is re-run (or a reflected re-setup); the player is in the passage. Over 6 s:
    - the oni never enters the passage footprint;
    - `oni.Velocity` is non-zero at least once each second (it never idles).
  - `OniPostureDoesNotFlicker` (Review Focus 2): the oni sits at the passage mouth for 2 s. Its posture target changes at most twice.
  - `EmptyRoomChaseUnchanged`: no new code is needed. Run `OniChaseTests`, `InertiaPlayTests`, `OniSpeedTests` and `OniDoorDragTests` unchanged as the guard.

- [ ] **Step 2: Run them and see them fail**

  Run: PlayMode `-testFilter OniPostureTests`.

- [ ] **Step 3: Implement**

- [ ] **Step 4: Run them and see them pass**, then run the whole PlayMode suite. Every existing test must pass unchanged. If one does not, stop and report: do not edit it.

- [ ] **Step 5: Commit** with message `Oni steers around props and crouches through passages`.

---

### Task 10: Pose, views, docs, full run and build

**Files:**
- Modify:
  - `Assets/Scripts/Core/Character/CharacterPose.cs` (add `Posture Posture; float Height;`)
  - `Assets/Scripts/Runtime/GrayboxCharacterView.cs` (scale the capsule y and position to `pose.Height`; scale the oni eyes with it)
  - `PlayerController.SendPose` and `OniController.SendPose` (fill the new fields)
  - `docs/design/decisions.md` (D-042, under 已確認, above `## 暫緩`)
  - `docs/design/backlog.md` (a new B-013, 魔王的鑽洞博弈, quoting 「可以鑽，但是不一定跟著鑽，這是一場博弈」)
  - `CLAUDE.md`
  - `.opencode/skills/unity-graybox/SKILL.md`
- Test: `Assets/Tests/PlayMode/CharacterViewTests.cs` (add cases), `Assets/Tests/EditMode/CharacterPoseTests.cs` (add cases)

**Interfaces:**
- Consumes: everything above.

- [ ] **Step 1: Write failing tests**
  - EditMode `PoseCarriesPostureAndHeight`.
  - PlayMode `CrouchedMarkerShrinks`: player 1 crouches, and its `PlayerMarker` shape's world height is about 1.1.
  - PlayMode `SecondPlayerCrouchesOnPad` (Review Focus 5): with `PlayerCount = 2`, give player 2 a `ScriptedPlayerInput` with `Crouch`. Only player 2's height drops, and player 2's marker shrinks on layer 9.

- [ ] **Step 2: Run them and see them fail**

  Run: EditMode `-testFilter CharacterPoseTests`, PlayMode `-testFilter CharacterViewTests`.

- [ ] **Step 3: Implement** the pose fields and view scaling.

- [ ] **Step 4: Run them and see them pass**

- [ ] **Step 5: Update the docs**
  - **D-042:** posture heights; crouch dodges sight and not the catch; the slide goes under the standing grab and costs stamina and noise; the oni crouches and steers; body size decides fit; bindings. Note any changed existing test and why, as D-040 does.
  - **CLAUDE.md and SKILL.md:** one bullet each on posture, `RoomNavGrid` and props, the `PropsEnabled` test switch, and the controls.

- [ ] **Step 6: Run the full suite**

  Run EditMode, then PlayMode. Expected: `failed="0"` on both.

- [ ] **Step 7: Regenerate the scene and build the Mac app**

  Run `GrayboxSceneBuilder.Build`, then `GrayboxMacBuilder.Build`. Expected: the log shows `Build Finished, Result: Success.`

- [ ] **Step 8: Commit** with message `Show posture on characters and document crouch, lean and slide`.
