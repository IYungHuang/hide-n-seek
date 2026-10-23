# 魔王信念地圖與埋伏 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 讓魔王以「各房間有玩家的機率」找人（只靠證據更新），並在連續 24 秒找不到人時由一隻魔王去埋伏約 6 秒、發出沉重呼吸聲，整體約 80% 搜索、20% 埋伏。

**Architecture:** 新增純 C# 的 `BeliefMap`、`RouteHabits`、`OniIntel`（多隻魔王共用，放在 `HideNSeek.Core`），`OniBrain` 改用它選巡邏與搜索目標並新增 `Ambush` 狀態。Runtime 新增 `OniDirector`（每幀推進共用資料、回合重置時清空）、埋伏站位與呼吸聲。以無頭模擬衡量尋獲時間與埋伏占比。

**Tech Stack:** Unity 6000.3.10f1、C#、NUnit（EditMode 與 PlayMode）。

**Spec:** `docs/superpowers/specs/2026-10-23-belief-map-and-ambush-design.md`（含「審查後補充的決定」一節，兩節都是需求）。

## Global Constraints

- 規則放 `Assets/Scripts/Core`（`noEngineReferences`，不引用 `UnityEngine`），亂數走 `IRandom`，使用固定時間步長。
- 信念只能由證據更新（看到、聽到、聽到門被推開、搜過）；沒有任何介面可以在沒有證據時讓信念收斂到玩家真實位置。
- 所有數字是 `BeliefTuning` 的可調預設值：擴散每秒 30%、路線習慣權重 `1 + 2 × 比例`、只聽到＝拉走 60%（一半在該房間、一半平分相鄰房間）、門噪音＝拉走 40%、搜過需待 **至少 1 秒**、移動中每秒降 40%／原地掃視或埋伏每秒降 80%、距離成本 0.15、分數平方加權抽選、24 秒觸發埋伏、埋伏站定 6 秒。只有「24 秒」與「約 80/20」是使用者定的。
- 埋伏一次只有一隻魔王；共用計時為「距離上次任何魔王感知到玩家」；埋伏結束或被打斷後計時重算並換另一隻輪流。
- 埋伏狀態（含走過去）占比驗收 15% 到 30%；魔王除了 `Scan`、`Hold`（埋伏站定）之外不得原地不動。
- 信念與路線習慣是單局資料：回合重置與換層都清空（D-016）。
- 呼吸聲只在埋伏狀態播放，3D，約 10 公尺內聽得到，程序合成，不引入音檔。
- 每次改完要重新打包 Mac app 並告知使用者；沒實機驗證的要明說。

## Review Focus

1. 全知洩漏：玩家站著、沒有任何證據時，該房間的信念不得高於其他房間。
2. 埋伏卡住：魔王走不到埋伏點、玩家一直不出現、或兩隻魔王同時認領同一埋伏房間。
3. 埋伏被打斷：埋伏中看到、聽到或近身感知到玩家要立刻轉為追逐，並釋放認領。
4. 證據風暴：玩家一直在發出噪音（衝刺、刺升起的超時噪音）時，信念與計時不能因每幀重複回報而抖動或溢位（總和維持 1）。
5. 玩家在門口或房間之間：以最近房間中心為準，路線轉移計數不得把非相鄰的跳躍當成路線。
6. 回合重置與 `ResetRun`：信念回到均勻、習慣清空、認領與埋伏狀態清空、魔王回到出生房。
7. 只有一個房間、房間沒有鄰居、`PickRoom` 沒有候選：不得丟例外也不得原地閒置。

---

## File Structure

| 檔案 | 責任 |
|---|---|
| `Assets/Scripts/Core/Ai/BeliefTuning.cs`（新） | 可調數字 |
| `Assets/Scripts/Core/Ai/BeliefMap.cs`（新） | 機率分布與其運算 |
| `Assets/Scripts/Core/Ai/RouteHabits.cs`（新） | 單局路線轉移計數 |
| `Assets/Scripts/Core/Ai/OniIntel.cs`（新） | 多隻魔王共用：信念、習慣、認領、埋伏協調、計時 |
| `Assets/Scripts/Core/Ai/OniTypes.cs`、`OniBrain.cs`（改） | `Ambush` 狀態、`Hold` 等意圖欄位、改用 `OniIntel` 選目標 |
| `Assets/Scripts/Runtime/OniDirector.cs`（新） | 每幀推進共用資料、重置 |
| `Assets/Scripts/Runtime/OniController.cs`、`OniVisionFan.cs`、`GrayboxBootstrap.cs`、`GrayboxGame.cs`（改） | 接線、埋伏站位、扇形顏色、重置 |
| `Assets/Scripts/Runtime/OniBreath.cs`、`GrayboxAudio.cs`（新／改） | 呼吸聲 |
| `Assets/Tests/EditMode/*`、`Assets/Tests/PlayMode/*` | 各任務測試與模擬 |

---

### Task 1: BeliefMap、RouteHabits、BeliefTuning

**Files:**
- Create: `Assets/Scripts/Core/Ai/BeliefTuning.cs`、`BeliefMap.cs`、`RouteHabits.cs`
- Test: `Assets/Tests/EditMode/BeliefMapTests.cs`

**Interfaces:**
- Produces:
  - `[Serializable] public sealed class BeliefTuning`：欄位 `DiffusionPerSecond = 0.3f`、`HabitWeight = 2f`、`HeardPullStrength = 0.6f`、`DoorPullStrength = 0.4f`、`SearchDwellSeconds = 1f`、`ClearMovingPerSecond = 0.4f`、`ClearStillPerSecond = 0.8f`、`DistanceCost = 0.15f`、`GoalSharpness = 2f`、`AmbushAfterSeconds = 24f`、`AmbushHoldSeconds = 6f`。
  - `public sealed class RouteHabits { void Record(RoomId from, RoomId to); float Frequency(RoomId from, RoomId to) /*該轉移占 from 所有轉移的比例，沒有紀錄為 0*/; void Reset(); }`
  - `public sealed class BeliefMap { BeliefMap(IMapLayout layout); float this[RoomId room] { get; } float Total { get; } void Reset() /*均勻*/; void Collapse(RoomId room); void Pull(RoomId room, float strength) /*strength 比例的質量改放到：一半在 room、一半平分其相鄰房間（無鄰居則全在 room）*/; void Clear(RoomId room, float fraction) /*移除該房間 fraction 的質量並正規化*/; void Diffuse(float deltaTime, float ratePerSecond, RouteHabits habits, float habitWeight) /*每房質量的 rate×dt 依權重（1 + habitWeight × Frequency）分給相鄰房間*/; float NeighborMass(RoomId room); }`

- [ ] **Step 1: 寫失敗測試**（4×4 蜂巢）：`StartsUniform`（16 房各約 1/16、總和 1）；`CollapsePutsAllMassOnOneRoom`；`PullMovesTheRequestedShareHalfToTheRoomAndHalfToNeighbors`（先 `Collapse((0,0))`，再對 `(3,3)` 拉 0.6：`(3,3)` 約 0.3、其鄰居合計約 0.3、`(0,0)` 約 0.4）；`DiffusionSpreadsMassToNeighborsAndKeepsTheTotalAtOne`（collapse 後擴散 1 秒：中心下降、鄰居上升、總和 1，連續 100 次也維持 1）；`HabitsSkewDiffusionTowardTheFamiliarNeighbor`（記錄 `(1,1)→(2,1)` 十次後，從 `(1,1)` 擴散，`(2,1)` 的質量大於其他鄰居）；`ClearRemovesMassAndRedistributes`（清掉 0.8 後該房間下降、總和 1、其他房間上升）；`NoEvidenceMeansNoPlayerRoomBias`（對任意玩家房間，沒有呼叫任何證據介面、只呼叫擴散與 `Clear` 自己所在房間時，信念不依賴玩家位置：兩個不同「玩家房間」的實驗產生完全相同的分布）；`SingleRoomLayoutDoesNotThrow`（`HoneycombLayout(1,1)` 的 `Diffuse`、`Pull`、`Clear` 都安全）；`RouteHabitsFrequencyIsTheShareOfTransitionsFromTheRoom`。
- [ ] **Step 2: 執行確認失敗**（EditMode，`-testFilter BeliefMapTests`，預期編譯失敗）。
- [ ] **Step 3: 實作** 上述介面。以 `IMapLayout.Rooms` 的順序建立索引字典；浮點運算後正規化避免漂移。
- [ ] **Step 4: 執行確認通過。**
- [ ] **Step 5: Commit** `Add BeliefMap and RouteHabits`。

---

### Task 2: OniIntel（共用資料、認領、埋伏協調）

**Files:**
- Create: `Assets/Scripts/Core/Ai/OniIntel.cs`
- Test: `Assets/Tests/EditMode/OniIntelTests.cs`

**Interfaces:**
- Consumes: Task 1 的 `BeliefMap`、`RouteHabits`、`BeliefTuning`。
- Produces:
  - `public readonly struct AmbushSpot { public readonly RoomId Room; public readonly RoomId Watch; }`
  - `public sealed class OniIntel { OniIntel(IMapLayout layout, BeliefTuning tuning); BeliefMap Belief { get; } RouteHabits Habits { get; } float SecondsSinceEvidence { get; } void Advance(float deltaTime) /*擴散一步並累計無證據秒數*/; void ReportSeen(RoomId room) /*收斂、若與上次證據房間相鄰且不同則記錄路線轉移、無證據計時歸零*/; void ReportHeard(RoomId room); void ReportDoorNoise(RoomId a, RoomId b); void ReportSearching(RoomId room, float dwellSeconds, bool still, float deltaTime) /*dwell < SearchDwellSeconds 不處理；否則以 Clear 依移動／原地速率降低*/; RoomId? PickRoom(int oniId, RoomId from, IRandom random) /*分數＝信念 ÷ (1 + DistanceCost × 路徑距離)，再取 GoalSharpness 次方做加權抽選；排除 from 與其他魔王認領的房間；選出後認領；沒有候選回傳 null*/; bool TryBeginAmbush(int oniId, RoomId oniRoom, out AmbushSpot spot) /*SecondsSinceEvidence ≥ AmbushAfterSeconds 且目前沒人埋伏，且 oniId 不是上一個埋伏者（只有一隻魔王時例外）；spot.Room＝相鄰房間信念質量總和最高的房間（可為 oniRoom 之外的任何房間），spot.Watch＝其中信念最高的相鄰房間；認領 spot.Room*/; void EndAmbush(int oniId) /*釋放認領、SecondsSinceEvidence 歸零、記下上一個埋伏者*/; void ReleaseClaim(int oniId); void Reset(); }`

- [ ] **Step 1: 寫失敗測試**：`SeenCollapsesBeliefAndResetsTheEvidenceTimer`；`HeardAndDoorNoisePullMassAndResetTheTimer`；`TimerCountsUpWithoutEvidenceAndAmbushOpensAt24Seconds`（`Advance` 24 秒後 `TryBeginAmbush` 為 true，23 秒時為 false）；`OnlyOneOniAmbushesAtATime`（第一隻成功、第二隻失敗）；`AmbushRotatesBetweenOnisAfterItEnds`（A 結束後，A 再要求失敗、B 成功，再結束後 A 成功）；`AmbushSpotIsTheRoomWithTheMostNeighborMass`（先 `Collapse` 某房間，擴散一小段後，`spot.Watch` 為該房間）；`PickRoomNeverReturnsTheCurrentRoomOrAClaimedOne`（兩隻魔王各抽 200 次，不同魔王的目前認領不重複）；`PickRoomFavorsHighBeliefRooms`（collapse 在房間 X、擴散少許後，從遠處抽 300 次，落在 X 或其鄰居的次數明顯多於其他）；`SearchingNeedsAtLeastOneSecondOfDwell`（dwell 0.9 秒信念不變，1.1 秒才下降；原地比移動降得更多）；`ResetRestoresUniformBeliefAndClearsEverything`；`TransitionsAreRecordedOnlyBetweenAdjacentRooms`（遠距離跳躍不計入 `Habits`）。
- [ ] **Step 2: 執行確認失敗。**
- [ ] **Step 3: 實作。** 無證據計時：任何 `Report*`（含 `ReportSearching` 不算）歸零。`PickRoom` 同分用隨機打破。
- [ ] **Step 4: 執行確認通過。**
- [ ] **Step 5: Commit** `Add OniIntel shared belief, claims, and ambush coordination`。

---

### Task 3: OniBrain 改用 OniIntel 並新增 Ambush

**Files:**
- Modify: `Assets/Scripts/Core/Ai/OniTypes.cs`、`OniBrain.cs`；`Assets/Tests/EditMode/OniBrainTests.cs`

**Interfaces:**
- Consumes: Task 2 的 `OniIntel`、`AmbushSpot`、`BeliefTuning`。
- Produces:
  - `OniState` 新增 `Ambush`。
  - `OniIntent` 新增 `bool Hold`（埋伏站定，允許不動）、`RoomId AmbushRoom`、`RoomId AmbushWatch`。
  - `OniTuning` 新增 `bool UseBeliefMap = true`（false＝舊的隨機選房，作為模擬基準）。
  - `OniBrain(IMapLayout layout, IRandom random, OniTuning tuning, OniIntel intel = null, int oniId = 0)`；`intel` 為 null 時自建私有的。
- 行為：每次 `Tick` 把證據回報給 `intel`（看到／聽到／門噪音；魔王在房間內且沒感知到玩家時回報 `ReportSearching`，`dwellSeconds` 為在該房間的累計秒數、`still` 為 Scan 或 Hold 中）。`ChoosePatrolRoom` 與 `ChooseSearchGoal` 在 `UseBeliefMap` 為 true 時改用 `intel.PickRoom`，無候選時退回原本的隨機相鄰房。沒有感知到目標、且不在追逐／調查中時呼叫 `TryBeginAmbush`：成功則 `State = Ambush`，走向 `AmbushRoom`；抵達後 `Hold = true` 持續 `AmbushHoldSeconds`，之後 `EndAmbush` 並回到巡邏。埋伏中感知到玩家（`Decide` 的任何感知）立即 `ReleaseClaim`、`EndAmbush` 並轉為追逐。`Reset` 清除埋伏狀態與在房間累計秒數。

- [ ] **Step 1: 寫失敗測試**（`OniBrainTests`，用 `Dt = 0.1`）：
  - `AfterTwentyFourSecondsWithoutEvidenceTheOniWalksToAnAmbushAndHolds`：不給任何觀測，`Tick` 約 24 秒後 `State == Ambush`；沿 `NextRoom` 走到 `AmbushRoom` 後 `Hold == true`，持續約 6 秒（±0.5），之後 `State != Ambush`。
  - `AmbushIsInterruptedTheMomentThePlayerIsSensed`：埋伏中送入可見玩家 → `State == Chase`、`PursueDirect`。
  - `OnlyOneOfTwoOnisAmbushes`：兩個共用同一 `OniIntel` 的 brain，同時達到條件，只有一個進入 `Ambush`。
  - `PatrolGoalsFollowTheBeliefMap`：`intel.ReportSeen(X)` 後擴散少許，魔王連續選 100 次巡邏目標，多數落在 X 或其鄰居。
  - `UseBeliefMapFalseKeepsRandomPatrol`：同種子下，關掉時目標序列與舊行為的性質一致（不依賴信念；以兩個不同信念狀態得到相同序列證明）。
  - 改寫既有測試的「不得閒置」斷言為 `PursueDirect || Scan || Hold || NextRoom != at`。
- [ ] **Step 2: 執行確認失敗。**
- [ ] **Step 3: 實作。**
- [ ] **Step 4: 執行 EditMode 全部測試確認通過**（既有 85 加 Task 1、2 的測試皆通過）。
- [ ] **Step 5: Commit** `Drive oni search with the belief map and add the ambush state`。

---

### Task 4: 無頭模擬（尋獲時間與埋伏占比）

**Files:**
- Test: `Assets/Tests/EditMode/OniSimulationTests.cs`（含測試用的 `OniWorldSim` 輔助類別）

**Interfaces:**
- Consumes: Task 3 的 `OniBrain`、`OniIntel`、`OniTuning.UseBeliefMap`。
- 模擬規則（寫在測試輔助類別內）：4×4 蜂巢；時間步長 0.1 秒；魔王每 2.5 秒前進一房（依 `NextRoom`）；腳本玩家每 2.5 秒走到一個相鄰房間；同房間＝看到；玩家在相鄰房間且正在移動＝每秒 50% 機率聽到（給該房間）；其餘無觀測。兩種玩家：`RandomWalker`、`CamperRotation`（每房停留 8 秒後輪轉）。

- [ ] **Step 1: 寫失敗測試**：
  - `BeliefOniFindsARandomWalkerFasterThanTheRandomBaseline`：各 200 局（固定種子序列），回報兩邊平均尋獲秒數；斷言「信念版 ≤ 基準 × 0.85」，並把兩個平均值與比值用 `TestContext.WriteLine` 輸出。
  - `BeliefOniFindsACamperRotationFasterThanTheBaseline`：同上。
  - `AmbushShareStaysNearTwentyPercentWhenThePlayerIsNeverFound`：玩家完全無證據（永不被感知）跑 600 秒，量測 `State == Ambush` 的時間占比（含走過去）；斷言落在 15% 到 30%，輸出實際值與埋伏次數。
  - `OnlyOneOniAmbushesAtATimeInTheLongRun`：兩隻魔王共用 `OniIntel` 跑同一模擬，任何時刻處於 `Ambush` 的魔王不超過一隻。
- [ ] **Step 2: 執行確認失敗**（若 Task 3 的基準開關尚未正確運作，會因數值不符而失敗；記錄實際數字）。
- [ ] **Step 3: 調整** `BeliefTuning` 預設值（只動預設數字，不動介面），直到三項斷言通過；把最終數字寫進決策紀錄 D-030。
- [ ] **Step 4: 執行確認通過**，並重跑全部 EditMode 測試。
- [ ] **Step 5: Commit** `Add headless oni search simulations and tune belief defaults`。

---

### Task 5: Runtime 接線（OniDirector、站位、重置）

**Files:**
- Create: `Assets/Scripts/Runtime/OniDirector.cs`
- Modify: `OniController.cs`、`OniVisionFan.cs`、`GrayboxBootstrap.cs`、`GrayboxGame.cs`
- Test: `Assets/Tests/PlayMode/AmbushTests.cs`；更新 `OniVisionTests` 的「不得站著不動」例外

**Interfaces:**
- Consumes: Task 3 的 `OniIntent.Hold/AmbushRoom/AmbushWatch`、`OniState.Ambush`；Task 2 的 `OniIntel`。
- Produces:
  - `[DefaultExecutionOrder(-50)] public class OniDirector : MonoBehaviour { OniIntel Intel { get; } void Setup(IMapLayout layout, BeliefTuning tuning); void ResetRun(); }`：`Update` 在未暫停且回合進行中呼叫 `Intel.Advance(Time.deltaTime)`。
  - `OniController.Setup(..., OniIntel intel, int oniId)`；`OniController.IsHolding`（唯讀）。
  - `GrayboxGame.Director`（`OniDirector`），`ResetRound` 呼叫 `Director.ResetRun()`。
- 站位：魔王在 `AmbushRoom` 內時，目標點為「`AmbushRoom` 與 `AmbushWatch` 之間那道門的中點，往房間中心內縮 1.2 公尺，再沿牆方向偏移 1 公尺」；抵達後 `Hold` 期間原地靜止並面向門中點。`OniVisionFan` 在 `Ambush` 狀態使用冷色（藍）。

- [ ] **Step 1: 寫失敗的 PlayMode 測試**（`AmbushTests`；測試中把 `PlayerPressure.SafeSeconds` 設為很大，避免刺升起的超時噪音製造證據，玩家放在遠房間、靜止、門關著）：
  - `AfterTwentyFourSecondsWithNoEvidenceOneOniStandsAtADoorAmbush`：固定幀率跑約 40 秒遊戲時間，恰好一隻魔王處於 `Ambush`，`IsHolding` 為 true 時位置在該門內側約 1.2 公尺處並面向門。
  - `TheAmbushEndsAndTheOniGoesBackToSearching`：再跑約 10 秒後該魔王不再是 `Ambush`。
  - `AmbushIsBrokenWhenThePlayerAppearsInTheDoorway`：埋伏中把玩家放到門前並面向魔王 → 魔王轉為 `Chase`。
  - `ResetRoundClearsBeliefHabitsAndAmbush`：重置後 `Intel.Belief` 均勻、`Habits` 清空、魔王回出生房且不在 `Ambush`（Review Focus 6）。
  - 更新 `OniNeverStandsStillExceptWhileScanning`：允許 `IsHolding`。
- [ ] **Step 2: 執行確認失敗。**
- [ ] **Step 3: 實作** 上述介面與接線；`GrayboxBootstrap` 建立 `OniDirector`（掛在 Game 物件）並把 `Intel` 與各魔王的索引傳入 `Setup`。
- [ ] **Step 4: 執行確認通過**，重跑所有魔王與門相關 PlayMode 測試。
- [ ] **Step 5: Commit** `Wire the shared belief into the scene and stand the ambusher at a door`。

---

### Task 6: 呼吸聲

**Files:**
- Create: `Assets/Scripts/Runtime/OniBreath.cs`
- Modify: `Assets/Scripts/Runtime/GrayboxAudio.cs`（新增 `CreateBreathClip`）、`GrayboxBootstrap.cs`（掛元件）
- Test: `Assets/Tests/PlayMode/BreathTests.cs`

**Interfaces:**
- Consumes: Task 5 的 `OniController.State`、`IsHolding`。
- Produces: `public class OniBreath : MonoBehaviour { bool IsPlaying { get; } AudioSource Source { get; } }`；`GrayboxAudio.CreateBreathClip()` 回傳程序合成的循環呼吸片段（約每秒 1.6 次吸吐，雜訊加包絡，沉重急促）。`Source`：3D（`spatialBlend = 1`）、`maxDistance = 10`、線性衰減、循環。

- [ ] **Step 1: 寫失敗測試**：`BreathPlaysOnlyWhileAmbushing`（魔王進入 `Ambush` 時 `IsPlaying` 為 true；離開後為 false）；`BreathIsSpatialAndLimitedToAboutTenMeters`（`spatialBlend == 1`、`maxDistance` 約 10、`loop == true`）；`BreathIsSilentWhenMuted`（按 `M` 靜音時音量為 0）；`BreathClipIsGeneratedAndNonSilent`（片段長度約 2 到 4 秒、有非零樣本）。
- [ ] **Step 2: 執行確認失敗。**
- [ ] **Step 3: 實作。** 靜音狀態沿用 `GrayboxAudio.Instance.Muted`。
- [ ] **Step 4: 執行確認通過。**
- [ ] **Step 5: Commit** `Add the ambusher's heavy breathing`。

---

### Task 7: 整合、文件與打包

**Files:**
- Modify: `docs/design/decisions.md`、`docs/design/backlog.md`、`README.md`、`CLAUDE.md`、`.opencode/skills/unity-graybox/SKILL.md`

- [ ] **Step 1: 跑全部 EditMode 與 PlayMode 測試**，記錄各自結果、耗時、與模擬輸出的實際數字（尋獲時間比值、埋伏占比）。
- [ ] **Step 2: 更新文件：** `decisions.md` 新增 D-030（信念地圖、路線習慣、單局資料）、D-031（24 秒埋伏約 80/20、呼吸聲）；`backlog.md` 把 B-002 標為完成並記下待試玩項目；README 狀態；CLAUDE.md 新增 Core 模組說明（`BeliefMap`、`OniIntel`、`OniDirector`）；技能文件補上規則。
- [ ] **Step 3: 重新打包 Mac app**，確認 `Build Finished, Result: Success` 與 DLL 時間戳。
- [ ] **Step 4: 向使用者報告：** 通過與未通過的測試、模擬的實際數字、沒實機驗證的項目、需試玩的重點（魔王搜索方向是否有道理、埋伏的位置與呼吸聲、兩隻魔王是否分散）。
- [ ] **Step 5: Commit**（使用者核准後再推送）`Document the belief map and ambush`。
