# Oni Own Minds and Passage Game Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Each oni thinks only from its own senses. An oni that saw or heard the player in a low passage chooses to follow or to flank to the far mouth, biased by what it has seen that player do. Oni footsteps (and, in local coop, split left/right ears) let players read that choice.

**Architecture:**
- Runtime stops sharing one `OniIntel`: each `OniBrain` owns a private one. That path already exists when `intel == null`.
- Passages become first-class terrain: Core `PassageInfo`, registered in `RoomMap`, laid along X so both mouths open into the room.
- A Core `PassageGame` state machine holds one oni's plan:
  - It is started by the runtime from its own perception and ended by perception outside the passage.
  - It updates per-oni `PassageHabits` inside that oni's `OniIntel`.
- `OniController` executes the plan. A flank routes standing-only via a new `RoomNavGrid` option.
- `OniFootsteps` plays steps:
  - Single player: one 3D source.
  - Local coop: per-player 2D sources panned with Core `SplitAudio`. `OniBreath` gets the same split.

**Tech Stack:** Unity 6000.3.10f1, C#, NUnit EditMode/PlayMode.

**Spec:** `docs/superpowers/specs/2026-10-24-oni-own-minds-and-passage-game-design.md`

## Global Constraints

- Core has no `UnityEngine`. Randomness only through `IRandom`, with each oni's own seeded random.
- No oni reads a player's real position for decisions, nor another oni's memory. An ally counts only through this oni's own `VisionCone` plus a clear ray.
- Every waiting state times out. An oni never idles.
- Starting numbers (all tunable fields):

  | Number | Value |
  |---|---|
  | Flank wait | 4 s |
  | Stand-off outside a mouth | 1.0 m |
  | Passage zone margin past each mouth | 1.0 m |
  | Oni crouched top speed | 1.0 m/s |
  | Footsteps inaudible beyond | 18 m |
  | Passage spot radius | 4.4 m |
- Local coop: player 1 hears oni sounds in the left speaker (pan −1..0) and player 2 in the right (0..1). Single player stays plain 3D.
- Changed existing tests must be listed in D-043/D-044 with the reason, as D-040 did.
- Run Unity one instance at a time. Test helper:

  ```bash
  $U -batchmode -nographics -projectPath "$(pwd)" -runTests -testPlatform <EditMode|PlayMode> [-testFilter X] -testResults r.xml -logFile t.log
  ```

  Pass means `failed="0"`.

## Review Focus

1. **A flanking oni whose far mouth is blocked** (the planner keeps mouths clear, but a test-spawned crate could block one): it must time out into Follow rather than grind. Test in Task 6.
2. **The player leaves the passage while the oni is mid-follow, and the oni loses them:** the game must end into normal search, not loop. Test in Task 6 (`LosingThePlayerEndsTheGame`).
3. **Round reset during a flank:** plan cleared, habits cleared, oni standing. Test in Task 6.
4. **Two onis both trigger at once:** each decides alone. A visible ally changes the decision only through sight. Test in Task 6.
5. **Muted audio and two-player audio:** footsteps respect `GrayboxAudio.Muted`, and split sources exist only when `PlayerCount == 2`. Test in Task 7.

---

### Task 1: Each oni keeps its own memory

**Files:**
- Modify:
  - `Assets/Scripts/Runtime/GrayboxBootstrap.cs` (`CreateOnis`: no `OniDirector`; pass `intel: null`)
  - `Assets/Scripts/Runtime/GrayboxGame.cs` (drop `Director` field and its reset/destroy)
  - `Assets/Scripts/Core/Ai/OniBrain.cs` (expose `public OniIntel Intel => intel;`)
  - `Assets/Scripts/Runtime/OniController.cs` (expose `public OniIntel Intel => brain?.Intel;`)
  - `Assets/Tests/PlayMode/AmbushTests.cs`, `Assets/Tests/PlayMode/BreathTests.cs` (read `oni.Intel` instead of `game.Director.Intel`)
  - `Assets/Tests/EditMode/OniSimulationTests.cs` (add the two-oni find comparison)
- Delete: `Assets/Scripts/Runtime/OniDirector.cs` (+ `.meta`)
- Test: `Assets/Tests/PlayMode/OwnMindTests.cs`

**Interfaces:**
- Produces:
  - `OniBrain.Intel`, `OniController.Intel`. Each oni's intel is distinct, and `ResetOni` → `brain.Reset` clears it (the existing `ownsIntel` path).
  - `OniIntel` keeps its claim and ambusher-rotation code. It is inert with one oni per intel and still used by the shared baseline in the simulation.

- [ ] **Step 1: Write failing tests**
  - PlayMode `OwnMindTests`:
    - `EachOniHasItsOwnIntel`: `onis[0].Intel != onis[1].Intel`, and neither is null.
    - `OneOnisSightingLeavesTheOtherUnmoved`: `onis[0].Intel.ReportSeen(new RoomId(2,2))`. Assert `onis[0].Intel.Belief[(2,2)] > 0.5` and `onis[1].Intel.Belief[(2,2)] < 0.2`.
    - `ResetRoundClearsEveryOnisMemory`: report seen on both, `game.ResetRound()`, and both are uniform at 1/16 ±0.01.
  - EditMode `OniSimulationTests.TwoOnisFindTimeSharedVersusOwn`:
    - Two brains on the abstract honeycomb (same perception rule as `FindTime`), 300 games.
    - Variant A: one shared `OniIntel` advanced once per tick.
    - Variant B: `intel: null` each.
    - `TestContext.WriteLine("SIM two onis: shared X s, own Y s, ratio R")`.
    - Assert only that both averages are < the 300 s cap (they find someone). This test reports, it does not tune.
  - Update `AmbushTests.ResetRoundClearsBeliefHabitsAndAmbush` and both `BreathTests` uses to `onis[i].Intel`. In `BreathTests`, advance every oni's intel by 30 s.

- [ ] **Step 2: Run them and see them fail**

  Run: PlayMode `-testFilter OwnMindTests`, EditMode `-testFilter TwoOnisFindTimeSharedVersusOwn`.
  Expected: compile error (`Intel` not defined).

- [ ] **Step 3: Implement**

  Remove `OniDirector` usage and the file. `GrayboxGame.ResetRound` already resets each oni.

- [ ] **Step 4: Run them and see them pass**

  Then run the whole EditMode and PlayMode suites. `OnlyOneOniAmbushesAtATimeAndTheyTakeTurns` still tests the shared `OniIntel` and stays green. Record the SIM line.

- [ ] **Step 5: Commit** with message `Give every oni its own memory`.

---

### Task 2: Passages lie along X and are registered terrain

**Files:**
- Create: `Assets/Scripts/Core/Map/PassageInfo.cs`
- Modify:
  - `Assets/Scripts/Core/Map/PropPlanner.cs` (passages get `AlongX = true` at spot radius `PassageSpotRadius = 4.4f`)
  - `Assets/Scripts/Runtime/RoomMap.cs` (`Passages`)
  - `Assets/Scripts/Runtime/GrayboxProps.cs` (register on `LowPassage`)
- Test: `Assets/Tests/EditMode/PassageInfoTests.cs`, add to `Assets/Tests/EditMode/PropPlannerTests.cs`, add to `Assets/Tests/PlayMode/PropTests.cs`

**Interfaces:**
- Produces:
  - `struct PassageInfo { float CenterX, CenterZ; bool AlongX; float HalfLength, HalfWidth; }`.
    - `HalfLength = PropShapes.PassageLength/2`.
    - `HalfWidth = PassageInnerWidth/2 + PassageWallThickness`.
    - Methods:

      | Method | Returns |
      |---|---|
      | `void Mouth(int end, float standOff, out float x, out float z)` | Point on the axis, `HalfLength + standOff` past centre. End 0 is the negative side, end 1 the positive. |
      | `int NearerMouth(float x, float z)` | The end nearer the point |
      | `bool InZone(float x, float z, float margin)` | Inside the footprint extended `margin` past both mouths along the axis (not sideways) |
  - `RoomMap`:
    - `IReadOnlyList<PassageInfo> Passages`.
    - `void AddPassage(PassageInfo info)` increments `PropVersion`.
    - `int PassageAt(float x, float z, float margin)`: index or −1.
  - `GrayboxProps.Spawn(PropKind.LowPassage, …)` calls `map.AddPassage`.

- [ ] **Step 1: Write failing tests**
  - EditMode `PassageInfoTests`:
    - `MouthsSitPastEachEnd`: along X at (0,0), stand-off 1, gives mouth 0 at (−2.2, 0) and mouth 1 at (2.2, 0).
    - `ZoneCoversInsideAndJustPastTheMouths`: (0,0), (1.9,0) are in with margin 1; (2.5,0), (0,1.2) are out.
    - `NearerMouthPicksTheCloserEnd`.
  - `PropPlannerTests`:
    - `PassagesLieAlongX`: every `LowPassage` has `AlongX` and `|OffsetZ| ≈ 4.4`.
    - The existing `PropsStayOffCentreToDoorLines` must still pass.
    - New `PassageMouthsStayInsideTheRoom`: both mouth points at stand-off 1, inflated by 0.45, lie within the hex apothem 6.5 − 0.25.
  - PlayMode `PropTests.SpawningAPassageRegistersIt`: `map.Passages.Count == 1`, and `PassageAt(centre)` is 0.

- [ ] **Step 2: Run them and see them fail**

  Expected: compile error, then `PassagesLieAlongX` fails.

- [ ] **Step 3: Implement**

- [ ] **Step 4: Run them and see them pass**

  Run the EditMode `PropPlannerTests` and `PassageInfoTests`, and PlayMode `PropTests`.

- [ ] **Step 5: Commit** with message `Lay passages across corners and register them`.

---

### Task 3: Standing-only routes

**Files:**
- Modify: `Assets/Scripts/Core/Map/RoomNavGrid.cs`
- Test: `Assets/Tests/EditMode/RoomNavGridTests.cs`

**Interfaces:**
- Produces new overloads (the existing ones call them with `true`):
  - `bool StraightClear(float ax, float az, float bx, float bz, bool allowCrouch)`
  - `bool NextWaypoint(float fromX, float fromZ, float toX, float toZ, bool allowCrouch, out float wx, out float wz)`
  - With `allowCrouch == false`, crouch cells count as blocked.

- [ ] **Step 1: Write the failing test**

  `StandingOnlyRouteGoesAroundThePassage`:
  - Passage along X at (0,0).
  - From (−4, 0) to (4, 0) standing-only: `StraightClear(…, false)` is false, and the waypoint has `|z| > 0.9`.
  - With `allowCrouch` true it is straight.

- [ ] **Step 2: Run it and see it fail** (compile error).

- [ ] **Step 3: Implement**

- [ ] **Step 4: Run it and see it pass**

  Run all `RoomNavGridTests`.

- [ ] **Step 5: Commit** with message `Let a route forbid crawling`.

---

### Task 4: Core passage game and habits

**Files:**
- Create: `Assets/Scripts/Core/Ai/PassageGame.cs`
- Modify: `Assets/Scripts/Core/Ai/OniIntel.cs` (`PassageHabits Passages { get; }`, cleared in `Reset`)
- Test: `Assets/Tests/EditMode/PassageGameTests.cs`

**Interfaces:**
- Produces:
  - `enum PassagePlan { None, Follow, Flank }`.
  - `enum AllySeen { None, InPassage, AtFarMouth }`.
  - `sealed class PassageTuning { float WaitSeconds = 4f; float StandOff = 1f; float ZoneMargin = 1f; }`.
  - `sealed class PassageHabits`:
    - `void Record(int playerId, bool through)`, `int Through(int id)`, `int Reverse(int id)`.
    - `double FlankChance(int playerId) => (through + 1) / (through + reverse + 2.0)`.
    - `void Reset()`.
  - `sealed class PassageGame`:
    - `PassageGame(PassageTuning t)`.
    - Properties:

      | Property | Meaning |
      |---|---|
      | `PassagePlan Plan` | Current plan |
      | `int Passage` | Index of the passage in play |
      | `int PlayerId` | Player being played against |
      | `int EntryMouth`, `int FarMouth` | `FarMouth = 1 - EntryMouth` |
      | `float Waited` | Seconds waited at the far mouth |
    - `bool Active => Plan != None`.
    - `PassagePlan Begin(int passage, int playerId, int entryMouth, AllySeen ally, PassageHabits habits, IRandom random)`:
      - `ally == InPassage` → `Flank`; `AtFarMouth` → `Follow`.
      - Otherwise `Flank` if `random.NextFloat() < FlankChance`, else `Follow`.
      - Calling it while active returns the current plan unchanged.
    - `void Tick(float dt, bool atFarMouth)`: while `Flank` and `atFarMouth`, `Waited += dt`. At `WaitSeconds` the plan becomes `Follow`.
    - `void SeenOutside(int playerId, int nearerMouth, PassageHabits habits)`: if active and `playerId` matches, records `through = nearerMouth == FarMouth`, then `Plan = None`.
    - `void Clear()`.

- [ ] **Step 1: Write failing tests**
  - `NoHabitsIsAboutEven`: 2000 `Begin`/`Clear` draws, seed 1. The flank share is in [0.45, 0.55].
  - `GoingThroughMakesFlankingLikelier`: record through ×6 → `FlankChance` is 7/8. Over 2000 draws the share is > 0.8.
  - `ReversingMakesFollowingLikelier`: reverse ×6 gives share < 0.2.
  - `AllyInPassageMeansFlank` and `AllyAtFarMouthMeansFollow`: 50 draws each, always.
  - `BeginWhileActiveKeepsThePlan`.
  - `FlankTimesOutIntoFollow`: Tick(3.9, true) stays `Flank`; Tick(0.2, true) turns it into `Follow`. Ticks with `atFarMouth` false do not count.
  - `SeenOutsideRecordsAndEnds`:
    - Entry 0, seen nearer mouth 1 → `Through == 1` and the plan is `None`.
    - Entry 0, seen nearer mouth 0 → `Reverse == 1`.
    - Seeing another player id changes nothing.
  - `IntelResetClearsPassageHabits`.

- [ ] **Step 2: Run them and see them fail** (compile error).

- [ ] **Step 3: Implement**

- [ ] **Step 4: Run them and see them pass**

  Run the whole EditMode suite.

- [ ] **Step 5: Commit** with message `Add the passage game rules`.

---

### Task 5: Following oni is slower than a crawling player

**Files:**
- Modify: `Assets/Scripts/Runtime/OniController.cs` (`public float CrouchTopSpeed = 1.0f`; while `PostureState.IsLow`, pressing magnitude = `min(|pressing| * CrouchSpeedFactor, CrouchTopSpeed)`)
- Test: `Assets/Tests/PlayMode/OniPostureTests.cs` (add)

- [ ] **Step 1: Write the failing test**

  `CrouchedOniCreepsSlowerThanACrouchedPlayer`:
  - Use the `OniCrouchesIntoPassageAndCatches` setup with the player deeper.
  - Each frame the oni is at height ≤ 1.15, record its planar speed.
  - Assert the max is ≤ 1.05 and < `player.CrouchSpeed`.

- [ ] **Step 2: Run it and see it fail**

  Expected: max ≈ 1.8.

- [ ] **Step 3: Implement**

- [ ] **Step 4: Run it and see it pass**

  Run the whole `OniPostureTests` (the catch-in-passage test must still pass within its 8 s).

- [ ] **Step 5: Commit** with message `Crouched oni creeps slower than a player`.

---

### Task 6: Oni plays the passage game

**Files:**
- Modify: `Assets/Scripts/Runtime/OniController.cs`
- Test: `Assets/Tests/PlayMode/PassageGameTests.cs` (PlayMode assembly; the class is `PassagePlayTests` to avoid a clash with the EditMode class)

**Interfaces:**
- Consumes:
  - `PassageGame`, `PassageHabits` (Task 4).
  - `RoomMap.Passages`/`PassageAt` (Task 2).
  - `NextWaypoint(…, allowCrouch:false, …)` (Task 3).
  - `OniController.Intel` (Task 1).
- Produces on `OniController`:
  - `public PassageTuning Passage = new PassageTuning()`.
  - `PassageGame PassagePlay { get; }`.
- Behavior:
  - **Perception point.** Each `Observe`, for the pursued player, the oni stores that player's position as "last perceived" only when this oni perceives it:
    - `Visible`; or
    - within `CloseSenseRange` and not walled; or
    - `MovesAudibly` within `Tuning.NoisyHearingRange`; or
    - `IsLoudMoment` within `Tuning.LoudHearingRange`.
  - **Begin.** While `intent.State == Chase`, the last perceived point is in a passage zone (`PassageAt(…, Passage.ZoneMargin)`), and the game is not active:
    - Entry mouth = the mouth nearer the oni.
    - The ally is judged by this oni's sight of each other active oni (`GrayboxGame.Instance.Onis`), using `VisionCone` + a linecast to the ally's centre:
      - `InPassage` if the ally is in this passage's zone.
      - `AtFarMouth` if the ally is within 1.5 m of the far mouth point.
    - Call `Begin(..., Intel.Passages, ownRandom)`.
    - `ownRandom` = a `SeededRandom` derived in `Setup` from the oni's random.
  - **Follow.** Move (through `MoveToward`, crouch allowed) to the entry mouth, then to the far mouth. If the player is visible, pursue them directly as usual. Reaching the far mouth with nothing seen ends the game (`Clear`), and the brain takes over.
  - **Flank.**
    - Move standing-only (Task 3 overload) to the far mouth point at `StandOff`.
    - Once within 0.4 m, face the mouth and press nothing, but turn.
    - `Tick(dt, atFarMouth)` runs every frame. On timeout the oni follows from the far end: the entry mouth becomes the far one, and it crawls back through.
  - **End.** The oni perceives the player outside every passage zone → `SeenOutside(…)` → normal brain movement.
  - **Override.** The game overrides `Move(intent)` only while active and the intent is not `PursueDirect` with a visible target.
  - **Reset.** `ResetOni` calls `PassagePlay.Clear()`.

- [ ] **Step 1: Write failing PlayMode tests**

  Setup:
  - Props off; one passage spawned along X at the room centre.
  - Player crouched just inside its −X mouth.
  - Oni 4 m west on the axis, chasing (it sees the player first).

  Tests:
  - `NoGameWithoutPerception`: the oni faces away, and the player is behind a wall from it. Over 3 s, `PassagePlay.Active` stays false.
  - `SeeingThePlayerGoInStartsAGame`: within 2 s `PassagePlay.Active`, and the plan is `Follow` or `Flank`.
  - `AFlankingOniWaitsAtTheFarMouth`:
    - Seed the habits through ×20, so a flank is near certain, or force with `Begin` via the ally rule.
    - Within 4 s the oni stands within 0.5 m of mouth 1's stand-off point, and its height stays ≥ 2.1 the whole way (standing-only route).
  - `FlankTimesOutIntoFollow` (Review Focus 1, a crate also blocks the far mouth):
    - The player stays hidden.
    - Within `WaitSeconds + 3` s the plan is `Follow`.
    - `oni.Velocity` is non-zero at some frame after the timeout.
  - `SeeingAnAllyInThePassageMeansFlank` (Review Focus 4):
    - The second oni is placed inside the passage, visible to the first.
    - The first oni's plan is `Flank`, 5 runs out of 5 (reloading the scene each time is too slow, so run it once with a `[Repeat]`-free loop of 5 `Clear`/re-trigger cycles).
  - `LosingThePlayerEndsTheGame` (Review Focus 2):
    - Teleport the player to another room after the game starts.
    - Within `WaitSeconds + 5` s, `PassagePlay.Active` is false, and the oni's intent is not `Hold`.
  - `ResetDuringFlankClearsIt` (Review Focus 3): during a flank, `game.ResetRound()`. Next frame `!PassagePlay.Active`, `Intel.Passages.Through(0) == 0`, and the oni is standing.
  - `EmergingAtTheFarEndRecordsThrough`:
    - Teleport the player to just outside mouth 1, visible to the oni.
    - Next frames: `Intel.Passages.Through(playerId) == 1`, and the game ends.

- [ ] **Step 2: Run them and see them fail**

  Run: PlayMode `-testFilter PassagePlayTests`. Expected: compile error, then failures.

- [ ] **Step 3: Implement**

- [ ] **Step 4: Run them and see them pass**, then run the whole PlayMode suite.

- [ ] **Step 5: Commit** with message `Oni follows or flanks a player in a passage`.

---

### Task 7: Oni footsteps and split ears

**Files:**
- Create:
  - `Assets/Scripts/Core/Rules/SplitAudio.cs`
  - `Assets/Scripts/Runtime/OniFootsteps.cs`
  - `Assets/Scripts/Runtime/SplitEars.cs` (a per-player 2D source set, shared by footsteps and breath)
- Modify:
  - `Assets/Scripts/Runtime/OniBreath.cs` (use `SplitEars` when two players)
  - `Assets/Scripts/Runtime/GrayboxAudio.cs` (`AudioClip OniStepClip`, `AudioClip OniScrapeClip`, synthesized; update the clip count log)
  - `Assets/Scripts/Runtime/GrayboxBootstrap.cs` (add `OniFootsteps` per oni)
- Test: `Assets/Tests/EditMode/SplitAudioTests.cs`, `Assets/Tests/PlayMode/FootstepTests.cs`

**Interfaces:**
- Produces:
  - `static class SplitAudio`:
    - `float Pan(int playerIndex, int playerCount, float relativeRight)`. `relativeRight` is −1..1, the oni's side relative to that player's facing.
      - One player: returns `relativeRight`.
      - Two players: player 0 maps to −1..0, player 1 to 0..1, i.e. `(relativeRight − 1)/2` and `(relativeRight + 1)/2`.
    - `float Volume(float distance, float minDistance, float maxDistance)`: linear, 1 inside min, 0 beyond max.
  - `OniFootsteps` fields:

    | Field | Default |
    |---|---|
    | `AudibleDistance` | 18f |
    | `ChaseVolume` | 0.9f |
    | `PatrolVolume` | 0.45f |
    | `ScrapeVolume` | 0.3f |
    | `StrideMetres` | 1.4f |
  - `OniFootsteps` exposes:
    - `float LastStepVolume`.
    - `bool LastStepWasScrape`.
    - `int Steps`.
    - `AudioSource Source` (single-player 3D).
    - `SplitEars Ears` (two players, else null).
  - Behavior:
    - Accumulates distance from the planar velocity. Every `StrideMetres` (half that while crouched) it plays one step.
    - The scrape clip plays while crouched, the step clip otherwise.
    - The volume is by state: Chase uses the chase volume, crouched the scrape volume, else the patrol volume.
    - Muted follows `GrayboxAudio.Muted`.
  - `SplitEars`:
    - `void Setup(Transform owner, int players)` creates one 2D `AudioSource` per player.
    - `void Play(AudioClip clip, float volume, IReadOnlyList<PlayerRig> rigs, float maxDistance)` sets each source's `panStereo` and volume (× `SplitAudio.Volume`) from that rig's position/facing, then plays one-shot.
    - `void Loop(AudioClip clip, bool on, …)` is for breath.

- [ ] **Step 1: Write failing tests**
  - EditMode `SplitAudioTests`:
    - `OnePlayerKeepsFullPan`.
    - `PlayerOneIsLeftPlayerTwoIsRight`: −1 → −1; +1 → 0 for p0; −1 → 0; +1 → 1 for p1.
    - `VolumeFallsToZeroAtMax`.
  - PlayMode `FootstepTests`:
    - `EachOniHasSpatialFootstepsInSinglePlayer`: `Source.spatialBlend == 1`, `maxDistance == 18`, `Ears == null`.
    - `ChasingStepsAreLouderThanPatrolSteps`:
      - Drive an oni patrolling ~3 s and record `LastStepVolume`.
      - Then make it chase a visible player and record again.
      - Chase > patrol, and `Steps` increased in both.
    - `CrouchedOniScrapes`: in the passage scenario, at some frame `LastStepWasScrape`.
    - `TwoPlayersGetSplitEars` (Review Focus 5):
      - `PlayerCount = 2`.
      - `Ears != null` with 2 sources.
      - After a step, `pan[0] ≤ 0 ≤ pan[1]`.
      - The source of the player nearer the oni is louder.
      - Reset `PlayerCount` in `finally`.
    - `FootstepsRespectMute`: `GrayboxAudio.Instance.SetMuted(true)` makes every source muted.
  - Keep the existing `BreathTests` passing. Add `BreathSplitsInTwoPlayer`: with two players, `OniBreath` uses `Ears`.

- [ ] **Step 2: Run them and see them fail** (compile error).

- [ ] **Step 3: Implement**

- [ ] **Step 4: Run them and see them pass**, plus `BreathTests`.

- [ ] **Step 5: Commit** with message `Give the oni footsteps and split coop ears`.

---

### Task 8: Docs, full run, build

**Files:**
- Modify:
  - `docs/design/decisions.md`:
    - Add a D-030 note.
    - Add D-043 (own minds; the SIM numbers from Task 1; changed tests: `AmbushTests.ResetRoundClearsBeliefHabitsAndAmbush` and `BreathTests` ×2 now read per-oni intel).
    - Add D-044 (passage game, along-X passages, oni crouch top speed 1.0 replacing D-042's 0.4 factor, footsteps, split ears).
    - Insert both under 已確認, above `## 暫緩`.
  - `docs/design/backlog.md` (remove B-013, or mark it done and point to D-044)
  - `CLAUDE.md` (the "Belief map and ambush" bullet: per-oni intel, no `OniDirector`; add the passage game and footsteps)
  - `.opencode/skills/unity-graybox/SKILL.md` (same contracts)

- [ ] **Step 1: Update the docs**

  Quote the user's words where the spec does.

- [ ] **Step 2: Run the full suite**

  Run EditMode, then PlayMode. Expected: `failed="0"` on both.

- [ ] **Step 3: Build the Mac app**

  Run `GrayboxMacBuilder.Build`. Expected: the log shows `Build Finished, Result: Success.` If running the scene builder only churns file IDs, revert `Graybox.unity`.

- [ ] **Step 4: Commit** with message `Document oni own minds and the passage game`.
