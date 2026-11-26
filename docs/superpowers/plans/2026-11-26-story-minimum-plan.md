# Story minimum (box 1) — implementation plan

- Spec: `docs/superpowers/specs/2026-11-25-story-minimum-design.md` (approved 2026-11-26). Texts: `docs/design/2026-11-25-fragment-samples.md`, `docs/design/story-bible.md` 10.2.
- Read the spec first; this plan says HOW, the spec says WHAT. Where they disagree, stop (`BLOCKED:`).
- Unity: `/Applications/Unity/Hub/Editor/6000.3.10f1/Unity.app/Contents/MacOS/Unity`, always `-projectPath /Users/appgongyong/hide-n-seek/.claude/worktrees/vigilant-khorana-fef9f4` (absolute). Only one Unity at a time on this project.
- No commits, no branches. Strings shown on screen only use glyphs in `Assets/Resources/Fonts/Cubic11.ttf` (all sample texts were checked: they fit).

## Task 1 — Core rules (`Assets/Scripts/Core/Story/`, namespace `HideNSeek.Core`, no UnityEngine)

Write the EditMode tests first (`Assets/Tests/EditMode/StoryRulesTests.cs`, `ReelClockTests.cs`, `StoryCatalogTests.cs`, `StoryFlashTests.cs`), then the code.

### 1.1 `StoryProgress.cs`
```csharp
[Serializable] public sealed class StoryRead { public string Id; public string FirstOpened = ""; public int Count; }
[Serializable] public sealed class StoryProgress {
    public int Version = 1;
    public List<string> Boxes = new List<string>();        // "box1"
    public List<string> Envelopes = new List<string>();    // "env1"
    public List<string> Fragments = new List<string>();    // doc ids received, in order
    public int FixedIssued;                                 // how many of fixed2, fixed3 were issued (0..2)
    public bool Comment1Issued;
    public string Box1Date = "";                            // "2026.11.26" (modern date, StoryRules.FormatDate)
    public string ClippingTime = "";                        // "下午 2 時 31 分", written when the envelope opens
    public List<StoryRead> Reads = new List<StoryRead>();
    public void Normalize()  // null lists -> empty (JsonUtility may leave them null), null strings -> ""
    public bool Has(string docId); public StoryRead ReadOf(string docId) /* null if never */;
    public StoryRead MarkOpened(string docId, string nowStamp) // count++, FirstOpened = nowStamp if empty; returns entry
}
```

### 1.2 `StoryCatalog.cs`
- `public enum StoryDocKind { Box, Note, Audio, Still, Label, Report, Clipping, Comment }`
- `public sealed class StoryDoc { Id, Kind, VersionLabel, Body }` and `public sealed class StoryEntry { Id, Group, Title, string[] DocIds }` (DocIds length 1, or 2 = versions shown side by side).
- Constants shared with the Runtime layout: `PageColumns = 56` (cells; a full-width char is 2 cells, ASCII 1, a redaction `[[塗黑:n]]` is 2n cells), `PairColumns = 24` (each half of a side-by-side pair), `PageLines = 18`.
- Placeholders: `DateToken = "{收到日期}"`, `TimeToken = "{時刻}"`. Redaction marker `[[塗黑:n]]`, n = width in full-width characters, 1..12. No `█` anywhere.
- Groups in this order: `第 1 盒`, `帶子`, `紙袋`, `頻道`.
- Entries (id / group / title / docs):
  - `box1` / 第 1 盒 / `外盒` / box1
  - `fixed1` / 第 1 盒 / `拆盒筆記` / fixed1
  - `fixed2` / 帶子 / `操作員錄音 · 第 1 卷` / fixed2
  - `fixed3` / 帶子 / `靜止畫面 · 第 1 卷` / fixed3
  - `env1.label` / 紙袋 / `帶子標籤` / env1.label
  - `env1.reports` / 紙袋 / `校正紀錄 K-7` / env1.reportA, env1.reportB (version labels `（1）`, `（2）`)
  - `env1.clipping` / 紙袋 / `剪報` / env1.clipping
  - `comment1` / 頻道 / `頻道留言` / comment1
- Bodies, line breaks `\n`. Copy sample texts verbatim (full-width spaces `　` included); `[塗黑]` → `[[塗黑:n]]`.
  - `box1` (new copy, bare form fields after bible 10.2; listed in the final report for the user):
    ```
    寄　　到　報社
    收 件 人　沈以恆
    寄 件 人
    郵　　戳　模糊
    內　　容　錄影帶 3 卷
    標　　籤　1965.4.12
    ```
  - `fixed1`: sample 3 verbatim, first line `{收到日期}`.
  - `fixed2`: `17 號進入 [[塗黑:2]] 區，計時開始。`
  - `fixed3`: `[靜止畫面 · 第 1 卷 · 測點正對鏡頭]`
  - `env1.label`: `場次 0412／測點 17／第 3 卷`
  - `env1.reportA`, `env1.reportB`: sample 1 verbatim; `[塗黑] 地質地震觀測所` → `[[塗黑:4]] 地質地震觀測所`; A's `操作員簽名　[塗黑]` → `操作員簽名　[[塗黑:5]]`; B keeps `＿＿＿＿＿＿`.
  - `env1.clipping`: sample 2 with each paragraph UNWRAPPED onto one line (the sample's hard breaks inside a paragraph removed; blank lines between paragraphs kept), `[塗黑]` → `[[塗黑:4]]`, `{時刻}` → `{時刻}` token. Runtime wraps it.
  - `comment1`: sample 4 verbatim.
- API: `Docs` (all), `Entries` (in order), `Doc(id)`, `Entry(id)`, `EntryOfDoc(docId)`, `Fill(body, progress)` (replaces the two tokens with `progress.Box1Date` / `progress.ClippingTime`), `AllText()` (every title, version label, group, body, for the glyph test).
- `StoryText.Layout(string body, int columns) -> List<List<StorySpan>>`: lines of spans (`StorySpan { string Text; int RedactWidth; }`, RedactWidth > 0 = a black box of that many full-width chars); splits at `\n`, wraps a line longer than `columns` cells (cell width per char as above; never splits a redaction). `StoryText.Cells(string)` helper.

### 1.3 `StoryRules.cs`
- `public enum StoryFloorEnd { Cleared, Died }`
- `public enum StoryDeliveryKind { None, Box, Fixed, Envelope, Comment }`
- `public sealed class StoryDelivery { Kind; List<string> DocIds; string Title }` — `Title` = what the flash names: Box `包裹已收到`; Fixed/Comment = `新紀錄 · ` + entry title; Envelope `第 1 盒 · 紙袋已拆`. `StoryDelivery.None` static.
- `FormatDate(DateTime d)` = `d.Year + "." + d.Month + "." + d.Day` (e.g. `2026.11.26`).
- `OnSinglePlayerStart(StoryProgress p, DateTime today)`: if `box1` not in Boxes → add box1, add fragments `box1`, `fixed1`, set Box1Date; return Box delivery. Else None.
- `OnFloorEnded(StoryProgress p, int floor, StoryFloorEnd end, float clippingSeconds)`:
  - box1 not received → None.
  - `end == Cleared && floor == 3 && !Envelopes.Contains("env1")` → add env1, fragments `env1.label`, `env1.reportA`, `env1.reportB`, `env1.clipping`, `ClippingTime = ReelClock.ClippingTime(clippingSeconds)`; Envelope.
  - else `FixedIssued < 2` → issue `fixed2` (then `fixed3`), FixedIssued++; Fixed.
  - else `Envelopes.Contains("env1") && !Comment1Issued` → `comment1`, Comment1Issued = true; Comment.
  - else None. At most one per call.

### 1.4 `ReelClock.cs`
- Reel starts (seconds of day): reel 1 `9*3600`, reel 2 `11*3600+30*60`, reel 3 `13*3600+58*60`; date 1965-04-12 (not shown).
- `ReelTimecode(int floor, float seconds)`: floors 1-3 → `HH:MM:SS:FF` of start + seconds (hours mod 24; frames as `CrtHudRules.Timecode`, `CrtHudRules.FramesPerSecond`; negative/NaN/inf seconds → 0); floor ≥ 4 or < 1 → `CrtHudRules.Timecode(seconds)`. Same width as `CrtHudRules.Timecode`.
- `ClippingTime(float seconds)`: reel 3 start + seconds → `下午 2 時 31 分` (hour ≥ 12 `下午`, else `上午`; 12-hour clock, 0 and 12 → 12; minutes not padded). Bad seconds → 0.
- `ClippingSeconds(float firstMoveAt, float firstWarningAt, float clearSeconds)`: first that is not NaN, in that order.
- Do NOT change `CrtHudRules.Timecode`.

### 1.5 `StoryFlash.cs` (one-line notice)
- `public enum StoryScreen { None, Preview, Intermission, Defeat }`
- `Show(string text, StoryScreen screen)`, `Clear()`, `Text`, `Screen`, `float Alpha(StoryScreen screen, double now)`: 0 unless `screen` matches; the first call for that screen starts the clock, 1 for `VisibleSeconds` 6 s, then fades linearly over `FadeSeconds` 1 s, then 0. (The defeat screen comes up seconds after the death, so the clock starts when the screen is first drawn.)

### 1.6 `FloorStats` (`Assets/Scripts/Core/Progression/FloorStats.cs`)
- `public float FirstWarningAt { get; private set; } = float.NaN;` and `FirstMoveAt` the same; `NoteWarning()` / `NoteMove()` set them to `Seconds` only while NaN; `Reset()` sets both back to NaN. Not added to `FloorMetricsCsv`.

### EditMode tests (spec section 6)
- `StoryRulesTests`: box1+fixed1 once (second start None, date kept); fixed carried across runs (fresh calls on the same progress: die floor 1 → fixed2, end floor 1 again → fixed3); at most one per end; floor 3 first clear → envelope even with fixed left, the fixed come after in order; envelope only once (second floor-3 clear → normal); comment1 only after the envelope and only after both fixed; death counts; a death on floor 3 does not open the envelope; nothing before box1.
- `ReelClockTests`: reel starts (`ReelTimecode(1,0)=="09:00:00:00"`, 2 → `11:30:00:00`, 3 → `13:58:00:00`), `ReelTimecode(3, 271.5f) == "14:02:31:15"`, width equals `CrtHudRules.Timecode(0).Length`, floor 4 equals `CrtHudRules.Timecode`, `ClippingTime(0) == "下午 1 時 58 分"`, `ClippingTime(33*60) == "下午 2 時 31 分"`, the NaN fallback order, NaN/negative seconds.
- `StoryCatalogTests`: every entry's docs exist, every doc in exactly one entry; every body (filled with `2026.12.31` and `上午 12 時 59 分`) fits `PageLines` at `PageColumns` (pairs: at `PairColumns`); redaction markers well formed (regex `\[\[塗黑:(\d+)\]\]`, 1..12, and no other `[[`/`]]`, no `█`); `StoryText.Layout` wraps and keeps redactions whole.
- `StoryFlashTests`: alpha 0 for another screen, clock starts on first query, 1 → fade → 0, Show resets.

Run: `-runTests -testPlatform EditMode -testFilter "StoryRulesTests;ReelClockTests;StoryCatalogTests;StoryFlashTests;FloorStatsTests;CrtHudRulesTests"` (check the existing FloorStats test class name with grep).

## Task 2 — Runtime: store, director, hooks (files directly in `Assets/Scripts/Runtime/`, no subfolder)

### 2.1 `StoryStore.cs` (static)
- `FileName = "story-progress.json"`, `FilePath` = `PathOverride` or `persistentDataPath/FileName`.
- `PathOverride` is a property: setting it drops the cached progress (next `Progress` reloads).
- `ReadOnly` (static bool): true when the app was started with `-startFloor` (set in `GrayboxBootstrap.Start` inside the existing `StartFloorArgument.TryRead` branch; NOT keyed on `StartFloor != 1`). While ReadOnly: `StoryBox` delivers nothing and `Save` writes nothing (opening in the archive still works in memory).
- `Progress` (lazy `Load()`), `Reload()`, `Save()`: `JsonUtility.ToJson(progress, true)` → `path + ".tmp"`, then `File.Replace(tmp, path, null)` if `path` exists, else `File.Move(tmp, path)`; create the folder. `Load()`: missing file → new progress; exception or null from `JsonUtility.FromJson<StoryProgress>` → keep the bad file as `path + ".bad-" + DateTime.UtcNow.Ticks` (move), warn, new progress; always `Normalize()`.
- Every IO failure → `Debug.LogWarning` only (never LogError: it fails unrelated tests), game goes on.

### 2.2 `StoryBox.cs` (static; the Runtime side of the rules)
- `Flash` (a `StoryFlash`), `ResetForScene()` (clears Flash).
- `OnSinglePlayerStart()`: unless ReadOnly → `StoryRules.OnSinglePlayerStart(StoryStore.Progress, DateTime.Now)`; on a delivery: `Save`, `Flash.Show(d.Title + " · 首頁 [檔案庫]", StoryScreen.Preview)`, log `STORYGOT <ids>`.
- `OnFloorEnded(int floor, StoryFloorEnd end, FloorStats stats)`: unless ReadOnly → clippingSeconds = `ReelClock.ClippingSeconds(stats.FirstMoveAt, stats.FirstWarningAt, stats.Seconds)`; rules; on a delivery `Save`, flash: Cleared → `title + " · [A] 檔案庫"` on Intermission; Died → `title + " · 首頁 [檔案庫]"` on Defeat. Log `STORYGOT`.
- `Opened(StoryEntry entry)`: for each doc → `progress.MarkOpened(id, DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss"))`, `Debug.Log("STORYREAD " + id + " first=" + r.FirstOpened + " count=" + r.Count)`; `Save()` (skipped when ReadOnly).
- `UnreadCount` (entries received with any doc never opened).

### 2.3 Hooks
- `GrayboxGame.SelectPlayers`: after `Flow.SelectPlayers(count)` and before `ShowPreview()`: `if (count == 1) StoryBox.OnSinglePlayerStart();`.
- `GrayboxGame.TriggerFloorClear`: inside the `if (Run != null)` branch only, and only `if (Players.Count <= 1)`: `StoryBox.OnFloorEnded(Run.CurrentFloor, StoryFloorEnd.Cleared, Stats);` (CurrentFloor is unchanged there: `RunState.TriggerFloorClear` does not touch it).
- `GrayboxGame.OnPlayerDown`: in the single-player branch, inside `if (Run != null)` right after `Run.MarkDefeat()`: `StoryBox.OnFloorEnded(Run.CurrentFloor, StoryFloorEnd.Died, Stats);`.
- Never in `EndRound` / `FinishFloor`. Falls (`PlayerFell` → `RestartFloorAfterFall`), R, back-to-menu: nothing.
- `ReconfigDirector.OnPhaseChanged`: `to == Warning` → `game.Stats.NoteWarning()`; `from == Warning && to == Spreading` → `game.Stats.NoteMove()` (null-check game).
- `GrayboxGame.ResetRound`, `PrepareFloorPreview`, `BackToMenu`: `StoryBox.Flash.Clear()`.
- Scene build (`GrayboxGame.Awake`): `StoryArchive.ResetForScene(); StoryBox.ResetForScene();` so no flag leaks between tests.

### 2.4 REC
- `GrayboxHUD.DrawCorners` and the pause screen (`"PAUSE " + ...`): `Game.Players.Count == 1 ? ReelClock.ReelTimecode(floor, Game.Stats.Seconds) : CrtHudRules.Timecode(Game.Stats.Seconds)` (floor = `Game.Run?.CurrentFloor ?? 1`). The defeat screen's 用時 stays `CrtHudRules.Timecode`. Grep tests for `"REC "`/`Timecode` first.

## Task 3 — Archive and the one-line notices

### 3.1 `StoryArchive.cs` (static, Runtime)
- State: `IsOpen`, `openedFrame`, `closedFrame`, selected entry index. `BlocksInput => IsOpen || closedFrame == Time.frameCount` (the Esc that closes it must not also quit or advance in a later Update of the same frame). `Open()` (sets openedFrame, selects the first unread entry else the first; counts that entry as opened via `StoryBox.Opened`), `Close()`, `ResetForScene()`.
- `public struct ArchiveInput { public bool Escape, Up, Down; }`, `ReadInput()` from `Input.GetKeyDown`, `Tick(ArchiveInput input)`: ignored on `openedFrame`; Escape → Close; Up/Down move the selection over the received entries (wrap) and count the newly shown entry as opened.
- `Draw()`: full screen, opaque (dark fill like the terminal intermission, `TacticalUI.DrawDeviceFrame`), so nothing underneath can be clicked; header `檔案庫 · ARCHIVE` and `[↑↓] 選擇 · [Esc] 關閉` (check those arrows are in the font; if not use `[上下]`); left pane: groups and their received entries (unread entries prefixed `● `, the selected one with the phosphor highlight bar as on the home menu; click selects and counts as opened); right pane: the body, one doc, or two side by side with their version labels. Received nothing → `尚無紀錄`. Kind look: Box drawn in a `TacticalUI.Notice` frame, Note in `TextWhite`, others `Phosphor` on `PhosphorDim` frames. Redaction spans = black filled rect (`Color.black`, 1 px phosphor-dim outline optional) of `RedactWidth` full-width glyphs at the line's height. The column count passed to `StoryText.Layout` = floor(pane width / half the measured width of `"國"` in the body style).
- `public struct ArchiveRects { Rect List, Body, BodyLeft, BodyRight, Header; int Units; }` and `public static ArchiveRects Layout(Rect screen)`: pure (uses `TacticalUI.ScaleFor(screen.height)` and `UnitSize`), picks body units 2 when `PageColumns` cells and `PageLines` lines fit at units 2 (cell = UnitSize(u)*s/2, line = (UnitSize(u)+4)*s, plus 15 % margin), else 1.

### 3.2 Entry points and key gating
- Home menu (`MatchController`): items become `1 單人潛入`, `2 雙人協力`, difficulty, `檔案庫` (+ `  ● ` + unread count when > 0), `離開 [Esc / Q]`; `MenuItemCount = 5`; `ActivateMenu`: 0, 1, 2 unchanged, `3` → `StoryArchive.Open()`, default quit. Update the summary comment. `MenuLabels` += `檔案庫`.
- `MatchController.ArchiveOpen => StoryArchive.BlocksInput`.
- `MatchController.Update`: right after the `Game == null` return: `if (StoryArchive.IsOpen || StoryArchive.BlocksInput) { if (StoryArchive.IsOpen) StoryArchive.Tick(StoryArchive.ReadInput()); return; }`.
- `MatchController.OnGUI`: when `StoryArchive.IsOpen` → `StoryArchive.Draw()` instead of the phase's screen.
- `GrayboxGame.Update` ModeSelect branch: quit only through `internal bool ModeSelectQuits(bool escape, bool q) => !StoryArchive.BlocksInput && (escape || q);`.
- Intermission: refactor `UpdateIntermission` into reading an `internal struct IntermissionInput { bool Perk1, Perk2, Perk3, Left, Right, Up, Down, Treat, Advance, Archive; }` from Input and `internal void ApplyIntermissionInput(IntermissionInput i)` with exactly the old if/else logic; first line: `if (StoryArchive.BlocksInput) return;`, then `if (i.Archive && GrayboxHUD.UsesTerminalIntermission(Players.Count)) { StoryArchive.Open(); return; }` (Archive = `KeyCode.A`, single-player terminal layout only).
- `GrayboxHUD`: when `StoryArchive.IsOpen` during the intermission draw `StoryArchive.Draw()` instead of `DrawIntermissionScreen()` (so its buttons cannot be clicked).

### 3.3 One-line notices
- Shared draw helper (in `StoryArchive` or `StoryBox`): `DrawFlash(Rect r, StoryScreen screen, int units)`: alpha from `StoryBox.Flash.Alpha(screen, Time.unscaledTimeAsDouble)`, `TacticalUI.Notice` colour × alpha, centred, units lowered to 1 if the text is wider than r.
- Intermission (single-player terminal layout): pure `public static Rect IntermissionFlashRect(Rect screen)` = (0, m + 45s, width, lh) with the same m, s, lh as `DrawTerminalIntermission`; and `IntermissionSubRect(Rect screen)` for the existing sub line (m + 28s, lh); draw the subtitle from that rect; draw the flash in the new rect. Not added to `IntermissionRects`.
- Defeat screen (`MatchController.DrawDefeat`): one line at `y + lh * 4f + 8f * s`, height 30s, width w; between the stats panel and the options. Nothing else on that screen changes.
- Map preview (`DrawPreview`): one line under the badges (`badgeY + badgeHeight + 10s`, height 22s, units 2 → 1 if too wide).
- `DefeatLabels` += `新紀錄`, `首頁`, `檔案庫`; `MenuLabels` += `檔案庫`, `包裹已收到`, `新紀錄`, `紙袋已拆`.

### 3.4 Home page layout
- Pure `internal static MenuRects MenuLayout(Rect screen, int items, int tips)` (`Plate`, `Title`, `Sub`, `Rows[]`, `Tips[]`), s = `TacticalUI.ScaleFor(screen.height)`: content in units of s: title 44, sub at +46 (24 high), rows from +86 (28 high, pitch 32), tips 18 high after the rows + 8; plate = content + 16 padding top and bottom, width `min(760s, screen.width - 40s)`, centred horizontally, vertically centred inside the chrome (`ChromeInset`). Tips are as wide as the plate. `DrawModeSelect` draws from it (title units 4, sub 2, rows 2, tips 1).

## Task 4 — PlayMode tests (`Assets/Tests/PlayMode/`)
- `PlayModeSetUp`: `StoryStore.PathOverride = Path.Combine(Application.temporaryCachePath, $"test-story-progress-{pid}.json")` in OneTimeSetUp, `null` in OneTimeTearDown. Never point a test at the real save.
- A test that checks deliveries deletes the file (and `.tmp`) AND calls `StoryStore.Reload()` in its SetUp, BEFORE loading the scene (`SelectPlayers(1)` runs inside `Build()` under SkipMenu).
- `StoryStorePlayTests`: round trip (all fields incl. Reads); bad file → fresh progress + a `.bad-*` file kept, warning only (`LogAssert.Expect(LogType.Warning, ...)` or `LogAssert.ignoreFailingMessages` is NOT needed for warnings — check); save with the destination missing and present, no `.tmp` left; `PathOverride` change reloads; ReadOnly → no file written.
- `StoryFlowPlayTests`:
  - SkipMenu, one player: after load the progress has box1+fixed1 and the Preview flash text is set.
  - `GrayboxBootstrap.StartFloor = 3` (reset to 1 in TearDown), `Time.captureFramerate = 60`, `game.Reconfig.TriggerNow()`, wait until `!float.IsNaN(game.Stats.FirstMoveAt)` (cap the wait, ~15 game s), `game.Win()` → intermission; progress has the four env1 docs, `ClippingTime == ReelClock.ClippingTime(game.Stats.FirstMoveAt)`, `FirstWarningAt <= FirstMoveAt`, Intermission flash = `第 1 盒 · 紙袋已拆 · [A] 檔案庫`.
  - Single-player death (`game.OnPlayerDown(rig, "測試")`, CrtScreen off → over next frames): fixed2 delivered, Defeat flash set, `OverAcceptsInput` false right when Over and true after `GrayboxGame.OverInputDelay` (same as before).
  - Fall restart issues nothing: on a floor with `game.Bootstrap`, `game.PlayerFell(rig)` → wait for the restart → FixedIssued and Fragments unchanged.
  - Two players (`PlayerCount = 2`): nothing delivered, progress file unchanged.
  - Archive gating: menu scene (`SkipMenu = false`, as `TerminalMenuPlayTests`): `ActivateMenu(3)` opens; `MatchController.ArchiveOpen` true; `Tick(Escape)` closes; in that same frame `game.ModeSelectQuits(true, false)` is false (do NOT call anything that quits); next frame it would be true (assert after a `yield return null`, still without calling Quit). `StoryArchive.Open()` counts the shown entry (Reads count 1, `STORYREAD` logged: `LogAssert.Expect(LogType.Log, new Regex("STORYREAD"))`).
  - Intermission: `Win()` on floor 1, `ApplyIntermissionInput({Archive=true})` opens; `ApplyIntermissionInput({Advance=true})` while open does nothing (still Intermission); `Tick(Escape)` closes; same frame Advance still ignored; after a frame Advance works only with a picked perk (as before).
  - Floors 1-3 REC: `ReelClock.ReelTimecode` is what the HUD shows — test the pure call only if the HUD has no seam; don't add one just for this.
- `StoryLayoutPlayTests` (pure, `[Test]`): `MenuLayout(…, 5, 3)` at 1280×720, 1920×1080, 1024×600: every row/tip/title inside the plate, plate inside the screen minus chrome, rows not overlapping; `IntermissionFlashRect` does not overlap `IntermissionSubRect` nor any `IntermissionLayout` pane, and sits under the sub line; `StoryArchive.Layout`: rects inside the screen, list and body not overlapping, body ≥ `PageColumns` cells and `PageLines` lines at its units, each half ≥ `PairColumns`.
- Glyphs (`StoryGlyphPlayTests` or in `TerminalThemePlayTests`): `TtfGlyphs.Missing` over `StoryCatalog.AllText()` with redaction markers stripped, plus `StoryRules.FormatDate(new DateTime(2026,12,31))`, `ReelClock.ClippingTime(0)` and `ReelClock.ClippingTime(11 * 3600)` (past midnight: 上午), every `StoryDelivery` title, the archive's own strings (they are in Runtime, so the existing scan covers them). If `——` or `＿` is missing: BLOCKED (copy change is the user's).

Run the feature's PlayMode tests by `-testFilter`, then the full PlayMode suite once (shared paths: SetUpFixture, OnPlayerDown, SelectPlayers), in the background (~50 min), plus the full EditMode suite.

## Task 5 — Docs and build
- `CLAUDE.md` Architecture: one short **Story (box 1)** bullet: Core `Story/` (`StoryProgress`, `StoryRules`, `StoryCatalog`, `StoryText`, `ReelClock`, `StoryFlash`), Runtime `StoryStore` (JSON in persistentDataPath, tmp+replace, bad file kept, `PathOverride` in PlayModeSetUp, ReadOnly with `-startFloor`), `StoryBox`, `StoryArchive` (home + intermission [A], `MatchController.ArchiveOpen`/`BlocksInput`), hooks (`SelectPlayers(1)`, `TriggerFloorClear` single player, `OnPlayerDown` single branch, `ReconfigDirector.OnPhaseChanged` → `FloorStats.FirstWarningAt/FirstMoveAt` NaN), REC = `ReelTimecode` single player floors 1-3, `STORYREAD` lines in Player.log. Same short bullet in `.opencode/skills/unity-graybox/SKILL.md` (find the matching section).
- Mac build (CLAUDE.md command, absolute project path), confirm `Build Finished, Result: Success` and a fresh `HideNSeek.Runtime.dll` timestamp in `Builds/macOS/Hide-n-Seek.app`.

## Rules for the implementer
- On any problem (plan ambiguous or wrong against the code, an unexpected test result, a needed deviation, stuck after two tries): stop and end your turn with `BLOCKED:` + options + your recommendation.
- No commits. Report: files changed, tests run with pass/fail counts, every new piece of copy (box1 body, titles, flash lines, archive strings), any deviation.
