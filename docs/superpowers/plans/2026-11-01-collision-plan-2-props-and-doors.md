# Collision & Interaction — Plan 2: Physical Props and Doors

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Props get mass, size, centre of mass, friction and restitution; characters and moving props exchange impulses both ways (a hard knock tips or shoves the gas cylinders, a moving prop hurts and can knock down a player), impacts are heard by the oni, settled props update the oni's navigation, dead-end rooms never start with a movable prop, and swing doors open by their leaf mass instead of a fixed kick.

**Architecture:** Core holds prop data (`PhysicalPropSpec` in a `PropCatalog`, like `OniArchetypeCatalog`), the impact grading rule, the tipping formula used to derive and test spec §7, the planner's dead-end rule and the door hinge math. Runtime adds one interface for anything rigid a character can hit (`IPhysicalProp`), a registry, one component that wraps a Unity rigidbody (`PhysicalProp`, PhysX decides how a prop moves, spec §5.4), and extends `CharacterContacts` to character↔prop pairs. Anchored props (robotic arm, cooling tower, crates, pillars, passages) implement the same interface with infinite mass, so a new interactable object is a catalog entry plus a model.

**Contact height and TipRules (user 2026-11-01):** a body meets a prop at its measured shoulder height; `TipRules.Predict` is one data-driven rule for any prop (`PhysicalPropSpec` incl. optional `PivotInertia`, hit direction in the prop's frame, support distance for off-axis hits).

**Tech Stack:** Unity 6000.3.10f1 (PhysX rigidbodies, `CharacterController`), C#, NUnit EditMode/PlayMode; Core assembly has no `UnityEngine`.

**Spec:** `docs/superpowers/specs/2026-10-31-collision-and-interaction-design.md` (§5.3 prop rows, §5.4, §5.8, §5.9, §6, §7 prop rows, §10). Plan 1 (`docs/superpowers/plans/2026-10-31-collision-plan-1-foundation.md`) is merged: `IPhysicalProperties`, `PhysicalMath`, `ContactImpulse`, `IPhysicalBody`, `PhysicalBodies`, `CharacterContacts` exist.

## Global Constraints

- Core stays `noEngineReferences`; rules never read a look or bone (D-039).
- PhysX is authoritative for how a prop moves (spec §5.4); Core formulas derive initial values and are tested in EditMode, they never overrule the rigidbody.
- Values (spec §6, user 2026-10-31/11-01): gas cylinder array 1.10 × 0.88 × 1.90 m, **200 kg**, centre of mass 0.95 m, μ 0.45, e 0.3, movable; robotic arm 600 kg, e 0.4, anchored; cooling tower, crates, pillars, low passages anchored; door leaf **50 kg** each, e 0.3; people e 0.2; combined restitution = the smaller.
- Impact damage on a player from a moving prop (user 2026-11-01), momentum = prop mass × the prop's own speed toward the player: **< 170 none; 170–690 `Graze`; 690–1000 `Hit`; > 1000 `Tackle` and knocked down 1.2 s**. Props never damage onis. A player running into a still prop takes no damage (only speed loss).
- A moved prop counts as settled after **0.5 s** at rest (user 2026-11-01); only then are its blocks re-registered for navigation.
- Prop placement (user 2026-11-01, replaces spec §5.8 first bullet): props keep their corner spots; physics decides where they fall, even across a door. Only dead-end rooms (one door) get no movable prop at spawn, so a fallen prop can never seal the only way out.
- All props return to their spawn pose on `ResetRound`; a new floor rebuilds them anyway.
- Prop state (position, rotation, velocity, angular velocity, asleep, toppled) lives in one struct that can be read and written whole (spec §5.9).
- Turnstiles keep their current rules (spec §6). Deliberate push/drag/carry and force chains (cylinder behind a door) are plan 3; door leaves do not push props in this plan.
- Extensibility (user): a new prop is a `PropCatalog` entry (+ optional model); the contact system never branches on `PropKind`.
- Docs in Traditional Chinese; code and comments in English, matching the surrounding style. Run Unity as in CLAUDE.md; rebuild the scene after bootstrap changes.

## Review Focus

1. A player standing and walking into the cylinders for seconds must not tip or slide them (resting contact: 420 N drive < 883 N friction, torque 504 < 862 N·m). (Task 5 test.)
2. A prop asleep against a player must not drain the player's health or re-trigger damage every physics step (one damage per impact; a resting contact is not an impact). (Task 6 test.)
3. A toppled prop resting partly in two rooms, or tilted against a wall, must still register blocks (no lost obstacle, no exception). (Task 4 test.)
4. Reset mid-fall: `ResetRound` while a prop is moving must leave it upright, asleep and at its spawn pose, with its original blocks registered once (no duplicates). (Task 4 test.)
5. The door kick must never push a body backwards or add speed (impulse ≥ 0, loss ≤ speed) for any approach speed, including 0 and a body pressing a jammed door. (Task 8 test.)

---

### Task 1: Prop physics data in Core

**Files:**
- Create: `Assets/Scripts/Core/Physics/PhysicalPropSpec.cs`, `Assets/Scripts/Core/Physics/PropCatalog.cs`
- Test: `Assets/Tests/EditMode/PropCatalogTests.cs`

**Interfaces:**
- Consumes: `IPhysicalProperties`, `PropKind`, `PropShapes` (existing).
- Produces:
  ```csharp
  public sealed class PhysicalPropSpec : IPhysicalProperties
  {
      public PropKind Kind; public float HalfX, HalfZ, Height;
      public float Mass; public float CenterOfMassHeight; public float Friction; public float Restitution;
      public bool Anchored;   // bolted down: infinite mass, never moves
      public bool Movable => !Anchored;
      /// <summary>How far from its centre the prop can reach once toppled: max(HalfX, HalfZ) + Height.</summary>
      public float ToppledReach { get; }
  }
  public static class PropCatalog { public static PhysicalPropSpec For(PropKind kind); }
  ```
  Sizes come from `PropShapes` (no duplicated numbers). Crate, Pillar, LowPassage, RoboticArm anchored; GasCylinder movable with the Global Constraints values; RoboticArm Mass 600, Restitution 0.4.
- [ ] **Step 1: Write the failing tests** — `GasCylinderIsMovableWithTheSpecValues` (200, 0.95, 0.45, 0.3, sizes equal `PropShapes`); `RoboticArmIsAnchored600`; `EveryKindHasAnEntry` (loop over `Enum.GetValues(typeof(PropKind))`); `GasCylinderToppledReach` = 0.55 + 1.90.
- [ ] **Step 2: Run** `-testPlatform EditMode -testFilter PropCatalogTests`; expect compile failure.
- [ ] **Step 3: Implement** the spec class and catalog.
- [ ] **Step 4: Run**; expect PASS.
- [ ] **Step 5: Commit** `feat: 物件物理資料目錄`.

### Task 2: Tipping and impact rules (Core)

**Files:**
- Create: `Assets/Scripts/Core/Physics/TipRules.cs`, `Assets/Scripts/Core/Rules/ImpactRules.cs`
- Test: `Assets/Tests/EditMode/TipRulesTests.cs`, `Assets/Tests/EditMode/ImpactRulesTests.cs`

**Interfaces:**
- Consumes: `PhysicalPropSpec` (Task 1), `IPhysicalProperties`, `PhysicalMath`, `DamageTier` (existing).
- Produces:
  ```csharp
  public static class TipRules
  {
      /// <summary>Spec §5.3: the body hits the prop at contactHeight with closing speed; true when the rotational energy
      /// about the far bottom edge lifts the centre of mass over it. The prop is treated as a uniform box.</summary>
      public static bool Topples(PhysicalPropSpec prop, IPhysicalProperties body, float closingSpeed, float contactHeight);
      /// <summary>Steady push: true when force * height beats the restoring torque m g b (b = half depth along the push).</summary>
      public static bool SteadyPushTopples(PhysicalPropSpec prop, float force, float height);
      public static bool SteadyPushSlides(PhysicalPropSpec prop, float force); // force > μ m g
  }
  public enum ImpactGrade { None, Graze, Hit, Knockdown }
  public sealed class ImpactTuning { public float GrazeMomentum = 170f; public float HitMomentum = 690f; public float KnockdownMomentum = 1000f; }
  public static class ImpactRules
  {
      public static ImpactGrade Grade(float momentum, ImpactTuning tuning);
      public static DamageTier TierFor(ImpactGrade grade); // Graze->Graze, Hit->Hit, Knockdown->Tackle
  }
  ```
  Topple derivation (uniform box about its far bottom edge): `I_edge = m * ((2b)² + H²) / 3`, b = half depth along the hit, H = height; the prop's effective mass at the contact is `I_edge / h²` (h = contact height); `J` from `ContactImpulse` (restitution = the smaller, so 0.2 against a person); `ω = J * h / I_edge`; topples when `½ I_edge ω² > m g (√(b² + c²) − c)`, c = centre of mass height, g = 9.81. Spec §7 hits along the 0.88 m depth (b = 0.44) at h = 1.2 m. Checked by hand: 200 kg — walk 75 J vs 190 J needed (rocks), run 203 (topples, close), sprint 498, Stalker 202 (close), Breaker 681.
- [ ] **Step 1: Write the failing tests** — the spec §7 table for the 200 kg array, hit at 1.2 m along its depth: player (70 kg) at 2.8 → false; 4.6 → true; 7.2 → true; Stalker body at 4.85 → true; Breaker body at 4.15 → true. Same table with a 300 kg copy: 4.6 → false, 7.2 → true, Breaker 4.15 → true. `SteadyPushTopples(gas, 420, 1.2)` false and `SteadyPushSlides(gas, 420)` false; `SteadyPushSlides(gas, 900)` true. `ImpactRules.Grade`: 169 None, 170 Graze, 689 Graze, 690 Hit, 1000 Hit, 1001 Knockdown; NaN and negative → None.
- [ ] **Step 2: Run** both filters; expect compile failure.
- [ ] **Step 3: Implement.** If a §7 row disagrees with the formula, stop and report BLOCKED with the computed energies (do not tune to pass).
- [ ] **Step 4: Run**; expect PASS.
- [ ] **Step 5: Commit** `feat: 傾倒與撞擊等級規則`.

### Task 3: No movable props in dead-end rooms

**Files:**
- Modify: `Assets/Scripts/Core/Map/PropPlanner.cs`, `Assets/Scripts/Runtime/GrayboxBootstrap.cs` (`CreateSpawnGasCylinder`)
- Test: `Assets/Tests/EditMode/PropPlannerTests.cs` (exists; add tests)

**Interfaces:**
- Consumes: `PropCatalog.For(kind).Movable` (Task 1); `IMapLayout.Neighbors` (existing; on a `MazeTopology` it lists only rooms joined by a door).
- Produces: `public static bool IsDeadEnd(IMapLayout layout, RoomId room)` in `PropPlanner` (exactly one neighbour).
  The user dropped the old clearance rule on 2026-11-01: props stay at their corners (`DefaultSpotRadius` 4.2, the spawn cylinder 4.55) and physics decides where they fall afterwards. Only a room whose single door could be covered keeps movable props out at spawn: when the planner picks a movable kind for a dead-end room it places a `Crate` there instead; `Ensure` never puts a movable kind in a dead-end room; `CreateSpawnGasCylinder` skips the spawn room if it is a dead end.
- [ ] **Step 1: Write the failing tests** — `NoMovablePropInADeadEndRoom` (20 seeds over generated mazes: no `GasCylinder` planned in a room with one neighbour); `MovablePropsStillAppear` (every run still gets at least one gas cylinder when any non-dead-end room is free); `PropsKeepTheirCornerRadius` (every planned prop at 4.2 from its room centre, passages at 4.4); existing planner tests still pass.
- [ ] **Step 2: Run** `-testFilter PropPlannerTests`; expect failure.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run**; expect PASS. Regenerate the scene.
- [ ] **Step 5: Commit** `feat: 死路房間開局不放可倒物件`.

### Task 4: Rigid props in Runtime (data, state, settle, reset)

**Files:**
- Create: `Assets/Scripts/Runtime/Physics/IPhysicalProp.cs`, `Assets/Scripts/Runtime/Physics/PhysicalProps.cs`, `Assets/Scripts/Runtime/Physics/PhysicalProp.cs`, `Assets/Scripts/Runtime/Physics/AnchoredProp.cs`
- Modify: `Assets/Scripts/Runtime/GrayboxProps.cs`, `Assets/Scripts/Runtime/RoomMap.cs`, `Assets/Scripts/Runtime/GrayboxBootstrap.cs` (spawn cylinder through `GrayboxProps.Spawn`, cooling tower gets `AnchoredProp`), `Assets/Scripts/Runtime/GrayboxGame.cs` (`ResetRound`)
- Test: `Assets/Tests/PlayMode/PhysicalPropPlayTests.cs`

**Interfaces:**
- Consumes: `PropCatalog` (Task 1), `IPhysicalBody` (plan 1).
- Produces:
  ```csharp
  public interface IPhysicalProp
  {
      PhysicalPropSpec Spec { get; }
      Vector3 ClosestPoint(Vector3 point);          // on the prop's colliders, world space
      Vector3 PointVelocity(Vector3 point);         // zero when anchored or asleep
      void TakeImpulseAt(Vector3 newtonSeconds, Vector3 point, IPhysicalBody from);
  }
  public static class PhysicalProps { IReadOnlyList<IPhysicalProp> All; Register; Unregister; } // like PhysicalBodies
  public struct PropState { public Vector3 Position; public Quaternion Rotation; public Vector3 Velocity; public Vector3 AngularVelocity; public bool Asleep; public bool Toppled; }
  public sealed class PhysicalProp : MonoBehaviour, IPhysicalProp
  {
      public const float SettleSeconds = 0.5f;
      public PropState Capture(); public void Apply(PropState state);
      public void ResetToSpawn();
      public IPhysicalBody LastTouchedBy { get; }   // who set it moving last (for noise source)
      public bool IsToppled { get; }                // up axis more than 45° from vertical
  }
  public sealed class AnchoredProp : MonoBehaviour, IPhysicalProp { }  // no rigidbody; PointVelocity zero
  // RoomMap:
  public void SetPropBlocks(object owner, IReadOnlyList<PropBox> boxes); // replaces this owner's blocks, rooms by Nearest
  public void ClearPropBlocks(object owner);
  ```
  `PhysicalProp` (on the prop root, only for `Spec.Movable`): `Rigidbody` mass = `Spec.Mass`, `centerOfMass` (0, `CenterOfMassHeight`, 0), interpolation on, one `PhysicsMaterial` (static = dynamic friction `Spec.Friction`, bounciness `Spec.Restitution`, friction and bounce combine `Minimum`). Settled = sleeping or (speed < 0.05 m/s and angular < 0.05 rad/s) for `SettleSeconds` after it moved; then its blocks = each collider's world `bounds` as a `PropBox` (bottom/top from the floor) through `SetPropBlocks`. `GrayboxProps.Spawn` gains a `float yaw` overload, attaches `PhysicalProp` or `AnchoredProp` by `PropCatalog.For(kind).Anchored`, and registers movable props' blocks through `SetPropBlocks` (anchored keep `AddProp`). `GrayboxGame.ResetRound` calls `ResetToSpawn()` on every `PhysicalProp` (spawn pose captured in `Start`).
- [ ] **Step 1: Write the failing tests** — `GasCylinderSpawnsAsA200KgRigidbody` (mass 200, centre of mass y 0.95, asleep after 1 s, `PropsIn` has one block at its footprint); `RoboticArmIsAnchored` (`AnchoredProp`, no rigidbody); `AToppledPropReRegistersItsBlocksAfterSettling` (apply a 600 N·s impulse at 1.5 m height; after it settles + 0.5 s: `IsToppled`, its block top < 1.0 m, the old upright block gone, `PropVersion` increased); `ATiltedPropAcrossTwoRoomsStillRegisters` (place it on a room border, topple it: blocks registered, no exception); `ResetRoundMidFallRestoresTheSpawnPose` (reset while moving: upright, asleep, at spawn ±0.01 m, exactly one block registered); `CaptureApplyRoundTrips`.
- [ ] **Step 2: Run** `-testPlatform PlayMode -testFilter PhysicalPropPlayTests`; expect failure. (`PlayModeSetUp` disables props; these tests spawn their own with `GrayboxProps.Spawn`.)
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** the filter and `PropTests`; expect PASS. Regenerate the scene.
- [ ] **Step 5: Commit** `feat: 物件剛體、狀態、靜止後更新阻擋、回合重置`.

### Task 5: Characters and props exchange impulses

**Files:**
- Modify: `Assets/Scripts/Runtime/Physics/CharacterContacts.cs`, `Assets/Scripts/Runtime/Physics/PhysicalProp.cs`
- Test: `Assets/Tests/PlayMode/PropContactPlayTests.cs`

**Interfaces:**
- Consumes: `IPhysicalProp`, `PhysicalProps` (Task 4); `IPhysicalBody`, `PhysicalBodies`, `ContactImpulse` (plan 1).
- Produces: `CharacterContacts.PropContacted` event `(IPhysicalBody body, IPhysicalProp prop, float impulse, Vector3 point)`.
  Two paths, never both for one approach:
  - **Body closes on the prop** (`CharacterContacts.Update`, before the controllers move): for each body that `TakesContacts` and each prop, contact point = `prop.ClosestPoint` of the body's centre at height `min(Body.ChestHeight, prop top)`; in contact when flat distance ≤ `Radius + ContactSlack`; closing = (body velocity − `PointVelocity`) · normal; act only if closing > 0 **and** the prop is not itself moving toward the body. Body takes `−J·n`; prop `TakeImpulseAt(+J·n, point)` (`Rigidbody.AddForceAtPosition`, `ForceMode.Impulse`; anchored props ignore it).
  - **Prop closes on the body** (`PhysicalProp.OnCollisionEnter` with a collider that belongs to an `IPhysicalBody`): PhysX already bounced the prop as if the body were a wall; compute the correct `J` with `ContactImpulse` (prop vs body), give the body `−J·n` via `TakeImpulse`, and give the prop back `collision.impulse − J` along its motion so its net change matches spec §5.3. Record `LastTouchedBy`.
- [ ] **Step 1: Write the failing tests** (spec §7; 200 kg array standing in an empty test room, hit along its 0.88 m depth at the hitter's own shoulder height, user decision 2026-11-01: `BodySpec.ShoulderHeight`, measured, not the sight-point chest; `IPhysicalBody.ShoulderPoint`; contact height = min(shoulder, prop top)):
  - `PlayerWalkingIntoTheCylindersOnlyRocksThem` (2.8 m/s: not toppled after 2 s, moved < 0.1 m, the player slowed).
  - `PlayerRunningIntoTheCylindersKnocksThemOver` (4.6 m/s: toppled within 2 s).
  - `PlayerSprintingIntoTheCylindersKnocksThemOver` (7.2 m/s: toppled).
  - `StalkerKnocksThemOver` (Stalker body at 4.85, shoulder 1.36 m: toppled; measured in PhysX, matching `TipRules`).
  - `BreakerKnocksThemOverAndShovesThemAway` (Breaker at 4.15: toppled and its centre moved > 0.4 m along the hit (measured 0.46 to 0.80 depending on frame rate)).
  - `LeaningOnTheCylindersNeverTipsThem` (player holds forward into them for 3 s from standing: not toppled, moved < 0.05 m).
  - `RunningIntoTheRoboticArmStopsThePlayer` (anchored: the player's speed into it ≤ 0.05 m/s next frame (it rebounds at 0.2 of the closing speed), arm unmoved).
  - `EveryHitSlowsTheHitter` (player's speed after each contact above < before).
  If PhysX disagrees with the expected outcome, adjust only physical quantities (mass, centre of mass, friction, inertia) within spec §6 ranges and report it; never add thresholds.
- [ ] **Step 2: Run** `-testFilter PropContactPlayTests`; expect failure.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** the filter plus `CharacterContactPlayTests`, `GrabPlayTests`; expect PASS.
- [ ] **Step 5: Commit** `feat: 角色與物件互相傳遞衝量`.

### Task 6: Impact damage, knockdown and noise

**Files:**
- Create: `Assets/Scripts/Runtime/Physics/IImpactReceiver.cs`
- Modify: `Assets/Scripts/Runtime/PlayerRig.cs` (implements `IImpactReceiver`), `Assets/Scripts/Runtime/PlayerGrab.cs`, `Assets/Scripts/Runtime/Physics/PhysicalProp.cs`, `Assets/Scripts/Runtime/DoorNoiseLog.cs` (comment only if the source contract changes)
- Test: `Assets/Tests/PlayMode/PropImpactPlayTests.cs`

**Interfaces:**
- Consumes: `ImpactRules`, `ImpactTuning`, `ImpactGrade` (Task 2), `DoorImpact.Loudness`, `RoomMap.NoiseLog` (existing), the prop-closes-on-body path (Task 5).
- Produces:
  ```csharp
  public interface IImpactReceiver { void TakeImpact(float momentum, Vector3 direction, string source); }
  // PlayerGrab:
  public void KnockDownByImpact(DamageEvent blow, Vector3 direction); // down GetUpSeconds (1.2 s), Tackle damage, Jolt(1, 0.9, 9),
                                                                       // no oni stun, no item drop, no injury, no KnockdownRules judge
  ```
  Momentum = `prop.Spec.Mass ×` the prop's own velocity toward the body at the contact (from the collision, not the body's speed). `PlayerRig.TakeImpact`: `Graze` → `Health.Apply(DamageEvent.FromContact(Graze, …, "被重物撞擊"))`, `Controller.Stagger(0.4, 0.5)`; `Hit` → Hit damage, Stagger, `Jolt`; `Knockdown` → `Grab.KnockDownByImpact` with Tackle. One damage per impact: the same prop cannot damage the same player again until they have been apart > 0.2 s. Ignored while the player is held or already down. Noise: every prop impact with impulse J and every landing when it topples adds `RoomMap.NoiseLog.Add(room, room, DoorImpact.Loudness(J), point, source)` where `source` is `LastTouchedBy as IDoorBody` (an oni-caused fall is filtered like its door pushes).
- [ ] **Step 1: Write the failing tests** — `ASlowSlidingPropDoesNotHurt` (200 kg at 0.8 m/s → no damage); `AFastSlidingPropGrazes` (200 kg at 2 m/s = 400 → Graze range); `AHardHitHurts` (200 kg at 4 m/s = 800 → Hit range); `AVeryHardHitKnocksDown` (200 kg at 6 m/s → `Grab.IsKnockedDown`, up again after 1.2 s ± 0.1, no item dropped); `ARestingPropAgainstThePlayerHurtsOnce` (after the hit, 2 s leaning contact: health unchanged); `APropNeverHurtsAnOni`; `ToppledPropIsHeardByTheOni` (`NoiseLog.TotalAdded` increases with loudness > 0 at the prop); `AnOniCausedFallIsNotHeardByOtherOnis` (`Collect` for another oni skips it).
- [ ] **Step 2: Run** `-testFilter PropImpactPlayTests`; expect failure.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** the filter plus `GrabPlayTests`; expect PASS.
- [ ] **Step 5: Commit** `feat: 物件撞人傷害、撞倒與撞擊聲`.

### Task 7: Oni navigation follows moved props

**Files:**
- Modify: `Assets/Scripts/Runtime/OniController.cs` (only if needed; `GridFor` already rebuilds on `PropVersion`)
- Test: `Assets/Tests/PlayMode/PropNavigationPlayTests.cs`

**Interfaces:**
- Consumes: `RoomMap.SetPropBlocks`, `PropVersion` (Task 4).
- Produces: nothing new.
- [ ] **Step 1: Write the failing test** — `AnOniWalksAroundAToppledProp`: topple the cylinders across the straight line between an oni and its target in one room; after settling the oni reaches the target within 8 s without its capsule overlapping the prop's new block; before settling (first 0.4 s) the grid is unchanged (version not bumped).
- [ ] **Step 2: Run**; expect failure only if the grid does not refresh.
- [ ] **Step 3: Implement** the smallest change that passes (likely none beyond Task 4).
- [ ] **Step 4: Run**; expect PASS.
- [ ] **Step 5: Commit** `test: 魔王繞過倒下的物件`.

### Task 8: Swing doors by leaf mass and hinge

**Files:**
- Create: `Assets/Scripts/Core/Doors/DoorLeaf.cs`
- Modify: `Assets/Scripts/Core/Doors/SwingDoor.cs` (`DoorDefinition`, `DoorPush`, `Tick`), `Assets/Scripts/Runtime/Door.cs` (`KickNewPushers`, push speed)
- Test: `Assets/Tests/EditMode/DoorLeafTests.cs`, existing `DoorTests`, `TurnstileMazeTests`, `OniDoor*Tests`, `BunkerDoorwayTests`

**Interfaces:**
- Consumes: `ContactImpulse`, `IPhysicalProperties`, `PhysicalMath` (plan 1).
- Produces:
  ```csharp
  public sealed class DoorLeafSpec : IPhysicalProperties { public float Mass = 50f; public float Width; public float Restitution = 0.3f; Anchored => false; }
  public static class DoorLeaf
  {
      public static float Inertia(DoorLeafSpec leaf);                       // m w² / 3
      public static float EffectiveMass(DoorLeafSpec leaf, float r);        // I / r², r clamped to [0.2, Width]
      /// <summary>Kick when a body meets the leaves: a shoulder push stays on the leaf, so the contact is perfectly
      /// inelastic (restitution 0, not the leaf's 0.3): J = v / (1/m + 1/Meff) with Meff the touched leaves' effective mass,
      /// and the leaves' edge then moves with the body: opening speed = (v − J/m) / r in deg/s.</summary>
      public static DoorKick Kick(IPhysicalProperties body, float approachSpeed, DoorLeafSpec leaf, float r1, float r2, bool touches1, bool touches2);
  }
  public struct DoorKick { public float Impulse; public float OpenDegreesPerSecond; }
  // DoorDefinition: replace OpenImpulse with public DoorLeafSpec Leaf (Width = OpeningWidth / 2); add HingeDamping = 2.5f (1/s)
  // DoorPush: add public float OpenSpeed; // deg/s, 0 = the definition's OpenSpeed (keeps old callers and tests)
  ```
  F = ma both ways (user 2026-11-01): the same force that swings the leaves pushes back on the body, so a faster body opens the door faster and louder and gives up more speed, the same share for any speed; its legs (`BodyMotion` drive) win the speed back within a fraction of a second.
  A body touches leaf i when its centre is within `Width/2 + radius` of the leaf's middle along the door line; `r_i` = distance from hinge i to the closest point of that leaf's span to the body centre. `Door.KickNewPushers` replaces `TakeDoorImpulse(Definition.OpenImpulse)` with `TakeDoorImpulse(kick.Impulse)`; while pushed, the opening speed follows the body: `pressing speed along the normal / r` in deg/s, never below the kick's speed decayed by `e^(−HingeDamping·t)` (the door coasts on when the body stops), passed as `DoorPush.OpenSpeed`; closing and the noise threshold are unchanged; push loudness stays momentum-based (D-040).
  Expected kick for a body square to the middle of a double door (both leaves, r = 0.9, Meff 33.3 kg, inelastic), today 70 N·s and 240°/s for everyone (approved by the user 2026-11-01):

  | Body | Speed | Loss (m/s) | After | Door opens |
  |---|---|---|---|---|
  | player walk | 2.8 | 0.90 | 1.90 | 121°/s |
  | player run | 4.6 | 1.48 | 3.12 | 198°/s |
  | player sprint | 7.2 | 2.32 | 4.88 | 311°/s |
  | Breaker 220 kg | 4.15 | 0.55 | 3.60 | 229°/s |
- [ ] **Step 1: Write the failing tests** — `LeafInertia` (50 kg, 0.9 m → 13.5); `KickNumbers` (the four losses and opening speeds in the table ± 0.03 m/s / ± 2°/s); `KickNeverPushesBackOrAddsSpeed` (approach 0, negative, 1e-6, 20 m/s: impulse ≥ 0 and loss ≤ speed); `OneLeafTouchedHasHalfTheEffectiveMass`; `OpenSpeedDecaysWithHingeDamping`.
- [ ] **Step 2: Run** `-testFilter DoorLeafTests`; expect compile failure.
- [ ] **Step 3: Implement**; then run `DoorTests`, `TurnstileMazeTests`, `OniDoorBlockTests`, `OniDoorDragTests`, `BunkerDoorwayTests`. If an existing test fails because doors now open slower or faster, report BLOCKED with the test, the old and new opening times; do not change the test's expectation on your own.
- [ ] **Step 4: Run** all of the above; expect PASS.
- [ ] **Step 5: Commit** `feat: 推門依門扇質量與鉸鏈慣量`.

### Task 9: Docs and full verification

**Files:**
- Modify: `docs/design/decisions.md` (new D-058, 狀態「實作中」), `CLAUDE.md` (props, doors and contacts paragraph), `.opencode/skills/unity-graybox/SKILL.md`
- [ ] **Step 1:** Write D-058 in Traditional Chinese: prop data, impact grades (170 / 690 / 1000), settle 0.5 s, no placement clearance (physics decides), no movable props in dead-end rooms at spawn, door leaf 50 kg, push is inelastic (F = ma both ways) and the kick table, plan 3 scope left out.
- [ ] **Step 2:** Update CLAUDE.md and the skill with the new contracts (`IPhysicalProp`, `PhysicalProp`, `AnchoredProp`, `PropCatalog`, `ImpactRules`, `DoorLeaf`).
- [ ] **Step 3:** Run full EditMode and PlayMode; expect 0 failures.
- [ ] **Step 4:** Regenerate the scene; build the Mac app (`GrayboxMacBuilder.Build`).
- [ ] **Step 5: Commit** `docs: D-058 物件與門照物理`.

## Later plans

- **Plan 3 — Deliberate interaction** (spec §5.7): grip (RMB / LT), push, drag, carry (25 kg), force chains (cylinder behind a door jams it by force, door leaves push props), oni push-or-detour cost in `RoomNavGrid`.
- **Plan 4 — Body parts and grab poses** (spec §5.5, §5.6).
