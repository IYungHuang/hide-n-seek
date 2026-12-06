# Handoff：桌面端（Mac）Unity 驗證與後續接手

- 日期：2026-12-06
- 分支：`main`（目前 HEAD：`f57425b`，已推送至 `origin/main`）
- 來源：雲端 Linux Devbox（`.NET 8` / C# 9.0 離線環境，無 Unity／Blender／Git LFS 實體檔）
- 狀態：**三個功能分支的程式碼與 Core 測試皆已完成並無衝突合併進 `main`，等待回到 Mac 端以 Unity `6000.3.10f1` 執行完整編譯、EditMode／PlayMode 測試、真實 `Cubic11.ttf` 字型掃描與實機打包試玩。**
- 保留的遠端參考分支（均已合併進 `main`，驗證通過前暫不刪除）：
  - `origin/moving-rooms-3`（`bc1dae7`）
  - `origin/floor-curve-12`（`79f980d`）
  - `origin/story-boxes-2-4`（`589f8e8`）

---

## 1. 先讀這幾份

1. `CLAUDE.md`（第 66、74 行已同步更新移動房間計畫 3 與完整故事系統摘要；Commands 區有 Mac Unity 指令）
2. `docs/design/backlog.md`（見 `B-029`、`B-032`、`B-039`）
3. `docs/design/story-bible.md`、`docs/design/2026-11-25-fragment-samples.md`（故事第 2–4 盒、結局、時間碼與寫作規範依據）
4. `docs/design/2026-12-06-narrative-video-plan.md`（若接下來要做短片續拍／Unity `VideoPlayer` 整合）

---

## 2. 本次已合併進 `main` 的三項實作摘要

### 2.1 `4f32ce8`（`moving-rooms-3`）— B-029 移動房間計畫 3：魔王認知地圖與未知探索
- **Core**：
  - 新增 `Assets/Scripts/Core/Ai/OniCognitiveMap.cs`（實作 `IMapLayout` 包裝 `OniWayLayout`）：重組前與 `ResetFull()` 後維持完整已知路網；`OnReconfigured(currentRoom)` 轉為不確定狀態，只知道所在房間與當下鄰近出口；未探索房間不回傳鄰居以防 BFS／埋伏偷看；`ObserveRoom(room)` 隨行走更新即時邊並清除舊反向邊；`CollectFrontiers`／`IsFrontier` 導引向外探索。
  - 更新 `BeliefMap.cs`（`Invalidate(movedRooms)` 只重設移動房機率為均勻分布並維持總和為 1）、`RouteHabits.cs`（移除進出移動房的轉移並重建 `totals`）、`BeliefTuning.cs`（`ExploreSharpness = 4f`）、`OniTypes.cs`（`OniIntent.Exploring`）、`OniIntel.cs`（`OnReconfigured`、單次 BFS `ComputeDistances`、`PickFrontier`、可達性過濾）、`OniBrain.cs`（`OnReconfigured`、即時 `ObserveRoom`、`SeeAlly` 清除 `exploreGoal`、持久 `exploreGoal`/`fallbackGoal` 消抖、`ChooseExplorationGoal`、`CanTraverseEdge`）。
- **Runtime 與測試**：
  - `OniController.cs`（`CognitiveMap`、`IsExploring`、`OnFloorReconfigured(movedRooms)`；`ResetOni()` 在 `Reconfig.Done > 0` 時保留不確定狀態，防止重生的鬼偷看新圖；`ForgetRoute()` 保留給 `CrackedWall.Break()`）。
  - `ReconfigDirector.cs`（於清除 `moves` 前收集 `movedRooms`，並在 `RebuildAfterMove()` 後通知每隻鬼 `OnFloorReconfigured(movedRooms)`）。
  - 新增 `Assets/Tests/EditMode/OniCognitiveMapTests.cs`（14 項測試）；更新 `Assets/Tests/PlayMode/ReconfigNavPlayTests.cs`（新增 `AfterAMoveEachOniStartsWithOnlyItsOwnRoomExploredAndExploresOutward`）。

### 2.2 `5a70e15`（`floor-curve-12`）— B-032 12 層成長曲線與 Core 壓力測試
- **Core**：
  - 更新 `Assets/Scripts/Core/Progression/FloorState.cs`：新增 `MaxFloor = 12`、`MaxOniSpeedMultiplier = 1.25f`、`IsFinalFloor`；第 0–5 層數值完全維持原樣；第 6–12 層依規格縮放至第 12 層+ `7×7`（40 房）／7 鬼／1.25x 速度（第 10 層封頂）／6 道具。
- **測試**：
  - 新增 `Assets/Tests/EditMode/FloorCurveTests.cs`（4 項測試）：曲線目標驗證、第 1–12 層每層 20 種子生成與全連通檢查（F6–12 全種子精準命中目標房數）、F6–12 兩次重組後玩家與鬼連通檢查、第 12 層 40 房＋7 鬼＋全場煙霧 300 tick 無頭壓測。

### 2.3 `f57425b`（`story-boxes-2-4`）— B-039 敘事第 2–4 盒、結局、12 卷時間碼、沉降與碎片池
- **Core**：
  - `Assets/Scripts/Core/Story/StoryProgress.cs`：升級至 v2 `JsonUtility` 結構，新增第 2–4 盒日期與同步欄位、破關與重寄日期、測點編號遞增（`17` → `18`…）、跨局累計沉降（`TotalFalls`、`FallenSensors`、`FirstFallSensor`、`FinalOniFaceCount = 8 + TotalFalls + 1`）、深度門檻、`SpecialEvents`、`RecentPoolIds` 冷卻與 `LeapMissStreak` 保底；`Normalize()` 保留 v1 JSON 向下相容遷移。
  - `Assets/Scripts/Core/Story/ReelClock.cs`：補齊第 4–12 卷起始時間碼（`16:10` 至 `23:42`，維持 11 字元寬度，超出 1–12 退回 `CrtHudRules.Timecode`），新增 `BoxOfFloor`、`InnerReelDate`、`OuterDubDate`、`FormalTime`、`ModernTime` 與第 9 卷峰值計算 `PeakSeconds`。
  - `Assets/Scripts/Core/Story/StoryCatalog.cs`：保留第 1 盒原文與清單前段順序（`box1`、`fixed1` 維持在前兩項），擴充至 8 個分組、57 份文件、55 個條目與 17 項碎片池詮釋資料（第 2–4 盒外盒／紙袋、結局與 `ending.comment`、破關後潦草筆跡重寄 `box1.after`、沉降報告 `fall.*`、拖行／破牆／雙人特殊事件、依死因／深度／越級碎片與重複筆記），含 `FormatFallenSensors` 與全部 `Fill()` 權杖。
  - `Assets/Scripts/Core/Story/StoryRules.cs`：新增 `OnFloorEntered`（第 4／7／10 層發第 2–4 盒）、`OnPlayerFell`（沉降計數與補設報告）、5 參數 `OnFloorEnded(StoryFloorContext, IRandom)`（第 6／9／12 層拆紙袋、第 6 層是否遇標準型兩種照片、第 9 層晚於回收 3 分鐘紙帶峰值、第 12 層結局與疊加構成名單、單次事件、`DrawFromPool` 軟偏好＋保底＋冷卻＋重複筆記）、`ClassifyDeathCause`；保留原有 4 參數 `OnFloorEnded` 與 Box 1 行為不變。
  - `Assets/Scripts/Core/Progression/FloorStats.cs`：新增 `FirstBreachAt` 與 `NoteBreach()`（不改 `FloorMetricsCsv` v4 欄位）。
- **Runtime 與測試**：
  - `CrackedWall.cs`（`Break()` 記錄 `NoteBreach()`）、`StoryBox.cs`（`OnFloorEntered`、`OnPlayerFell`、完整 `OnFloorEnded` 傳參與 `SeededRandom`、`Opened()` 檢查 `Has()`）、`GrayboxGame.cs`（僅在 `Players.Count <= 1` 單人流程接上進層／墜落重開／標準型偵測通關／死因傳入）、`StoryArchive.cs`（`DrawList` 使用 `GUI.BeginGroup` 支援滾輪捲動、選取自動跟隨與可視範圍點擊判定，不動 `Layout()` 幾何）。
  - 新增 `Assets/Tests/EditMode/StoryBoxes2To4Tests.cs`（9 項測試）；更新 `ReelClockTests.cs`、`StoryCatalogTests.cs`、`FloorStatsStoryTests.cs`；更新 PlayMode 測試 `StoryFlowPlayTests.cs`、`StoryGlyphPlayTests.cs`、`StoryStorePlayTests.cs`。

---

## 3. 雲端已驗證項目 vs 桌面（Mac）未驗證項目

### 雲端 Devbox 已通過（`.NET 8` / `<LangVersion>9.0</LangVersion>`）
- 合併後整套 `HideNSeek.Core`（125 檔）與純 Core EditMode 測試（92 檔）：**0 Warning(s), 0 Error(s)**。
- 17 個相關測試套件 **100% 通過（0 failures）**：
  - `OniCognitiveMapTests` (14)、`OniBrainTests` (33)、`OniIntelTests` (22)、`BeliefMapTests` (10)、`OniSimulationTests` (5)
  - `FloorCurveTests` (4)、`ProgressionTests` (9)、`RunStateRerollTests` (3)、`ReconfigPlannerTests` (9)、`DoorFatesTests` (20)
  - `StoryRulesTests` (9)、`StoryBoxes2To4Tests` (9)、`StoryCatalogTests` (7)、`StoryFlashTests` (3)、`ReelClockTests` (10)、`FloorStatsStoryTests` (2)、`CalibrationTutorialTests` (5)
- 純 Core 全掃：`672 passed, 1 failed, 2 skippedExplicit`（唯一失敗為既有的 Linux x86_64 `.NET 8` `RubbleCutTests.TheCellsTileTheFace` 浮點數容差邊界問題，須在 Mac / Unity 確認其為綠色）。
- 靜態稽核：全專案 811 個 `.meta` GUID 唯一無缺漏；`StoryCatalog`／`StoryRules`／Runtime 字串皆通過 Big5 Level 1 與白名單符號檢查（無 `█`、`…`、`；` 等問題字元）；無殘留衝突標記。

### 尚未驗證（Mac 桌面階段必跑）
1. **Runtime 編譯**：雲端無 UnityEngine，本次改動的 6 支 Runtime（`OniController.cs`、`ReconfigDirector.cs`、`CrackedWall.cs`、`GrayboxGame.cs`、`StoryBox.cs`、`StoryArchive.cs`）與 4 支 PlayMode 測試未經過真實 Unity C# 編譯。
2. **依賴 UnityEngine／EditorTools 的 EditMode 測試**（含 `RubbleCutTests` 與既有 EditorTools 測試）。
3. **PlayMode 測試與真實 `Cubic11.ttf` 字型 cmap 掃描**（雲端上 `Cubic11.ttf` 為 Git LFS 指標檔）：
   - `ReconfigNavPlayTests`
   - `StoryFlowPlayTests`、`StoryLayoutPlayTests`、`StoryGlyphPlayTests`、`StoryStorePlayTests`
   - `TerminalThemePlayTests`
4. **第 12 層（40 房＋7 鬼＋SmokeField＋實體物理與渲染）Mac 實機幀率壓測**與 **B-029 探索／B-039 檔案庫清單捲動／第 2–4 盒流程** 實機手感確認。
5. **重建場景（如有需要）與重打包 Mac app**（`Builds/macOS/Hide-n-Seek.app`）。

---

## 4. 桌面端建議執行步驟與指令

```bash
# 0. 拉取最新 main 與 Git LFS 實體資產（確保 Cubic11.ttf、FBX 就位）
git checkout main
git pull --ff-only origin main
git lfs pull

# 1. 先跑 EditMode 全套（同時驗證 Unity 編譯與 RubbleCutTests）
/Applications/Unity/Hub/Editor/6000.3.10f1/Unity.app/Contents/MacOS/Unity \
  -batchmode -nographics -projectPath "$(pwd)" \
  -runTests -testPlatform EditMode \
  -testResults Logs/editmode-results.xml -logFile /tmp/hide-n-seek-editmode.log

# 2. 跑本次更動相關的 PlayMode 目標套件（含字型掃描）
/Applications/Unity/Hub/Editor/6000.3.10f1/Unity.app/Contents/MacOS/Unity \
  -batchmode -nographics -projectPath "$(pwd)" \
  -runTests -testPlatform PlayMode \
  -testFilter "ReconfigNavPlayTests;StoryFlowPlayTests;StoryLayoutPlayTests;StoryGlyphPlayTests;StoryStorePlayTests;TerminalThemePlayTests" \
  -testResults Logs/playmode-targeted-results.xml -logFile /tmp/hide-n-seek-playmode.log

# 3. 目標套件全過後，因改動了 GrayboxGame / OniController / StoryBox 共用路徑，跑一次 PlayMode 全套
/Applications/Unity/Hub/Editor/6000.3.10f1/Unity.app/Contents/MacOS/Unity \
  -batchmode -nographics -projectPath "$(pwd)" \
  -runTests -testPlatform PlayMode \
  -testResults Logs/playmode-full-results.xml -logFile /tmp/hide-n-seek-playmode-full.log

# 4. 打包最新 macOS app 供試玩
/Applications/Unity/Hub/Editor/6000.3.10f1/Unity.app/Contents/MacOS/Unity \
  -batchmode -nographics -projectPath "$(pwd)" -buildTarget StandaloneOSX \
  -executeMethod HideNSeek.EditorTools.GrayboxMacBuilder.Build \
  -logFile /tmp/hide-n-seek-mac-build.log
```

---

## 5. 注意事項與已知細節

- **`StoryFlowPlayTests` 測項更名**：原 `FallingAndRestartingHandNothingOver` 因本次接入 `B-039` 沉降追蹤與 `fall.first` 發放，已更名為 `FallingRecordsSubsidenceAndRestartingHandsNothingOver`（仍驗證 `FixedIssued` 不變與 `R` 重開不發碎片）。
- **檔案庫清單捲動（`StoryArchive.DrawList`）**：本次用 `GUI.BeginGroup(area)`＋滑鼠滾輪＋選取自動跟隨實作；Mac 上實測時請特別確認：
  1. 條目超過左側面板高度時，上下鍵／滾輪／滑鼠點擊是否對準；
  2. 視窗不同解析度（1280×720、1920×1080）下沒有裁切錯位。
- **敘事文本性質**：`StoryCatalog.cs` 第 2–4 盒、結局、沉降與碎片池文本係依 `story-bible.md` §14 與字型規範撰寫的首版完整可玩稿；文字語氣與細節可在試玩後再調。
- **既有偶發議題（B-038）**：跑 `ReconfigNavPlayTests` 時，`OnisNeverStandInARoomTheyCannotLeave` 過去存在與移動房間＋碎塊相關的低機率偶發失敗（見 `docs/design/backlog.md` B-038）。若新測項 `AfterAMoveEachOniStartsWithOnlyItsOwnRoomExploredAndExploresOutward` 全過而僅該舊測項因特定種子偶發失敗，請對照 B-038 區分。
- **`Graybox.unity` 雜訊**：若執行 `GrayboxSceneBuilder.Build`，產生的 `Assets/Scenes/Graybox.unity` 無意義行差不要 commit，直接 `git checkout -- Assets/Scenes/Graybox.unity`。
- **舊分支清理**：三個遠端分支 `moving-rooms-3`、`floor-curve-12`、`story-boxes-2-4` 待桌面驗證全部過關並經使用者確認後，再決定是否刪除。
- **驗證完成後的後續候選項目（視使用者決定）**：
  - N-TAP-E 敘事短片續拍（`V-01`～`V-04`、`F-03`、`F-05`、`F-06`）與 Unity `VideoPlayer`／`StreamingAssets/Videos/` 整合（見 `docs/design/2026-12-06-narrative-video-plan.md`）；
  - B-034 Blender 握物姿勢重做；
  - B-029 移動房間計畫 4（第 6 層起配置道具與房間重組聯動）。

---

## 6. 給桌面端代理人的起手提示（可直接貼）

```text
我們剛把雲端開發的三個分支（moving-rooms-3、floor-curve-12、story-boxes-2-4）合併並推送到 origin/main（f57425b）。
請先讀 docs/handoffs/2026-12-06-desktop-verification-handoff.md 與 CLAUDE.md，拉取最新 main 與 Git LFS 檔案後，依 handoff 第 4 節順序執行 Unity EditMode 全套、目標 PlayMode 測試（含 StoryGlyphPlayTests 與 TerminalThemePlayTests）、全套 PlayMode 檢查及 macOS app 重打包，並在遇到任何編譯錯誤、字型缺字或測試失敗時回報與修復。全程用繁體中文回報。
```
