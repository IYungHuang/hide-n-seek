# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project

First-person maze chase game (working name `hide-n-seek`), a Unity graybox for one player or local two-player coop (split screen). Unity `6000.3.10f1`, Built-in Render Pipeline. Keyboard and mouse use the old Input Manager (`Input.GetKey*`); gamepads only go through the `com.unity.inputsystem` package (Active Input Handling = Both). Docs and README are in Traditional Chinese. Online multiplayer, ability cards, and playable oni are not implemented yet.

Design intent lives in `docs/design/`. `decisions.md` holds only confirmed/deferred decisions — don't treat discussion-doc ideas as locked rules. Core design principle (D-007): difficulty is guessing the oni's next route, not shortest-path solving. Keep names/art/rules original (D-008).

## Commands

Unity binary: `/Applications/Unity/Hub/Editor/6000.3.10f1/Unity.app/Contents/MacOS/Unity`. Pure-logic tests live in `Assets/Tests/EditMode` (NUnit, `HideNSeek.Core` only); gameplay feel still needs playing the scene.

Pure-logic tests are EditMode; scene-level behavior is covered by PlayMode tests in `Assets/Tests/PlayMode` (use `-testPlatform PlayMode`, slower, add `-testFilter <name>`). The Mac app in `Builds/` is NOT rebuilt automatically — rebuild after changes before the user playtests.

Run tests (add `-testFilter <name>` for a single test):
```bash
Unity -batchmode -nographics -projectPath "$(pwd)" -runTests -testPlatform EditMode -testResults results.xml -logFile /tmp/hide-n-seek-tests.log
```

Regenerate scene (also compiles scripts):
```bash
Unity -batchmode -nographics -quit -projectPath "$(pwd)" \
  -executeMethod HideNSeek.EditorTools.GrayboxSceneBuilder.Build -logFile /tmp/hide-n-seek-build.log
```

Build macOS app (output `Builds/macOS/Hide-n-Seek.app`, git-ignored):
```bash
Unity -batchmode -nographics -projectPath "$(pwd)" -buildTarget StandaloneOSX \
  -executeMethod HideNSeek.EditorTools.GrayboxMacBuilder.Build -logFile /tmp/hide-n-seek-mac-build.log
```
Editor menus: `Hide-N-Seek > Build Graybox Scene` / `Build macOS App`. The Mac builder adds built-in `Standard` shader to Always Included Shaders (otherwise stripped in player builds).

## Architecture

- **The world is built procedurally at runtime.** `Assets/Scenes/Graybox.unity` is minimal; `GrayboxBootstrap.Start()` generates the 4×4 axial hex honeycomb (rooms, walls with door gaps on shared edges, floors, hazard spikes, materials, lighting, player, oni, exit, HUD). **Do not hand-edit the .unity file**; change `GrayboxBootstrap` and re-run `GrayboxSceneBuilder`. Hex neighbor edge order is fixed by `EdgeOffsets` in `HoneycombLayout` (wall geometry indexes edges by it).
- **`GrayboxGame`** (singleton `Instance`) owns round state, pause (`Time.timeScale`, cursor lock), reset, quit. It holds `Players` (a list of `PlayerRig`; `Player`/`Health`/`Pressure`/`Stamina` are shortcuts for the first), `Round` (Core `CoopRound`: who is Alive/Out/Escaped and the Perfect/Success/Failed outcome) and `Flow` (Core `MatchFlow`: ModeSelect → MapPreview → Playing → Over). Other components call `OnPlayerDown(rig, source)` / `PlayerEscaped(rig)`. **Everything that moves checks `GrayboxGame.IsSimulationRunning`** (Playing, not paused, round not over), so the menu and map preview freeze the maze.
- **Players and coop:** `PlayerRig` is one player (controller, health, pressure, stamina, peek, camera, spawn). Out or escaped rigs are frozen, off the doors' body lists, and their room timer stops. `GrayboxBootstrap.PlayerCount` (static, 1 or 2) picks the count for `SkipMenu` starts (tests set `SkipMenu` in `PlayModeSetUp`); otherwise `MatchController` shows the menu, `GrayboxGame.SelectPlayers` builds the match, and `SetReady` starts it. Player 1 reads `KeyboardMouseInput`, player 2 a `PadSlotInput` (binds to the first connected gamepad, idle without one). `SplitScreen` gives each camera its half; `GrayboxHUD` draws one panel per player. Single-player (`PlayerCount` 1) keeps its own look: no body marker, no god view, auto reset 2 s after the round.
- **Map view:** `MapView` is a 45 degree camera (yaw/zoom clamped, fog off, bright ambient while it renders). Real walls and door posts are on layer 10 (`GrayboxLayers.TallWall`, players see them); knee-high collider-less copies are on layer 11 (`MapWall`, only map cameras see them); door leaves (layer 6) are hidden from the map. Out or escaped players get `PlayerRig.GodView` in their half (Tab / gamepad triangle toggles `SpectateCamera` through the teammate's eyes). Player body markers use layers 8 and 9 so each player's camera skips their own.
- **Room pressure loop:** `RoomTrigger` reports current room → `PlayerPressure` runs the 16 s stay limit (D-041) → `RoomHazard` spikes rise and damage on a 1.5 s tick → `PlayerHealth` (3 HP, post-hit invulnerability) → `GrayboxGame.OnPlayerDown`.
- **Assemblies:** `HideNSeek.Core` (`Assets/Scripts/Core`, `noEngineReferences`: no `UnityEngine`) holds engine-free rules — `IRandom`/`SeededRandom`, `IMapLayout`/`HoneycombLayout`/`RoomId`/`RoomPathing`, and `OniBrain`. `HideNSeek.Runtime` and `HideNSeek.Editor` depend on Core, never the reverse. Gameplay randomness goes through `IRandom`, not `UnityEngine.Random`.
- **Oni AI:** `OniStamina` (Core): chasing drains 8 s of wind, then the oni is exhausted (patrol-speed chase, heavy breathing, faded cone) until half recovered. Close-sense and catching need a clear line (`PlayerObservation.Walled`), and solid door leaves stop the oni like walls. `OniBrain` (Core) turns per-player `PlayerObservation`s into an `OniIntent` (pursue directly, or step to an adjacent room); it must never idle. `OniController` (Runtime) is a thin adapter: measures line of sight/distance/noise, derives rooms from positions via `RoomMap.Nearest`, moves the capsule, applies catch damage. Noise from `PlayerController` (sprint, landing) and overstay spikes widens hearing range — that coupling is the core mechanic.
- **Player rules in Core:** `Stamina`/`GaitRules` (three gaits, drain/regen, speed curve), `StatModifiers`/`Injuries` (per-run multipliers; spike hits add injuries), `SpikeCycle` (room pressure), and `IPlayerInput`/`PlayerInputFrame` (device-agnostic intent), `CoopRound` and `MatchFlow`. Runtime wraps them in `PlayerStamina`, `PlayerPressure`, and `PlayerController`, which reads one input frame per Update from `InputSource` (default `KeyboardMouseInput`). Per D-016 nothing outside the current round may change base stats: `GrayboxGame.ResetRound` clears stamina and modifiers.
- **Doors and vision:** `Door` (Runtime) wraps Core `SwingDoor`/`DoorGeometry`: two leaves on Unity layer 6 (`Door.LeafLayer`, set to ignore layer 0 so leaves never block movement) that block rays always and switch to layer 0 only while an obstacle jams the door. Bodies that push or obstruct doors implement `IDoorBody` (player, oni). Pushes log to `RoomMap.NoiseLog` (`DoorNoiseLog`); oni hear others' pushes via `OniBrain.Tick(..., doorNoises)`. The oni sees only if `VisionCone` (Core) and an unobstructed ray agree (`OniController.EvaluateSight`); same room no longer auto-detects. `PlayerPeek` holds a door ajar (`E`). `OniVisionFan` draws each oni's cone on the floor (raycast-clipped; uses `Sprites/Default`, which the Mac builder adds to Always Included Shaders). In PlayMode tests call `Physics.SyncTransforms()` after moving things, or rays hit stale colliders.
- **Belief map and ambush:** `OniIntel` (Core) is what every oni shares in one run: a `BeliefMap` (probability per room), `RouteHabits`, room claims and the ambush schedule. It only changes through evidence (`ReportSeen/Heard/DoorNoise/Searching`) and `Advance`; nothing gives it the player's real position. `OniBrain` takes an `OniIntel` (null = a private one it advances itself), picks patrol/search goals with `intel.PickRoom`, and after 24 s without evidence one oni gets `OniState.Ambush` (`OniIntent.Hold` once in the ambush room; the 6 s hold only starts when the runtime sets `OniBrain.AtAmbushSpot`). Runtime: `OniDirector` advances the shared intel once per frame and `GrayboxGame.ResetRound` clears it; `OniBreath` plays the 3D breathing loop while ambushing. All numbers are `BeliefTuning`; `OniSimulationTests` measure search time and ambush share headless (`Sweep` is a by-hand parameter scan). Oni door pushes are filtered out of `DoorNoiseLog.Collect` so onis do not read each other's doors as the player.
- **Inertia (D-040):** `BodyMotion.Step` (Core) moves every body's carried velocity toward the wanted velocity by force / mass (`BodySpec.Mass/DriveForce/BrakeForce`); `Effort` turns stamina into drive and top speed (winded = walk speed); `DoorImpact` gives one fixed kick per door push (speed loss by mass, loudness by momentum). `PlayerController`/`OniController` keep a `PlanarVelocity`, and walls take the speed carried into them. The player's `IDoorBody.Velocity` is the velocity it presses with (so leaning on a jammed door counts); the oni's is what it achieves. `CharacterController.minMoveDistance` is 0 (tiny first moves must not be dropped). `ChaseSimulation` (PlayMode, `[Explicit]`, run by name) reports chase outcomes to `Logs/chase-simulation.md`; it must never drive tuning.
- **Body and look:** sizes the rules use live in `BodySpec` (Core; `PlayerController.Body`, `OniController.Body`; `PlayerController.ApplyBody` sizes the `CharacterController` and camera). Looks are `ICharacterView` components under the character that get a `CharacterPose` (`CharacterPoses` maps gait/status/oni state) every frame (`RefreshViews` after adding/removing one); `GrayboxCharacterView` is the graybox capsule, oni `Eyes` and two-player marker, with no colliders. Rules never read a look (D-039).
- **`GrayboxAudio`** synthesizes all SFX procedurally (no audio assets); `GrayboxHUD` draws HUD/pause overlay with IMGUI.
- Namespaces: runtime `HideNSeek`, editor `HideNSeek.EditorTools`.

## Repo notes

- `.opencode/skills/` holds project/third-party Unity agent skills (see its README); `unity-graybox/SKILL.md` documents gameplay contracts and verify steps — keep it in sync when gameplay contracts change.
- Design backlog and decisions: `docs/design/backlog.md`, `docs/design/decisions.md`.
- `Library/`, `Logs/`, `UserSettings/`, `Builds/` are local/ignored.
