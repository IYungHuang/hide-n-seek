# Collision & Interaction — Plan 1: Physical Abstractions and Character Contact

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Give every body in the game one physical abstraction (mass, restitution, anchored) and make character-to-character contact exchange momentum by classical mechanics, with oni archetypes and grab distance driven by data instead of switches and fixed numbers.

**Architecture:** Core gets engine-free physics data (`IPhysicalProperties`) and a pure impulse solver (`ContactImpulse`). Runtime gets one interface every movable thing implements (`IPhysicalBody`), a registry, and one system (`CharacterContacts`) that resolves contacts each frame before the oni grades a touch. Oni archetypes move into a data catalog (like `DifficultyCatalog`), so new character types are data plus a model, and grab distance is derived from measured bodies (`GrabGeometry`).

**Tech Stack:** Unity 6000.3.10f1, C#, NUnit EditMode/PlayMode; Core assembly has no `UnityEngine`.

**Spec:** `docs/superpowers/specs/2026-10-31-collision-and-interaction-design.md` (§5.1–5.3, §5.2, §8 decisions 1–2, §7 character rows). This is plan 1 of 4; see "Later plans" at the end.

## Global Constraints

- Core (`Assets/Scripts/Core`) stays `noEngineReferences`; Runtime and Editor depend on Core, never the reverse.
- Rules never read a bone or a look (D-039). Measuring a model happens in an Editor tool; its numbers are copied into Core data and pinned by an EditMode test.
- Rule capsule sizes (`BodySpec.Radius/Height`) do not change in this plan (spec §5.2, decision 2).
- Grab numbers stay (`GrabStruggle`, `GrabTuning`, `ShoveRules`); only `PlayerGrab` hold distance and `ContactTuning.SolidGrabDistance` change, and they are equal per oni (spec §3).
- Restitution for character contacts: 0.2; combined restitution of two bodies = the smaller of the two (my call, keeps person-vs-object at 0.2 per spec §7).
- Extensibility (user, 2026-10-31): a new interactable object or character type must be addable by implementing `IPhysicalBody` and adding a catalog entry, without editing the contact system or switch statements.
- Docs and user-facing text in Traditional Chinese; code and comments in English, matching the surrounding style.
- Run Unity as in CLAUDE.md (`-batchmode -nographics`, `-testFilter <name>`); rebuild the scene with `GrayboxSceneBuilder.Build` after Runtime changes that affect the bootstrap; rebuild the Mac app at the end.

## Review Focus

1. A player already held by an oni (and that oni) must not get knocked apart by the contact system — the grab would break every frame. (Task 4 test.)
2. Bodies on top of each other (distance ≈ 0, e.g. teleport or spawn) must not produce NaN velocities. (Task 2 and Task 4 tests.)
3. A player leaning on a standing Breaker for a second must not shove it across the room (resting contact must not accumulate impulses). (Task 4 test.)
4. A knocked-down player lying on the floor is not a collision target for the oni. (Task 4 test.)
5. Changing archetype data must not silently change the standard oni's numbers (refactor parity). (Task 5 test.)

---

### Task 1: Physical properties in Core

**Files:**
- Create: `Assets/Scripts/Core/Physics/IPhysicalProperties.cs`
- Modify: `Assets/Scripts/Core/Character/BodySpec.cs`
- Test: `Assets/Tests/EditMode/PhysicalPropertiesTests.cs`

**Interfaces:**
- Produces: `public interface IPhysicalProperties { float Mass { get; } float Restitution { get; } bool Anchored { get; } }` (namespace `HideNSeek.Core`). `BodySpec` implements it explicitly (`Mass` field already exists; add `public float Restitution = 0.2f;`, `Anchored` is always false for characters). Also `public static class PhysicalMath { public static float InverseMass(IPhysicalProperties p); public static float CombinedRestitution(IPhysicalProperties a, IPhysicalProperties b); }` — inverse mass is 0 when `Anchored` or `Mass <= 0`.

- [ ] **Step 1: Write the failing tests** — `EveryBodySpecIsAPhysicalBody` (Player/Oni/Breaker/Stalker: `Mass` equals the existing field, `Restitution` 0.2, `Anchored` false); `AnchoredBodiesHaveNoInverseMass`; `CombinedRestitutionIsTheSmaller` (0.2 and 0.3 → 0.2).
- [ ] **Step 2: Run** `-testPlatform EditMode -testFilter PhysicalPropertiesTests`; expect compile failure.
- [ ] **Step 3: Implement** the interface, `PhysicalMath` helpers and the `BodySpec` field.
- [ ] **Step 4: Run** the same filter; expect PASS.
- [ ] **Step 5: Commit** `feat: 物理性質介面（質量、恢復係數、固定）`.

### Task 2: Contact impulse solver (Core)

**Files:**
- Create: `Assets/Scripts/Core/Physics/ContactImpulse.cs`
- Test: `Assets/Tests/EditMode/ContactImpulseTests.cs`

**Interfaces:**
- Consumes: `IPhysicalProperties`, `PhysicalMath` (Task 1); `Planar` (existing, `BodyMotion.cs`).
- Produces:
  ```csharp
  public struct ImpulseResult { public float Impulse; public Planar DeltaA; public Planar DeltaB; }
  public static class ContactImpulse
  {
      // normal points from A to B (need not be unit length; zero length => no contact)
      public static ImpulseResult Resolve(Planar velocityA, IPhysicalProperties a, Planar velocityB, IPhysicalProperties b, Planar normal);
  }
  ```
  J = (1 + e)·closing / (invA + invB), closing = (vA − vB)·n̂; no impulse when closing ≤ 0, when both inverse masses are 0, or when the normal has zero length. DeltaA = −J·n̂·invA, DeltaB = +J·n̂·invB.

- [ ] **Step 1: Write the failing tests** with the spec §7 numbers (tolerance 0.02 m/s):
  - `ABreakerChargingAStandingPlayerThrowsThePlayerBack`: A = Breaker (220 kg) at (0, 4.15), B = Player at rest, normal (0,1) → DeltaB.Z ≈ +3.78, DeltaA.Z ≈ −1.20.
  - `ASprintingPlayerKnocksAStalkerBack`: A = Player at (0, 7.2), B = Stalker (65) → DeltaA.Z ≈ −4.16, DeltaB.Z ≈ +4.48.
  - `ASprintingPlayerBarelyMovesABreaker`: A = Player 7.2, B = Breaker → DeltaA.Z ≈ −6.55, DeltaB.Z ≈ +2.09.
  - `SeparatingBodiesExchangeNothing` (closing ≤ 0 → Impulse 0).
  - `AnAnchoredBodyTakesNothingAndReflectsTheOther` (B anchored: DeltaB 0, DeltaA.Z = −(1+0.2)·v).
  - `CoincidentBodiesExchangeNothing` (normal (0,0) → zeros, no NaN).
- [ ] **Step 2: Run** `-testFilter ContactImpulseTests`; expect FAIL.
- [ ] **Step 3: Implement** `ContactImpulse.Resolve`.
- [ ] **Step 4: Run**; expect PASS.
- [ ] **Step 5: Commit** `feat: 接觸衝量（依質量與相對速度交換動量）`.

### Task 3: One physical-body interface for everything that moves

**Files:**
- Create: `Assets/Scripts/Runtime/Physics/IPhysicalBody.cs`, `Assets/Scripts/Runtime/Physics/PhysicalBodies.cs`
- Modify: `Assets/Scripts/Runtime/PlayerController.cs`, `Assets/Scripts/Runtime/OniController.cs`
- Test: `Assets/Tests/PlayMode/PhysicalBodyPlayTests.cs`

**Interfaces:**
- Consumes: `IPhysicalProperties` (Task 1).
- Produces:
  ```csharp
  public interface IPhysicalBody
  {
      Vector3 Position { get; }            // centre on the floor plane is enough; contact uses flat distance
      float Radius { get; }
      Vector3 PlanarVelocity { get; }
      IPhysicalProperties Physical { get; }
      bool TakesContacts { get; }          // false while held, holding, knocked down, out or escaped
      void TakeImpulse(Vector3 newtonSeconds, IPhysicalBody from);
  }
  public static class PhysicalBodies
  {
      public static IReadOnlyList<IPhysicalBody> All { get; }
      public static void Register(IPhysicalBody body);
      public static void Unregister(IPhysicalBody body);
  }
  ```
  `PlayerController` and `OniController` implement it (register in `OnEnable`, unregister in `OnDisable`). `TakeImpulse` adds `newtonSeconds / Mass` to the body's carried planar velocity (`planar`), so `BodyMotion` carries it on. Player `TakesContacts` = active rig and not `Grab.IsBusy`; oni `TakesContacts` = not `IsGrabbing`. `PhysicalBodies` clears itself on scene load (`SceneManager.sceneUnloaded`) so tests do not leak bodies.

- [ ] **Step 1: Write the failing tests** — `PlayersAndOnisAreRegisteredPhysicalBodies` (after `Load(1)`, `PhysicalBodies.All` contains the player and every enabled oni); `AnImpulseChangesTheCarriedVelocity` (player at rest, `TakeImpulse((0,0,140), null)` → `PlanarVelocity.z` ≈ 2.0 the same frame); `AHeldPlayerTakesNoContacts` (after `rig.Grab.Begin(oni, 0f)`, both `TakesContacts` false).
- [ ] **Step 2: Run** `-testPlatform PlayMode -testFilter PhysicalBodyPlayTests`; expect FAIL.
- [ ] **Step 3: Implement** the interface, registry and both implementations.
- [ ] **Step 4: Run**; expect PASS. Also run `-testFilter GrabPlayTests` and `-testFilter CharacterViewTests`; expect PASS (nothing uses the impulses yet).
- [ ] **Step 5: Commit** `feat: 可受力的物體介面（玩家與魔王）`.

### Task 4: Character contacts exchange momentum before the touch is graded

**Files:**
- Create: `Assets/Scripts/Runtime/Physics/CharacterContacts.cs`
- Modify: `Assets/Scripts/Runtime/GrayboxBootstrap.cs` (add one `CharacterContacts` to the game object), `Assets/Scripts/Runtime/PlayerController.cs:720-745` (the oni overlap handler keeps pushing the player out of the oni but stops cancelling the velocity itself; it still records `LastOniImpact*` for the shove)
- Test: `Assets/Tests/PlayMode/CharacterContactPlayTests.cs`

**Interfaces:**
- Consumes: `IPhysicalBody`, `PhysicalBodies` (Task 3); `ContactImpulse.Resolve` (Task 2).
- Produces: `[DefaultExecutionOrder(-50)] public sealed class CharacterContacts : MonoBehaviour` that, every `Update` while `GrayboxGame.IsSimulationRunning`, resolves each pair of registered bodies whose flat centre distance ≤ `RadiusA + RadiusB + ContactSlack` (`public const float ContactSlack = 0.05f`) and that both have `TakesContacts`, calling `TakeImpulse` on both with ±J·n̂. It runs before `OniController.Update`, so `TryCatch` grades the touch with post-impact velocities (spec §5.3: impulse first, then graze/grab). It also exposes `public event Action<IPhysicalBody, IPhysicalBody, float> Contacted` (bodies and impulse) for noise and stats in later plans.

- [ ] **Step 1: Write the failing tests** (one player, one oni, others disabled; archetypes on via `GrayboxBootstrap.ArchetypesEnabled = true` before `Load`, reset in `finally`):
  - `AChargingBreakerThrowsTheStandingPlayerBack`: the player stands still 1.5 m in front of the Breaker; give the Breaker 4.15 m/s toward the player with `TakeImpulse(220 · 4.15 · dir)`; subscribe to `CharacterContacts.Contacted` and record the first impulse J between them → J / 70 ≥ 3.0 m/s (player thrown back) and J / 220 between 1.0 and 1.4 m/s (Breaker slowed). Measuring through the event avoids depending on whether `TryCatch` grabs right after.
  - `ASprintingPlayerKnocksAStalkerBack`: player carried velocity 7.2 m/s into a still Stalker → Stalker velocity away ≥ 3.5 m/s.
  - `LeaningOnABreakerDoesNotShoveItAway`: player presses forward into a standing Breaker for 1.0 s (scripted input `MoveY = 1`) → Breaker displaced < 0.1 m.
  - `AHeldPlayerIsNotKnockedOutOfTheGrip`: grab begun at the derived distance, 1.0 s → `rig.Grab.IsHolding` still true, player displacement from the hold spot < 0.1 m.
  - `AKnockedDownPlayerIsNotHit`: knock the player down the way the existing knockdown tests do (`grep -rn IsKnockedDown Assets/Tests/PlayMode`), then move a second, enabled oni through the player's spot → no `Contacted` event involves the player.
  - `CoincidentBodiesDoNotProduceNaN`: teleport player onto the oni centre, one frame → all velocities finite.
- [ ] **Step 2: Run** `-testFilter CharacterContactPlayTests`; expect FAIL.
- [ ] **Step 3: Implement** `CharacterContacts`, add it in `GrayboxBootstrap`, and change the player's oni overlap handler as described.
- [ ] **Step 4: Run** the new tests, then `-testFilter GrabPlayTests`, `-testFilter ShovePlayTests` (or whichever fixture holds the shove tests; `grep -rl OnShoved Assets/Tests`), `-testFilter ChaseSimulation` is `[Explicit]` and is not run. Expect PASS. If an existing grab/shove test fails only because the contact now throws the player back before the grab, stop and report which test and by how much (BLOCKED) — that is a gameplay change the user must see.
- [ ] **Step 5: Commit** `feat: 角色相撞依質量交換動量，先撞再判斷擦到或抓住`.

### Task 5: Oni archetypes as data

**Files:**
- Create: `Assets/Scripts/Core/Ai/OniArchetypeDefinition.cs` (definition + `OniArchetypeCatalog`), `Assets/Scripts/Runtime/OniLooks.cs`
- Modify: `Assets/Scripts/Core/Character/BodySpec.cs` (`ForArchetype` forwards to the catalog), `Assets/Scripts/Runtime/OniController.cs:388-415` (`ApplyArchetype` reads speeds from the definition), `Assets/Scripts/Runtime/HeavyOniCharacterView.cs` and `StalkerOniCharacterView.cs` (scale and tint from `OniLooks`), `Assets/Scripts/Runtime/GrayboxBootstrap.cs:~1499-1530` (prefab choice from `OniLooks`)
- Test: `Assets/Tests/EditMode/OniArchetypeCatalogTests.cs`

**Interfaces:**
- Produces (Core): `public sealed class OniArchetypeDefinition { public OniArchetype Id; public Func<BodySpec> Body; public Func<OniTuning> Tuning; public float PatrolSpeed, InvestigateSpeed, ChaseSpeed; }` and `public static class OniArchetypeCatalog { public static OniArchetypeDefinition For(OniArchetype id); public static IReadOnlyList<OniArchetypeDefinition> All { get; } }`. Values are today's: Standard 2.52/—/4.59 (InvestigateSpeed: today's default field value), Breaker 2.15/2.85/4.15, Stalker 2.65/3.45/4.85.
- Produces (Runtime): `public static class OniLooks { public static OniLook For(OniArchetype id); }` with `public struct OniLook { public string Prefab; /* "Heavy" or "Stalker" */ public float Scale; public Color Tint; }` — Standard: Heavy, 1.0, white; Breaker: Heavy, 1.18, (0.9,0.5,0.5); Stalker: Stalker prefab, its current scale, (0.65,0.95,0.9) as today.
- Adding a new oni type = one catalog entry + one look entry (+ an enum value). No `switch (archetype)` remains outside the two catalogs (`grep -n "OniArchetype\." Assets/Scripts/Runtime` shows only catalog keys and the bootstrap's assignment).

- [ ] **Step 1: Write the failing tests** — `EveryArchetypeHasADefinition` (each enum value); `TheCatalogKeepsTodaysNumbers` (speeds and `Body().Mass/Radius/Height/CatchReach` per archetype equal today's literals); `BodySpecForArchetypeUsesTheCatalog`.
- [ ] **Step 2: Run** `-testFilter OniArchetypeCatalogTests`; expect FAIL.
- [ ] **Step 3: Implement** the catalogs and replace the switches.
- [ ] **Step 4: Run** the new tests, then all PlayMode tests mentioning onis: `-testFilter "OniSimulationTests|OniStaminaPlayTests|GrabPlayTests|PassagePlayTests"`; expect PASS (pure refactor). Rebuild the scene.
- [ ] **Step 5: Commit** `refactor: 魔王型態改為資料目錄（新增型態只加資料）`.

### Task 6: Measure the bodies

**Files:**
- Create: `Assets/Editor/BodyMeasure.cs`
- Modify: `Assets/Scripts/Core/Character/BodySpec.cs` (new fields, measured values)
- Test: `Assets/Tests/EditMode/BodyMeasureTests.cs`

**Interfaces:**
- Produces: `BodySpec` fields `public float TorsoHalfDepth;` (half the front-to-back depth of the skinned mesh between hip and shoulder height, idle pose, model scale applied) and `public float ArmReach;` (shoulder joint to middle-finger knuckle, bone chain length × model scale). `public static class BodyMeasure { [MenuItem("Hide-N-Seek/Measure Bodies")] public static void Report(); public static BodyMeasurement Measure(GameObject modelPrefab, float scale); }` with `public struct BodyMeasurement { public float TorsoHalfDepth; public float ArmReach; }`. Players measure `Survivor.fbx` (scale 1); onis measure the prefab from `OniLooks.For(id).Prefab` at `OniLooks.For(id).Scale`.

- [ ] **Step 1: Write the failing test** — `BodySpecsMatchTheirModels`: for Player and each archetype, `BodyMeasure.Measure(...)` equals the `BodySpec` fields within 0.02 m.
- [ ] **Step 2: Run** `-testFilter BodyMeasureTests`; expect FAIL.
- [ ] **Step 3: Implement** `BodyMeasure`; run `-executeMethod HideNSeek.EditorTools.BodyMeasure.Report` and copy the printed numbers into `BodySpec.Player()/Oni()/Breaker()/Stalker()`.
- [ ] **Step 4: Run** `-testFilter BodyMeasureTests`; expect PASS. Report the measured numbers in the task summary (they are new facts the user will want).
- [ ] **Step 5: Commit** `feat: 從模型量出軀幹厚度與手臂長度`.

### Task 7: Grab distance from the bodies

**Files:**
- Create: `Assets/Scripts/Core/Rules/GrabGeometry.cs`
- Modify: `Assets/Scripts/Runtime/PlayerGrab.cs:625-645` (hold distance), `Assets/Scripts/Runtime/OniController.cs:1852-1868` (`GradeContact` sets `ContactTuning.SolidGrabDistance` for this pair before `Classify`)
- Test: `Assets/Tests/EditMode/GrabGeometryTests.cs`; extend `Assets/Tests/PlayMode/GrabPlayTests.cs`

**Interfaces:**
- Consumes: `BodySpec.TorsoHalfDepth/ArmReach` (Task 6).
- Produces: `public static class GrabGeometry { public const float ReachBend = 0.85f; public static float HoldDistance(BodySpec oni, BodySpec target); }` = `oni.TorsoHalfDepth + oni.ArmReach * ReachBend + target.TorsoHalfDepth`. `ReachBend` stands for elbows slightly bent and is replaced by the authored grab pose's measured reach in plan 4 (comment says so).

- [ ] **Step 1: Write the failing tests** — EditMode `HoldDistanceAddsReachAndBothBodies` (hand-built specs: 0.2 + 0.7·0.85 + 0.15 = 0.945); `ABiggerOniHoldsFromFurther` (Breaker > Oni > Stalker against Player). PlayMode: `TheHoldDistanceFollowsTheOni` (Breaker grab settles at `GrabGeometry.HoldDistance(Breaker, Player)` ± 0.05 m); extend `TheHeavyOniHoldingAPlayerStaysOutOfTheirView` to run for every archetype with a model.
- [ ] **Step 2: Run** `-testFilter "GrabGeometryTests|GrabPlayTests"`; expect the new tests to FAIL.
- [ ] **Step 3: Implement** `GrabGeometry`, use it in `PlayerGrab.Pull` and in `GradeContact`.
- [ ] **Step 4: Run** EditMode and PlayMode full suites. Existing tests that assumed 1.0 m hold distance: update only the distance they place players at, never the behaviour they check; list each changed test in the commit message.
- [ ] **Step 5: Commit** `feat: 抓人距離由魔王伸手與兩人身體推算`.

### Task 8: Docs, full verification, build

**Files:**
- Modify: `CLAUDE.md` (Architecture: new bullet "Physical bodies and contact" naming `IPhysicalProperties`, `ContactImpulse`, `IPhysicalBody`, `PhysicalBodies`, `CharacterContacts`, `OniArchetypeCatalog`/`OniLooks`, `BodyMeasure`, `GrabGeometry`), `.opencode/skills/unity-graybox/SKILL.md` (same contract), `docs/design/decisions.md` (new D-057: 角色相撞照力學、魔王型態資料化、抓人距離由身體推算; status 已確認並實作 only after the user plays it, until then 實作中).

- [ ] **Step 1:** Update the three docs.
- [ ] **Step 2:** Run full EditMode and PlayMode suites; expect 0 failures.
- [ ] **Step 3:** Rebuild the scene and the Mac app (`GrayboxMacBuilder.Build`); expect "macOS build result: Succeeded".
- [ ] **Step 4: Commit** `docs: 角色碰撞與型態資料化（D-057）`.

---

## Later plans (written after plan 1 lands)

- **Plan 2 — Physical props and doors** (spec §5.4, §5.8, §6, §7 prop rows): `PhysicalPropSpec` data + `PropCatalog` replacing `PropKind` switches; `PhysicalProp` (rigidbody, implements `IPhysicalBody`, one state component for future network sync, §5.9); character→prop and prop→character impulses through `ContactImpulse`; impact noise into `RoomMap.NoiseLog`; `PropsIn`/`RoomNavGrid` refresh after rest; generation clearance from doors/turnstiles/passages/exits; reset on round and floor; gas cylinder array 200 kg; robotic arm and cooling tower anchored; doors from fixed 70 N·s to leaf mass and hinge inertia.
- **Plan 3 — Deliberate interaction** (spec §5.7): hold RMB / LT to grip; push, drag, carry (25 kg lift limit) through `BodyMotion` with combined mass; rolling cylinders; force chains (cylinder behind a door jams it by force); oni push-or-detour with push cost in `RoomNavGrid`.
- **Plan 4 — Body parts and grab poses** (spec §5.5, §5.6): per-bone part capsules on a visual-only layer; limb depenetration by two-bone IK; first-person hands retract from walls and objects; grab pose per oni model authored in Blender and approved from screenshots; hands land on the held player's torso; `GrabGeometry.ReachBend` replaced by the pose's measured reach.
