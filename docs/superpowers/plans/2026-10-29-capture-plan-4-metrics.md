# 捕捉機制 計畫 4：每層數據、存活時間估算與觸控檢查 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Every played floor leaves one CSV row (time, rooms, items, every kind of oni contact, how the floor ended) so playtests show whether grabs stay rare and players explore more; a headless estimate reports how many hits and how long a player lasts with today's numbers; a written touch review lists where the grab inputs crowd a phone.

**Architecture:** Core `FloorStats` grows the new counters and a `FloorOutcome`; Core `FloorMetricsCsv` formats a header and a row (pure string work, testable). Runtime calls the counters where the events already happen and `FloorMetricsLog` appends the row to `Application.persistentDataPath/playtest-metrics.csv` exactly once per floor, before `Stats.Reset()`. Core `SurvivalEstimate` computes hits-to-death from the damage tuning; an `[Explicit]` EditMode test writes `Logs/survival-estimate.md`.

**Tech Stack:** Unity 6000.3.10f1, C#, NUnit EditMode/PlayMode, IMGUI HUD.

**Spec:** `docs/design/2026-10-29-capture-mechanic-design.md` §6.8, §6.9 (and §1 for why). User decisions 2026-10-29 (「依照建議」): record the counters below; CSV in the save folder; debrief shows grab counts but the score formula does **not** change; survival estimate is a report only; touch = review document only, no touch code.

## Global Constraints

- Core must not reference `UnityEngine`. Don't hand-edit the scene. Docs/in-game text Traditional Chinese. No commits by the implementer.
- `Debrief.Score` / `Debrief.Grade` and `DebriefTuning` stay exactly as they are (existing tests must pass unchanged).
- The estimate never drives tuning (CLAUDE.md rule for simulations); it only reports.
- CSV writes must never break play: any IO exception is caught and logged with `Debug.LogWarning`, the game continues. PlayMode tests must not write into the real save folder: `FloorMetricsLog.PathOverride` (static string, null = default) is set to a scratch path in `PlayModeSetUp` and cleared after.
- Counters count in co-op for all players together (like `SpikeHits` today); the row carries `Players` (1 or 2).

## Counters (added to `FloorStats`)

`RoomsEntered` (distinct rooms any player entered this floor, including the spawn room), `ItemsUsed`, `Grazes`, `Grabs`, `Knockdowns`, `Escapes` (struggle escapes, item escapes included), `ItemEscapes`, `Flings`, `Shoves`, plus `FloorOutcome Outcome { None, Cleared, Died, Abandoned }`.

CSV columns, in this order (header row written when the file is new or empty):
`timestamp,run_seed,floor,difficulty,players,outcome,seconds,rooms_entered,items_collected,items_used,chases,spike_hits,grazes,grabs,knockdowns,escapes,item_escapes,flings,shoves,score`
- `timestamp` ISO 8601 UTC (`yyyy-MM-ddTHH:mm:ssZ`), passed in by the caller (Core takes it as a string). `seconds` with one decimal, invariant culture. `difficulty` = `DifficultyDefinition.Id`. `score` = `Debrief.Score` rounded to int. `outcome` lower-case (`cleared`/`died`/`abandoned`).

Where each counter is bumped (Runtime):
- `RoomsEntered`: `PlayerPressure` when `CurrentRoom` changes (pass the `RoomId`; `FloorStats.EnterRoom(int key)` keeps a set).
- `ItemsUsed`: `PlayerRig.UseTacticalItem` and `TryUseCaptureItem` when an item is actually consumed.
- `Grazes`: the graze branch in `OniController` (both the contact graze and the immune-window graze).
- `Grabs`: `PlayerGrab.Begin` returning true. `Knockdowns`: `KnockDown`. `Escapes`: `Escape`. `ItemEscapes`: `TryItemEscape` success (also counts in `Escapes`). `Flings`: `Fling`. `Shoves`: `OniController.DetectShoves` per landed shove.

Outcome and the one write per floor (`GrayboxGame`):
- `Cleared` where `Flow.EnterIntermission()` runs; `Died` where the round becomes Over with a failure; `Abandoned` when the floor is left mid-play (`ResetRound` while Playing with time > 0, `BackToMenu`, `QuitGame`).
- A `metricsWritten` flag per floor: write at the first outcome, ignore later ones, cleared together with `Stats.Reset()`. Floors with `Seconds == 0` (menu, preview only) write nothing.

## Review Focus

1. Dying then pressing reset → one `died` row, not a second `abandoned` row. Test: Task 3 `ADeathThenResetWritesOneRow`.
2. Co-op Success with one player out → `cleared`, counters include both players. Test: Task 3 `ACoopClearWritesOneClearedRow`.
3. Save folder unwritable → game keeps running, warning logged. Test: Task 2 `AnUnwritablePathDoesNotThrow` (PathOverride to a directory path).
4. Decimal separator: a machine locale using `,` still writes `12.5`. Test: Task 1 `SecondsUseAnInvariantDot`.
5. Re-entering the same room does not count twice. Test: Task 1 `RoomsCountOnce`.

---

### Task 1: Core counters and CSV row

**Files:** Modify `Assets/Scripts/Core/Progression/FloorStats.cs`; Create `Assets/Scripts/Core/Progression/FloorMetricsCsv.cs`; Test `Assets/Tests/EditMode/FloorMetricsTests.cs`.

**Interfaces (Produces):**
- `public enum FloorOutcome { None, Cleared, Died, Abandoned }`
- `FloorStats`: properties above; `void EnterRoom(int roomKey)`, `AddItemUsed()`, `AddGraze()`, `AddGrab()`, `AddKnockdown()`, `AddEscape(bool byItem)`, `AddFling()`, `AddShove()`, `void SetOutcome(FloorOutcome o)` (only if `Outcome == None`); `Reset()` clears all of them.
- `public struct FloorMetricsContext { public string Timestamp; public ulong RunSeed; public int Floor; public string Difficulty; public int Players; }`
- `public static class FloorMetricsCsv { public const string Header = "..."; public static string Row(FloorStats stats, FloorMetricsContext context); }` — score via `Debrief.Score(stats, null)`.

- [ ] **Step 1: Failing tests** — `RoomsCountOnce` (EnterRoom 3,3,5 → 2), `ResetClearsEverything`, `OutcomeIsSetOnce` (Died then Abandoned → Died), `EscapeByItemCountsBoth`, `HeaderHasTwentyColumns`, `ARowMatchesTheHeader` (split count equal, known values in place, e.g. `outcome` = `cleared`), `SecondsUseAnInvariantDot` (set `CultureInfo.CurrentCulture` to `de-DE` in the test, restore in finally; 12.5 s → `12.5`), `TheScoreIsUnchanged` (existing Debrief expectations with the new counters non-zero give the same score).
- [ ] **Step 2: Run, fail. Step 3: Implement. Step 4: Run EditMode `FloorMetricsTests;IntermissionTests` (and any existing debrief tests), pass.**

### Task 2: Runtime counting and the CSV file

**Files:** Modify `PlayerPressure.cs`, `PlayerRig.cs`, `OniController.cs`, `PlayerGrab.cs`, `GrayboxGame.cs`; Create `Assets/Scripts/Runtime/FloorMetricsLog.cs`; Modify `Assets/Tests/PlayMode/PlayModeSetUp.cs` (PathOverride); Test `Assets/Tests/PlayMode/FloorMetricsPlayTests.cs`.

**Interfaces (Produces):** `public static class FloorMetricsLog { public static string PathOverride; public static string FilePath { get; } public static bool Append(string header, string row); }` (creates the file with the header when missing or empty; returns false on any exception after `Debug.LogWarning`). `GrayboxGame.FinishFloor(FloorOutcome outcome)` (private or internal: set outcome, write once).

- [ ] **Step 1: Failing PlayMode tests** — `EnteringRoomsCounts` (walk/teleport the player through 2 new rooms → `RoomsEntered` = 3), `AGrabAndAnEscapeAreCounted` (reuse `GrabArenaTests`: Begin + sprint away → Grabs 1, Escapes 1, Grazes ≥ 0), `AKnockdownIsCounted`, `AnItemUseIsCounted`, `AnUnwritablePathDoesNotThrow`.
- [ ] **Step 2: Run, fail. Step 3: Implement. Step 4: Run new class + `GrabPlayTests;GrabStylePlayTests;CoopShovePlayTests;IntermissionFlowTests`, pass.**

### Task 3: One row per floor, and the debrief lines

**Files:** Modify `GrayboxGame.cs`, `GrayboxHUD.cs` (`DrawDebrief`: add two lines 「被抓住　N 次（掙脫 N／撲倒 N）」 and 「探索房間　N 間」; grow the panel height as needed, keep the score line last); Test `FloorMetricsPlayTests.cs`.

- [ ] **Step 1: Failing tests** — `AClearWritesOneClearedRow` (escape → file has header + 1 row, outcome `cleared`), `ADeathThenResetWritesOneRow`, `ResetMidFloorWritesAbandoned`, `ACoopClearWritesOneClearedRow` (2 players, one out, other escapes), `TheMenuAloneWritesNothing`.
- [ ] **Step 2: Run, fail. Step 3: Implement. Step 4: Run, pass.**

### Task 4: Survival estimate (report only)

**Files:** Create `Assets/Scripts/Core/Rules/SurvivalEstimate.cs`; Test `Assets/Tests/EditMode/SurvivalEstimateTests.cs` (normal tests) and `SurvivalEstimateReport` (`[Explicit]`, writes `Logs/survival-estimate.md`).

**Interfaces (Produces):**
- `public struct SurvivalScenario { public string Name; public DamageTier Tier; public float Momentum; public int SpikeTicksPerContact; }`
- `public static class SurvivalEstimate { public static int HitsToDeath(int maxHp, int damagePerHit); public static int HitsToCritical(int maxHp, int damagePerHit); public static (int min, int max) Damage(DamageTier tier, float momentum, DamageTuning tuning); }` — uses `DamageRules.Amount` at the tier's low and high end (no randomness).
- Report table (Traditional Chinese headings): for each scenario × standard/heavy/light oni momentum (`BodySpec.Oni/Breaker/Stalker` mass × chase speed): damage range, hits to critical (≤ 25), hits to death, for: graze only; grab escaped (graze); fling (Hit); knockdown Tackle; knockdown Slam; spikes 15/tick. Plus one paragraph explaining it is a reference, not a tuning target, and a time row: "if contacts happen every N seconds" for N = 20/40/60 → seconds to death.

- [ ] **Step 1: Failing tests** — `HitsToDeathRoundsUp` (100 HP, 30 dmg → 4), `HitsToCriticalStopsAtAQuarter` (100, 30 → 3: 70, 40, 10), `ZeroDamageNeverDies` (returns `int.MaxValue`), `DamageRangeFollowsTheTier` (Tackle within 35–45).
- [ ] **Step 2: Run, fail. Step 3: Implement. Step 4: Run, pass; then run `SurvivalEstimateReport` by name and check the file exists.**

### Task 5: Touch review, docs, verification

**Files:** Create `docs/design/2026-10-29-touch-grab-review.md` (Traditional Chinese): what the grab asks for at once (push direction, sprint burst at the loose moment, item use, camera drift), why each is hard on a phone, options with a recommendation (e.g. sprint burst as a flick on the move stick; item as a large context button that appears only while held; reduce-motion on by default on touch), what to playtest; marked 【Claude】 throughout as proposals, not decisions. Modify `CLAUDE.md` (intermission bullet: new counters, CSV path, `PathOverride`), `.opencode/skills/unity-graybox/SKILL.md`, `docs/design/decisions.md` (add to D-050/D-051 area a short note: metrics recorded per floor, score unchanged — as 已確認 since the user agreed), spec §8 note 「計畫 4 已實作」.

- [ ] **Step 1:** Write docs.
- [ ] **Step 2:** Full EditMode, then full PlayMode (background, ~15 min). Known flakes `GrayboxViewTests.TheOniStillChasesAndCatchesWithoutItsLook`, `PlayerInputTests.JumpLeavesTheGroundOnlyOnce`: rerun alone.
- [ ] **Step 3:** Regenerate scene, build Mac (`macOS build result: Succeeded`).
- [ ] **Step 4:** Report totals, the CSV path on the Mac build, and every deviation.
