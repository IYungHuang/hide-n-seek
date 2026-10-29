# 捕捉機制 計畫 3：依體型的抓法與雙人協助 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** The oni's body decides how it holds (heavy pins, light drags, middle starts loose and bears down), a teammate can shove the oni to tip the struggle (not a revive), the oni turns on the shover, and the struggle is a sound other onis can hear.

**Architecture:** Core stays the rule owner: `GrabStyleRules` derives a `GrabStyle` from `BodySpec`; `GrabStruggle` gains the style (pin grip floor, mixed bear-down, drag tell → drag → fling) and `Shove`; `ShoveRules` turns a shover's momentum into an effect. Runtime: `PlayerGrab` moves the pair while dragging and resolves a fling; `OniController` detects shoves on the oni it holds with, and notes the shover; struggle noise rides on `PlayerController.EmitNoise` as a loud moment.

**Tech Stack:** Unity 6000.3.10f1, C#, NUnit EditMode (Core) and PlayMode (scene), IMGUI HUD, Input System rumble.

**Spec:** `docs/design/2026-10-29-capture-mechanic-design.md` — §5.5, §5.6, §6.3, §6.5, §7.1. Builds on plan 2 (`GrabStruggle`, `PlayerGrab`, `ContactRules`, D-051). Details below were agreed by the user on 2026-10-29 (「依照建議」).

## Global Constraints

- Core must not reference `UnityEngine`. No `switch` on oni archetype: style comes only from `BodySpec` numbers.
- Style thresholds: `Mass >= 200` → `Pin`; `Mass <= 90` → `Drag`; otherwise `Mixed`. (Breaker 220 = Pin, Stalker 65 = Drag, standard Oni 150 = Mixed.)
- Pin: grip low point 60 % (`PinLowGripFraction 0.6`) instead of 40 %; cap 2.5 s as before; a pin knockdown always uses `DamageTier.Slam`.
- Mixed: plays as today; at `Elapsed >= MaxSeconds / 2` (1.25 s) with `Progress < 0.3` (`MixedBearDownProgress`) the grip switches to the pin low point for the rest of the grab. Knockdown tier: `Slam` if it bore down, else `Tackle` (today's choice).
- Drag: 0.5 s tell (`DragTellSeconds`: struggle runs, oni still, low growl + one rumble pulse), then dragging for at most 1.5 s (`DragSeconds`) or 3 m (`DragMeters`, speed 2 m/s `DragSpeed`), then a fling: `DamageTier.Hit` damage, `Stagger(0.4 s, 0.5)`, no knockdown, no item drop, oni not stunned. Player can escape at any time during tell and drag. Drag direction = toward the centre of the oni's own `LastIntent.NextRoom`; if that is the current room, or that room's `RoomHazard.IsActive`, fling in place at the end of the tell (no drag). Never uses the player's real goal or another oni's intel (§7.1).
- Shove (teammate): only on an oni that is holding someone else, contact within `oni radius + player radius + 0.2 m`, closing speed ≥ 1.5 m/s (`MinClosingSpeed`), one shove per shover per 0.6 s. Effect from `ratio = shoverMass × closingSpeed / oniMass`: progress `+min(0.9, 0.14 × ratio)`, grip × 0.5 for 1 s. Never frees by itself: progress is capped so the held player's own push finishes it (`Progress` max 0.95 from shoves). Shover pays: stamina −20 (`Stamina.Drain`), `Stagger(0.4 s, 0.5)`. Feedback: thud sound, shover pad rumble, held player's camera kick.
- Retarget: if the held player escapes within 2 s of the last shove, the oni treats the shover as seen (its own evidence, it felt the body) and pursues the shover.
- Struggle noise: while held, the struggle is a loud moment for other onis within 12 m (`OniTuning.StruggleHearingRange`); each oni hears only for itself (`OniIntel.ReportHeard` on its own intel through the existing perception path).
- Chain guard: after escaping or getting up, the player cannot be *grabbed* for 1.0 s (`PlayerGrab.GrabImmuneSeconds`); grazes and damage still apply (spec §6.3: no full invulnerability).
- All new numbers live in `GrabTuning` / `ShoveTuning` / `GrabStyleTuning` / `OniTuning`, tentative until playtest.
- Existing plan 2 tests use the standard oni (Mixed) and must still pass; where a test needs today's behaviour exactly, set the oni body explicitly in the test, do not change thresholds.
- Don't hand-edit `Assets/Scenes/Graybox.unity`. Docs/in-game text in Traditional Chinese. No commits by the implementer.

Unity binary `$UNITY=/Applications/Unity/Hub/Editor/6000.3.10f1/Unity.app/Contents/MacOS/Unity`; `-testFilter` names separated by `;`; absolute `-testResults` paths; one Unity batch process at a time.

## Review Focus

1. Drag toward a room whose spikes rise mid-drag → stop and fling at once, never finish the drag on spikes. Test: Task 3 `ADragStopsWhenSpikesRiseAhead`.
2. Drag into a wall or door leaf → pair stops at the obstacle (CharacterController collision), drag time still ends in a fling; no tunnelling. Test: Task 3 `ADragIntoAWallStopsAtTheWall`.
3. Shover is the held player itself, an out/escaped rig, or a second oni → no shove. Test: Task 2 `ShovesNeedAMovingBody` (Core) and Task 4 `TheHeldPlayerCannotShoveItsOwnOni`.
4. Repeated shoves alone never end the struggle without the held player's push. Test: Task 2 `ShovesAloneNeverFree`.
5. Shover runs away before the escape → retarget only if within 2 s of the shove and the shover is still active. Test: Task 4 `TheOniTurnsOnTheShover`.

---

### Task 1: Core grab styles in the struggle

**Files:**
- Create: `Assets/Scripts/Core/Rules/GrabStyle.cs`
- Modify: `Assets/Scripts/Core/Rules/GrabStruggle.cs`
- Test: `Assets/Tests/EditMode/GrabStyleTests.cs`, extend `Assets/Tests/EditMode/GrabStruggleTests.cs`

**Interfaces:**
- Produces:
  - `public enum GrabStyle { Pin, Drag, Mixed }`
  - `public sealed class GrabStyleTuning { public float PinMass = 200f; public float DragMass = 90f; }`
  - `public static class GrabStyleRules { public static GrabStyle For(BodySpec body, GrabStyleTuning tuning); }`
  - `GrabTuning` adds `PinLowGripFraction = 0.6f`, `MixedBearDownProgress = 0.3f`, `DragTellSeconds = 0.5f`, `DragSeconds = 1.5f`, `DragMeters = 3f`, `DragSpeed = 2f`, `ShoveGripFactor = 0.5f`, `ShoveGripSeconds = 1f`, `ShoveProgressCap = 0.95f`.
  - `GrabPhase` adds `Flung`.
  - `GrabStruggle(float fullGrip, GrabTuning tuning, GrabStyle style = GrabStyle.Mixed)`; properties `Style`, `BoreDown` (bool), `IsDragTell`, `IsDragging`, `DragTravelled` (float); methods `void Travelled(float meters)` (runtime reports drag distance), `void CancelDrag()` (go straight to `Flung`, used for blocked destinations / spikes), `void Shove(float progressBonus)`; `DamageTier KnockdownTier` (Slam if Pin or BoreDown, else Tackle).
  - Drag-style phases inside `Step`: tell while `Elapsed < DragTellSeconds`, then dragging until `Elapsed >= DragTellSeconds + DragSeconds` or `DragTravelled >= DragMeters` → `Flung`. Escape still wins if progress reaches 1 first.

- [ ] **Step 1: Write failing tests** — `GrabStyleTests`: `HeavyBodiesPin` (Breaker → Pin), `LightBodiesDrag` (Stalker → Drag), `TheStandardOniIsMixed`, `ThresholdsAreInclusive` (mass 200 → Pin, 90 → Drag). `GrabStruggleTests`: `APinGripNeverDropsBelowSixtyPercent` (sample Grip over 2 rhythms, min ≥ 0.6 × full − 1e-3), `AMixedGripBearsDownWithoutProgress` (no push, step to 1.3 s → `BoreDown`, min grip after ≥ 0.6 × full), `AMixedGripStaysLooseWithProgress` (strong push → progress ≥ 0.3 by 1.25 s → `BoreDown` false), `PinAndBoreDownKnockDownWithSlam`, `ADragTellsThenDragsThenFlings` (no push: `IsDragTell` at 0.2 s, `IsDragging` at 0.8 s, `Flung` at 2.0 s), `ADragEndsAfterThreeMeters` (`Travelled(3f)` at 1.0 s → next Step `Flung`), `CancelDragFlings`, `EscapeBeatsTheDrag` (strong sprint push → `Escaped` before `Flung`).
- [ ] **Step 2: Run, verify they fail.** `-testPlatform EditMode -testFilter "GrabStyleTests;GrabStruggleTests"`.
- [ ] **Step 3: Implement.** Grip low point = `PinLowGripFraction` when `Style == Pin || BoreDown`; shove factor multiplies grip while its timer runs (timer counts down in `Step`). `IsLoose` threshold follows the active low point.
- [ ] **Step 4: Run; all pass (old struggle tests too).**

### Task 2: Core shove rules

**Files:**
- Create: `Assets/Scripts/Core/Rules/ShoveRules.cs`
- Test: `Assets/Tests/EditMode/ShoveRulesTests.cs`

**Interfaces:**
- Produces:
  - `public sealed class ShoveTuning { public float MinClosingSpeed = 1.5f; public float ProgressPerRatio = 0.14f; public float MaxProgress = 0.9f; public float CooldownSeconds = 0.6f; public float StaminaCost = 20f; public float StaggerSeconds = 0.4f; public float RetargetWindowSeconds = 2f; }`
  - `public static class ShoveRules { public static float Progress(float shoverMass, float closingSpeed, float oniMass, ShoveTuning tuning); }` — 0 if closing speed < min, any mass ≤ 0 or NaN; else `min(MaxProgress, ProgressPerRatio × shoverMass × closingSpeed / oniMass)`.
  - `GrabStruggle.Shove(bonus)` does `if (Progress < ShoveProgressCap) Progress = min(ShoveProgressCap, Progress + bonus)` (shoves never push progress past the cap; the held player's own push can), and starts the grip factor timer (`ShoveGripSeconds`).

- [ ] **Step 1: Failing tests** — `ASprintingShoverAlmostFreesFromALightOni` (70 kg, 6 m/s, oni 65 → 0.9), `ABreakerTakesMoreThanOneShove` (70, 6, 220 → < 0.5), `ShovesNeedAMovingBody` (speed 1.0 → 0; mass 0 → 0; NaN → 0), and in `GrabStruggleTests`: `ShovesAloneNeverFree` (ten shoves of 0.9 → `Progress == 0.95`, phase `Holding`), `AShoveLoosensTheGripForASecond` (grip after shove ≈ half; after 1.1 s back to normal).
- [ ] **Step 2: Run, fail. Step 3: implement. Step 4: run, pass.**

### Task 3: Runtime styles, drag and fling

**Files:**
- Modify: `Assets/Scripts/Runtime/PlayerGrab.cs`, `Assets/Scripts/Runtime/OniController.cs` (expose `GrabStyleTuning GrabStyleTuning`), `Assets/Scripts/Runtime/GrayboxAudio.cs` (`PlayDragTell()` low growl, synthesized like the others)
- Test: `Assets/Tests/PlayMode/GrabPlayTests.cs` (or new `GrabStylePlayTests.cs` reusing its `Arena` helpers)

**Interfaces:**
- Consumes: Task 1 API; `OniController.LastIntent.NextRoom`; `RoomMap` room centre lookup and the room's `RoomHazard.IsActive`.
- Produces: `PlayerGrab.Style` (GrabStyle of the current grab); `PlayerGrab.DragTarget` (Vector3, valid while dragging); `PlayerGrab.LastFlung` (bool, for tests/HUD).

- [ ] **Step 1: Failing PlayMode tests** — `ABreakerPins` (oni `ApplyArchetype(Breaker)`, no input → knockdown with Slam-range damage 45–65), `AStalkerDragsTowardItsNextRoom` (Stalker, set its intent target room adjacent; after 1.2 s player moved ≥ 1 m toward that room's centre), `ADragEndsInAFlingNotAKnockdown` (after 2.2 s: not busy, not knocked down, `IsStaggered`, HP lost in Hit range, held item still in hand), `ADragStopsWhenSpikesRiseAhead` (activate hazard in the target room mid-drag → flung within 0.2 s), `ADragIntoAWallStopsAtTheWall` (wall placed 1 m ahead → player never passes the wall plane), `NoDragWhenTheNextRoomIsThisRoom` (fling at end of tell, player moved < 0.3 m).
- [ ] **Step 2: Run, fail.**
- [ ] **Step 3: Implement.** `Begin` picks `GrabStyleRules.For(oni.Body, oni.GrabStyleTuning)`. During the tell play `PlayDragTell` once and one rumble pulse. While `IsDragging` move player (`CharacterController.Move`) and oni together toward `DragTarget` at `DragSpeed`, report actual distance with `Travelled`; check the target room's hazard each frame → `CancelDrag`. On `Flung`: `Health.Apply(DamageEvent.FromContact(DamageTier.Hit, ...))`, `Stagger(0.4f, 0.5f)`, `Clear()` without stun. On knockdown use `Struggle.KnockdownTier`.
- [ ] **Step 4: Run new tests + all `GrabPlayTests`; pass.**

### Task 4: Runtime shove and retarget

**Files:**
- Modify: `Assets/Scripts/Runtime/OniController.cs` (detect shoves while `IsGrabbing`; `ShoveTuning Shove`), `Assets/Scripts/Runtime/PlayerGrab.cs` (`OnShoved(PlayerRig shover)`), `Assets/Scripts/Core/Ai/OniBrain.cs` (`void FeelContact(int playerId, RoomId room)`: counts as seeing that player now → pursue it), `GrayboxAudio.cs` (`PlayShoveThud()`)
- Test: `Assets/Tests/PlayMode/CoopShovePlayTests.cs`, EditMode `OniBrainTests` case `FeltContactIsPursued`

**Interfaces:**
- Produces: `OniController.LastShover` (PlayerRig) and `LastShoveAt` (float); `PlayerGrab.OnShoved(PlayerRig shover, float progress)`.

- [ ] **Step 1: Failing tests** — `OniBrainTests.FeltContactIsPursued` (after `FeelContact(1, room)`, next intent `TargetPlayerId == 1`, state Chase). PlayMode (2 players): `ASprintingTeammateShoveRaisesEscapeProgress` (P2 moved into the oni at 6 m/s → P1 `Struggle.Progress` up ≥ 0.2; P2 stamina −20, `IsStaggered`), `AWalkingTouchIsNotAShove` (1 m/s → no change), `TheHeldPlayerCannotShoveItsOwnOni`, `ShovesAloneDoNotFree` (three shoves, P1 no input → still holding until knockdown/cap), `TheOniTurnsOnTheShover` (shove, then P1 escapes → oni `LastIntent.TargetPlayerId` = P2's id within 0.5 s after stun ends).
- [ ] **Step 2: Run, fail. Step 3: implement** (closing speed = shover velocity · direction to oni; skip inactive rigs, the held rig and onis; per-shover cooldown). **Step 4: run, pass.**

### Task 5: Struggle noise and chain guard

**Files:**
- Modify: `Assets/Scripts/Runtime/PlayerController.cs` (`IsStruggleNoisy` true while `EmitNoise` window is active), `Assets/Scripts/Runtime/OniController.cs` (`IsLoudMoment` includes it, range `Tuning.StruggleHearingRange`), `Assets/Scripts/Core/Ai/OniTypes.cs` (`OniTuning.StruggleHearingRange = 12f`), `Assets/Scripts/Runtime/PlayerGrab.cs` (`GrabImmuneSeconds = 1f`, `CanBeGrabbed`)
- Test: `Assets/Tests/PlayMode/GrabPlayTests.cs`

- [ ] **Step 1: Failing tests** — `ASecondOniHearsAStruggleWithinTwelveMeters` (second oni 10 m away, no sight line → its intel belief of the player's room rises / it heads there), `AStruggleIsNotHeardFromFarAway` (20 m → unchanged), `ASecondOniCannotGrabRightAfterAnEscape` (escape, second oni in reach at once → only grazes for 1 s, grab after), `TheGrabbingOniIgnoresTheStruggleNoiseOfItsOwnHold` (no double report needed; just no exception/state change).
- [ ] **Step 2: Run, fail. Step 3: implement. Step 4: run, pass.**

### Task 6: Docs, full verification, builds

**Files:**
- Modify: `docs/design/decisions.md` (new D-052 confirmed: the agreed points in Global Constraints), `CLAUDE.md` (Grab and struggle bullet: styles, drag, shove, retarget, noise, chain guard), `.opencode/skills/unity-graybox/SKILL.md`, spec §8 note "計畫 3 已實作".

- [ ] **Step 1:** Write docs.
- [ ] **Step 2:** Full EditMode, then full PlayMode (background, ~15 min). Known flakes `GrayboxViewTests.TheOniStillChasesAndCatchesWithoutItsLook`, `PlayerInputTests.JumpLeavesTheGroundOnlyOnce`: rerun alone before reporting.
- [ ] **Step 3:** Regenerate scene (`GrayboxSceneBuilder.Build`), build Mac (`GrayboxMacBuilder.Build`, expect `macOS build result: Succeeded`).
- [ ] **Step 4:** Report totals, flakes, anything deviating from this plan.
