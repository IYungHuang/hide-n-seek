# 介面終端機化改造 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 把單人模式的遊戲中 HUD、暫停、整理室、首頁與失敗結算，改成「1965 年監控終端機裡的讀數」：點陣字型、磷光單色、四角 OSD、按住 Tab 浮出狀態讀數。

**Architecture:** 風格集中在 `TacticalUI`（字型、色票、面板、字元進度條），所有畫面共用，換掉就全部跟著換。純邏輯（字元進度條、心率等級、傷勢對照）放 Core 並寫 EditMode 測試；畫面部分是 IMGUI，用 PlayMode 測試守住行為，用 `CaptureScreenFx` 人工比對。規則一律不動（D-039）。

**Tech Stack:** Unity 6000.3.10f1、Built-in RP、IMGUI、NUnit（EditMode／PlayMode）、Git LFS、Cubic 11 點陣字型（OFL 1.1）。

**Spec:** `docs/superpowers/specs/2026-10-30-terminal-ui-overhaul-design.md`

## Global Constraints

- 範圍只有**單人**；雙人專屬介面（整理室左右分半、玩家 2 手把導覽、手把叫出狀態讀數）不在本計畫。雙人模式仍須正常遊玩（整理室雙人維持現有版面與操作）。
- 不改任何玩法規則、數值、難度（D-039）；Core 不引用 `UnityEngine`。
- 不加套件、不換渲染管線；維持 Built-in RP + IMGUI。
- 字型：Cubic 11（俐方體11號），11 px，OFL 1.1；附 `OFL.txt`；不單獨販售字型檔；衍生版本不得使用保留名稱「Cubic」。字級一律是 11 的整數倍。
- `*.ttf` 要加進 `.gitattributes` 的 LFS 規則，與第一個字型檔同一個 commit。
- 面板最多佔該玩家半邊螢幕寬度的 50%，貼左側，半透明；按住期間不暫停遊戲。
- 配色：單色磷光綠青為主；紅色只給危險，琥珀色只給提醒與道具。
- 所有介面文字繁體中文；英文只用於讀數標籤（REC、HP、FLOOR）。
- 沿用第一階段的開關：`CrtScreen.Enabled`、`CrtScreen.SimplifiedFx`（`[B]`）、`PlayerCameraBob.ReduceMotion`（`[V]`）。PlayMode 測試會把 `CrtScreen.Enabled` 關掉。
- 遊戲邏輯變更後要重新打包 Mac app（`GrayboxMacBuilder.Build`），並告訴使用者；commit 只在使用者同意後才做（本計畫每個 Task 末尾的 commit 步驟是建議的切分，執行前先向使用者確認）。
- Unity 指令：`/Applications/Unity/Hub/Editor/6000.3.10f1/Unity.app/Contents/MacOS/Unity -batchmode -nographics -projectPath "$(pwd)" -runTests -testPlatform EditMode|PlayMode -testResults <xml> -logFile <log>`（加 `-testFilter <name>` 跑單項）。

## Review Focus

1. **字型缺字**：現有字串有 emoji（`GetItemIcon` 的 💉⚡📡 等、`⏱`、`🎮`），Cubic 11 沒有，會變成方框。所有 UI 字串要換成字型有的字元或文字代號；用測試掃過。
2. **小視窗重疊**：1280×720 下雙人每半邊只有 640 px 寬，四角資訊與中央警告不能互相蓋住。
3. **Tab 誤觸**：選單、暫停、整理室、出局後、被抓掙扎中按 Tab，狀態讀數不能亂開；出局後 Tab 仍是切換地圖。
4. **死亡時按住的鍵**：玩家死亡當下可能正按著 Space／Enter，結算畫面不能立刻被「確認」掉。
5. **減少晃動／簡化模式**：展開動畫要跟著縮短或取消，不能無視 `[V]`、`[B]`。
6. 傷勢數量超過人形圖的部位數、傷勢為 0、卡片超過 6 張時，讀數不能溢出或崩掉。

---

## File Structure

| 檔案 | 責任 |
| --- | --- |
| `Assets/Resources/Fonts/Cubic11.ttf`、`OFL.txt`（新） | 字型與授權 |
| `Assets/Scripts/Runtime/TacticalUI.cs`（改） | 字型載入、`UnitSize`、`MakeStyle`、新色票、終端機面板 `DrawGlassPanel`、字元條 |
| `Assets/Scripts/Core/Screen/TerminalReadout.cs`（新） | 純邏輯：`TerminalText`、`PulseLevel`、`BodyPart`、`InjuryLine`、`InjuryMap` |
| `Assets/Scripts/Core/Input/IPlayerInput.cs`（改） | `PlayerInputFrame.ViewStatus` |
| `Assets/Scripts/Runtime/StatusDisplay.cs`（新） | 每個 rig 的狀態讀數開合進度與按鍵聲 |
| `Assets/Scripts/Runtime/GrayboxHUD.cs`（改） | 四角 HUD、DISP 面板、暫停、整理室 |
| `Assets/Scripts/Runtime/MatchController.cs`（改） | 首頁、地圖預覽文字、結算 |
| `Assets/Scripts/Runtime/GrayboxGame.cs`（改） | 單人死亡改進入 Over |
| `Assets/Scripts/Runtime/GrayboxAudio.cs`（改） | `PlayDispOn`／`PlayDispOff` |

---

### Task 1: 點陣字型與 TacticalUI 字型接線

**Files:**
- Create: `Assets/Resources/Fonts/Cubic11.ttf`、`Assets/Resources/Fonts/OFL.txt`
- Modify: `.gitattributes`、`Assets/Scripts/Runtime/TacticalUI.cs`
- Test: `Assets/Tests/PlayMode/TerminalFontPlayTests.cs`

**Interfaces:**
- Produces（`TacticalUI`，皆 `public static`）：
  - `Font Font { get; }`：`Resources.Load<Font>("Fonts/Cubic11")`，載入失敗回傳 `null` 並只警告一次（遊戲仍可用預設字型）。
  - `int UnitSize(int units)`：回傳 `11 * units`（units ≥ 1）。
  - `int Scale { get; }`：依 `Screen.height` 決定整數倍數：`Mathf.Max(1, Mathf.RoundToInt(Screen.height / 720f))`。
  - `GUIStyle MakeStyle(int units, Color color, TextAnchor anchor = TextAnchor.MiddleLeft, FontStyle style = FontStyle.Normal)`：字型 = `Font`，`fontSize = UnitSize(units) * Scale`（字級永遠是 11 的整數倍），`clipping = TextClipping.Overflow`。
  - 常數 `string FilledCell`、`string EmptyCell`（字元條用的字元，見 Step 3）。

- [ ] **Step 1: 取得字型（不信任的下載檔，放獨立空資料夾）**

下載 Cubic 11 的最新 release（`https://github.com/ACh-K/Cubic-11`）到 scratchpad 內新建的空資料夾，解壓；只把 `.ttf` 與 `OFL.txt` 複製進 `Assets/Resources/Fonts/`。讀完整的 `OFL.txt`，確認允許隨遊戲散布與商用、保留名稱為「Cubic」；在 `Assets/Resources/Fonts/OFL.txt` 保留原文。

- [ ] **Step 2: 加 LFS 規則並與字型同一個 commit**

在 `.gitattributes` 加 `*.ttf filter=lfs diff=lfs merge=lfs -text`；`git lfs ls-files` 確認字型被追蹤。

- [ ] **Step 3: 決定字元條用的字元**

寫測試 `TerminalFontPlayTests.FontCoversEveryUiGlyph`：載入 `TacticalUI.Font`，斷言它含有 `"HIDE-N-SEEK REC STANDBY NO SIGNAL FLOOR HP STA BATT LIGHT CH-0123456789:[]<>/·●▶◂▸▲"` 與 `"血量體力傷勢暫停繼續重新連線離開操作員失聯用時探索房間被抓住評級難度單人雙人協力瀕危終端待機等待"` 的每個字元（逐字 `HasCharacter`）。依序試 `("▮","▯")`、`("■","□")`、`("█","░")`、`("#","-")`，第一組兩個字元字型都有的，就是 `FilledCell`／`EmptyCell`；缺的字元（例如 ● 或 ▶）就改用字型有的相近字元，並同步改設計稿 §6 範例。

- [ ] **Step 4: 實作 `Font`／`UnitSize`／`Scale`／`MakeStyle`／常數**

動態字型的貼圖設 `filterMode = FilterMode.Point`（`Font.material.mainTexture`），否則點陣字會糊。

- [ ] **Step 5: 加測試 `UnitSizeIsAlwaysAMultipleOfEleven`**

對 units 1..6 斷言 `TacticalUI.UnitSize(n) % 11 == 0`；`MakeStyle` 回傳的 `fontSize % 11 == 0`。

- [ ] **Step 6: 跑 `-testFilter TerminalFontPlayTests`（PlayMode）確認通過，commit**

```bash
git add .gitattributes Assets/Resources Assets/Scripts/Runtime/TacticalUI.cs Assets/Tests/PlayMode/TerminalFontPlayTests.cs
git commit -m "feat: 加入 Cubic 11 點陣字型與 TacticalUI 字型接線"
```

---

### Task 2: 終端機色票、面板與全面換字型

**Files:**
- Modify: `Assets/Scripts/Runtime/TacticalUI.cs`、`Assets/Scripts/Runtime/GrayboxHUD.cs`（`EnsureStyles`）、`Assets/Scripts/Runtime/MatchController.cs`（`EnsureStyles`）
- Test: `Assets/Tests/PlayMode/TerminalThemePlayTests.cs`

**Interfaces:**
- Consumes: Task 1 的 `TacticalUI.MakeStyle`、`FilledCell`、`EmptyCell`。
- Produces: `TacticalUI.Phosphor`（主色，`Color`）、`TacticalUI.PhosphorDim`（暗版）、`TacticalUI.Danger`（紅）、`TacticalUI.Notice`（琥珀）；`TacticalUI.DrawBar(Rect rect, float ratio, Color color, int cells = 10)`（用 `FilledCell`／`EmptyCell` 畫字元條）；`DrawGlassPanel` 簽名不變，但畫成單色細方框（無圓角、無角落強調），既有呼叫端自動換風格。

- [ ] **Step 1: 寫失敗測試 `NoUiStringContainsGlyphTheFontLacks`**

收集 `TacticalUI`、`GrayboxHUD`、`MatchController` 提供的所有靜態 UI 字串（`GrayboxHUD.GetItemIcon`／`GetShortItemSummary`／`GetShortPerkSummary` 在本 Task 改成 `internal static` 以便測試；首頁與結算字串抽成 `MatchController` 的 `internal static readonly string[] AllStaticLabels`），對每個字元斷言 `TacticalUI.Font.HasCharacter(c)`（忽略 ASCII 空白與換行）。預期先失敗（emoji）。

- [ ] **Step 2: 色票與面板換成終端機風格**

把 `CyanAccent/GreenAccent/GoldAccent` 等舊名稱保留但值改為：Cyan/Green/Gold 皆指向 `Phosphor`，`RedAccent`＝`Danger`，`AmberAccent`＝`Notice`，背景色改為深綠黑半透明。`DrawGlassPanel` 改成單色 1 px 細框。`DrawHealthBar`／`DrawProgressBar`／`DrawHealthPips` 改為字元條。

- [ ] **Step 3: 全部 `GUIStyle` 改用 `TacticalUI.MakeStyle`**

`GrayboxHUD.EnsureStyles` 與 `MatchController.EnsureStyles` 的每個 style 以 `MakeStyle(units, color, anchor, style)` 建立；原本的 `fontSize` 對照：≤ 14 → 1 單位、15–26 → 2 單位、27–40 → 3 單位、> 40 → 4 單位。

- [ ] **Step 4: 把 emoji 圖示換成文字代號**

`GetItemIcon` 回傳 3 字以內的大寫代號（例如 `MED`、`ADR`、`BCN`、`PIK`、`JAM`、`SMK`、`LGT`、`KEY`、`KEY`、`CRK`、`FSE`，預設 `BOX`）；`⏱`、`🎮` 等一併移除。

- [ ] **Step 5: 跑測試確認通過**

Run: PlayMode `-testFilter TerminalThemePlayTests` → PASS；再跑 `-testFilter SplitScreen` 確認不壞。

- [ ] **Step 6: Commit**

```bash
git add Assets/Scripts/Runtime Assets/Tests/PlayMode/TerminalThemePlayTests.cs
git commit -m "feat: 終端機色票、面板與全面換用點陣字型，移除 emoji"
```

---

### Task 3: Core 讀數邏輯

**Files:**
- Create: `Assets/Scripts/Core/Screen/TerminalReadout.cs`
- Test: `Assets/Tests/EditMode/TerminalReadoutTests.cs`

**Interfaces:**
- Produces（皆在 `HideNSeek.Core`）：
  - `static class TerminalText`：`string Bar(float ratio, int cells, string filled, string empty)`（ratio 夾在 0–1，四捨五入成格數；NaN 當 0）。
  - `enum PulseLevel { Calm, Raised, Racing }` 與 `static PulseLevel TerminalText.Pulse(float pressureRatio, float staminaRatio, bool critical)`：`critical` → `Racing`；否則 `pressureRatio >= 0.66f || staminaRatio <= 0.25f` → `Racing`；`pressureRatio >= 0.33f || staminaRatio <= 0.5f` → `Raised`；其餘 `Calm`。
  - `static string TerminalText.PulseLabel(PulseLevel)`：`"平穩"`、`"偏高"`、`"急促"`。
  - `enum BodyPart { LegLeft, ArmRight, LegRight, ArmLeft, Torso, Head }`。
  - `struct InjuryLine { BodyPart Part; int Count; }`。
  - `static class InjuryMap`：`BodyPart PartFor(int injuryIndex)`（依 `BodyPart` 宣告順序循環，`index % 6`，負數當 0）；`List<InjuryLine> Describe(int injuryCount)`（同部位合併成一行並標次數，依部位順序；0 筆回傳空清單）；`string PartName(BodyPart)`：`"左腿"`、`"右臂"`、`"右腿"`、`"左臂"`、`"軀幹"`、`"頭部"`。

- [ ] **Step 1: 寫失敗測試**

`TerminalReadoutTests`：
  - `Bar(0.7f, 10, "#", "-")` 為 `"#######---"`；`Bar(-1f,…)` 全空；`Bar(2f,…)` 全滿；`Bar(float.NaN,…)` 全空。
  - `Pulse(0f, 1f, false) == Calm`；`Pulse(0.4f, 1f, false) == Raised`；`Pulse(0f, 0.2f, false) == Racing`；`Pulse(0f, 1f, true) == Racing`。
  - `Describe(0)` 為空；`Describe(1)` 為 `[LegLeft×1]`；`Describe(7)` 的第一行是 `LegLeft` 且 `Count == 2`，總次數和為 7。

- [ ] **Step 2: 跑 EditMode `-testFilter TerminalReadoutTests`，確認失敗（類型未定義）**

- [ ] **Step 3: 實作上述類型於 `TerminalReadout.cs`**

純 C#，不引用 `UnityEngine`。

- [ ] **Step 4: 跑測試確認通過，commit**

```bash
git add Assets/Scripts/Core/Screen/TerminalReadout.cs Assets/Tests/EditMode/TerminalReadoutTests.cs
git commit -m "feat: 終端機讀數純邏輯（字元條、心率等級、傷勢部位對照）"
```

---

### Task 4: 按住 Tab 的狀態讀數（輸入、開合、按鍵聲）

**Files:**
- Modify: `Assets/Scripts/Core/Input/IPlayerInput.cs`、`Assets/Scripts/Runtime/KeyboardMouseInput.cs`、`Assets/Scripts/Runtime/PlayerController.cs`、`Assets/Scripts/Runtime/GrayboxAudio.cs`、`Assets/Scripts/Runtime/PlayerRig.cs`
- Create: `Assets/Scripts/Runtime/StatusDisplay.cs`
- Test: `Assets/Tests/PlayMode/StatusDisplayPlayTests.cs`

**Interfaces:**
- Consumes: Task 3 無；僅用現有輸入管線。
- Produces:
  - `PlayerInputFrame.ViewStatus`（`bool`，按住）。
  - `KeyboardMouseInput`：`ViewStatus = Input.GetKey(KeyCode.Tab)`（玩家 2 的 `PadSlotInput` 本分支不設，恆為 false）。
  - `StatusDisplay : MonoBehaviour`（掛在 `PlayerRig` 上，`PlayerRig.Status` 欄位）：`float Open { get; }`（0–1）、`bool Wanted { get; }`；`Tick(bool held, float dt)` 為 `public`，供測試呼叫。
  - `GrayboxAudio.PlayDispOn()`、`PlayDispOff()`：程序化短促機械聲（沿用現有程序化音效寫法，不加音檔）。
  - `PlayerController.StatusHeld`（`bool`，上一個輸入幀的 `ViewStatus`）。

- [ ] **Step 1: 寫失敗測試 `StatusDisplayPlayTests`**

  - `OpensOverAboutATenthOfASecondAndCloses`：`Tick(true, 0.05f)` 後 `0 < Open < 1`；再 `Tick(true, 0.1f)` 後 `Open == 1`；`Tick(false, 0.2f)` 後 `Open == 0`。
  - `ReduceMotionOrSimplifiedSnapsOpen`：`PlayerCameraBob.ReduceMotion = true` 時 `Tick(true, 0.01f)` 後 `Open == 1`（還原旗標）。
  - `NeverOpensWhenNotActive`：rig 出局（`SetOut()`）後 `Tick(true, 1f)` 的 `Open == 0`。
  - `NeverOpensWhilePausedOrNotPlaying`：`GrayboxGame.IsPaused` 為 true 或 `Flow.Phase != Playing` 時 `Open == 0`。
  - `NeverOpensWhileGrabbed`：`rig.Grab.IsBusy` 為 true 時 `Open == 0`。

- [ ] **Step 2: 確認失敗**

- [ ] **Step 3: 實作**

`StatusDisplay.Tick` 在上述條件任一不成立時把 `Open` 歸零並不出聲；從關到開播 `PlayDispOn`，從開到關播 `PlayDispOff`；開合速度 `1 / 0.1` 每秒，`ReduceMotion` 或 `CrtScreen.SimplifiedFx` 時直接到位。`Update` 讀 `rig.Controller.StatusHeld`，並且只在 `GrayboxGame.IsSimulationRunning` 時算「按住」。

- [ ] **Step 4: 跑測試確認通過；再跑 `-testFilter Input` 與 `-testFilter Spectate`（若有）確認出局後 Tab 切地圖行為不變**

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts Assets/Tests/PlayMode/StatusDisplayPlayTests.cs
git commit -m "feat: 按住 Tab 的狀態讀數輸入、開合與按鍵聲"
```

---

### Task 5: 遊戲中 HUD：四角 OSD 與 DISP 面板

**Files:**
- Modify: `Assets/Scripts/Runtime/GrayboxHUD.cs`（`DrawPlayer`、`DrawDeviceChrome`、`PanelRect`、橫幅與提示）、`Assets/Tests/PlayMode/SplitScreenTests.cs`
- Test: `Assets/Tests/PlayMode/TerminalHudLayoutPlayTests.cs`

**Interfaces:**
- Consumes: Task 2（`MakeStyle`、`DrawBar`、色票）、Task 3（`TerminalText`、`InjuryMap`）、Task 4（`rig.Status.Open`）。
- Produces: `GrayboxHUD.CornerRects(Rect half)` → `struct HudCorners { Rect TopLeft, TopRight, BottomLeft, BottomRight, Center, DispPanel; }`（`public static`，純版面計算，測試用）。`DispPanel` 寬度 ≤ `half.width * 0.5f`，貼 `half` 左側。

- [ ] **Step 1: 寫失敗測試 `TerminalHudLayoutPlayTests`**

  - `CornersNeverOverlapAtSmallestHalf`：對 `half = (0,0,640,720)`、`(0,0,1920,1080)`、`(0,0,400,600)`，`TopLeft/TopRight/BottomLeft/BottomRight` 兩兩不相交，且都在 `half` 內。
  - `DispPanelIsAtMostHalfTheWidthAndOnTheLeft`：`DispPanel.width <= half.width*0.5f + 0.01f`、`DispPanel.x == half.x + ChromeInset`（或更小的固定內縮）。
  - `CenterStaysClearOfTheDispPanelOnlyWhenClosed`：僅說明性，不測。
  - `NoStaticStringHasGlyphsTheFontLacks`（Task 2 的測試擴充涵蓋新字串）。

- [ ] **Step 2: 確認失敗**

- [ ] **Step 3: 實作四角**

  - 左上：`● REC` 與時間碼（`CrtHudRules.Timecode(Game.Stats.Seconds)`）。右上：`FLOOR 0N · CH-0N` 與訊號格。左下：`HP`、`STA` 字元條（`TacticalUI.DrawBar`）與血量旁的 `INJ ▲`（有傷勢時，用 `InjuryRecords.Read(...).Count > 0` 判斷）。右下：手上道具代號與按鍵 `[F]`（琥珀色）。型號 `VT-1965` 放右上角第二行。
  - 中央只在危險時出字：房間倒數（`pressure.SafeSeconds - pressure.CurrentRoomTime < 6` 且在計時中時紅色）與掙扎／被抓提示；其餘中央留空。
  - 移除 `DrawPlayer` 裡原本的 `DrawGlassPanel` 大面板、perk 區與道具行；樓層橫幅併入右上。其他提示（門、格柵、轉門、黑洞、toast）沿用，已被 Task 2 換風格。
  - 第一階段的底部資訊列（`DrawDeviceChrome` 的底部）移除，REC／時間碼／頻道／訊號改到四角；POST 自檢文字與 `NO SIGNAL` 保留。
  - `PanelRect(Rect half)` 保留回傳目前版面的左上區塊（`SplitScreenTests` 繼續使用），或同步更新該測試為 `CornerRects`。

- [ ] **Step 4: 實作 DISP 面板**

`rig.Status.Open > 0` 時在 `DispPanel` 畫：半透明深色底、一條中心展開線（高度 = `Open`）、四區標題 `BIOMETRIC`、`POWER`、`MODULES`、`BELT`。內容：
  - BIOMETRIC：`HR` = `TerminalText.PulseLabel(TerminalText.Pulse(pressure 比、stamina 比、health.IsCritical))`；傷勢用 `InjuryMap.Describe(InjuryRecords.Read(stamina.Modifiers).Count)`，每行 `左腿 受損 ×N`，下方一行固定說明「速度與體力回復下降」（不寫具體百分比，避免與規則不一致）；沒有傷勢寫 `無`。
  - POWER：只放有真實資料的 `LIGHT`（`TacticalFlashlight` 電量；沒帶手電筒時整行省略）；不放 `BATT`。
  - MODULES：`Game.Run.ActiveCards` 最近拿的最多 6 張（卡名＋`GetShortPerkSummary`），超過 6 張在末尾加 `+N`。
  - BELT：`rig.Inventory` 1–4 格，選中格標示，未解鎖格寫 `--`。
  - 面板高度不超過 `half.height - 2 * ChromeInset`，內容過多時各區等比縮小行距而非溢出。

- [ ] **Step 5: 跑 `TerminalHudLayoutPlayTests`、`SplitScreen`、`CrtSignalSourcePlayTests` 確認通過**

- [ ] **Step 6: Commit**

```bash
git add Assets/Scripts/Runtime/GrayboxHUD.cs Assets/Tests
git commit -m "feat: 遊戲中 HUD 改為四角 OSD，按住 Tab 浮出狀態讀數"
```

---

### Task 6: 暫停待機畫面

**Files:**
- Modify: `Assets/Scripts/Runtime/GrayboxHUD.cs`（`DrawPauseOverlay`）、`Assets/Scripts/Runtime/GrayboxGame.cs`（暫停鍵位，如需要）
- Test: `Assets/Tests/PlayMode/TerminalPausePlayTests.cs`

**Interfaces:**
- Consumes: Task 2 的 `MakeStyle`、色票。
- Produces: `GrayboxHUD.PauseLabels`（`internal static readonly string[]`，暫停畫面全部靜態字串，供字型測試）。

- [ ] **Step 1: 寫失敗測試 `PauseScreenOffersTheFiveEntriesAndNoGameFrame`**

斷言 `PauseLabels` 含「繼續」「減少畫面晃動」「螢幕特效」「重來本層」「離開」，且所有字元都在字型內（沿用 Task 2 的檢查函式）。

- [ ] **Step 2: 確認失敗，實作**

`DrawPauseOverlay`：背景改為不透明深綠（不再半透明蓋住遊戲），中央放很淡的 `PAUSED` 浮水印（alpha ≤ 0.12），左上 `● PAUSE`＋時間碼、右上 `STANDBY`，右下兩行：`OPERATOR: P1`、`FLOOR NN / <難度名稱>`；選單五項用反白條表示目前選取，鍵位維持現有（`Esc` 繼續、`V`、`B`、`R`、`Q`），並把按鍵標在項目後面。原本的「戰術檔案」兩欄操作說明保留，換成同字型的純文字排版。

- [ ] **Step 3: 跑測試與 `-testFilter Pause` 相關既有測試通過；Commit**

```bash
git add Assets/Scripts/Runtime Assets/Tests/PlayMode/TerminalPausePlayTests.cs
git commit -m "feat: 暫停改為終端機待機畫面"
```

---

### Task 7: 單人死亡改進入結算，與失敗結算畫面

**Files:**
- Modify: `Assets/Scripts/Runtime/GrayboxGame.cs`（`OnPlayerDown`、`EndRound`、`ScheduleReset`）、`Assets/Scripts/Runtime/MatchController.cs`（`DrawGameOver`、`Update` 的 Over 輸入）
- Modify（如有單人死亡後自動重置的斷言）：`Assets/Tests/PlayMode/*`
- Test: `Assets/Tests/PlayMode/SinglePlayerDefeatPlayTests.cs`

**Interfaces:**
- Consumes: Task 2。
- Produces: `GrayboxGame.OverShownAt`（`float`，`Time.unscaledTime`，進入 Over 的時間）；`GrayboxGame.OverInputDelay`（`const float = 0.6f`）；`MatchController` 只有在 `Time.unscaledTime - Game.OverShownAt >= GrayboxGame.OverInputDelay` 之後才接受重新連線的確認。

- [ ] **Step 1: 先找出受影響的既有測試**

`grep -rn "OnPlayerDown\|RoundOver" Assets/Tests/PlayMode` 並在單人死亡後預期「自動重置」的測試（`HealthPlayTests`、`MatchFlowRuntimeTests`、`FloorMetricsPlayTests` 等）逐一確認，改成預期 `Flow.Phase == MatchPhase.Over`，再呼叫 `ResetRound()` 驗證能重來。

- [ ] **Step 2: 寫失敗測試 `SinglePlayerDefeatPlayTests`**

  - `DefeatStopsOnTheResultScreen`：單人 `OnPlayerDown(rig, "x")` 後等 `DownHoldSeconds` 之外 0.5 秒，`Flow.Phase == Over`，`game.RoundOver`，且沒有自動重置（`Run.CurrentFloor` 不變、`rig.IsActive == false`）。
  - `ConfirmIsIgnoredRightAfterDeath`：進入 Over 後 0.1 秒內模擬確認，仍在 Over；超過 `OverInputDelay` 後確認，`ResetRound` 被呼叫（`rig.IsActive == true`）。
  - `EscGoesBackToTheMenu`：Over 時 `BackToMenu()` 仍可用（既有行為）。

- [ ] **Step 3: 實作**

單人死亡路徑（有 `Run` 與沒有 `Run` 兩個分支）都改為：`ScheduleReset` 換成延遲 `DownHoldSeconds`（沿用第一階段的延遲）後呼叫 `Flow.End()` 並記錄 `OverShownAt`；不再自動 `ResetRound`。雙人路徑不動。

- [ ] **Step 4: 失敗結算畫面**

`MatchController.DrawGameOver` 單人版：標題「操作員失聯」（紅），副標 `CAUGHT BY <死因>` 與樓層；數據表：用時（`Game.Stats.Seconds`）、探索房間（`Stats.RoomsEntered`／總房間數）、被抓住（`Stats.Grabs`，括號內掙脫 `Stats.Escapes`）、評級欄顯示 `--`（失敗不給評級）；底部選項 `▶ 重新連線 [Enter]`、`回首頁 [Esc]`、`離開 [Q]`。雙人 Over 畫面維持原結構但用新風格與字型。

- [ ] **Step 5: 跑 `-testFilter SinglePlayerDefeatPlayTests` 與整套 PlayMode，通過後 Commit**

```bash
git add Assets
git commit -m "feat: 單人死亡改停在結算畫面，加入失敗結算與確認延遲"
```

---

### Task 8: 整理室（單人）一個畫面總結

**Files:**
- Modify: `Assets/Scripts/Runtime/GrayboxHUD.cs`（`DrawIntermissionScreen` 與其子函式）
- Test: `Assets/Tests/PlayMode/TerminalIntermissionPlayTests.cs`

**Interfaces:**
- Consumes: Task 2、Task 3（`InjuryMap`、`TerminalText`）。
- Produces: `GrayboxHUD.IntermissionLayout(Rect screen)` → `struct IntermissionRects { Rect Injury, Recovery, Belt, Debrief, Modules; }`（`public static`，純版面）。

- [ ] **Step 1: 寫失敗測試**

  - `PanesFitAndNeverOverlapAt1280x720And1920x1080`：`Injury/Recovery/Belt` 三塊並排、互不相交，`Debrief` 與 `Modules` 在下方一列，全部在螢幕內。
  - `TwoPlayerStillUsesTheOldLayout`：雙人進整理室時不呼叫新版面（以 `GrayboxHUD.UsesTerminalIntermission(int playerCount)` 回傳 `playerCount == 1` 驗證）。

- [ ] **Step 2: 確認失敗，實作單人版面**

  - 左 Injury：人形示意圖（用 `GUI.DrawTexture` 畫簡單方框組成頭、軀幹、雙臂、雙腿，受傷部位塗琥珀色，部位由 `InjuryMap.Describe` 決定）；下方列 `左腿 受損 ×N` 與「速度與體力回復下降」；`[H]` 包紮沿用現有 `TreatInjuries` 規則（`IntermissionTreatment`）。
  - 中 Recovery：`HP`、`STA` 字元條與數字；已有注射器時顯示 `INJECTOR ×N [F] 注射`，沿用現有注射器規則；體力如實顯示當下值（若規則不是回滿，不寫「已回滿」）。
  - 右 Belt：背包 1–4 格，沿用現有選格與 `SwapSlots` 操作（點兩格互換、`[←][→]`、`[↑][↓]`）。
  - 底部：`DEBRIEF` 一行（用時、追逐、地刺、評級 S/A/B，沿用現有 `DebriefGrade`）；`MODULE` 區列出這次抽到的 3 張卡名，**選到的那張才展開說明**（`CardDefinition.Description`），確認鍵沿用現有（Enter）。
  - 已拿過的卡顯示在 Modules 一行（最近 6 張＋`+N`）。

- [ ] **Step 3: 跑 `-testFilter Intermission`（含既有 `IntermissionFlowTests`）通過**

- [ ] **Step 4: Commit**

```bash
git add Assets
git commit -m "feat: 單人整理室改為終端機單一畫面"
```

---

### Task 9: 首頁與地圖預覽文字

**Files:**
- Modify: `Assets/Scripts/Runtime/MatchController.cs`（`DrawModeSelect`、`DrawPreview`）
- Test: `Assets/Tests/PlayMode/TerminalMenuPlayTests.cs`

**Interfaces:**
- Consumes: Task 2。

- [ ] **Step 1: 寫失敗測試 `MenuLabelsUseOnlyGlyphsTheFontHas`**

沿用 Task 2 的字元掃描，涵蓋 `MatchController.AllStaticLabels`（首頁＋地圖預覽）。

- [ ] **Step 2: 確認失敗，實作**

首頁：標題 `HIDE - N - SEEK`、「// 終端待機 · 等待操作員 //」、選項 `▶ 1 單人潛入`／`2 雙人協力`／難度列（`切換 [D]`）／離開，用反白條表示目前選取（方向鍵與 Enter 也可操作，滑鼠點擊保留）；沿用第一階段的 `● REC --:--:--:--`、`STANDBY`、`VT-1965`。地圖預覽：版面不動，只換字型與外框。

- [ ] **Step 3: 跑 `-testFilter MatchFlowRuntimeTests` 與 `CrtSignalSourcePlayTests` 通過；Commit**

```bash
git add Assets
git commit -m "feat: 首頁與地圖預覽文字改為終端機風格"
```

---

### Task 10: 驗收、文件與打包

**Files:**
- Modify: `CLAUDE.md`、`AGENTS.md`、`.opencode/skills/unity-graybox/SKILL.md`、`docs/design/backlog.md`

- [ ] **Step 1: 跑完整 EditMode 與 PlayMode，記錄結果**

兩者都要全綠（已知會因隨機種子而 Inconclusive 的 `AStruggleIsNotHeardFromFarAway` 不算失敗）。

- [ ] **Step 2: 同步文件**

`CLAUDE.md` 與 `AGENTS.md` 的架構段落加一段「終端機介面」：`TacticalUI` 的字型／色票／字元條、`StatusDisplay`（Tab 按住）、單人死亡進 Over 與 `OverInputDelay`；單人「死亡後自動重置」的舊描述改掉。`unity-graybox/SKILL.md` 同步這幾個合約。`backlog.md` 的 B-024 加一行「終端機介面改造：單人完成，雙人留待另一分支」。

- [ ] **Step 3: 重新打包 Mac app 並用 `CaptureScreenFx` 請使用者試玩**

```bash
Unity -batchmode -nographics -projectPath "$(pwd)" -buildTarget StandaloneOSX -executeMethod HideNSeek.EditorTools.GrayboxMacBuilder.Build -logFile /tmp/hide-n-seek-mac-build.log
```

- [ ] **Step 4: Commit**

```bash
git add CLAUDE.md AGENTS.md .opencode docs
git commit -m "docs: 終端機介面改造合約與 backlog 同步"
```
