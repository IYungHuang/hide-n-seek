# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project

First-person multiplayer maze chase game (working name `hide-n-seek`), currently a single-player Unity graybox. Unity `6000.3.10f1`, Built-in Render Pipeline, old Input Manager (`Input.GetKey*`, not the Input System). Docs and README are in Traditional Chinese. Multiplayer, interactive doors, ability cards, and playable oni are not implemented yet.

Design intent lives in `docs/design/`. `decisions.md` holds only confirmed/deferred decisions — don't treat discussion-doc ideas as locked rules. Core design principle (D-007): difficulty is guessing the oni's next route, not shortest-path solving. Keep names/art/rules original (D-008).

## Commands

Unity binary: `/Applications/Unity/Hub/Editor/6000.3.10f1/Unity.app/Contents/MacOS/Unity`. There is no test suite; verify via batch-mode compile/scene build and playing the scene.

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

- **The world is built procedurally at runtime.** `Assets/Scenes/Graybox.unity` is minimal; `GrayboxBootstrap.Start()` generates the 4×4 axial hex honeycomb (rooms, walls with door gaps on shared edges, floors, hazard spikes, materials, lighting, player, oni, exit, HUD). **Do not hand-edit the .unity file**; change `GrayboxBootstrap` and re-run `GrayboxSceneBuilder`. Hex neighbor edge order is fixed by `HexNeighborOffsets` in the bootstrap.
- **`GrayboxGame`** (singleton `Instance`) owns round state, pause (`Time.timeScale`, cursor lock), reset, quit; other components call into it (`OnPlayerDown`, etc.) and hold refs to Player/Health/Pressure/Oni.
- **Room pressure loop:** `RoomTrigger` reports current room → `PlayerPressure` runs the 5 s stay limit → `RoomHazard` spikes rise and damage on a 1.5 s tick → `PlayerHealth` (3 HP, post-hit invulnerability) → `GrayboxGame.OnPlayerDown`.
- **`OniController`** (largest file) is the AI: patrol, sight/hearing, last-known-position memory, adjacent-room search, route prediction. Noise from `PlayerController` (sprint, landing) and spikes widens its hearing range — noise coupling between player and oni is the core mechanic.
- **`GrayboxAudio`** synthesizes all SFX procedurally (no audio assets); `GrayboxHUD` draws HUD/pause overlay with IMGUI.
- Namespaces: runtime `HideNSeek`, editor `HideNSeek.EditorTools`.

## Repo notes

- `.opencode/skills/` holds project/third-party Unity agent skills (see its README); `unity-graybox/SKILL.md` documents gameplay contracts and verify steps — keep it in sync when gameplay contracts change.
- `Library/`, `Logs/`, `UserSettings/`, `Builds/` are local/ignored.
