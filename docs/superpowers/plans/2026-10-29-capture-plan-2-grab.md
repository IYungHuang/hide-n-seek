# 捕捉機制 計畫 2：抓握與掙扎 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** An oni touch is no longer a flat hit: it is a miss, a graze (tempo cost) or a grab; a grab is a live struggle (push against the pull, burst at the oni's loose moments, use the walls, or burn an item) that ends in an escape with a price or a knockdown judged by the 1/4 rule.

**Architecture:** All rules are Core and engine-free: `ContactRules` grades a contact, `GrabStruggle` is the struggle state machine (grip rhythm, escape progress, time cap), `KnockdownRules` decides get-up or failure and why, and items declare a `CaptureItemEffect`. Runtime is thin: a `PlayerGrab` component per player runs the struggle and owns the player's body while grabbed; `OniController` grades its touches, holds while grabbing and is stunned when the player gets free. Feedback (camera pull, grip-rhythm sound, gamepad rumble, reduce-motion, failure reason, first-grab hint) rides on existing systems.

**Tech Stack:** Unity 6000.3.10f1, C#, NUnit EditMode (Core) and PlayMode (scene), Input System (gamepad rumble only), IMGUI HUD.

**Spec:** `docs/design/2026-10-29-capture-mechanic-design.md` — §5.1, §5.2, §5.3 (graze tempo, thresholds visible), §5.4, §5.4.1, §6.1, §6.2, §6.3, §6.7, §7.1. Builds on plan 1 (`Vitality`, `DamageEvent`, `PlayerHealth.Apply`, D-050).

## Global Constraints

- Core must not reference `UnityEngine`; Runtime depends on Core. Randomness, if any, through `IRandom` (none is needed here: the grip rhythm is deterministic).
- No QTE: no on-screen button prompt during a grab. Escaping uses only the existing move and sprint inputs (`PlayerInputFrame.MoveX/MoveY/Sprint`) plus `UseItem` for item escapes (spec §5.1).
- Direction and timing go on separate channels: pull direction = camera drift; grip timing = sound + gamepad rumble (spec §5.1, review). Provide a reduce-motion option.
- Knockdown judgment (spec §5.2): get up only if **HP before the knockdown damage > 1/4 of max** AND **stamina at the moment of the grab > 1/4 of max**; otherwise failure. Any HP reaching 0 is failure. Failure reason is shown: 「被抓時太累」 (stamina) or 「傷勢太重」 (HP). If both, show 「傷勢太重」.
- Every grab costs something even on escape (anti-goal): graze damage at the grab, at least 30 stamina spent by the end of the struggle (spec §6.2).
- Items: whether an item works while grabbed is item data (`CaptureItemEffect`), never a `switch` on item type inside the struggle (spec §5.4.1). Item escape: only while standing grabbed; the item is consumed (flashlight: one charge); a graze-level cost is still paid.
- Held item is knocked loose **only on knockdown**, dropped as a `PickupItem` near the player; key-pouch items never drop (spec §5.4).
- No player invulnerability after escape or get-up: the oni is stunned instead (`OniController.ApplyStun`), spec §6.3. `PlayerHealth.InvulnerabilitySeconds` default becomes 0.
- One oni grabs one player at a time; a grabbed or knocked-down player cannot be grabbed by another oni; an oni holding someone grabs nobody else.
- Out of scope (plan 3): pin phase, drag, grab style by body, teammate assist/retarget, struggle noise pulling other onis (beyond the existing noise level). Out of scope (plan 4): metrics.
- Starting numbers (all in tuning classes, to be tuned by playtest): grab time cap 2.5 s; grip rhythm period 0.9 s, grip low point 40 % of full; full grip = oni `Body.DriveForce`; player push = `Effort.DriveForce(Body.DriveForce, effort)`; sprint burst ×1.8; escape needs progress 1.0 with rate `max(0, push − grip) / 300` per second; obstacle (wall, door leaf, door frame, spike floor) behind the oni in the push direction within 0.6 m halves the grip; struggle costs 10 stamina/s, +25/s while sprinting; get-up delay 1.2 s; oni stun 1.0 s after an escape, 1.2 s after a get-up; graze stagger 0.4 s at 50 % speed; graze if contact distance > 80 % of reach.
- Don't hand-edit `Assets/Scenes/Graybox.unity`. Docs/in-game text in Traditional Chinese. Commit only when the user asks.

Unity binary: `/Applications/Unity/Hub/Editor/6000.3.10f1/Unity.app/Contents/MacOS/Unity` (`$UNITY`). Multiple test names in `-testFilter` are separated by `;`. Use absolute `-testResults` paths.

```bash
$UNITY -batchmode -nographics -projectPath "$(pwd)" -runTests -testPlatform EditMode -testFilter "ContactRulesTests;GrabStruggleTests" -testResults "$SCRATCH/edit.xml" -logFile "$SCRATCH/edit.log"
grep -o 'total="[0-9]*" passed="[0-9]*" failed="[0-9]*"' "$SCRATCH/edit.xml" | head -1
```

## Review Focus

1. Player and oni both pressing toward each other, or no move input at all → no escape progress; the time cap ends it in a knockdown (never an endless hold). Test: Task 2 `DoingNothingEndsInAKnockdownAtTheCap`.
2. The grabbing oni is destroyed/disabled, the round resets, or the player is taken out by spikes mid-grab → the grab ends cleanly; no frozen player, no oni stuck holding. Test: Task 5 `TheGrabEndsIfTheOniGoesAway`, `ResetRoundClearsAGrab`.
3. Zero or NaN `deltaTime`, push vector of zero length → state unchanged, no NaN. Test: Task 2 `BadInputLeavesTheStateAlone`.
4. Item escape pressed with nothing in hand, a non-capture item, or an empty flashlight → nothing consumed, still grabbed. Test: Task 5 `UsingANonCaptureItemDoesNothing`.
5. Two players (co-op) and one oni: holding player A, the oni never grabs or damages B; B can still be grabbed after A gets free. Test: Task 6 `AnOniHoldsOnlyOnePlayer`.

---

### Task 1: Core contact grading

**Files:**
- Create: `Assets/Scripts/Core/Rules/ContactRules.cs`
- Test: `Assets/Tests/EditMode/ContactRulesTests.cs`

**Interfaces:**
- Consumes: `CatchRules.InReach` (`Assets/Scripts/Core/Rules/CatchRules.cs`), `Planar`.
- Produces (namespace `HideNSeek.Core`):
  - `public enum ContactGrade { Miss, Graze, Grab }`
  - `public enum ContactSide { Front, Side, Back }`
  - `public sealed class ContactTuning { public float GrazeReachFraction = 0.8f; }`
  - `public struct Contact { public ContactGrade Grade; public ContactSide Side; }`
  - `public static class ContactRules`
    - `public static Contact Classify(float flatDistance, float reach, float grabBottom, float grabTop, float targetBottom, float targetTop, bool targetSliding, Planar targetForward, Planar targetToOni, ContactTuning tuning)` — `Miss` if `!CatchRules.InReach(...)`; `Graze` if `flatDistance > reach * GrazeReachFraction` or `targetSliding`; else `Grab`. Side from the angle between `targetForward` and `targetToOni`: ≤ 60° Front, ≥ 120° Back, otherwise Side (zero-length vectors → Front).

- [ ] **Step 1: Write failing tests:** `OutOfReachIsAMiss`; `UnderTheGrabIsAMiss` (target top below `grabBottom`); `TheEdgeOfReachIsAGraze` (reach 1.4, distance 1.2 → Graze; 1.0 → Grab); `ASlidingTargetIsOnlyGrazed`; `SideComesFromWhereTheOniIs` (oni ahead → Front, at 90° → Side, behind → Back, zero vectors → Front).
- [ ] **Step 2: Run** `-testFilter ContactRulesTests`. Expected: FAIL (types missing).
- [ ] **Step 3: Implement** per Interfaces.
- [ ] **Step 4: Run.** Expected: PASS.
- [ ] **Step 5: Commit** (only if the user asked) `feat(core): grade oni contacts as miss, graze or grab`.

---

### Task 2: Core struggle state machine

**Files:**
- Create: `Assets/Scripts/Core/Rules/GrabStruggle.cs`
- Modify: `Assets/Scripts/Core/Rules/Stamina.cs` — add `public float Drain(float amount)` (returns amount actually removed, clamps at 0; non-positive → 0).
- Test: `Assets/Tests/EditMode/GrabStruggleTests.cs` (add a `StaminaDrainRemovesAndClamps` test to it)

**Interfaces:**
- Consumes: `Planar`.
- Produces (namespace `HideNSeek.Core`):
  - `public enum GrabPhase { Holding, Escaped, KnockedDown }`
  - `public sealed class GrabTuning` (public fields): `MaxSeconds = 2.5f, RhythmSeconds = 0.9f, LowGripFraction = 0.4f, SprintBurst = 1.8f, ProgressForcePerSecond = 300f, ObstacleGripFactor = 0.5f, StaminaPerSecond = 10f, SprintStaminaPerSecond = 25f, MinStaminaCost = 30f`.
  - `public struct StruggleInput { public float DeltaTime; public Planar Push; public bool Sprint; public float PushForce; public Planar AwayFromOni; public bool OniAgainstObstacle; }` — `Push` is the player's wanted move in world space (length 0..1); `PushForce` is the player's current drive force (N); `AwayFromOni` points from the oni to the player.
  - `public sealed class GrabStruggle`
    - `public GrabStruggle(float fullGrip, GrabTuning tuning)` — `fullGrip` = oni drive force (N).
    - `public GrabPhase Phase { get; }`, `public float Elapsed { get; }`, `public float Progress { get; }` (0..1), `public float StaminaSpent { get; }`
    - `public float Grip { get; }` — current grip force: `fullGrip × lerp(LowGripFraction, 1, 0.5 + 0.5·cos(2π·Elapsed/RhythmSeconds))` (tight at t = 0, loosest at half a period), × `ObstacleGripFactor` while `OniAgainstObstacle`.
    - `public bool IsLoose => Grip <= fullGrip × (LowGripFraction + 0.15f)` (the moment the sound/rumble cue marks).
    - `public float Step(in StruggleInput input)` — returns stamina to spend this step. While `Holding`: `alignment = max(0, dot(normalize(Push), normalize(AwayFromOni))) × min(1, |Push|)`; `push = PushForce × alignment × (Sprint ? SprintBurst : 1)`; `Progress += max(0, push − Grip) / ProgressForcePerSecond × dt`; cost `(StaminaPerSecond + (Sprint && alignment > 0 ? SprintStaminaPerSecond : 0)) × dt` only while `alignment > 0`; `Progress ≥ 1` → `Escaped`; `Elapsed ≥ MaxSeconds` → `KnockedDown`. Bad dt (≤ 0, NaN) → returns 0, no change.
    - `public void BreakFree()` — item escape: `Holding` → `Escaped`.
    - `public float RemainingMinimumCost => max(0, MinStaminaCost − StaminaSpent)` — what the runtime still charges on escape.

- [ ] **Step 1: Write failing tests:**
  - `TheGripBreathesBetweenTightAndLoose`: fullGrip 525 → `Grip` at t=0 is 525, at t=0.45 is 210 (±1), `IsLoose` true at 0.45, false at 0.
  - `PushingAwayAtTheLooseMomentEscapes`: fullGrip 525, PushForce 420, sprint, push along `AwayFromOni`, stepped at 1/60 s → `Escaped` before `Elapsed` 2.5.
  - `PushingIntoTheOniOrSidewaysGainsNothing`: push toward the oni or at 90° → `Progress` stays 0.
  - `DoingNothingEndsInAKnockdownAtTheCap`: zero push for 2.5 s → `KnockedDown`, `StaminaSpent == 0`, `RemainingMinimumCost == 30`.
  - `AWallBehindTheOniHalvesTheGrip`: `OniAgainstObstacle` → `Grip` at t=0 is 262.5.
  - `StrugglingCostsStaminaAndSprintCostsMore`: 1 s pushing → spent 10 (±0.2); 1 s pushing + sprint → 35 (±0.5).
  - `BreakFreeEscapesAtOnce` and calling `Step` after `Escaped` changes nothing.
  - `BadInputLeavesTheStateAlone`: dt 0, NaN; zero-length `Push` → no NaN in `Grip`/`Progress`.
  - `StaminaDrainRemovesAndClamps`: pool 100, `Drain(30)` → 70 returned 30; `Drain(500)` returns 70 → 0; `Drain(-5)` returns 0.
- [ ] **Step 2: Run** `-testFilter GrabStruggleTests`. Expected: FAIL.
- [ ] **Step 3: Implement** `GrabStruggle` and `Stamina.Drain` per Interfaces.
- [ ] **Step 4: Run.** Expected: PASS. Also run all EditMode (Stamina is shared): `failed="0"`.
- [ ] **Step 5: Commit** (only if asked) `feat(core): grab struggle with grip rhythm and time cap`.

---

### Task 3: Core knockdown judgment and item capture data

**Files:**
- Create: `Assets/Scripts/Core/Rules/KnockdownRules.cs`
- Modify: `Assets/Scripts/Core/Items/TacticalItem.cs` — add `CaptureItemEffect` and `TacticalItemInfo.CaptureEffect(PickupType)`
- Test: `Assets/Tests/EditMode/KnockdownRulesTests.cs`

**Interfaces:**
- Produces (namespace `HideNSeek.Core`):
  - `public enum KnockdownOutcome { GetUp, TooTired, TooHurt }`
  - `public static class KnockdownRules`
    - `public static KnockdownOutcome Judge(int hpBefore, int maxHp, float staminaAtGrab, float maxStamina)` — `TooHurt` if `hpBefore <= floor(maxHp / 4)`; else `TooTired` if `staminaAtGrab <= maxStamina / 4`; else `GetUp` (both failing → `TooHurt`, spec constraint).
    - `public static string Describe(KnockdownOutcome outcome)` — `TooTired` → 「被抓時太累，爬不起來」, `TooHurt` → 「傷勢太重，爬不起來」, `GetUp` → "".
  - `public enum CaptureItemEffect { None, BreakGrip }` (data enum; more effects come with later items)
  - `TacticalItemInfo.CaptureEffect(PickupType type)` → `BreakGrip` for `TacticalFlashlight` and `SmokeGrenade`; `None` for everything else. This table is the only place item–capture behaviour lives.

- [ ] **Step 1: Write failing tests:** `HealthyAndRestedGetsUp` (60/100 HP, 50/100 stamina → GetUp); `AtAQuarterHpIsTooHurt` (25 → TooHurt, 26 → GetUp); `AtAQuarterStaminaIsTooTired` (stamina 25 → TooTired, 25.1 → GetUp); `BothLowReadsAsTooHurt`; `DescribeGivesTheReasonInChinese`; `OnlyFlashAndSmokeBreakAGrip` (loop all `PickupType` values: only those two return `BreakGrip`).
- [ ] **Step 2: Run** `-testFilter KnockdownRulesTests`. Expected: FAIL.
- [ ] **Step 3: Implement** per Interfaces.
- [ ] **Step 4: Run.** Expected: PASS.
- [ ] **Step 5: Commit** (only if asked) `feat(core): knockdown judgment and item capture effects`.

---

### Task 4: Graze — tempo cost instead of a hit

**Files:**
- Modify: `Assets/Scripts/Runtime/PlayerController.cs` — add `public void Stagger(float seconds, float speedFactor)` (scales the top speed in `HandleMove` until it expires and cuts current `planar` by `speedFactor` once) and `public void EmitNoise(float seconds)` (makes `NoiseLevel` return 1 until it expires).
- Modify: `Assets/Scripts/Runtime/OniController.cs` (`TryCatch`, ~line 1670) — classify with `ContactRules.Classify`; `Graze` → `Apply(DamageEvent.FromContact(Graze, momentum, "oni", DamageTuning))`, `Stagger(0.4f, 0.5f)`, `EmitNoise(1.5f)`, cooldown as today; `Grab` → still the plan-1 `Hit` for now (Task 6 replaces it); `Miss` → nothing.
- Modify: `Assets/Scripts/Runtime/PlayerHealth.cs` — `InvulnerabilitySeconds` default `0f`.
- Test: Create `Assets/Tests/PlayMode/GrabPlayTests.cs` (helpers copied from `HealthPlayTests`).

**Interfaces:**
- Produces: `PlayerController.Stagger(float seconds, float speedFactor)`, `PlayerController.EmitNoise(float seconds)`, `PlayerController.IsStaggered`, `OniController.ContactTuning` field (`new ContactTuning()`).

- [ ] **Step 1: Write failing PlayMode tests:**
  - `AGrazeCostsTempoAndALittleHp`: with onis disabled, call `player.Stagger(0.4f, 0.5f)` while running forward → speed after one frame ≤ 50 % of before; `IsStaggered` true, false after 0.5 s.
  - `AGrazeIsLoud`: `EmitNoise(1.5f)` while idle → `NoiseLevel == 1`; after 1.6 s back to 0.05.
  - `AnOniAtTheEdgeOfReachOnlyGrazes`: place an oni so the flat distance is 1.25 m with a clear line, let one `TryCatch` happen (reuse the oni-catch setup of `HealthPlayTests.AnOniTouchIsAHitScaledByMomentum`, positioned at the edge) → `LastDamage.Tier == Graze`, HP loss 3–8.
- [ ] **Step 2: Run** `-testPlatform PlayMode -testFilter GrabPlayTests`. Expected: FAIL.
- [ ] **Step 3: Implement** per Files/Interfaces.
- [ ] **Step 4: Run** `GrabPlayTests;HealthPlayTests`, then the full PlayMode suite (invulnerability default changed). Expected: PASS; any test that relied on default invulnerability is fixed by setting the value it needs explicitly in the test, not by changing the new default.
- [ ] **Step 5: Commit** (only if asked) `feat: grazes cost tempo, noise and a little HP`.

---

### Task 5: `PlayerGrab` — the struggle in the scene

**Files:**
- Create: `Assets/Scripts/Runtime/PlayerGrab.cs`
- Modify: `Assets/Scripts/Runtime/PlayerController.cs` — while `PlayerGrab.IsBusy` (holding or knocked down): skip `HandleMove`/slide, keep `HandleLook`, move the body only by `PlayerGrab`'s pull; `SendPose` still runs.
- Modify: `Assets/Scripts/Runtime/PlayerRig.cs` — `public PlayerGrab Grab;` assigned on creation; `ResetForRound` calls `Grab.Clear()`; `UseTacticalItem` while `Grab.IsHolding` routes to `Grab.TryItemEscape()` instead.
- Modify: `Assets/Scripts/Runtime/GrayboxBootstrap.cs` (`CreatePlayer`) — add the component and assign `rig.Grab`.
- Modify: `Assets/Scripts/Runtime/GrayboxGame.cs` — `OnPlayerDown(rig, source)` keeps working with a reason string as `source`; single-player message uses it (「被抓時太累，爬不起來」 etc.).
- Test: `Assets/Tests/PlayMode/GrabPlayTests.cs`

**Interfaces:**
- Consumes: `GrabStruggle`, `GrabTuning`, `KnockdownRules`, `TacticalItemInfo.CaptureEffect`, `Stamina.Drain`, `PlayerHealth.Apply`, `DamageEvent.FromContact`, `OniController.ApplyStun`, `OniController.Body.DriveForce`, `PickupItem.Create(Vector3, PickupType, Transform)`, `Effort.DriveForce`, `TacticalFlashlight.TryStrobe`.
- Produces (Runtime `HideNSeek.PlayerGrab : MonoBehaviour`):
  - `public GrabTuning Tuning = new GrabTuning();`
  - `public OniController GrabbedBy { get; }`, `public bool IsHolding`, `public bool IsKnockedDown`, `public bool IsBusy => IsHolding || IsKnockedDown`
  - `public GrabStruggle Struggle { get; }` (null when free), `public Vector3 PullDirection { get; }` (world, from player toward the oni; zero when free)
  - `public bool Begin(OniController oni, float momentum)` — refuses if busy or the rig is not active; records `staminaAtGrab`, applies `DamageEvent.FromContact(Graze, momentum, "oni", oni.DamageTuning)` (the grab's own price), creates `GrabStruggle(oni.Body.DriveForce, Tuning)`.
  - `public bool TryItemEscape()` — only while holding; the held item must have `CaptureEffect == BreakGrip`; flashlight needs `TryStrobe()` to succeed (consumes a charge), smoke is consumed via `Inventory.Use()`; then `Struggle.BreakFree()`, plus a graze-level price (`Graze` damage at momentum 0 and `RemainingMinimumCost` stamina). Returns false and consumes nothing otherwise.
  - `public void Clear()` — ends any grab without side effects (round reset, oni gone).
  - Per frame (`Update`, only while `GrayboxGame.IsSimulationRunning`): build `StruggleInput` from `Controller.CurrentFrame` (world push from MoveX/MoveY and the body's facing), `PushForce = Effort.DriveForce(Controller.Body.DriveForce, stamina effort)`, `AwayFromOni`, `OniAgainstObstacle` = a `SphereCast` (radius 0.3) from the oni along `−AwayFromOni` hits something within 0.6 m that is not a player/oni (walls, door leaves, props; `Prop_*` included) or the oni stands on a raised spike floor; drain the returned stamina; pull the player toward the oni at 0.6 m/s × (1 − Progress); keep `Controller.EmitNoise(0.5f)` refreshed while holding (the struggle is loud, spec §5.4 — other onis hear it through their normal hearing).
  - On `Escaped`: drain `RemainingMinimumCost`; `oni.ApplyStun(1.0f)`; free.
  - On `KnockedDown`: `outcome = KnockdownRules.Judge(hpBefore, MaxHealth, staminaAtGrab, pool.Max)`; if not `GetUp` → `GrayboxGame.Instance.OnPlayerDown(rig, KnockdownRules.Describe(outcome))`; else apply `Tackle` (or `Slam` when a wall is within 0.6 m behind the player) with the grab's momentum (if that reaches 0 HP, the normal down path fires with source 「傷勢太重，爬不起來」), add one injury (`stamina.ApplyInjury("oni")`, spec §5.4 — carries over on Harsh per D-049), drop the held tactical item (not key items) with `PickupItem.Create` 0.8 m beside the player and clear its slot, posture to `Slide` height for 1.2 s, then stand, `oni.ApplyStun(1.2f)`, free.
  - If `GrabbedBy` is destroyed/disabled or the rig stops being active → `Clear()`.

- [ ] **Step 1: Write failing PlayMode tests** (call `rig.Grab.Begin(oni, 0f)` directly with an oni placed 1 m in front; `ScriptedPlayerInput` drives the push):
  - `ABeginningGrabCostsAGrazeAndHoldsThePlayer`: HP drops 3–8; `IsHolding`; the player does not move under forward input.
  - `PushingAwayWithSprintEscapesAndStunsTheOni`: input MoveY = −1 (away) + Sprint → within 2.5 s `!IsBusy`, oni `IsStunned`, stamina spent ≥ 30 in total.
  - `DoingNothingEndsInAKnockdownAndGettingUp`: no input, HP 100, stamina full → after 2.5 s `IsKnockedDown`; HP lost 35–65 more; after 1.3 s more `!IsBusy`, status Alive, oni stunned.
  - `TooTiredWhenGrabbedFails`: drain stamina to 20 before `Begin`, no input → after the cap the rig is Out and `game.Message` contains 「被抓時太累」.
  - `TooHurtFails`: HP set to 25 (via `TakeDamage(75)`) → after the cap Out, message contains 「傷勢太重」.
  - `AFlashlightBreaksTheGripAndUsesACharge`: flashlight in the held slot with N charges; `rig.UseTacticalItem()` while holding → free immediately, charges N−1, HP lost a graze more.
  - `UsingANonCaptureItemDoesNothing`: `DecoyBeacon` in hand → `UseTacticalItem()` while holding leaves `IsHolding` true and the item in the slot; empty hand → same.
  - `TheHeldItemDropsOnlyOnAKnockdown`: `SmokeGrenade` in a non-selected slot and `LockpickKit` in hand, `BlueKeycard` in the pouch → after a knockdown/get-up the lockpick slot is empty and a `PickupItem` of type `LockpickKit` exists within 1.5 m; the smoke grenade and keycard are still held.
  - `AKnockdownLeavesAnInjuryAndAStruggleIsLoud`: after a knockdown/get-up `InjuryCount` is 1 more; while holding `Controller.NoiseLevel == 1`.
  - `TheGrabEndsIfTheOniGoesAway`: destroy the oni mid-grab → next frame `!IsBusy`, player can move.
  - `ResetRoundClearsAGrab`: `game.ResetRound()` mid-grab → `!IsBusy`.
- [ ] **Step 2: Run** `-testFilter GrabPlayTests`. Expected: the new tests FAIL.
- [ ] **Step 3: Implement** `PlayerGrab` and the listed modifications.
- [ ] **Step 4: Run** `GrabPlayTests;HealthPlayTests;IntermissionFlowTests;CoopPlayersTests`. Expected: PASS.
- [ ] **Step 5: Commit** (only if asked) `feat: grab struggle, knockdown and item escape`.

---

### Task 6: Oni grabs, holds and lets go

**Files:**
- Modify: `Assets/Scripts/Runtime/OniController.cs` — `TryCatch`: `Grab` grade → `rig.Grab.Begin(this, momentum)` (no `Hit` any more); skip players whose `Grab.IsBusy`; while `IsGrabbing` the oni does not move or call `TryCatch`, turns to face the held player and ticks `Stamina.Tick(dt, true)`; `IsGrabbing` clears when the player is free.
- Modify: `Assets/Tests/PlayMode/HealthPlayTests.cs` — `AnOniTouchIsAHitScaledByMomentum` becomes `AnOniTouchGrabsAndCostsAGraze` (expects `rig.Grab.IsHolding`, HP loss 3–8).
- Test: `Assets/Tests/PlayMode/GrabPlayTests.cs`

**Interfaces:**
- Produces: `public bool IsGrabbing { get; }`, `public PlayerRig Holding { get; }` on `OniController`.

- [ ] **Step 1: Write failing tests:**
  - `AnOniCloseInFrontGrabsInsteadOfHitting` (real AI: oni enabled, player idle 1 m away in sight) → `rig.Grab.GrabbedBy == oni`, `oni.IsGrabbing`.
  - `AHoldingOniStaysPut`: during the hold the oni's position changes < 0.05 m.
  - `AnOniHoldsOnlyOnePlayer` (2 players): oni holding A, B placed 1 m from the oni for 1 s → B's HP unchanged, `B.Grab.IsBusy` false; after A escapes and the stun ends, B can be grabbed.
  - `ASecondOniCannotGrabABusyPlayer`: two onis next to a held player → only one `IsGrabbing`.
  - Update `HealthPlayTests.AnOniTouchGrabsAndCostsAGraze`.
- [ ] **Step 2: Run** `-testFilter "GrabPlayTests;HealthPlayTests"`. Expected: FAIL.
- [ ] **Step 3: Implement** per Files.
- [ ] **Step 4: Run** the full PlayMode suite (oni behaviour changed). Expected: `failed="0"`. Existing oni tests that waited for "HP changed" still pass (the grab costs a graze); tests that assert the oni keeps moving after contact are adjusted only if they asserted contact-then-chase timing, and each such change is listed in the final report.
- [ ] **Step 5: Commit** (only if asked) `feat: onis grab and hold instead of hitting`.

---

### Task 7: Feedback, reduce-motion and the first-grab hint

**Files:**
- Modify: `Assets/Scripts/Runtime/PlayerCameraBob.cs` — `public static bool ReduceMotion;` (scales every bob amplitude and the pull drift by 0.3); `public Vector3 ExternalPull` (set by `PlayerGrab`, local metres; drift up to 0.06 m and 2° toward the pull, eased with the existing blend; zero when free).
- Modify: `Assets/Scripts/Runtime/GrayboxAudio.cs` — procedural `PlayGripStrain()` (short low grunt/creak) and `PlayKnockdown()` (heavy thud); `PlayerGrab` plays the strain when `Struggle.IsLoose` turns true (once per rhythm cycle) and the thud on knockdown. With two players, use the player's `SplitEars` side as the other clips do.
- Modify: `Assets/Scripts/Runtime/GamepadInput.cs` / `PadSlotInput.cs` — `public void Rumble(float low, float high, float seconds)` (Input System `Gamepad.SetMotorSpeeds`, stopped after `seconds` and on `Clear`); `PlayerGrab` pulses it on the loose moment and on knockdown for pad players.
- Modify: `Assets/Scripts/Runtime/GrayboxHUD.cs` — pause overlay gets a 「減少畫面晃動：開／關 [V]」 line toggled by `V` while paused; when the player is grabbed and stamina at the grab was ≤ 1/4, show a red 「太累了」 tint/line on that player's panel (spec §5.3 thresholds visible); single-player failure message shows the knockdown reason.
- Modify: `Assets/Scripts/Core/Progression/RunState.cs` — `public bool HasBeenGrabbed { get; private set; }` + `MarkGrabbed()`; cleared on `Reset`.
- Modify: `Assets/Scripts/Runtime/PlayerGrab.cs` — on the first grab of a run (`!Run.HasBeenGrabbed`): show the hint 「被抓住了！往反方向推，在牠鬆手的瞬間衝刺」 for 4 s on that player's panel, halve the knockdown damage and treat the outcome as `GetUp` (safe tutorial grab, spec §6.7); then `MarkGrabbed()`.
- Test: `Assets/Tests/PlayMode/GrabPlayTests.cs`, `Assets/Tests/PlayMode/CameraBobPlayTests.cs`

- [ ] **Step 1: Write failing tests:**
  - `TheFirstGrabOfARunCannotFail`: fresh run, stamina 10 before `Begin`, no input → after the cap the player gets up (Alive); `Run.HasBeenGrabbed`; a second grab with stamina 10 → Out.
  - `TheLooseMomentIsMarkedOncePerCycle`: expose `PlayerGrab.LooseCues` (count) → after 2.0 s holding, 2 cues (±0).
  - In `CameraBobPlayTests`: `AGrabPullsTheViewTowardTheOni` (bob enabled; oni at +X; after 0.5 s the pivot's local x offset > 0.01) and `ReduceMotionScalesTheBob` (amplitude with `ReduceMotion` ≤ 35 % of without).
  - Existing tests that grab must set `Run.MarkGrabbed()` first when they test failure; Task 5 tests `TooTiredWhenGrabbedFails` and `TooHurtFails` get that line.
- [ ] **Step 2: Run** `-testFilter "GrabPlayTests;CameraBobPlayTests"`. Expected: the new tests FAIL.
- [ ] **Step 3: Implement** per Files.
- [ ] **Step 4: Run** the same filter. Expected: PASS. Rumble is not testable headless; verify it once with a DualSense if available, otherwise list it as unverified.
- [ ] **Step 5: Commit** (only if asked) `feat: grab feedback, reduce-motion and first-grab tutorial`.

---

### Task 8: Decisions, docs, full verification and rebuild

**Files:**
- Modify: `docs/design/decisions.md` — add **D-051「捕捉：接觸分級、抓握掙扎、撲倒判定」** (date 2026-10-29, 已確認並實作, citing the spec sections and the starting numbers in Global Constraints); in D-050 change "在計畫 2 加入抓取之前，魔王接觸是一次 `Hit`" to point at D-051; in「提案中」update the 「魔王抓到」line to point at D-051.
- Modify: `CLAUDE.md` — Oni AI bullet: catching is `ContactRules` → graze or `PlayerGrab` struggle; add a bullet for `GrabStruggle`/`KnockdownRules`/`PlayerGrab` and `PlayerCameraBob.ReduceMotion`; PlayerHealth invulnerability now 0 by default.
- Modify: `.opencode/skills/unity-graybox/SKILL.md` — same contract.
- Modify: `docs/design/2026-10-29-capture-mechanic-design.md` header → 「計畫 2 已實作」.

- [ ] **Step 1: Run the full EditMode suite.** Expected: `failed="0"`.
- [ ] **Step 2: Run the full PlayMode suite** in the background (~15+ min). Expected: `failed="0"`. The known flake `GrayboxViewTests.TheOniStillChasesAndCatchesWithoutItsLook` (if it fails) is rerun alone twice and reported, not loosened. Note: with grabs, that test's "caught" condition may need to accept a grab; if so, that is a real change — report it.
- [ ] **Step 3: Regenerate the scene and build the Mac app.** Expected: `macOS build result: Succeeded`.
- [ ] **Step 4: Update the docs** listed above.
- [ ] **Step 5: Commit** only with the user's go-ahead; never push unasked.
