# 捕捉機制 計畫 1：血量刻度與分級傷害 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Replace the 3-pip HP with a 0–100 vitality scale, a critical zone at 1/4, and tiered physics-based damage through one damage entry point, so every later capture feature (grab, knockdown, drones) has a health model to build on.

**Architecture:** Health rules move into Core (`Vitality`, `DamageRules`, `DamageEvent`); Runtime `PlayerHealth` becomes a thin adapter that keeps its public shape (`TakeDamage(int, string)`, `CurrentHealth`, `MaxHealth` as a settable int) so existing tests and callers keep compiling. The oni touch becomes a `Hit`-tier event scaled by momentum (interim until plan 2 adds the grab); spikes, injector and HUD move to the new scale.

**Tech Stack:** Unity 6000.3.10f1, C#, NUnit (EditMode for Core, PlayMode for scene behaviour), IMGUI HUD.

**Spec:** `docs/design/2026-10-29-capture-mechanic-design.md` (§5.3, §5.7, §6.1, §6.2, §7). This is plan 1 of 4; see "Later plans" at the end.

## Global Constraints

- Core (`Assets/Scripts/Core`, asmdef `HideNSeek.Core`) must not reference `UnityEngine`; Runtime depends on Core, never the reverse.
- HP is an **integer 0–100** (`Vitality.DefaultMax = 100`). Integer keeps every existing `int` caller and test compiling.
- Critical zone: `Current <= Max / 4` (25 of 100). Spec: "血量與體力都高於 1/4 才爬得起來", so exactly 1/4 is critical.
- Any source that takes HP to 0 is a failure (spec §5.2) — unchanged path `GrayboxGame.OnPlayerDown`.
- No in-floor regeneration; only items heal (spec §5.3). Medical injector heals **35** (spec §6.2).
- Spikes: **15 HP per 1.5 s tick** (spec §6.2).
- Damage tiers (spec §5.3, numbers from §6.2, reviewed): `Graze` 3–8, `Hit` 20–30, `Tackle` 35–45, `Slam` 45–65. Physics (attacker mass × closing speed) only picks the value inside a tier. Reference momentum for the top of a tier: **690 kg·m/s** (standard oni 150 kg × chase 4.59 m/s).
- Do not hand-edit `Assets/Scenes/Graybox.unity`; regenerate with `GrayboxSceneBuilder.Build`. Rebuild the Mac app at the end.
- Docs and in-game text are Traditional Chinese.
- The user commits only on request: the "Commit" steps below are to be run only when the user has asked for commits in this execution.

Unity binary: `/Applications/Unity/Hub/Editor/6000.3.10f1/Unity.app/Contents/MacOS/Unity` (below: `$UNITY`). The Editor must not have the project open.

```bash
# EditMode, one fixture
$UNITY -batchmode -nographics -projectPath "$(pwd)" -runTests -testPlatform EditMode -testFilter VitalityTests -testResults /tmp/edit.xml -logFile /tmp/edit.log
# PlayMode, one fixture
$UNITY -batchmode -nographics -projectPath "$(pwd)" -runTests -testPlatform PlayMode -testFilter HealthPlayTests -testResults /tmp/play.xml -logFile /tmp/play.log
# result line
grep -o 'total="[0-9]*" passed="[0-9]*" failed="[0-9]*"' /tmp/edit.xml | head -1
```

## Review Focus

1. Healing above max clamps to max; a player already at 0 HP (out) is never healed back, and healing never changes `PlayerStatus`. Eligibility to heal (active rig, intermission) is the caller's job. Test: Task 1 `HealClampsToMax`, Task 3 `HealNeverRevivesAnOutPlayer`; the escaped-in-intermission case is covered by `IntermissionFlowTests.HarshBandagingInTheIntermissionUsesAnInjector`.
2. Damage arriving while already at 0, while invulnerable, or with a non-positive amount → ignored, `OnPlayerDown` fires once only. Test: Task 1 `DamageAtZeroIsIgnored`, Task 3 `DownFiresOnceAtZero`.
3. Tests and tools set `MaxHealth = 999` then call `ResetHealth()` → new max is used and current is full. Test: Task 3 `ChangingMaxThenResetUsesTheNewMax`.
4. Momentum that is negative (moving apart), NaN or huge → bottom of tier, never above the tier's max, never NaN. Test: Task 2 `MomentumIsClampedInsideTheTier`.
5. HP exactly at 25 → critical; 26 → not critical. Test: Task 1 `CriticalIsAtOrBelowAQuarter`.

---

### Task 1: Core `Vitality`

**Files:**
- Create: `Assets/Scripts/Core/Rules/Vitality.cs`
- Test: `Assets/Tests/EditMode/VitalityTests.cs`

**Interfaces:**
- Produces:
  - `public sealed class Vitality` (namespace `HideNSeek.Core`)
    - `public const int DefaultMax = 100;`
    - `public const float CriticalFraction = 0.25f;`
    - `public Vitality(int max = DefaultMax)`
    - `public int Max { get; }`, `public int Current { get; }`
    - `public bool IsDown => Current <= 0;`
    - `public bool IsCritical => Current <= CriticalThreshold;` with `public int CriticalThreshold => (int)Math.Floor(Max * CriticalFraction);`
    - `public float Ratio => Max <= 0 ? 0f : (float)Current / Max;`
    - `public int Damage(int amount)` — returns HP actually removed (0 if amount ≤ 0 or already down); never below 0.
    - `public int Heal(int amount)` — returns HP actually restored; clamps to `Max`; 0 when down.
    - `public void Reset(int max)` — sets `Max` (min 1) and `Current = Max`.

- [ ] **Step 1: Write the failing tests** in `VitalityTests.cs`:
  - `StartsFullAtOneHundred`: `new Vitality()` → `Max == 100`, `Current == 100`, `!IsCritical`, `!IsDown`.
  - `DamageLowersAndStopsAtZero`: `Damage(30)` returns 30, `Current == 70`; `Damage(500)` returns 70, `Current == 0`, `IsDown`.
  - `DamageAtZeroIsIgnored`: at 0, `Damage(10)` returns 0; `Damage(0)` and `Damage(-5)` on a full one return 0 and leave 100.
  - `CriticalIsAtOrBelowAQuarter`: `CriticalThreshold == 25`; at 26 `!IsCritical`; at 25 `IsCritical`; with `Reset(999)` threshold is 249.
  - `HealClampsToMax`: from 60, `Heal(35)` returns 35 → 95; `Heal(35)` returns 5 → 100; when down, `Heal(35)` returns 0 and stays 0.
  - `ResetUsesTheGivenMax`: `Reset(999)` → `Max == 999`, `Current == 999`; `Reset(0)` → `Max == 1`.

- [ ] **Step 2: Run** `-testFilter VitalityTests` (EditMode). Expected: compile failure / FAIL ("Vitality could not be found").

- [ ] **Step 3: Implement `Vitality`** as specified in Interfaces (plain `System.Math`, no Unity types).

- [ ] **Step 4: Run** `-testFilter VitalityTests`. Expected: all PASS.

- [ ] **Step 5: Commit** `git add Assets/Scripts/Core/Rules/Vitality.cs* Assets/Tests/EditMode/VitalityTests.cs*` → `git commit -m "feat(core): add Vitality 0-100 health with critical quarter"`

---

### Task 2: Core damage tiers and the damage event

**Files:**
- Create: `Assets/Scripts/Core/Rules/DamageRules.cs` (holds `DamageTier`, `DamageTuning`, `DamageEvent`, `DamageRules`)
- Test: `Assets/Tests/EditMode/DamageRulesTests.cs`

**Interfaces:**
- Consumes: `Planar` (`Assets/Scripts/Core/Character/BodyMotion.cs`).
- Produces (namespace `HideNSeek.Core`):
  - `public enum DamageTier { Fixed, Graze, Hit, Tackle, Slam }` — `Fixed` means "use `DamageEvent.Amount` as given" (spikes, tests).
  - `public sealed class DamageTuning` with public fields: `GrazeMin = 3, GrazeMax = 8, HitMin = 20, HitMax = 30, TackleMin = 35, TackleMax = 45, SlamMin = 45, SlamMax = 65` (ints) and `ReferenceMomentum = 690f`.
  - `public struct DamageEvent { public DamageTier Tier; public int Amount; public float Momentum; public string Source; public bool CanKnockDown; }`
    - `public static DamageEvent Fixed(int amount, string source)` — `Tier = Fixed`, `CanKnockDown = false`.
    - `public static DamageEvent FromContact(DamageTier tier, float momentum, string source, DamageTuning tuning)` — fills `Amount = DamageRules.Amount(tier, momentum, tuning)`, `CanKnockDown = tier == Tackle || tier == Slam` (data the grab plan reads; drones will send `false`, spec §5.7 / review #13).
  - `public static class DamageRules`
    - `public static int Amount(DamageTier tier, float momentum, DamageTuning tuning)` — `t = clamp01(momentum / ReferenceMomentum)` (NaN/negative → 0); `round(lerp(min, max, t))`; `Fixed` → 0 (caller supplies the amount).
    - `public static float ClosingMomentum(float attackerMass, Planar attackerVelocity, Planar targetVelocity, Planar attackerToTarget)` — `mass × max(0, dot(attackerVel − targetVel, normalize(attackerToTarget)))`; zero-length direction → 0.

- [ ] **Step 1: Write the failing tests** in `DamageRulesTests.cs`:
  - `EachTierStaysInsideItsRange`: for momentum 0 → `Amount(Graze)==3, Hit==20, Tackle==35, Slam==45`; momentum 690 → `8, 30, 45, 65`.
  - `MomentumPicksTheValueInsideTheTier`: `Amount(Hit, 345f) == 25`.
  - `MomentumIsClampedInsideTheTier`: momentum `-50f`, `float.NaN` → bottom of tier; `1e9f` → top of tier.
  - `ClosingMomentumOnlyCountsSpeedTowardTheTarget`: oni 150 kg at (4.59,0) toward target at +X standing still → `688.5f ±0.01`; target running away at (4.59,0) → 0; oni moving away (−4.59,0) → 0; zero direction → 0.
  - `FixedEventsKeepTheirAmountAndNeverKnockDown`: `DamageEvent.Fixed(15,"spikes")` → `Amount==15`, `Tier==Fixed`, `!CanKnockDown`.
  - `OnlyTacklesAndSlamsCanKnockDown`: `FromContact(Graze/Hit, …)` → false; `Tackle/Slam` → true.

- [ ] **Step 2: Run** `-testFilter DamageRulesTests`. Expected: FAIL (types missing).

- [ ] **Step 3: Implement** the types in `DamageRules.cs` per Interfaces.

- [ ] **Step 4: Run** `-testFilter DamageRulesTests`. Expected: PASS.

- [ ] **Step 5: Commit** `git add Assets/Scripts/Core/Rules/DamageRules.cs* Assets/Tests/EditMode/DamageRulesTests.cs*` → `git commit -m "feat(core): tiered damage with momentum inside each tier"`

---

### Task 3: `PlayerHealth` becomes a Vitality adapter with one damage entry

**Files:**
- Modify: `Assets/Scripts/Runtime/PlayerHealth.cs` (whole file, ~75 lines)
- Test: Create `Assets/Tests/PlayMode/HealthPlayTests.cs` (load pattern: copy `Load`/`Frames` helpers from `Assets/Tests/PlayMode/IntermissionFlowTests.cs`)

**Interfaces:**
- Consumes: `Vitality` (Task 1), `DamageEvent` (Task 2).
- Produces (Runtime, namespace `HideNSeek`), keeping existing members:
  - `public int MaxHealth = Vitality.DefaultMax;` (still a settable field; read on `Awake` and `ResetHealth`)
  - `public float InvulnerabilitySeconds = 1.2f;` (unchanged; plan 2 replaces it with oni stumble per spec §6.3)
  - `public int CurrentHealth => vitality.Current;`
  - `public bool IsCritical => vitality.IsCritical;`
  - `public float Ratio => vitality.Ratio;`
  - `public DamageEvent LastDamage { get; private set; }` and existing `LastDamageTime`, `IsInvulnerable`
  - `public bool Apply(DamageEvent damage)` — the single entry: ignores `Amount <= 0`, already down, invulnerable, or `rig != null && !rig.IsActive`; otherwise `vitality.Damage`, sets `LastDamage`, `LastDamageTime`, invulnerability, plays `GrayboxAudio.PlayDamage()`, and on reaching 0 calls `GrayboxGame.Instance.OnPlayerDown(rig, damage.Source)` exactly as today. Returns true when HP was removed.
  - `public bool TakeDamage(int amount, string source) => Apply(DamageEvent.Fixed(amount, source));` (kept for existing callers/tests)
  - `public int Heal(int amount)` — returns HP restored; pure resource change with no rig-status guard (`Vitality.Heal` returns 0 at 0 HP, so an out player stays down; callers decide eligibility).
  - `public void ResetHealth()` — `vitality.Reset(MaxHealth)`; clears invulnerability and `LastDamageTime = -10f`.

- [ ] **Step 1: Write the failing PlayMode tests** in `HealthPlayTests.cs`:
  - `APlayerStartsAtOneHundred`: after load, `game.Health.MaxHealth == 100`, `CurrentHealth == 100`, `!IsCritical`.
  - `ChangingMaxThenResetUsesTheNewMax`: set `MaxHealth = 999`, `ResetHealth()` → `CurrentHealth == 999`.
  - `ApplyRemovesTheEventAmountAndRemembersIt`: `InvulnerabilitySeconds = 0`; `Apply(DamageEvent.FromContact(DamageTier.Hit, 0f, "oni", new DamageTuning()))` → `CurrentHealth == 80`, `LastDamage.Tier == Hit`.
  - `DownFiresOnceAtZero`: invulnerability 0; `TakeDamage(100, "test")` → `rig.Status == PlayerStatus.Out` (single player: `game.RoundOver`); a second `TakeDamage(10,…)` returns false.
  - `CriticalAtAQuarter`: invulnerability 0; `TakeDamage(75,"test")` → `IsCritical`; fresh reset then `TakeDamage(74,…)` → `!IsCritical`.
  - `HealNeverRevivesAnOutPlayer`: invulnerability 0, `TakeDamage(100,"test")` → `Status == Out`; `Heal(35)` returns 0, `CurrentHealth` stays 0, `Status` still `Out`.

- [ ] **Step 2: Run** `-testPlatform PlayMode -testFilter HealthPlayTests`. Expected: FAIL (`Apply`, `IsCritical` missing; max is 3).

- [ ] **Step 3: Rewrite `PlayerHealth`** per Interfaces; it owns a private `Vitality vitality` created in `Awake` from `MaxHealth`.

- [ ] **Step 4: Run** `-testFilter HealthPlayTests`, then the whole PlayMode suite. Expected: `HealthPlayTests` PASS. Fix any existing test that hard-codes the old 3-HP scale:
  - `SplitScreenTests.OnePlayersHealthDoesNotChangeTheOthersHudNumbers` (`MaxHealth - 1` after `TakeDamage(1)`) stays valid — verify, do not change.
  - `CoopPlayersTests` loop `for (i < MaxHealth) TakeDamage(1)` stays valid (100 iterations, invulnerability 0) — verify.
  - Any assertion that one oni touch removes exactly 1 HP is updated in Task 4, not here.

- [ ] **Step 5: Commit** `git add Assets/Scripts/Runtime/PlayerHealth.cs Assets/Tests/PlayMode/HealthPlayTests.cs*` → `git commit -m "feat: PlayerHealth wraps Core Vitality with a single damage entry"`

---

### Task 4: Damage sources and healing on the new scale

**Files:**
- Modify: `Assets/Scripts/Runtime/OniController.cs:1657-1677` (`TryCatch`)
- Modify: `Assets/Scripts/Runtime/PlayerPressure.cs:11` (`DamagePerTick`)
- Modify: `Assets/Scripts/Runtime/PlayerRig.cs:270-285` (`UseTacticalItem`, MedicalInjector) and `Assets/Scripts/Runtime/GrayboxGame.cs` (`TreatInjuries`, `rig.Health.Heal(1)`)
- Create: `Assets/Scripts/Core/Items/ItemTuning.cs` — `public static class ItemTuning { public const int MedicalInjectorHeal = 35; }`
- Test: extend `Assets/Tests/PlayMode/HealthPlayTests.cs`; update `Assets/Tests/PlayMode/IntermissionFlowTests.cs` (the `hp + 1` assertion)

**Interfaces:**
- Consumes: `PlayerHealth.Apply`, `DamageEvent.FromContact`, `DamageRules.ClosingMomentum`, `DamageTuning`, `OniController.Body.Mass`, `OniController.PlanarVelocity`, `PlayerController.PlanarVelocity`.
- Produces: `OniController.DamageTuning` public field (`new DamageTuning()`), used again by plan 2.

- [ ] **Step 1: Write the failing tests** (PlayMode, in `HealthPlayTests.cs`):
  - `AnOniTouchIsAHitScaledByMomentum`: place an enabled oni next to the player with line of sight (reuse the setup in `OniVisionTests`/`OniChaseTests` that already waits for a catch); after the first catch, `100 - CurrentHealth` is between 20 and 30 inclusive and `LastDamage.Tier == DamageTier.Hit`, `LastDamage.Source == "oni"`.
  - `SpikesTakeFifteenPerTick`: `game.Pressure.DamagePerTick == 15` and, reusing the overstay setup in `PressureTests` (`ARoomAllowsEightSecondsBeforeTheSpikesRise`), the first spike tick leaves `CurrentHealth == 85`.
  - `TheInjectorHealsThirtyFive`: invulnerability 0; `TakeDamage(50)`; put `PickupType.MedicalInjector` in slot 0 and `rig.UseTacticalItem()` → `CurrentHealth == 85`.
  - Update `IntermissionFlowTests.HarshBandagingInTheIntermissionUsesAnInjector`: `TakeDamage(1,…)` becomes `TakeDamage(50,…)`, expectation `hp + 1` becomes `hp + ItemTuning.MedicalInjectorHeal`.

- [ ] **Step 2: Run** `-testFilter "HealthPlayTests;IntermissionFlowTests"`. Expected: the new/updated tests FAIL.

- [ ] **Step 3: Implement:**
  - `TryCatch`: replace `rig.Health.TakeDamage(1, "oni")` with `rig.Health.Apply(DamageEvent.FromContact(DamageTier.Hit, DamageRules.ClosingMomentum(Body.Mass, planar(PlanarVelocity), planar(rig.Controller.PlanarVelocity), planar(rig.transform.position - transform.position)), "oni", DamageTuning))`; keep the cooldown and the D-038 walled check unchanged.
  - `PlayerPressure.DamagePerTick = 15`.
  - Both injector heals use `ItemTuning.MedicalInjectorHeal`.

- [ ] **Step 4: Run** the full PlayMode suite. Expected: all pass. Tests that wait for "HP changed" or set `MaxHealth = 999` need no change; any test asserting an exact post-catch HP of `max - 1` is updated to the Hit range (20–30 removed).

- [ ] **Step 5: Commit** `git add -A Assets/Scripts Assets/Tests` → `git commit -m "feat: oni hits, spikes and injector on the 100-point scale"`

---

### Task 5: HUD bar, critical cues and post-process

**Files:**
- Modify: `Assets/Scripts/Runtime/TacticalUI.cs:140` — add `public static void DrawHealthBar(Rect rect, float ratio, bool critical)` next to `DrawHealthPips` (bar fill `GreenAccent`, `AmberAccent` above critical but ≤ 50%, `RedAccent` pulsing when critical; reuse `DrawProgressBar`). Keep `DrawHealthPips` (unused afterwards is fine; delete only if nothing references it).
- Modify: `Assets/Scripts/Runtime/GrayboxHUD.cs:395-398` (player panel row) and `:1174-1175` (intermission status `maxHp` fallback `3` → `Vitality.DefaultMax`).
- Modify: `Assets/Scripts/Runtime/RetroIndustrialCameraEffect.cs:239` — heartbeat when `rig.Health.IsCritical` instead of `CurrentHealth == 1`.
- Test: extend `Assets/Tests/PlayMode/HealthPlayTests.cs`.

**Interfaces:**
- Consumes: `PlayerHealth.Ratio`, `PlayerHealth.IsCritical`, `CurrentHealth`, `MaxHealth`.

- [ ] **Step 1: Write the failing test** `TheHeartbeatFollowsTheCriticalZone` (PlayMode): expose `public bool HeartbeatActive { get; private set; }` on `RetroIndustrialCameraEffect` (set in `Update` where the heartbeat is computed); with invulnerability 0, after `TakeDamage(74)` → `!HeartbeatActive` (after one frame); after `TakeDamage(1)` (HP 25) → `HeartbeatActive`.

- [ ] **Step 2: Run** `-testFilter HealthPlayTests`. Expected: FAIL (`HeartbeatActive` missing).

- [ ] **Step 3: Implement** the HUD row as `"HP"` label, `DrawHealthBar(hpBarRect, health.Ratio, health.IsCritical)`, number `CurrentHealth + "/" + MaxHealth`, and the text `"危急"` in `RedAccent` beside it when critical; heartbeat condition as above.

- [ ] **Step 4: Run** `-testFilter "HealthPlayTests;RetroIndustrialPostProcessTests;SplitScreenTests"`. Expected: PASS. Then regenerate the scene (`GrayboxSceneBuilder.Build`) and look at the HUD once in the Editor or the Mac build: the bar reads in both single and split screen (spec §3 split-screen constraint).

- [ ] **Step 5: Commit** `git add -A Assets` → `git commit -m "feat(hud): continuous health bar with critical state"`

---

### Task 6: Decisions, docs, full verification and rebuild

**Files:**
- Modify: `docs/design/decisions.md` — add **D-050「血量改為 100 刻度、分級傷害與統一傷害入口」** (date 2026-10-29, 已確認並實作, citing the spec §5.3/§5.7/§6.2 values above and that the oni touch is a `Hit` until plan 2 adds the grab); in「提案中，尚未鎖定」remove「3 HP」and「地板刺每 1.5 秒扣 1 HP」, and change「魔王抓到扣 1 HP + 擊退 + 短暫無敵」to point at the capture design (grab arrives in plan 2).
- Modify: `CLAUDE.md` room-pressure bullet (`PlayerHealth (3 HP, …)`) → `PlayerHealth` (Core `Vitality` 0–100, critical ≤ 25, single entry `Apply(DamageEvent)`); add one line on `DamageRules` tiers.
- Modify: `.opencode/skills/unity-graybox/SKILL.md` — same contract change.
- Modify: `docs/design/2026-10-29-capture-mechanic-design.md` header status → "計畫 1 已實作".

- [ ] **Step 1: Run the full EditMode suite.** Expected: `failed="0"`.
- [ ] **Step 2: Run the full PlayMode suite** (background, ~15 min). Expected: `failed="0"`. A failure in `GrayboxViewTests.TheOniStillChasesAndCatchesWithoutItsLook` that passes on two isolated reruns is the known order-dependent flake; report it as such, do not "fix" by loosening the test.
- [ ] **Step 3: Regenerate the scene** (`GrayboxSceneBuilder.Build`) and **build the Mac app** (`GrayboxMacBuilder.Build`). Expected: log line `macOS build result: Succeeded`.
- [ ] **Step 4: Update the docs** listed above.
- [ ] **Step 5: Commit** `git add -A` → `git commit -m "docs: D-050 health scale and tiered damage"` (only with the user's go-ahead; never push without being asked).

---

## Later plans (not in this plan)

Each is written after the previous one lands, against the same spec:

- **Plan 2 — Grab and struggle:** `ContactRules` (miss/graze/grab + front/side/back), `GrabState`, struggle force with the oni's grip rhythm, environment-assisted release (door frame, door leaf, wall, spikes), knockdown and the 1/4 check (HP before the knockdown, stamina at the grab), failure reason readout, item use while grabbed as item data, graze tempo costs, oni stumble instead of player invulnerability, camera drift + audio/rumble timing cues, reduce-motion option, tutorial grab. (Spec §5.1, §5.2, §5.4, §5.4.1, §6.3, §6.7.)
- **Plan 3 — Grab styles by body and co-op assist:** `GrabStyle` from `BodySpec` (pin for heavy, drag for light, mixed), pin phase, drag destination from the oni's own intel with a tell, teammate push/disrupt raising the escape odds, oni retargets the rescuer, struggle noise as evidence. (Spec §5.5, §5.6, §6.3, §7.1.)
- **Plan 4 — Measurement and platforms:** per-floor metrics (time, rooms entered, items used, contact grade ratio, continue rate), a headless time-to-death estimate, touch controls review. (Spec §6.8, §6.9.)
