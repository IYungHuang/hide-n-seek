# 煙霧與氣流 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 煙霧彈的煙變成一張照物理演進的濃度場：照濃度梯度擴散、經開口飄進相通的房間、被深淵吸走、往上逸散；鬼的視線與畫面都讀同一張場。

**Architecture:** Core `SmokeField` 持有每個房間一張 0.5 m 的濃度網格（房間自己的座標系），每 0.1 s 走一步：擴散、開口交換、往深淵開口的平流、逸散、來源。Runtime `SmokeAir`（掛在 `GrayboxGame`）每步從房間、邊、門讀出開口與抽吸餵給場，提供 `IsObscured(eye, target)`；`SmokeView` 依場在每個有煙的房間生成 `SmokeLook` 煙團。`SmokeCloud` 只剩「罐子」：一個會噴煙的來源。

**Tech Stack:** Unity 6000.3.10f1、NUnit（EditMode 只用 `HideNSeek.Core`）、PlayMode 測試。

**Spec:** `docs/superpowers/specs/2026-11-09-smoke-airflow-design.md`（必讀，下文不重複其中的理由）。

## Global Constraints

- Core 不得引用 UnityEngine；隨機一律 `IRandom`。
- 煙不穿牆：關著的牆、門、艙門另一側濃度恆為 0。
- 規則與畫面讀同一張場；沒有任何煙時整套不做事（`SmokeField.IsIdle`）。
- 物理是明說的模型；數值是設定值，註解寫明；不因測試放寬門檻。
- 只有使用者說了才 commit、push、merge。
- 新的 UI 字串只能用 Cubic 11 有的字形（`TerminalThemePlayTests`）。
- 起點：本分支 `cracked-walls` 目前工作樹上的碎塊與第三版煙霧外觀（`SmokeLook`、`SmokeParticle.shader`、`tools/smoke_sheet.py`）；執行前先問使用者是否先 commit 它們。

## 起始值（Core `SmokeRules`）

| 常數 | 值 | 說明 |
|---|---|---|
| `CellSize` | 0.5 m | 網格邊長 |
| `Diffusion` | 0.6 m²/s | 房間內攪拌（遠快於分子擴散，設定值） |
| `StepSeconds` | 0.1 s | 場的更新間隔；內部再切成 ≤ `h²/(4D)` 的子步 |
| `PullSpeed` / `PullReach` | 1.5 m/s / 2 m | 深淵開口的抽吸：開口處最快，`PullReach` 外為 0 |
| `GratingShare` | 0.7 | 十字轉門、捲門（欄杆）讓煙過的比例 |
| `SmokeHeight` | 3 m | 煙視為從地面到此高度均勻 |
| `SampleStep` / `BlockDepth` | 0.25 m / 2.0 | 視線取樣間距；光學厚度門檻（透過率約 13%） |
| `SourceSeconds` | 6.5 s | 罐子噴煙時間 |
| `SourceRate` (Q)、`Escape` (k) | 由 Task 1 校準決定 | 關門房間擋視線 10 ± 1 s |

## Review Focus

1. 兩扇門葉只開一扇、或門被道具卡住半開：開口寬度照量到的角度，不照「門的種類」→ Task 2 `AHalfOpenDoorPassesLessThanAFullyOpenOne`。
2. 房間移動、旋轉中：煙跟著房間（網格在房間座標系），散開期間只從開口流失 → Task 2 `SmokeRidesItsTurningRoom`、`RoomsApartOnlyLoseSmokeThroughOpenings`。
3. 視線跨過兩個散開房間之間的空隙：空隙沒有煙（不是取最近的房間）→ Task 2 `TheGapBetweenRoomsHoldsNoSmoke`。
4. 回合重置、重試樓層、樓層重建：場清空、罐子消失 → Task 2 `ARoundResetClearsTheAir`。
5. 雙人分割畫面：兩個鏡頭都看得到煙、柔邊都有深度圖（`SmokeDepth` 已處理 `Camera.allCameras`）→ Task 3 `BothPlayersSeeTheSmoke`。

---

### Task 1: Core：濃度場

**Files:**
- Create: `Assets/Scripts/Core/Smoke/SmokeRules.cs`、`SmokeGrid.cs`、`SmokeField.cs`
- Test: `Assets/Tests/EditMode/SmokeFieldTests.cs`

**Interfaces:**
- Produces:
  - `SmokeGrid(float apothem, IReadOnlyList<(float X, float Z)> edgeOutward)` —— 一個正六邊形房間的網格，房間本地座標（中心為原點），`apothem` 為中心到邊（內牆面）距離，`edgeOutward[l]` 為本地邊 `l` 的外向單位向量（Runtime 從房間的牆量出來，見 Task 2）。屬性 `Count`、`this[int] : float`、`CellAt(float x, float z) : int`（房外回 −1）、`Density(float x, float z) : float`、`EdgeCells(int edge) : IReadOnlyList<int>`（貼著該邊的格子，沿邊由左到右排序）、`Total : float`。
  - `SmokeField`：`AddRoom(RoomId id, SmokeGrid grid)`；每步前呼叫 `ClearOpenings()` 再 `Open(RoomId a, int edgeA, RoomId b, int edgeB, float width, float share)`、`OpenToAbyss(RoomId a, int edge, float width, float share)`；`AddSource(int handle, RoomId room, float x, float z, float rate)` / `RemoveSource(int handle)` / `MoveSource(int handle, RoomId room, float x, float z)`；`Step(float dt)`；`Density(RoomId room, float x, float z) : float`；`IsIdle : bool`；`Clear()`。
  - `SmokeRules`：上表常數；`Blocks(float opticalDepth) : bool`（`>= BlockDepth`）。
- 開口交換：兩側 `EdgeCells` 中落在開口寬度內（以邊中點為中心）的格子，照沿邊位置配對（`b` 側順序反向），每對交換 `Diffusion * share / h² * (cA − cB) * dt`。深淵開口：`PullReach` 內的格子以 upwind 平流往開口送，速度 `PullSpeed * share * (1 − d / PullReach)`，送出開口的濃度移除。逸散：每格 `c *= exp(−Escape * dt)`。來源：所在格 `c += rate * dt / h²`。

- [ ] **Step 1: 寫失敗測試**（兩個 apothem 6.25 的房間，邊 0 對邊 3 相鄰）：
  - `SmokeSpreadsFromThickToThin`：中心來源 2 s 後，離中心 1、2、3 m 的濃度嚴格遞減且都 > 0。
  - `AWallStopsSmoke`：沒有 `Open`，10 s 後另一房 `Total == 0`。
  - `AnOpeningRushesFirstThenSlows`：房 A 先充滿（停來源），之後 `Open`；第 1 秒流過的量 > 第 5 秒流過的量 × 2。
  - `AWiderOpeningPassesMore`：寬 2.3 對 1.8，2 s 內流過量前者大。
  - `AGratingPassesLessThanAnOpenDoor`：`share` 0.7 對 1。
  - `TheAbyssDrawsSmokeOut`：`OpenToAbyss` 後總量下降比只有逸散快；開口 0.5 m 內的格子在下一步濃度下降。
  - `NothingIsMadeOrLostInTheRoom`：`Escape` 設 0（測試用多載 `SmokeField(float escape)`）、無深淵，兩房總量不變（誤差 1e-4 相對）。
  - `StaysFiniteAndPositive`：`Step(0.1f)` 跑 600 次，沒有負值、NaN。
  - `AnEmptyFieldIsIdle`：新場與清空後 `IsIdle`；來源加入後不是。
  - `AClosedRoomBlocksSightAboutTenSeconds`：單一房間、中心罐子噴 `SourceSeconds`，從 (−3, 0) 看 (3, 0)、每 `SampleStep` 累加 `Density * SampleStep`；`Blocks` 為真的總時間在 `[9, 11]` s。
- [ ] **Step 2: 跑測試確認失敗**：`-testPlatform EditMode -testFilter HideNSeek.Tests.SmokeFieldTests`。
- [ ] **Step 3: 實作；調 `SourceRate` 與 `Escape` 讓校準測試通過**（兩者並調：`Escape` 太小煙留太久，太大第一秒就不夠濃；寫下最後的值與擋住的秒數）。
- [ ] **Step 4: 跑測試確認通過。** 存檔點。

### Task 2: Runtime：`SmokeAir` 與視線

**Files:**
- Create: `Assets/Scripts/Runtime/SmokeAir.cs`
- Modify: `SmokeCloud.cs`（變成罐子來源）、`OniController.cs`（`EvaluateSight`、`CanSeeAlly`）、`OniVisionFan.cs`、`GrayboxGame.cs`（建立、`ResetRound`、`RebuildFloor`）、`Core/Items/TacticalItem.cs`（說明文字）、`ThrowableCanister.cs`、`PlayerRig.cs`（只確認呼叫端仍是 `SmokeCloud.Create`）
- Test: `Assets/Tests/PlayMode/SmokeAirPlayTests.cs`；改 `ThrowAimPlayTests.SmokeIsThrownAndBloomsWhereItLands`（若依賴舊半徑）

**Interfaces:**
- Consumes: Task 1。
- Produces:
  - `SmokeAir`（`GrayboxGame.Air`）：`Build(RoomMap map)`（每個房間一張 `SmokeGrid`：`apothem` = 房間外接半徑 7.5 × cos30° − 牆半厚 0.25；`edgeOutward[l]` = 房間中心到 `room.Edges[l]` 牆中點，在 `room.transform` 的本地座標）、`Tick()`（`FixedUpdate` 累積到 `StepSeconds` 才 `Step`，只在 `IsSimulationRunning`）、`Density(Vector3 world) : float`（找 `RoomMap.Nearest`，再判斷是否真的在該房網格內，不在任何房間 = 0；高度不在地面到 `SmokeHeight` 之間 = 0）、`OpticalDepth(Vector3 from, Vector3 to) : float`、`IsObscured(Vector3 from, Vector3 to) : bool`、`Clear()`。
  - 每步餵開口（從 `ArrangedLayout.Edges(room)` 與 `RoomEdge`）：
    - 邊是 `Open` 且門顯示中：`StandardSwing` → 寬 = 兩扇門葉依量到角度張開的縫加總（不超過 1.8 m），`share` 1；`TurnstileGate`、`RollupGrate` → 寬 = 框內開口，`share` = 捲門升起比例 × 1 +（未升起部分 × `GratingShare`）；`BulkheadDoor` 等密閉門 → 關著 0、開著照開口。
    - `Hole`、破牆的洞：寬照實際開口，`share` 1。
    - 邊外沒有房間（`FacesNothing`）或 `GrayboxGame.Reconfig.IsApart` 時：上面同樣的開口改走 `OpenToAbyss`，`share` 再乘 `AbyssDraftRules.Strength(門角度)`（洞與破牆 = 1）。牆板關著的邊什麼都不送。
  - `SmokeCloud.Create(Vector3 position)` 保留簽名：找所在房間，沒有（深淵上、空隙）就只播落下的聲音、不產生來源；否則 `AddSource` 噴 `SourceSeconds`，來源位置每步以房間本地座標更新（`MoveSource`），結束後自毀。`SmokeCloud.ActiveClouds` 只列活著的罐子；移除 `Radius`、`Duration` 與舊的 `IsObscured`。
  - 呼叫端：`OniController.EvaluateSight`、`OniVisionFan`（兩處）、`OniController.CanSeeAlly`（新增，在 `VisionCone` 判定後）改呼叫 `GrayboxGame.Instance.Air.IsObscured(eye, target)`。
  - 說明文字（`TacticalItemInfo`，SmokeGrenade）：「按住 F 舉手瞄準，放開丟出（輕按直接丟），落地後持續噴煙；煙會飄進相通的房間、被深淵吸走，擋住魔王的視線；被抓住時按 F 在腳邊爆開掙脫」。

- [ ] **Step 1: 寫失敗測試**（第 1 層除非另寫；`PropsEnabled` false；鬼關掉除非測鬼）：
  - `SmokeDriftsIntoTheNextRoomThroughAnOpenDoor`：門用 `Door` 的測試鉤子推開並固定；15 s 後隔壁房 `Density` 在門內 1 m 處 > 0。
  - `AShutDoorKeepsTheNextRoomClear`：同上但門關著：隔壁房 0。
  - `OpeningTheDoorLetsItRushThrough`：先關門噴完，開門後第 1 秒隔壁總量增加 > 第 5 秒增加 × 2。
  - `AHalfOpenDoorPassesLessThanAFullyOpenOne`。
  - `ATurnstileLetsSmokeThroughABulkheadDoesNot`（第 3 層找這兩種門；找不到就換種子）。
  - `AnAbyssDoorDrawsItOut`：面向虛空的門開著，房內總量下降比門關著快。
  - `RoomsApartOnlyLoseSmokeThroughOpenings`（第 3 層，`ReconfigDirector.TriggerNow()`）：四邊牆板都關的房間，散開期間總量只以 `Escape` 下降（誤差 5%）。
  - `SmokeRidesItsTurningRoom`（`ReconfigDirector.Settle` 轉 60°）：煙相對房間的位置不變。
  - `TheGapBetweenRoomsHoldsNoSmoke`：散開時兩房之間空隙的 `Density == 0`。
  - `AnOniCannotSeeThroughTheSmokeButCanWhenItHasGone`：鬼與玩家隔著罐子；煙濃時 `EvaluateSight` 假，煙散後真。
  - `AnOniInsideTheSmokeCannotSeeOut`。
  - `AnOniCannotSeeItsAllyThroughSmoke`（`CanSeeAlly` 用反射或測試鉤子呼叫）。
  - `SmokeDoesNotStopHearing`：煙中玩家跑步，鬼照樣聽到（`OniBrain` 收到聲音）。
  - `ACanOverTheAbyssMakesNoSmoke`：在兩房之間空隙 `SmokeCloud.Create` → 場 `IsIdle`。
  - `ARoundResetClearsTheAir`：`ResetRound` 後 `IsIdle`、沒有罐子。
- [ ] **Step 2: 跑測試確認失敗。**
- [ ] **Step 3: 實作。**
- [ ] **Step 4: 跑測試確認通過；再跑 `ThrowAimPlayTests`、`OniSimulationTests`（EditMode）、`CrackedWallPlayTests`、`ReconfigDirectorPlayTests`、`TerminalThemePlayTests`。** 存檔點。

### Task 3: 畫面跟著場

**Files:**
- Create: `Assets/Scripts/Runtime/SmokeView.cs`
- Modify: `SmokeCloud.cs`（移除自己的粒子系統）、`SmokeLook.cs`（如需共用設定）、`RubbleDust.cs`（粉塵改用 `SmokeLook`，混凝土米灰色，只是畫面，不進場；使用者 2026-11-09：濃度不可能跟煙霧彈一樣，只是短暫的。所以每團透明度上限 0.35、團數約煙霧彈每秒量的四分之一、一陣揚起後 `RubbleDust.DustSeconds` 2.8 s 內散完，不持續噴）
- Test: `SmokeAirPlayTests`；錄影 `SmokeDemoRecordingTests`（不 commit）

**Interfaces:**
- Consumes: Task 2 的 `SmokeAir.Density`、場的格子。
- Produces: `SmokeView`（`SmokeAir` 擁有，每個有煙的房間一個 `ParticleSystem`，掛在房間下，`SmokeLook.Apply`）：每個場步，在濃度 > `VisibleDepth`（設定值，起始 0.3）的格子依濃度比例補生煙團（數量上限每房 260），每個煙團的透明度乘上所在格的 `saturate(c / FullDepth)`（起始 2.0），速度加上所在處的抽吸向量（往深淵開口）；房間沒煙時停用。罐子 1 m 內新生的煙團帶 1.5–3.8 m/s 往外的初速（噴口），其餘近乎靜止、靠 `SmokeLook` 的雜訊翻動。

- [ ] **Step 1: 寫失敗測試**：`ThePuffsFollowTheField`（煙飄進隔壁後該房有煙團；門關著的隔壁房沒有煙團）、`BothPlayersSeeTheSmoke`（兩人模式兩個鏡頭 `depthTextureMode` 含 Depth、兩個畫面都渲染到煙團）、`RubbleDustIsOnlyALook`（破牆後場 `IsIdle`、粉塵粒子存在、每團起始透明度 ≤ 0.35、`DustSeconds` + 0.5 s 後一團都不剩）。
- [ ] **Step 2: 跑測試確認失敗；實作；跑測試確認通過。**
- [ ] **Step 3: 錄影**：`SmokeDemoRecordingTests` 加三段：關門房間、開門通隔壁、通深淵的門；放大檢查（煙團是否一團一團、是否穿牆、開口處是否被吸出、第一人稱是否被擋）後才寄給使用者。
- [ ] **Step 4: 效能**：Mac 版量一顆、三顆同時的每幀時間，寫進報告。存檔點。

### Task 4: 收尾

- [ ] `CLAUDE.md`（新增一段煙霧與氣流；修正「煙霧彈 3.5 m、5 秒」等舊描述）、`.opencode/skills/unity-graybox/SKILL.md`、`docs/design/decisions.md`（新增一條煙霧與氣流決定，狀態「drafted，等使用者試玩」）。
- [ ] 全套 EditMode 與 PlayMode；失敗照實回報。
- [ ] 一次最終審查；重建 Mac 版。commit 與合併等使用者指示。
