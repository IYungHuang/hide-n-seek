# Project skills

Unity-related skills for this repo. The imported skills are vendored from public GitHub repositories at pinned commits; their licenses are in `THIRD_PARTY_LICENSES/`.

## Project-specific

| Skill | Purpose |
|---|---|
| `unity-graybox` | This project's scene, gameplay, build, and smoke-test workflow |
| `unity-mcp-verify-loop` | Batch-mode compile/exception/build/player verification loop |
| `character-anim-pipeline` | Blender-to-Unity character animation & pose production line (via `.agents/skills/character-anim-pipeline`) |

## Imported from Unity Technologies

Source: <https://github.com/Unity-Technologies/skills> at `51f530f4de53da76b4f5e1b9f57d5622df35ae83`
License: Unity Companion License for Unity-dependent projects

| Skill | Why it is here |
|---|---|
| `setup-multiplayer-services` | Multiplayer is a core requirement; covers sessions, hosting, and netcode alignment |
| `physics-3d-collision` | Diagnosing CharacterController, trigger, raycast, and collider problems |
| `ui-imgui` | The current HUD and pause overlay use IMGUI/`OnGUI` |
| `unity-package-management` | Adding/verifying UPM packages when multiplayer, input, or navigation work begins |

## Imported from awesome-gamedev-agent-skills

Source: <https://github.com/gamedev-skills/awesome-gamedev-agent-skills> at `38a4c2500eeb5ff9ac084336b8f66108069d2f8d`
License: Apache-2.0

| Skill | Why it is here |
|---|---|
| `unity-csharp-scripting` | MonoBehaviour lifecycle, component access, serialization, coroutines |
| `unity-physics` | Colliders, triggers, layers, raycasts, and Rigidbody/CharacterController movement |
| `unity-build-pipeline` | Build settings, player settings, `BuildPipeline.BuildPlayer`, headless builds |
| `unity-scriptableobjects` | Data architecture for future cards, potions, and room configs |
| `unity-navmesh` | Optional pathfinding for the oni if the custom route logic grows |

## Global

`unity-mcp-orchestrator` is installed globally at `~/.config/opencode/skills/unity-mcp-skill`, symlinked from `~/.claude/skills/unity-mcp-skill`. It comes from the Unity MCP package and is kept in sync there; it is not vendored.

## Deliberately skipped

- `unity-input-system`: this project uses the old Input Manager.
- `unity-animation`, `unity-tilemap-2d`: not used by the graybox.
- Official URP, 2D, IAP, LevelPlay, audio, localization, and sprite skills: not relevant yet, or they target a different render/UI stack.
- The installed `unity-kit` marketplace skills: they assume Fiami-specific Rider MCP, `UnityMCP`, `GameUnit`, and test-assembly conventions.
