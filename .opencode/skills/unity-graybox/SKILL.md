---
name: unity-graybox
description: Work on the Hide-n-Seek Unity graybox: procedural 4x4 hexagonal honeycomb maze, first-person controller, 5-second room pressure, oni hearing, pause/quit UI, procedural audio, scene regeneration, macOS player build, and batch-mode smoke tests. Use when editing or verifying this project's Unity scripts, scene, or player build.
---

# Hide-n-Seek Unity Graybox

## Ground truth

- Project root: `/Users/appgongyong/hide-n-seek`
- Unity: `6000.3.10f1`, Built-in Render Pipeline, old Input Manager for keyboard/mouse plus the `com.unity.inputsystem` package (Active Input Handling = Both) for gamepads only
- Scene: `Assets/Scenes/Graybox.unity`
- Runtime: `Assets/Scripts/Runtime/`
  - `GrayboxBootstrap.cs`: procedural 4x4 hexagonal honeycomb rooms, player, multiple oni, exit, lighting
  - `PlayerController.cs`: first-person movement, sprint, jump, landing noise, recent-movement memory
  - `OniController.cs`: proactive patrol, sight/hearing, last-known memory, cross-room pursuit, search, route prediction, catch
  - `PlayerPressure.cs`: 5-second room limit and spike damage
  - `GrayboxGame.cs`: round state, match phase (`Flow`), `Players` list, pause, cursor lock, quit, reset
  - `PlayerRig.cs`, `MatchController.cs`, `MapView.cs`, `SplitScreen.cs`, `GamepadInput.cs`/`PadSlotInput.cs`: one player's state and cameras, the menu/preview/result screens, the 45 degree map camera, split-screen viewports, gamepad input
  - `GrayboxHUD.cs`: HUD, pause overlay, controls text
  - `GrayboxAudio.cs`: procedural footsteps, jump, landing, damage, alert, win/lose, and mute
- Editor/build: `Assets/Editor/GrayboxSceneBuilder.cs`, `Assets/Editor/GrayboxMacBuilder.cs`
- Build output: `Builds/macOS/Hide-n-Seek.app` (ignored by git)

Do not hand-edit `Assets/Scenes/Graybox.unity`; regenerate it through `GrayboxBootstrap` and `GrayboxSceneBuilder` so the scene stays reproducible.

## Gameplay contracts

- Local two-player coop (D-033..D-036): left/right split screen, independent HP/stamina/room timer per player, caught (HP 0) = out, reaching the exit = escaped; both escape = perfect, one = success, none = failed. Out or escaped players get a 45 degree map camera in their half (Tab / gamepad triangle toggles watching the teammate). The match starts from a mode menu and a shared map preview where every player readies up; nothing moves until then (`GrayboxGame.IsSimulationRunning`). Single-player must stay as it was: no menu changes to its rules, auto reset after the round. Player 2 uses a gamepad (DualSense); with none connected they stand idle and the preview asks for one.
- Terminal UI (single player): `TacticalUI` holds the Cubic 11 bitmap font, the phosphor palette and character bars; UI strings may only use glyphs in the font (a PlayMode test scans the runtime sources). In play the HUD is four corners with a clear middle; holding Tab (`PlayerInputFrame.ViewStatus`) opens the status readout via `PlayerRig.Readout` (`StatusDisplay`), never while out, paused, outside Playing or held by an oni. A single-player defeat stops on the defeat screen (`Flow.End()` after the collapse hold) and ignores confirmation for `GrayboxGame.OverInputDelay` (0.6 s); it does not reset by itself. One-player intermission uses the single-screen terminal layout, two players keep the old one.
- Rooms are regular hexagons in a 4x4 axial honeycomb; each room has up to 6 neighbors. Shared edges get door gaps, outer edges stay solid.
- Each room allows at most 16 seconds before spikes/HP pressure (D-041).
- Health (D-050): `PlayerHealth` wraps Core `Vitality` (integer 0-100, critical at HP <= 25). Every damage source goes through `PlayerHealth.Apply(DamageEvent)` (`TakeDamage(int, string)` = fixed amount); Core `DamageRules` picks the value inside the tier (`Graze` 3-8, `Hit` 20-30, `Tackle` 35-45, `Slam` 45-65) from attacker mass x closing speed. Spikes take 15 per 1.5 s tick, the medical injector heals 35 (`ItemTuning`), an oni touch is graded by `ContactRules` into a graze or a grab (D-051); `PlayerHealth.InvulnerabilitySeconds` defaults to 0 (the oni is stunned after an escape or get-up instead). `Heal` is a pure resource change (callers decide eligibility; HP 0 stays down). HUD draws a health bar with a critical cue and the camera heartbeat follows the critical zone.
- The graybox spawns 2 oni by default (`GrayboxBootstrap.OniCount`, max 4), each in a different far room; `GrayboxGame.Onis` resets all of them.
- Three gaits: walk (hold Ctrl, 2.8 m/s, silent), run (default, 4.6 m/s), sprint (Shift + forward, 7.2 m/s, loud). Running, sprinting and jumping drain stamina; walking and standing recover it. Low stamina slows run/sprint on a log curve (floor 0.45); empty stamina blocks sprint and jump. Spike hits add an injury (slower regen and movement) that only clears on round reset for now.
- Rooms connect through 1.8 m swinging doors: closed doors block sight (not sound), pushing makes noise by gait and briefly slows the pusher, an obstacle behind a door jams it and blocks the pusher, and `E` near a door you face holds it ajar 20 degrees (walk only). Pushing a door drags the pusher (0.4x) from first contact until through. The oni shows its cone as a floor fan and has eyes on its front. The oni sees only inside a 120 degree / 32 m cone with a clear ray, notices anyone within 1.5 m, hears others' door pushes, and scans at search spots; being in its room no longer reveals you.
- Each oni searches with its own belief map (evidence only, single-run): no `OniDirector`, no shared intel and no room claims, and a teammate counts only through the oni's own cone and a clear ray. After 24 s without evidence that oni ambushes at a door for ~6 s (hold starts on arrival), breathing heavily (3D for one player; two 2D ears for coop, ~10 m); sensing the player or hearing the player's door breaks it. Because every oni keeps its own clock, two may ambush at once. Round reset clears each oni's belief, habits and ambush state.
- Grab (D-051): `OniController.TryCatch` grades a touch with Core `ContactRules` (miss / graze / grab) by where the target will be when the hand arrives (0.25 s, relative velocity): ≤ 1.0 m grab, farther in reach or crossing > 3 m/s graze, beyond reach miss; retry 0.5 s after a graze. A graze costs `Graze` HP + `PlayerController.Stagger(0.4, 0.5)` + `EmitNoise(1.5)`. A grab is `PlayerGrab.Begin` -> Core `GrabStruggle` (grip rhythm 0.9 s, escape progress from pushing away with move/sprint, wall behind the oni halves the grip, 2.5 s cap, no QTE); the player is frozen by `PlayerController` while `PlayerGrab.IsBusy`, the oni stands still (`IsGrabbing`) and holds one player at a time. Escape stuns the oni 1.0 s (get-up 1.2 s); a stunned oni cannot catch. Cap = knockdown judged by `KnockdownRules.Judge` (HP before the blow and stamina at the grab both above 1/4; failure reasons 「被抓時太累」/「傷勢太重」 go through `OnPlayerDown` as the source). Knockdown: `Tackle`/`Slam`, one injury, the held tactical item drops as a `PickupItem`. Items break a grip through data (`TacticalItemInfo.CaptureEffect`; flashlight, smoke). First grab of a run is a safe tutorial (`RunState.HasBeenGrabbed`). `PlayerCameraBob.ReduceMotion` (V when paused) scales the bob and the grab pull to 30 %. In PlayMode tests call `game.Run.MarkGrabbed()` to skip the tutorial, and place the player and call `rig.Grab.Begin(oni, 0f)` in the same frame (an oni left alone grabs by itself).
- Grab styles, shove, noise (D-052): Core `GrabStyleRules.For(BodySpec)` picks `Pin` (mass >= 200: grip floor 60 %, `Slam`), `Drag` (<= 90) or `Mixed` (bears down to the pin floor when progress < 0.3 at 1.25 s). Drag = 0.5 s tell, then `PlayerGrab` drags the pair toward the centre of `OniController.LastIntent.NextRoom` (2 m/s, <= 1.5 s / 3 m, stops at walls, `CancelDrag` when the room is this one or its spikes are up), then `GrabPhase.Flung` (`Hit`, stagger, no knockdown, no stun). A teammate's shove (`OniController.DetectShoves`, closing >= 1.5 m/s) -> `PlayerGrab.OnShoved` -> `GrabStruggle.Shove` (progress capped at 0.95 by shoves, grip x0.5 for 1 s); shover pays 20 stamina + stagger; escape within 2 s -> `OniBrain.FeelContact` (that oni pursues the shover). Struggle noise is loud only within `OniTuning.StruggleHearingRange` (12 m); past it only `PlayerController.MovementNoiseLevel` counts, so grazes carry 12 m too. `PlayerGrab.CanBeGrabbed` is false for 1 s after escape / get-up / fling. PlayMode tests: derive from `GrabArenaTests` (`Arena(players, keepOtherOnis)`, `Stand`); `OniController.LastIntent` has a public setter so tests can choose the drag room.
- The oni has stamina (D-037): ~8 s of chasing exhausts it; it then chases only at patrol speed, breathes heavily and its cone fades, until half recovered. Being close or catching needs no wall or closed door in between (D-038), and a jammed (solid) door leaf blocks the oni.
- Intermission (`MatchPhase.Intermission`): a cleared floor (single escape, or coop Perfect/Success) goes Playing → Intermission, never straight to the next floor. The HUD draws debrief (`FloorStats`/`Debrief` S/A/B), player status (HP/injuries; Standard resets both at the next floor, Harsh carries injuries over and allows bandaging with a belt `MedicalInjector`, `H` — D-049; difficulties are data in `DifficultyCatalog`, floor-start order lives in Core `FloorStart`), the belt (click two slots to swap, arrows move the item in hands; the belt is unlocked from the first intermission) and the perk station (1-3 or click picks, `RunState.PickDraftCard`). Ready (Space/Enter/pad) only works with a pick: `ConfirmPendingDraft` → `RebuildFloor` → next floor's preview. Belt order carries over; taken perks are re-applied after each floor's reset (`GrayboxGame.ApplyActiveCards`). `ResetRound` from the intermission replays the floor without a perk. Per-floor metrics (D-053): `FloorStats` counts rooms entered, items used, grazes, grabs, knockdowns, escapes (item escapes too), flings and shoves plus a `FloorOutcome`; `GrayboxGame.FinishFloor` appends one `playtest-metrics-v2.csv` row (Core `FloorMetricsCsv`, `FloorMetricsLog` in `persistentDataPath`) exactly once per floor (Cleared/Died/Abandoned, 0 s floors write nothing, IO errors only warn); PlayMode tests set `FloorMetricsLog.PathOverride`. The score formula is unchanged. `SurvivalEstimateReport` (`[Explicit]`) writes `Logs/survival-estimate.md`, reference only.
- Full body, authored arm poses and aimed throw (D-056): every player is the rigged survivor (`PlayerBodyView`, built by `GrayboxBootstrap` from `PlayerBodyModel`/`PlayerBodyController`, set by the scene builder; no model or `GrayboxBootstrap.BodiesEnabled = false` = the capsule look). Animator parameters Speed/Crouched/Sliding/KnockedDown/Held are read from the rules; nothing flows back (D-039, no colliders). The owner's camera draws only the headless torso on layer 17 + index (looking down shows chest, hands, feet, never the head); the teammate's camera draws the head and a full-body copy on layer 8 + index (two players); spectate draws the teammate's headless body; map and god cameras skip 17-18. The body hangs under the controller-driven camera (head under the lens, a little behind, 0.5 m behind while sliding so the boots show ahead; sinks to follow a low crouch, foot IK keeps feet above the floor; never switched off: the owner's `HideNSeek/SurvivorBody` material cuts a 0.12 m hole around the eye, wider at the start of a slide). Arm poses (no hand IK any more): twenty authored poses from `ArmPoses.fbx` (flashlight, push, syringe, canister, bar, penknife, card, aim, the blend ends push_far, push_pulled, aim_start, aim_release, and eight sprint takes sprint_0..sprint_7) are baked by `SurvivorImport` into `Assets/Resources/ArmPoseSet.asset` and written onto the arm/finger/spine/hips bones in `PlayerBodyView.LateUpdate`, faded over 0.2 s (`RightPoseWeight` / `BothPoseWeight`). Hand mode picks the pose: flashlight; grabbed = push (both arms; per bone `push` toward `push_far` by `GrabStruggle.Progress`, then toward `push_pulled` by a smoothed `pulled` that is 1 while `ProgressRate <= 0`: elbows collapse when not gaining, arms go straight at full progress); aiming = aim (both arms; `aim_start` toward `aim` by charge = (`ThrowAim.HeldSeconds` - tap time) / charge time, the hand ends behind the head and out of view on purpose; the 0.2 s after a throw is `aim_release`, a tap goes straight to it); a held item by `ItemGrips` grip (injector/adrenaline syringe; decoy/smoke canister; fuse cell/jammer/crank bar; lockpick penknife; keycards card). While a pose is up the torso tilts with the camera pitch (+-60 deg, `AimPitch`) and the head is pinned 0.10 below / 0.17 behind the lens in the camera's frame. The torso is no longer held at rest: hips/spine/chest follow the Animator: its sway about its own slow average (a clip's constant lean taken out) while standing still or grabbed, the full rotation including the forward lean while moving (see Sprint fists and lean), and a two-bone IK brings each posed hand (right for items, both for push/aim) back toward its authored place in the view with `PlayerBodyView.HandPinWeight` 0.9 (sprint not pinned: its fists are seen through the pulled-back hands camera), rotation included; fingers stay as posed. `SurvivorImport` appends any new `ArmPose_*` take to the fbx importer's clip list itself. Placeholders sit from the finger bones (fist centre). The owner's forearms and the placeholders are drawn by a separate hands camera (layer 19/20 + index; `ViewmodelCamera.HandFov` 60, `HandCameraBack` 0, depth-only, rendered into the frame after the arc pass and before the CRT pass); the aim arc stays on layer 15/16 with the main FOV; arms hang on layer 17/18 (main camera) when no pose is active; teammates, spectate and the map see arms from layer 21/22; main, spectate and map cameras skip 15-16 and 19-20. Throwing: hold F (pad: hold the use button) to aim a decoy or smoke grenade and see the arc, release to throw; under 0.2 s is the old fixed throw. Core `ThrowRules`: speed 7 to 16 m/s over 1 s of holding, lift = 3.2 * speed / 13. If the item changes, the player is grabbed or goes out before release, nothing is thrown or spent. Smoke bursts where the canister settles. Held by an oni, smoke still bursts at the feet on the press. Tests: `PlayerBodyPlayTests`, `ThrowAimPlayTests`, EditMode `ThrowRulesTests`, `GrabPushRulesTests`, `SurvivorAssetTests`; by hand `BodyScreenshotTests` (Explicit, needs graphics). Move the camera in PlayMode through `rig.Camera.transform.localEulerAngles` (cursor unlocked). **Sprint fists and lean (2026-10-31):** empty hands + `Gait.Sprint` standing, not sliding, planar speed >= `SprintEnterSpeed` 5 m/s (exits below 4) = `HandMode.Sprint` / `ArmPose.Sprint` (both arms, lowest priority: any item, flashlight, aim or grab wins). The pose has no take of its own: per bone it is the cyclic slerp between the two of `ArmPose.Sprint0..7` (take k = the arm pose at FastRun frame 1 + 2k of 16, phase (1 + 2k) / 16) around `StridePhase`, the fractional normalized time of Animator layer 0's `Locomotion` state (measured to line up with the legs: correlation of the right hand's forward reach, clip vs posed, 0.985). The sprint keeps the clip's own stride sway (only the lean's offset, averaged over a few strides, is taken out; pinning the head sideways each frame swung the hips and crossed the feet). Loop clips do not bake XZ travel into the pose (`SurvivorImport`, `lockRootPositionXZ` false; no root motion is applied): baked, the sprint's body swung about 0.8 m sideways each stride and planted feet skated. Every clip's avatar takes the model's rest rotations below the hips (`SurvivorImport.UseModelRestPose`): a skin-less clip's own pose made a bad rest and twisted the left foot. No foot IK, no ankle correction. Walking and normal running pose nothing. While moving the torso takes the Animator's full rotation (forward lean kept) in pass two: `LeanBlend` goes 0..1 with planar speed 0..`FullLeanSpeed` 1 m/s (0.2 s smoothing) and stays 0 while grabbed (push pose); at 0 it is the old rest torso plus sway about the mean. `PlayerBodyView.ProbeSprintPhase` is a test-only probe.
- Head bob (`PlayerCameraBob`, Core `CameraBob`): the player camera sits under `PlayerCameraPivot`; the controller owns the camera's local pose, the bob owns the pivot (LateUpdate, absolute values, turns about the eyes). Rules (sight, catch) never read it; item aim and the flashlight follow the camera, so the bob nudges them slightly. PlayMode tests run with `PlayerCameraBob.Enabled = false` (`PlayModeSetUp`); `CameraBobPlayTests` turns it on.
- Body vs. look (D-039): every size the rules use (radius, height, eye height/forward, sight target, chest, catch reach, camera height) is `BodySpec` on `PlayerController.Body` / `OniController.Body`. Looks implement `ICharacterView` and get a `CharacterPose` each frame; `GrayboxCharacterView` builds the graybox capsule, oni `Eyes` and two-player markers with no colliders. The oni root is unscaled; never read a look's renderer, bounds, animator or child names from rules.
- Inertia (D-040): player and oni share one movement rule (mass, drive and brake force in `BodySpec`): nobody starts, stops or turns instantly; the 150 kg oni is slower off the mark and wider in turns. Out of stamina, top speed drops to the body's walk (never slower). Door pushes cost a fixed kick (1 m/s for the player, under 0.5 for the oni) and are as loud as the momentum (walk 0.1, run 0.35, sprint 1.0). Top speeds unchanged. No win-rate knobs or rubber-banding; `ChaseSimulation` only reports.
- Posture (D-042): `C` / circle toggles crouch (1.1 m, 1.4 m/s, quiet; hides from sight but not from a grab); `C` while sprinting at 5 m/s+ slides (0.6 m, costs 20 stamina, loud, no steering, ends crouched). `Q`/`E` / d-pad lean the head 0.45 m (feet still; the oni can see the head); `E` facing a door is still the door peek. Bodies cannot stand under a roof. The oni grabs 0.8–2.0 m off the floor standing and needs 0.5 s to bend, so a fast slide gets under it.
- Props (D-042): crates, pillars and low passages are seeded toward room corners (never in exit or oni start rooms). The spawn room has the cooling tower (D-045) 3.5 m ahead of the spawn; seeded props keep out of its corner (`PropPlanner.Plan(..., takenCorners)`). The oni steers around them with a per-room grid only where props exist, crouches through passages its body fits, and treats the rest as walls. PlayMode tests build empty rooms (`GrayboxBootstrap.PropsEnabled = false`).
- Passages (D-044): low passages lie along X and are registered in `RoomMap.Passages`. An oni that personally saw or heard the player go in plays `PassageGame`: follow through, or flank to the far mouth on standing-only routes, wait at most `PassageTuning.WaitSeconds`, then follow instead; nothing in sight at the far mouth ends it (no guarding the entrance). It ducks for a low target only inside `CatchReach`, crouch top speed is 1.0 m/s (player 1.4), so a follower cannot catch a crawler. `OniFootsteps` steps every 1.4 m (half while crouched, scrape clip), 0.45 patrol / 0.9 chase / 0.3 crouched, audible 18 m, muted with `GrayboxAudio.Muted`; two players each get a 2D ear (`SplitEars`/`SplitAudio`, player 1 left, player 2 right).
- Sprinting, sliding and landing from a jump are loud; the oni's hearing range expands.
- Oni hearing crosses adjacent rooms, and a chasing oni keeps pursuing when it hears recent movement instead of dropping to search at the last room.
- `Space` jumps only from the ground, with no double jump and no spike immunity.
- `Esc` pauses, sets `Time.timeScale = 0`, and unlocks the cursor.
- Pause menu has clickable `Resume` and `Quit`; `Q` quits, `R` resets.
- `Builds/` is local output; do not commit it.

## Build and verify

Compile / regenerate the scene:

```bash
"/Applications/Unity/Hub/Editor/6000.3.10f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -nographics -quit \
  -projectPath /Users/appgongyong/hide-n-seek \
  -executeMethod HideNSeek.EditorTools.GrayboxSceneBuilder.Build \
  -logFile /tmp/hide-n-seek-scene.log
```

Build the macOS player (the builder calls `EditorApplication.Exit`, so do **not** add `-quit`):

```bash
"/Applications/Unity/Hub/Editor/6000.3.10f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -nographics \
  -projectPath /Users/appgongyong/hide-n-seek \
  -buildTarget StandaloneOSX \
  -executeMethod HideNSeek.EditorTools.GrayboxMacBuilder.Build \
  -logFile /tmp/hide-n-seek-macos.log
```

Success markers:

```text
Build Finished, Result: Success.
macOS build result: Succeeded
```

Smoke-test the built player:

```bash
APP=Builds/macOS/Hide-n-Seek.app/Contents/MacOS/Hide-n-Seek
LOG=/tmp/hide-n-seek-player.log
"$APP" -batchmode -nographics -logFile "$LOG" &
PID=$!
for i in {1..20}; do
  if grep -q 'Hide-n-Seek graybox built: 4x4 rooms.' "$LOG" && \
     grep -q 'Maze layout: 16 hexagonal cells.' "$LOG"; then
    break
  fi
  sleep 0.5
done
kill "$PID" 2>/dev/null || true
wait "$PID" 2>/dev/null || true
grep -n 'Hide-n-Seek graybox built: 4x4 rooms.' "$LOG"
grep -n 'Maze layout: 16 hexagonal cells.' "$LOG"
```

## Common pitfalls

- `Time.timeScale = 0` freezes reset coroutines; resume before expecting death/win resets.
- Standard shader must stay in Always Included Shaders or player materials can turn magenta.
- The macOS app is windowed/resizable at 1280x720 with product name `Hide-n-Seek`.
- Keep the Beat Attack repo untouched.
