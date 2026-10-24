# 慣性、重量與推門動量 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 玩家與魔王用同一套有慣性的移動規則（重量、加速、煞車、轉向、體力影響出力、推門吃動量），並有一個自動追逐模擬產出報告。

**Architecture:** 規則全在 `HideNSeek.Core`：`Motion`（速度朝目標靠近，受力／質量限制）、`Effort`（體力→出力與極速）、`DoorImpact`（推門的速度損失與聲音）。`BodySpec` 加質量與出力欄位。`PlayerController`、`OniController`、`Door` 只是轉接：保存一個平面速度、每幀呼叫 Core、把實際位移回寫成速度。模擬是 PlayMode 的 `[Explicit]` 測試，用機器人 `IPlayerInput` 在真實場景裡跑。

**Tech Stack:** Unity 6000.3.10f1、C#、NUnit（EditMode／PlayMode）。

**Spec:** `docs/superpowers/specs/2026-10-24-inertia-and-momentum-design.md`

## Global Constraints

- 極速不動：玩家 `WalkSpeed 2.8`、`RunSpeed 4.6`、`SprintSpeed 7.2`；魔王 `PatrolSpeed 2.52`、`InvestigateSpeed 3.24`、`ChaseSpeed 4.59`。
- 沒有勝率旋鈕、沒有橡皮筋（不得依距離、勝負、玩家狀態改魔王數值，反之亦然）；模擬結果不回寫任何參數。
- 玩家與魔王走同一個 `Motion.Step`、同一個 `Effort`、同一個 `DoorImpact`。
- 規則在 Core（不引用 `UnityEngine`），數值有「像真的」的理由，寫在欄位註解裡。
- 魔王的決策（`OniBrain`、去哪個房間、哪扇門）、`OniStamina` 的 8 秒氣／疲累／喘息／視野變淡不變。
- 推門聲音在一般速度下維持：玩家走 ≈ 0.1、跑 ≈ 0.35、衝刺 ≈ 1.0；追逐中的魔王 ≈ 1.0。
- 每幀不配置記憶體。
- 既有測試只有「本意是驗證舊規則（瞬間到速、固定 0.4 拖慢、體力下限 0.45）」的才能改；每改一個在 commit 訊息與最後回報中列出測試名與理由。其他既有測試必須照常通過。
- 每個任務結束跑相關測試；最後全部 EditMode、PlayMode 通過，重新打包 Mac app。本機 commit，不推送。

## Review Focus

1. **撞牆後的速度：** 玩家跑進牆或魔王被推離牆，保存的速度要變成實際位移（否則放開後會「彈」出去或貼牆滑行加速）。Task 3、4 各有測試。
2. **體力見底的矛盾：** 沒力時跑步不得比走路慢、不得比累了的魔王慢。Task 2 測試。
3. **魔王在門口與轉角：** 有慣性後不得卡在門框、不得穿過門扇或牆（既有 `ClippingTests`、`OniDoorDragTests` 是證據）。Task 4。
4. **停住不是溜冰：** 玩家從跑步放開到停住的滑行距離有上限。Task 3 測試。
5. **推門聲音的大小：** 改成動量後，走路推門仍然安靜、衝刺推門仍然 1.0（影響聽覺這條核心機制）。Task 5 測試（既有 `DoorTests` 也覆蓋衝刺 1.0）。

---

### Task 1: Motion 規則與 BodySpec 的質量／出力（Core）

**Files:**
- Create: `Assets/Scripts/Core/Character/Motion.cs`
- Modify: `Assets/Scripts/Core/Character/BodySpec.cs`
- Test: `Assets/Tests/EditMode/MotionTests.cs`；`Assets/Tests/EditMode/BodySpecTests.cs`（只新增測試）

**Interfaces:**
- Produces:
  - `public struct Planar { public float X, Z; public Planar(float x, float z); public float Length { get; } }`
  - `BodySpec` 新欄位：`float Mass`、`float DriveForce`、`float BrakeForce`。`Player()`：`Mass 70, DriveForce 420, BrakeForce 630`（加速 6 m/s²，約 0.8 秒跑到 4.6；煞車 9 m/s²，跑步放開約 1.2 公尺停住）。`Oni()`：`Mass 150, DriveForce 525, BrakeForce 750`（加速 3.5 m/s²、煞車 5 m/s²：大塊頭起步與轉彎都較慢）。理由寫進欄位註解。
  - `public static class Motion`
    - `static Planar Step(Planar velocity, Planar desired, float mass, float driveForce, float brakeForce, float dt)`：速度朝 `desired` 靠近，每秒最多改變 `force / mass`。`desired` 長度大於目前速度長度時用 `driveForce`，其他情況（減速、同速轉向、停下）用 `brakeForce`。到達目標不超過。
    - `static float ApproachSpeed(float topSpeed, float distance, float turnDegrees, float brakeAccel)`：轉角前的速度上限 = `sqrt(corner² + 2·brakeAccel·distance)`，`corner = topSpeed · (1 + cos(turn)) / 2`，結果不超過 `topSpeed`。

- [ ] **Step 1: 寫失敗測試** `MotionTests`：
  - `FromRestItTakesTimeToReachTopSpeed`：`Step` 以 `mass 70, drive 420` 從 0 朝 (0, 4.6)，dt 0.02 跑 0.5 秒後 `Length` 約 3.0（±0.05），0.8 秒後為 4.6（±0.01），之後不超過 4.6。
  - `LettingGoSlidesToAStop`：從 (0, 4.6)、`desired` 0、`brake 630`：0.25 秒後仍 > 2；累計滑行距離在 1.0–1.4 公尺；最終剛好 0（不反向）。
  - `HeavierBodiesSpeedUpSlower`：同 0.5 秒，`mass 150, drive 525` 的速度 < `mass 70, drive 420` 的。
  - `ATurnAtSpeedIsAnArc`：從 (0, 4.6) 改成 `desired` (4.6, 0)：一幀後方向未到位；0.2 秒後 X、Z 都 > 0（畫弧），約 0.72 秒（player）後到位；oni 數值需要更久（> 1.2 秒）。
  - `ApproachSpeedSlowsForSharpCorners`：`ApproachSpeed(4.59, 0, 0, 5)` = 4.59；`(4.59, 0, 90, 5)` ≈ 2.295；`(4.59, 0, 180, 5)` = 0；`(4.59, 10, 90, 5)` = 4.59（夾住）；距離越近越慢（單調）。
  - `BodySpecTests` 新增 `MassAndForcesStartAsDesigned`：上列六個數字；`Player().DriveForce / Player().Mass` > `Oni().DriveForce / Oni().Mass`。
- [ ] **Step 2: 跑 EditMode，確認編譯失敗。**
  `Unity -batchmode -nographics -projectPath "$(pwd)" -runTests -testPlatform EditMode -testFilter "MotionTests|BodySpecTests" -testResults /tmp/hns-em.xml -logFile /tmp/hns-em.log`
- [ ] **Step 3: 實作** `Planar`、`Motion`、`BodySpec` 新欄位。
- [ ] **Step 4: 跑同一指令，全部 PASS。**
- [ ] **Step 5: Commit** `Add Motion rules and body mass`。

---

### Task 2: 體力影響出力（Core）

**Files:**
- Create: `Assets/Scripts/Core/Rules/Effort.cs`
- Modify: `Assets/Scripts/Core/Rules/Stamina.cs`（`SpeedMultiplier` 改為 `Effort`；`StaminaTuning.CurveFloor` 移除）
- Test: `Assets/Tests/EditMode/EffortTests.cs`；`Assets/Tests/EditMode/StaminaTests.cs`（改寫測舊下限 0.45 的那幾個斷言，見 Step 1）

**Interfaces:**
- Produces:
  - `Stamina.Effort` (`float`, 0–1)：現在的對數曲線 `ln(1 + k·ratio) / ln(1 + k)`，`k = CurveK 6`（滿＝1、空＝0、半滿約 0.73）。取代 `SpeedMultiplier(Gait)`。
  - `public static class Effort`
    - `static float TopSpeed(float walkSpeed, float gaitTopSpeed, float effort)` = `walk + (gaitTop − walk) · effort`；`gaitTop <= walk` 時回傳 `gaitTop`（走路不受體力影響）。理由：喘不過氣時最多退回走路的速度，跑不會比走慢。
    - `static float DriveForce(float bodyDrive, float effort)` = `bodyDrive · (TiredDriveFraction + (1 − TiredDriveFraction) · effort)`，`TiredDriveFraction = 0.5f`（常數，註解：沒力的腿還推得動一半）。
  - 魔王：`effort = OniStamina.IsExhausted ? 0 : 1`；`walk` 對應 `PatrolSpeed`。

- [ ] **Step 1: 寫失敗測試** `EffortTests`：
  - `RunningOnEmptyIsStillAtLeastWalking`：`TopSpeed(2.8, 4.6, 0)` = 2.8；`TopSpeed(2.8, 7.2, 0)` = 2.8；`TopSpeed(2.8, 4.6, 1)` = 4.6。
  - `WalkingIgnoresEffort`：`TopSpeed(2.8, 2.8, 0)` = 2.8。
  - `ATiredOniChasesAtItsWalk`：`TopSpeed(2.52, 4.59, 0)` = 2.52。
  - `AnEmptyPlayerIsNotSlowerThanATiredOni`：`TopSpeed(2.8, 4.6, 0)` > `TopSpeed(2.52, 4.59, 0)`。
  - `TiredLegsPushHalfAsHard`：`DriveForce(420, 0)` = 210；`DriveForce(420, 1)` = 420。
  - `StaminaTests` 中測 `SpeedMultiplier` 的斷言改測 `Effort`：滿＝1、空＝0、半滿 > 0.5（對數曲線勝直線）、隨體力單調。**列入改動清單：本意是舊的 0.45 速度下限。**
- [ ] **Step 2: 跑 EditMode，確認失敗。**
- [ ] **Step 3: 實作。** `PlayerController` 暫時把 `pool.SpeedMultiplier(CurrentGait)` 換成 `Effort.TopSpeed(WalkSpeed, baseSpeed, pool.Effort) / baseSpeed` 以維持可編譯（Task 3 會整個改掉）。
- [ ] **Step 4: 跑全部 EditMode PASS；跑 PlayMode `StaminaPlayTests`。** `EmptyStaminaBlocksSprintAndSlowsRunning` 的速度斷言從「約 2.07」改成「約 2.8（不比走路慢）」：**列入改動清單。**
- [ ] **Step 5: Commit** `Stamina limits effort instead of scaling speed`。

---

### Task 3: 玩家走 Motion

**Files:**
- Modify: `Assets/Scripts/Runtime/PlayerController.cs`
- Test: `Assets/Tests/PlayMode/InertiaPlayTests.cs`

**Interfaces:**
- Consumes: `Motion.Step`、`Effort.TopSpeed/DriveForce`、`Body.Mass/DriveForce/BrakeForce`、`Stamina.Effort`。
- Produces: `PlayerController.PlanarVelocity`（`Vector3`，y=0，目前保存的水平速度）；`public void LoseSpeed(float metersPerSecond)`（Task 5 由門呼叫，沿目前方向減少速度，不低於 0）。

- [ ] **Step 1: 寫失敗測試** `InertiaPlayTests`（單人場景、魔王全部 `enabled = false`、`ScriptedPlayerInput`、`captureFramerate 60`，放在房間中央）：
  - `ThePlayerTakesTimeToGetUpToARun`：前進 6 幀後水平速度 < 1.5；60 幀後約 4.6（±0.2）。
  - `ThePlayerSlidesAShortWayWhenLettingGo`：先跑 60 幀，放開；下一幀速度仍 > 3；停住前的滑行距離 0.8–1.6 公尺；120 幀內完全停住。
  - `ATurnAtARunIsAnArc`：跑到極速後輸入改成右（`MoveX 1`）：0.2 秒後速度方向介於原前方與右方之間（兩分量都 > 0.5 m/s）。
  - `RunningIntoAWallLeavesNoStoredSpeed`：朝最近的牆跑 120 幀（撞住），放開；`PlanarVelocity` 長度 < 0.3，10 幀內位置移動 < 0.1 公尺。
- [ ] **Step 2: 跑 PlayMode `-testFilter InertiaPlayTests`，確認失敗。**
- [ ] **Step 3: 實作。** `HandleMove`：想要的速度＝輸入方向 × `Effort.TopSpeed(WalkSpeed, 步態極速, effort) × MoveSpeed modifier`（Idle 為 0）；`PlanarVelocity = Motion.Step(..., Body.Mass, Effort.DriveForce(Body.DriveForce, effort), Body.BrakeForce, dt)`；`controller.Move(PlanarVelocity·dt)`；移動後把 `PlanarVelocity` 設為實際水平位移／dt（長度不超過原值）。走路與 Idle 時 effort 視為 1。移除 `pushDragMultiplier/pushDragUntil`（Task 5 前先保留 `ApplyPushDrag` 為空實作以維持編譯）。凍結與暫停時 `PlanarVelocity` 歸零。空中沿用同一規則。
- [ ] **Step 4: 跑 `InertiaPlayTests` 與全部 PlayMode。** 預期會因不再瞬間到速而失敗、且本意是瞬間到速的：`PlayerInputTests.ScriptedForwardInputMovesPlayerWithoutSprint`（30 幀距離區間改為依加速度計算的值）、`StaminaPlayTests.WalkingMovesAtWalkSpeedIsQuietAndKeepsStamina`（距離區間同理）、`CharacterViewTests.ARecordingViewGetsThePlayersPose`（`Run` 的 `Speed01 > 0.5` 改為多跑幾幀後量）。**列入改動清單。** 其他失敗視為 bug，修程式不修測試。
- [ ] **Step 5: Commit** `Give the player inertia`。

---

### Task 4: 魔王走 Motion

**Files:**
- Modify: `Assets/Scripts/Runtime/OniController.cs`
- Test: `Assets/Tests/PlayMode/InertiaPlayTests.cs`（新增）

**Interfaces:**
- Consumes: Task 1、2；`OniStamina.IsExhausted`。
- Produces: `OniController.PlanarVelocity`（同玩家）；`public void LoseSpeed(float metersPerSecond)`。

- [ ] **Step 1: 寫失敗測試**（沿用 `OniStaminaPlayTests` 的擺放方式：玩家在 (1,1) 房中央右 4–5 公尺，魔王在左側面向玩家）：
  - `TheOniTakesTimeToGetUpToAChase`：開始追逐後第 6 幀水平速度 < 1.0；2 秒內達到約 4.59（±0.25）。
  - `ATiredOniStillOnlyReachesItsWalk`：`Stamina.Tick(9, true)` 後追逐，2 秒後速度 ≤ 2.52 × 1.05。
  - `TheOniSlowsBeforeASharpCornerAtADoor`：讓魔王以巡邏走向一扇需要轉彎超過 60 度的門（擺放：門的法線與魔王來向夾角 > 60 度），離門 0.5 公尺內時的速度 < 進門前 3 公尺處的速度。
  - `TheOniSlidesToAStopWhenItStartsScanning`：追逐全速時強制 `intent` 改成原地（關掉玩家、等它進入 `IsScanning`）：進入後下一幀仍在移動、1.5 秒內停住。
  - `PushedOffAWallTheOniKeepsNoStoredSpeed`：魔王全速朝牆（目標設在牆後）跑 2 秒，`PlanarVelocity` 長度 < 0.5。
- [ ] **Step 2: 跑，確認失敗。**
- [ ] **Step 3: 實作。** 所有分支（`Move`、`Ambush` 走位、`Sweep`、`Hold`）都經過同一次 `Motion.Step`；不移動的分支 `desired = 0`。想要的速度大小＝`Effort.TopSpeed(PatrolSpeed, 狀態極速, effort)`，`effort = Stamina.IsExhausted ? 0 : 1`（取代 `CurrentChaseSpeed`；`CurrentChaseSpeed` 改為讀同一公式）。走向門（路點）時速度上限再取 `Motion.ApproachSpeed(top, 到門距離, 門→下一房中心 與 目前方向 的夾角, BrakeForce/Mass)`；直接撲向玩家（`PursueDirect`）不設上限。位置 `+= PlanarVelocity·dt`，`ResolveScenery` 之後把 `PlanarVelocity` 設為實際水平位移／dt（不超過原值）。面向仍朝目標轉（不改視野行為）。`JammedDoorSpeedFactor` 保留為對想要速度的上限。移除 `pushDragMultiplier/pushDragUntil`（`ApplyPushDrag` 暫時空實作）。
- [ ] **Step 4: 跑 `InertiaPlayTests` 與全部 PlayMode。** 預期本意是瞬間到速而需改的：`OniStaminaPlayTests.ARestedOniChasesAtFullSpeed`（量測前多等到加速完成，例如先追 2 秒再量 0.5 秒）、`CharacterViewTests.ARecordingViewGetsTheOnisPose`（若 `Speed01 > 0` 的時點不夠）。**列入改動清單。** `OniDoorDragTests`、`ClippingTests`、`OniSpeedTests`、`AmbushTests`、`OniCoopTests` 必須不改通過；失敗就修程式。
- [ ] **Step 5: Commit** `Give the oni inertia`。

---

### Task 5: 推門吃動量（Core + Door）

**Files:**
- Create: `Assets/Scripts/Core/Doors/DoorImpact.cs`
- Modify: `Assets/Scripts/Core/Doors/SwingDoor.cs`（`DoorDefinition`：移除 `PushDragMultiplier`、`PushDragSeconds`，加 `OpenImpulse = 70f`）、`Assets/Scripts/Runtime/IDoorBody.cs`、`Assets/Scripts/Runtime/Door.cs`、`PlayerController.cs`、`OniController.cs`
- Test: `Assets/Tests/EditMode/DoorImpactTests.cs`；`Assets/Tests/PlayMode/DoorTests.cs`（見 Step 4）

**Interfaces:**
- Produces:
  - `public static class DoorImpact`
    - `static float SpeedLoss(float openImpulse, float mass, float speed)` = `min(speed, openImpulse / mass)`。理由：推開門需要固定的衝量（門的重量與彈簧），動量越大損失比例越小。
    - `static float Loudness(float momentum)`：分段線性通過 (0, 0)、(196, 0.1)、(322, 0.35)、(504, 1.0)，之後夾在 1。這三點是 70 公斤玩家以走 2.8／跑 4.6／衝刺 7.2 的動量，對應現在的聲音大小。
  - `IDoorBody`：移除 `ApplyPushDrag`；新增 `float Mass { get; }`、`void LoseSpeed(float metersPerSecond)`。`PushLoudness` 兩個控制器都改為 `DoorImpact.Loudness(Body.Mass × 水平速度)`。
  - `Door`：每次「推門事件」只撞一次：新的推門者（與上次撞的不同）出現時呼叫 `pusher.LoseSpeed(DoorImpact.SpeedLoss(Definition.OpenImpulse, pusher.Mass, 水平速度))`；門回到關閉（`Model.IsClosed`）時清除「上次撞的」。

- [ ] **Step 1: 寫失敗測試** `DoorImpactTests`：
  - `WalkingLosesTheBiggestShareSprintingTheSmallest`：`mass 70`：走 2.8 損失 1.0（36%）、跑 4.6 損失 1.0（22%）、衝刺 7.2 損失 1.0（14%）；比例嚴格遞減。
  - `AHeavyOniBarelyNoticesADoor`：`SpeedLoss(70, 150, 4.59)` ≈ 0.467。
  - `NeverLosesMoreThanItHas`：`SpeedLoss(70, 70, 0.5)` = 0.5。
  - `LoudnessKeepsTodaysLevels`：`Loudness(196)` = 0.1、`Loudness(322)` = 0.35、`Loudness(504)` = 1、`Loudness(150×4.59)` = 1、`Loudness(0)` = 0、單調。
- [ ] **Step 2: 跑 EditMode，確認失敗。**
- [ ] **Step 3: 實作**上述。
- [ ] **Step 4: 跑全部 PlayMode。**
  - `DoorTests.PushingADoorFeelsHeavyForAsLongAsYouAreShovingIt` 本意是舊的固定 0.4 拖慢：改名 `PushingADoorCostsSomeMomentum`，斷言改為「撞門那一刻速度下降約 1.0 m/s（±0.3），之後 1 秒內回到 4.6（±0.5）」。**列入改動清單。**
  - `DoorTests` 裡的假 `IDoorBody` 隨介面更新（只改編譯所需）。**列入改動清單。**
  - 新增 `DoorTests.WalkingThroughADoorIsStillQuiet`：走路推門的 `NoiseLog` 最大聲 ≤ 0.15。
  - 既有 `DoorTests` 衝刺推門最大聲 1.0 必須不改通過。
- [ ] **Step 5: Commit** `Doors take momentum instead of a fixed drag`。

---

### Task 6: 自動追逐模擬

**Files:**
- Create: `Assets/Tests/PlayMode/EscapeBot.cs`、`Assets/Tests/PlayMode/ChaseSimulation.cs`

**Interfaces:**
- Consumes: 場景、`GrayboxGame`、`RoomMap`、`OniController.State/CanSeePlayer`、`PlayerHealth`。
- Produces:
  - `public sealed class EscapeBot : IPlayerInput`（`Tick(PlayerController self, IReadOnlyList<OniController> onis, RoomMap map)` 每 0.25 秒決策一次；`Read()` 回傳該幀輸入；直接設定玩家 yaw 面向目標——模擬人用滑鼠快速轉頭）。
  - `[Explicit] [UnityTest] ChaseSimulation.Report()`。

機器人只能用「玩家看得到的資訊」：迷宮配置與自己的位置；魔王只有在自己眼睛到魔王之間沒有遮擋時才知道位置（記住最後看到的位置與時間）。不得讀 `OniBrain`、意圖、信念地圖或看不見的魔王位置。策略：
- 看得到魔王或 3 秒內看過：在相鄰房間中選門，分數＝門到最近已知魔王的距離 − 自己到門的距離，排除門在魔王與自己之間的；朝門跑，過門後朝該房中心。
- 步態：看得到魔王且體力 > 50% 衝刺；被追但看不到就跑；連續 3 秒沒看到魔王改用走的（回體力、安靜）。
- 沒有魔王資訊時在相鄰房間間隨機走（種子固定）。

- [ ] **Step 1: 量起始距離。** `ChaseSimulation.DiscoveryDistances()`（`[Explicit]`）：機器人只做隨機走（不逃），兩隻魔王照常；記錄每場第一次被看見（任一魔王 `CanSeePlayer` 由假轉真）時的水平距離，20 場，印出中位數與四分位距。把中位數寫成 `ChaseSimulation.StartDistance` 常數並在註解註明量測日期與數字。
- [ ] **Step 2: 實作 `Report()`。** 40 場（種子 1..40），每場：`GrayboxGame.ResetRound`；機器人放在隨機房間中央；魔王 A 放在 `StartDistance` 外、同房或可視、面向機器人；魔王 B 照常 AI；`captureFramerate 60`。判定：第一次扣血＝被抓；連續 10 秒沒有魔王在 `Chase` 也沒有魔王 `CanSeePlayer`＝甩掉；60 秒＝未定。每場記錄：結果、持續秒數、結束時與最近魔王的距離、走／跑／衝刺各占秒數、推門次數（`NoiseLog.TotalAdded` 中來源是玩家的）。最後印出摘要表並寫到 `Logs/chase-simulation.md`（git 忽略）：甩掉／被抓／未定的比例、各中位數。**只報告，不斷言勝率。** 測試本身只斷言「40 場都跑完、沒有例外」。
- [ ] **Step 3: 跑** `Unity -batchmode -nographics -projectPath "$(pwd)" -runTests -testPlatform PlayMode -testFilter "ChaseSimulation" -testResults /tmp/hns-sim.xml -logFile /tmp/hns-sim.log`（`[Explicit]` 測試以名稱指定時會執行），確認產生報告。
- [ ] **Step 4: Commit** `Add the chase simulation`。報告開頭並列設計文件「為什麼做」裡舊版的數學模型數字作為對照（舊版不重跑模擬）。

---

### Task 7: 文件與打包

**Files:**
- Modify: `docs/design/decisions.md`（D-040）、`CLAUDE.md`（架構：Motion／Effort／DoorImpact、`BodySpec` 新欄位）、`.opencode/skills/unity-graybox/SKILL.md`（gameplay contracts：慣性、推門動量、體力下限＝走路）、`docs/design/backlog.md`（B-003 備註體力改為出力）

- [ ] **Step 1: 搜尋殘留。** `grep -rn "PushDrag\|SpeedMultiplier\|CurveFloor\|CurrentChaseSpeed" Assets` 只剩合理用途。
- [ ] **Step 2: 跑全部 EditMode 與 PlayMode，全部通過。**
- [ ] **Step 3: 寫 D-040**：慣性與重量、體力影響出力（空體力退回走速）、推門依動量、模擬只報告；列出本計畫改過的既有測試與理由。
- [ ] **Step 4: 重新打包 Mac app**，確認 `Build Finished, Result: Success`。
- [ ] **Step 5: Commit** `Document inertia and momentum`。
