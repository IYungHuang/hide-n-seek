---
name: unity-mcp-verify-loop
description: Verify Hide-n-Seek Unity C# edits without Rider/MCP: compile in Unity batch mode, scan the log for CS errors and runtime exceptions, rebuild the macOS player when behavior changes, and smoke-test the app. Use after any Assets/**/*.cs edit before claiming success.
---

# Unity Verify Loop (Hide-n-Seek)

This is the project-specific version of the Unity verify loop. It does not assume Rider or Unity MCP is available. Batch-mode Unity is the source of truth.

After any edit under `Assets/Scripts/`, run the steps below and report the verdict line for each. Silent verification does not count.

## Step 1 — Compile / regenerate scene

```bash
LOG=/tmp/hide-n-seek-verify-scene.log
"/Applications/Unity/Hub/Editor/6000.3.10f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -nographics -quit \
  -projectPath /Users/appgongyong/hide-n-seek \
  -executeMethod HideNSeek.EditorTools.GrayboxSceneBuilder.Build \
  -logFile "$LOG"
```

Required verdict:

```text
UNITY_EXIT=0
no "error CS" / "Compilation failed" / "Scripts have compiler errors"
Build Finished, Result: Success.
```

If there are compile errors, fix them and rerun Step 1. Do not proceed.

## Step 2 — Scan the editor log

```bash
grep -nE 'error CS|Compilation failed|Scripts have compiler errors|NullReferenceException|MissingReferenceException' "$LOG" || true
```

Required verdict: no project compile errors and no new project exceptions.

Batch-mode Unity can print unrelated internal noise (for example QuickSearch or editor-only `ArgumentOutOfRangeException`). Only dismiss noise if the log still ends with a successful build and the message is clearly unrelated to project scripts.

## Step 3 — Build the macOS player (runtime code changed)

`GrayboxMacBuilder` calls `EditorApplication.Exit`, so do **not** add `-quit`:

```bash
LOG=/tmp/hide-n-seek-verify-macos.log
"/Applications/Unity/Hub/Editor/6000.3.10f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -nographics \
  -projectPath /Users/appgongyong/hide-n-seek \
  -buildTarget StandaloneOSX \
  -executeMethod HideNSeek.EditorTools.GrayboxMacBuilder.Build \
  -logFile "$LOG"
```

Required verdict:

```text
Build Finished, Result: Success.
macOS build result: Succeeded
```

## Step 4 — Smoke-test the player

```bash
APP=/Users/appgongyong/hide-n-seek/Builds/macOS/Hide-n-Seek.app/Contents/MacOS/Hide-n-Seek
LOG=/tmp/hide-n-seek-verify-player.log
"$APP" -batchmode -nographics -logFile "$LOG" &
PID=$!
for i in {1..20}; do
  grep -q 'Hide-n-Seek graybox built: 4x4 rooms.' "$LOG" && break
  sleep 0.5
done
kill "$PID" 2>/dev/null || true
wait "$PID" 2>/dev/null || true
grep -n 'Hide-n-Seek graybox built: 4x4 rooms.' "$LOG"
```

Required verdict: the startup marker appears, and the player log has no `Exception` or shader/material failure.

## Step 5 — Report

Report these lines explicitly:

- compile: exit code + success marker
- editor log: no new project errors/exceptions
- build: `macOS build result: Succeeded`
- player: startup marker + no runtime exceptions

If any step fails, do not claim the change is done. Fix and rerun from the failed step.
