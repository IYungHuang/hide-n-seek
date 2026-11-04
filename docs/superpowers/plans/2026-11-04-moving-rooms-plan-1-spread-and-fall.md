# 移動房間 — 計畫 1：整層拉開、收攏與墜落

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans (this project runs one implementer per the user's workflow: on any problem stop with `BLOCKED:` + options + recommendation). Steps use checkbox (`- [ ]`) syntax.

**Goal:** 第 3 層起，整層樓在有預警的時刻從中心拉開成懸空平台、再收攏回原位；人和物品被平台帶著走並感受慣性；走進縫裡就掉下去，該層換新地圖重來。

**Architecture:** 規則（時程、運動曲線、平衡）放 `HideNSeek.Core`。每間房成為自己的牆、門、家具的父物件；會重組的樓層在房間物件上加運動學 `Rigidbody`（`RoomPlatform`），由 `ReconfigDirector` 依規則移動。角色的腿改成相對腳下平台出力，所以慣性是引擎算出來的，不是另外加的。

**Tech Stack:** Unity 6000.3.10f1，Built-in RP，NUnit EditMode / PlayMode。

**Spec:** `docs/superpowers/specs/2026-11-04-moving-rooms-design.md`

## 分成四份計畫

設計涵蓋幾個互相獨立的子系統，一份計畫會過大。每份都能單獨上線：

| 計畫 | 內容 | 完成時玩家看到 |
|---|---|---|
| **1（本文件）** | 每房自有牆門、拉開收攏、慣性、預警與聲音、墜落重來 | 第 3 層起整層會「呼吸」，闖出去會掉下去；配置不變 |
| 2 | 房間身分與格子分離、旋轉、環與空格交換、每房 42% 的門、開新門、連通檢查、出口限制、導航重建 | 配置真的改變 |
| 3 | 每隻鬼自己認知的地圖、探索行為、信念失效 | 鬼也不知道新配置 |
| 4 | 配置道具（第 6 層起第二次重組） | 道具可找、可跨層 |

計畫 2–4 等計畫 1 上線並試玩後再寫，因為它們會依賴計畫 1 實際長出來的介面。**第 6 層起「兩次」的時程在本計畫就生效**（第二次同樣只是拉開收攏）。

## Global Constraints

- 第 1、2 層玩法不變：不加 `Rigidbody`、不觸發重組。既有 PlayMode 測試跑第 1 層，必須照常通過。
- `HideNSeek.Core` 無 `UnityEngine` 參考；亂數走 `IRandom`；不寫手調補償，模型要講得清楚（使用者的物理原則）。
- 不手改 `.unity`；改 `GrayboxBootstrap`。測試擺放角色用 `MoveTo`。測試跑完不留靜態狀態。
- 時程數字：第一次 60 s（該層開始起）；第二次在第一次收攏完成後 120 s；計時只在 `IsSimulationRunning` 走，預警與移動不計入間隔。
- 房寬 13 m，縫 `SpreadGap` 4.4 m。UI 字串只用 Cubic 11 有的字（`TerminalThemePlayTests` 會掃）。
- 掉落：單人該層換新種子重來，道具全失（含鑰匙袋），血量傷勢與卡片保留，樓層數不變；雙人掉的人算出局，全員都因墜落出局才重來。
- 提交只在分支 `moving-rooms-1`（從 `moving-rooms-design` 開）。全程不推。

## Review Focus

1. 暫停（`Time.timeScale` 0）落在移動中：解除後從同一點繼續，房間不跳位。→ Task 5 `PausingMidMoveResumesWhereItWas`
2. 回合重置或換層落在移動中：新回合房間都在原位，舊 `RoomPlatform` 不再動。→ Task 5 `ResettingMidSpreadPutsEveryRoomHome`
3. 被鬼抓著時房間拉開，兩人在不同平台：抓握超過手臂距離就鬆手，不把人拖過深淵。→ Task 6 `AGripAcrossTheGapLetsGo`
4. 搬著箱子站在移動的房間：箱子跟著人，不被甩掉。→ Task 4 `ACarriedCrateRidesWithItsCarrier`
5. 挖掉格子的不規則地圖（第 3 層 3×5、carve 0.14）：拉開中心用實際房間的中心，每間房都走得開、彼此間距一致。→ Task 5 `EveryLayoutSpreadsEvenly`

---

### Task 1: 重組時程與運動規則（Core）

**Files:**
- Create: `Assets/Scripts/Core/Map/ReconfigSchedule.cs`, `Assets/Scripts/Core/Character/BalanceRules.cs`
- Test: `Assets/Tests/EditMode/ReconfigScheduleTests.cs`

**Interfaces — Produces:**
- `enum ReconfigPhase { Idle, Warning, Spreading, Holding, Closing }`
- `static class ReconfigRules`: `int CountFor(int floor)`（≤2 → 0，3–5 → 1，≥6 → 2）；常數 `FirstDelay` 60、`NextDelay` 120、`WarningSeconds` 10、`SpreadSeconds` 6、`HoldSeconds` 4、`CloseSeconds` 6、`SpreadGap` 4.4f、`RoomWidth` 13f、`RampUpSeconds` 0.8f、`DockSeconds` 0.4f
- `sealed class ReconfigSchedule(int floor)`：`Phase`、`int Done`、`void Tick(float dt)`、`float Spread01`（0 貼緊，1 全開）、`bool IsMoving`（Spreading/Closing）、`bool IsApart`（`Spread01 > 0`）
- `static float ReconfigRules.Travel01(float t, float seconds)`：梯形速度曲線，加速 `RampUpSeconds`、等速、在 `DockSeconds` 內減到 0；回傳 0..1
- `static class BalanceRules`：`float TopplingAccel(BodySpec body, float gravity)` = g × `StanceHalfWidth` / (`body.Height` × `CentreOfMassShare`)，常數 `StanceHalfWidth` 0.15 m、`CentreOfMassShare` 0.55（一個人站立時重心越出雙腳就要踏步，這是模型，寫在註解）

- [ ] **Step 1: 寫失敗測試**

```csharp
[Test] public void FloorsOneAndTwoNeverReconfigure() { Assert.AreEqual(0, ReconfigRules.CountFor(1)); Assert.AreEqual(0, ReconfigRules.CountFor(2)); Assert.AreEqual(1, ReconfigRules.CountFor(3)); Assert.AreEqual(1, ReconfigRules.CountFor(5)); Assert.AreEqual(2, ReconfigRules.CountFor(6)); }
[Test] public void TheFirstWarningStartsSoThatTheMoveBeginsAtOneMinute() // Tick 49.9 s: Idle; 50.1 s: Warning; 60.1 s: Spreading
[Test] public void TheSecondComesTwoMinutesAfterTheFirstHasClosed() // floor 6: after the first Closing ends, Idle for 110 s, then Warning; Done == 2 after it, and Idle for good
[Test] public void FloorThreeStopsAfterOne()
[Test] public void TravelStartsGentlyAndDocksHard() // Travel01(0)==0, Travel01(seconds)==1, monotonic; slope over the last DockSeconds step is larger per unit accel than over RampUp: peak decel = 2 x peak accel
[Test] public void ASurvivorTopplesAtAboutOneAndAHalfMetresPerSecondSquared() // TopplingAccel(Survivor, 9.81) within 1.3..1.8
```

- [ ] **Step 2: 跑測試確認失敗**

Run: `Unity -batchmode -nographics -projectPath "$(pwd)" -runTests -testPlatform EditMode -testFilter ReconfigScheduleTests -testResults results.xml`。Expected: 編譯失敗（型別不存在）。

- [ ] **Step 3: 實作上述介面**

`FirstDelay` 指移動開始的時間，所以預警在 50 s 開始。

- [ ] **Step 4: 跑測試確認通過**

- [ ] **Step 5: Commit** `feat: the schedule and motion of a floor's reconfiguration`

---

### Task 2: 每間房擁有自己的牆、門與家具

全樓層共用的結構改動，**不移動任何東西**，第 1 層玩法不變。

**Files:**
- Modify: `Assets/Scripts/Runtime/GrayboxBootstrap.cs`（`BuildHexWallEdge`、`BuildHexWallSegment`、`CreateMapWall`、`BuildHexDoorFrame`、`BuildBreachedOctagonalOpening`、門的建立 `:885-960`、`BuildGlobalTiledFloor`、`PlaceCoolingTower`、固定家具）
- Modify: `Assets/Scripts/Runtime/Door.cs`（`SetShutter`）
- Test: `Assets/Tests/PlayMode/RoomOwnershipPlayTests.cs`

**Interfaces — Produces:**
- 房間物件 `Room_q_r` 底下有它自己的 `Wall`、`MapWall`、`DoorPost`、`DoorBeam`、地板磚、`AnchoredProp`、門物件；動態物（`PhysicalProp` 有剛體者、角色）不在房間底下。
- `Room OwnerOf(Door)` 規則：門與其門框屬於 `RoomA`。
- `Door.SetShutter(bool closed)`：開在 `RoomB` 那側的擋板（無門那側拉開時的防護，見下）；靜止時關掉（無碰撞、不顯示）。

**做法（已定）：**
- 內部邊沒有門：兩側各一面 `WallThickness / 2` 的牆，各往自己房間內退四分之一厚，合起來就是今天那面牆的體積；裝飾照現有的 `WallVisualApplier` 分給各自那面。
- 外緣邊：維持一面整厚，屬於該房。
- 有門的邊：門、門柱、門楣屬於 `RoomA`；`RoomB` 只有開口兩旁的半厚牆，再加一塊擋板（`Door.SetShutter`）。**這是本計畫的新決定，見文末「要請使用者確認」。**
- 破門（breached）：倒地的門框屬於 `RoomA`，兩側都沒有擋板。
- 地板磚：`BuildGlobalTiledFloor` 的每塊磚掛到中心最近的房間。

- [ ] **Step 1: 寫失敗測試**

```csharp
[UnityTest] public IEnumerator EveryWallAndDoorBelongsToARoom() // no Wall, MapWall, DoorPost, DoorBeam or Door directly under Maze; each is under exactly one Room_*
[UnityTest] public IEnumerator AnInteriorWallIsTwoHalvesThatMeet() // for every geometric neighbour pair without a door: one Wall under each room, their outer faces 0.5 m apart and their inner faces touching (within 1 mm)
[UnityTest] public IEnumerator NothingCrossesAWallThatUsedTo() // a ray at 1 m height across each doorless interior edge hits a Wall
[UnityTest] public IEnumerator AnOpenShutterIsNothingAndAClosedOneIsAWall() // SetShutter(false): ray through the doorway passes the far side; SetShutter(true): a collider stops it
```

- [ ] **Step 2: 跑測試確認失敗**（`-testPlatform PlayMode -testFilter RoomOwnershipPlayTests`）

- [ ] **Step 3: 實作**

- [ ] **Step 4: 跑 `RoomOwnershipPlayTests`、`ClippingTests`、`BunkerDoorwayTests`、`DoorTests`、`MapDoorwayPlayTests`、`OniMeshClearancePlayTests`、`MapViewTests` 確認通過**

- [ ] **Step 5: Commit** `refactor: each room owns its walls, doors and fixtures`

---

### Task 3: 會動的房間平台

**Files:**
- Create: `Assets/Scripts/Runtime/RoomPlatform.cs`
- Modify: `Room.cs`、`GrayboxBootstrap.cs`（`StartFloor` 測試鉤子、加平台）、`Door.cs:278-330`、`:146-147`
- Modify: `Assets/Scripts/Runtime/Physics/PushHands.cs:188`（靜態判斷）
- Test: `Assets/Tests/PlayMode/RoomPlatformPlayTests.cs`

**Interfaces:**
- Consumes: Task 2 的房間階層。
- Produces:
  - `sealed class RoomPlatform : MonoBehaviour`：`Rigidbody Body`（kinematic，`Interpolate`）、`Vector3 Home`、`void MoveTo(Vector3 offset)`（在 `FixedUpdate` 以 `Rigidbody.MovePosition` 走到 `Home + offset`，同步 `Room.Center`）、`Vector3 Velocity`、`Vector3 Acceleration`（相鄰兩個物理步差分）、`void SnapHome()`
  - `Room.Platform`（可為 null）
  - `GrayboxBootstrap.StartFloor`（靜態 `int`，預設 1，同 `StartDifficulty` 的測試鉤子）；只有 `ReconfigRules.CountFor(floor) > 0` 的樓層才加平台
  - `Door.Hinge(i)`：門片鉸鏈的目前世界位置（由門的本地座標算，取代存死的 `Leaf.Hinge`）

**做法（已定）：** 門片剛體不放在房間底下（動態子物件不跟運動學父物件走，實作時用測試驗證），`HingeJoint.connectedBody` 設為所屬房間的 `Body`，`connectedAnchor` 用該剛體的本地座標；沒有平台的樓層維持 `null` 與世界座標。靜態判斷一律改成「沒有剛體或是運動學」：`PushHands.cs:188`。

- [ ] **Step 1: 寫失敗測試**

```csharp
[UnityTest] public IEnumerator FloorsWithoutReconfigurationHaveNoPlatforms() // StartFloor 1: every Room.Platform null
[UnityTest] public IEnumerator ARoomMovesWithAllItOwns() // StartFloor 3: MoveTo(5,0,0) over 1 s; Room.Center, a Wall and the Door.Midpoint all moved 5 m within 1 cm
[UnityTest] public IEnumerator ADoorStillSwingsOnItsMovingHinges() // while the room moves at 2 m/s a body pushes a leaf open: the leaf's hinge stays within 2 cm of Door.Hinge(0) and the angle passes 20 degrees
[UnityTest] public IEnumerator SnapHomePutsItBackExactly()
```

- [ ] **Step 2: 跑測試確認失敗**

- [ ] **Step 3: 實作**

- [ ] **Step 4: 跑測試確認通過**，再跑 `DoorHingePlayTests`、`DoorTests`、`OniPushDoorPlayTests`

- [ ] **Step 5: Commit** `feat: rooms on floors that reconfigure are moving platforms`

---

### Task 4: 站在平台上：腿相對腳下出力

**Files:**
- Modify: `Assets/Scripts/Runtime/Physics/RigidCharacter.cs`、`PlayerController.cs:408-445`、`OniController.cs:2345-2360`、`PropGrip.cs`
- Test: `Assets/Tests/PlayMode/RidingPlatformPlayTests.cs`

**Interfaces — Produces:**
- `static Vector3 RigidCharacter.GroundVelocity(Rigidbody body, CapsuleCollider capsule)`：往下短距離 `SphereCast`（`GrayboxLayers.Queries`），打到運動學剛體就回傳 `GetPointVelocity`，否則零；空中回傳零
- `PlayerController.GroundAcceleration`（`RoomPlatform.Acceleration`，沒站在平台上為零）

**做法（已定）：** `BodyMotion.LegForce(planar, legWanted + ground, ...)`，上限仍是 `TractionLimit`，所以加速度超過摩擦就真的滑。滑行（`SlideRules.Step`）與躺著的摩擦（`LyingFrictionForce`）都用相對於地面的速度計算。`RigidCharacter.StepUp` 用相對速度。動態物品靠 `PhysicsMaterial` 摩擦，不用改。平衡：站立時 `GroundAcceleration.magnitude > BalanceRules.TopplingAccel` 就呼叫既有 `PlayerController.Stagger`（站穩的玩家才算）。

- [ ] **Step 1: 寫失敗測試**

```csharp
[UnityTest] public IEnumerator ABodyStandingOnAMovingRoomRidesIt() // room accelerates to 2 m/s gently: the player's place in the room stays within 0.2 m after 3 s, input none
[UnityTest] public IEnumerator WalkingOnAMovingRoomIsWalkingInTheRoom() // input forward: speed against the room within 10% of the walk on a still floor
[UnityTest] public IEnumerator AHardStopUnbalancesAStander() // 2 m/s to 0 in 0.4 s (5 m/s^2): IsStaggered true
[UnityTest] public IEnumerator AGentleStartDoesNot() // 1 m/s^2: IsStaggered false
[UnityTest] public IEnumerator ACrateOnTheFloorRidesByFrictionAndSlidesOnAHardStop() // SmallCrate: rides the gentle start within 5 cm; moves against the room on a stop harder than mu g
[UnityTest] public IEnumerator ACarriedCrateRidesWithItsCarrier() // Carry mode, 2 m/s ride, hard stop: Grip.Mode stays Carry
[UnityTest] public IEnumerator AnOniStandingOnAMovingRoomRidesIt()
[UnityTest] public IEnumerator AStillFloorIsNoChange() // StartFloor 1: GroundVelocity zero, walking speed same as before
```

- [ ] **Step 2: 跑測試確認失敗**

- [ ] **Step 3: 實作**

- [ ] **Step 4: 跑測試確認通過**，再跑 `RigidPlayerPlayTests`、`RigidOniPlayTests`、`InertiaPlayTests`、`GrabJointPlayTests`、`PropGripPlayTests`

- [ ] **Step 5: Commit** `feat: bodies ride the room under their feet and feel its inertia`

---

### Task 5: 導演：預警、拉開、收攏

**Files:**
- Create: `Assets/Scripts/Runtime/ReconfigDirector.cs`
- Modify: `GrayboxGame.cs`（`Reconfig` 欄位、`ResetRound`）、`GrayboxBootstrap.cs`、`GrayboxAudio.cs`、`GrayboxHUD.cs`、`PlayerPressure.cs`、`OniController.cs:786`、`PlayerCameraBob`（呼叫既有 `Shake`）
- Test: `Assets/Tests/PlayMode/ReconfigDirectorPlayTests.cs`

**Interfaces:**
- Consumes: `ReconfigSchedule`、`RoomPlatform.MoveTo/SnapHome`、`Door.SetShutter`
- Produces: `GrayboxGame.Reconfig`（`ReconfigDirector`，可為 null）：`ReconfigPhase Phase`、`bool IsMoving`、`bool IsApart`、`void TriggerNow()`（測試鉤子，跳到 Warning）；`GrayboxAudio.PlayReconfigAlarm()`、`SetRoomsMoving(bool)`（移動聲迴圈）、`PlayRoomDock()`（程序合成）

**做法（已定）：**
- 每間房的位移 = `(Home − 所有房間 Home 的平均) × SpreadGap / RoomWidth × Travel01`；中心隨實際房間算，所以不規則地圖也成立。
- 只在 `IsSimulationRunning` 時 `Tick`；`Closing` 結束時 `SnapHome`。
- 預警開始時播 `PlayReconfigAlarm`、單人 HUD 低處一行琥珀色 `警告：樓層重組` 字樣、輕微 `Shake`；移動中持續 `Shake`，定位時 `PlayRoomDock` 加一下 `PlayerController.Jolt`。
- `IsApart` 時擋板關上（`Door.SetShutter(true)`），收攏完成才打開；門不上鎖。
- `IsApart` 時 `PlayerPressure` 不走計時、`RoomHazard` 維持狀態；鬼的 `OniController` 在 `IsApart` 時不規劃、`legWanted` 為零（站穩，由 Task 4 帶著走）。
- 重設回合、換層時 `SnapHome` 全部並重建時程。

- [ ] **Step 1: 寫失敗測試**

```csharp
[UnityTest] public IEnumerator FloorThreeSpreadsAtAMinuteAndComesBackExactly() // TriggerNow; at Holding every neighbouring room pair's gap is 4.4 m +-0.05; after Closing every Room.Center == Home within 1 mm
[UnityTest] public IEnumerator FloorOneHasNoDirector() // StartFloor 1: Reconfig null
[UnityTest] public IEnumerator EveryLayoutSpreadsEvenly() // seeds x 5 at StartFloor 3 (3x5 and 4x4 with carved rooms): all neighbour gaps 4.4 m +-0.05
[UnityTest] public IEnumerator PausingMidMoveResumesWhereItWas() // SetPaused mid Spreading: Center unchanged over 1 s real time; resumes and completes
[UnityTest] public IEnumerator ResettingMidSpreadPutsEveryRoomHome() // ResetRound during Spreading: Phase Idle, Center == Home
[UnityTest] public IEnumerator TheShutterIsShutWhileApartAndTheSpikesWait() // IsApart: B side collider on, PlayerPressure stay clock unchanged over 2 s; after closing shutter off, clock runs
[UnityTest] public IEnumerator AnOniStandsStillOnItsRoomWhileApart() // its offset from its room's centre changes < 0.3 m during the whole move
[UnityTest] public IEnumerator TheTimeBetweenDoesNotCountTheMove() // floor 6: second Warning starts 110 s of simulation after first Closing ended
```

- [ ] **Step 2: 跑測試確認失敗**

- [ ] **Step 3: 實作**

- [ ] **Step 4: 跑測試確認通過**

- [ ] **Step 5: Commit** `feat: from floor three the floor warns, spreads apart and closes again`

---

### Task 6: 墜落

**Files:**
- Create: `Assets/Scripts/Core/Map/AbyssRules.cs`
- Modify: `GrayboxGame.cs`、`RunState.cs`、`FloorStats.cs`、`FloorMetricsCsv.cs`、`PlayerController.cs` 或 `PlayerRig.cs`、`PlayerGrab.cs`、`OniController.cs`、`PhysicalProp.cs`、`PlayerInventory.cs`
- Test: `Assets/Tests/EditMode/RunStateRerollTests.cs`、`Assets/Tests/PlayMode/FallingPlayTests.cs`

**Interfaces — Produces:**
- `AbyssRules.FallY` −6f、`OniRespawnSeconds` 10f
- `FloorOutcome.Fell`、`FloorStats.Falls`（CSV 新欄位 `falls`，新欄位開新檔，比照 v3 的做法改 v4）
- `RunState.RerollFloor(ulong seed)`：同樓層數的新 `FloorState`，卡片、難度、`EscapesCount` 不變
- `PlayerInventory.ClearAll()`：腰帶與鑰匙袋全清
- `GrayboxGame.PlayerFell(PlayerRig rig)`、`bool RestartFloorAfterFall()`

**做法（已定）：**
- 角色的 `PhysicalPosition.y < FallY`：玩家呼叫 `PlayerFell`。單人：畫面切黑，`FinishFloor(FloorOutcome.Fell)`、`RerollFloor`、`RebuildFloor`、`ClearAll`；血量與傷勢沿用當下，不走失敗畫面，不算 `Flow.End`。雙人：走 `OnPlayerDown(rig, "墜入深淵")`，記下「因墜落出局」；全員都因墜落出局才重來並清兩人的道具，否則照 `CoopRound` 的結果。
- 被抓著時，`PlayerGrab` 的握距超過 `BodySpec.ArmReach` 就鬆手（兩人分屬不同平台時會發生）。
- 鬼 `y < FallY`：停用身體，`OniRespawnSeconds` 後從離所有玩家最遠的房間中心回來，並 `ResetOni`。
- 動態物品 `y < FallY`：從 `RoomMap` 除名並銷毀，`ResetToSpawn` 不再救回。

- [ ] **Step 1: 寫失敗測試**

```csharp
// EditMode
[Test] public void RerollingKeepsTheFloorAndTheCardsAndChangesTheSeed()
// PlayMode
[UnityTest] public IEnumerator WalkingOutOfAnOpenDoorWhileApartFalls() // TriggerNow, wait Holding, player pushes a leaf from RoomA's side and walks on: y < FallY within 4 s
[UnityTest] public IEnumerator AFallRebuildsTheFloorWithADifferentMapAndNoItems() // items in slots and key pouch: all gone; Run.CurrentFloor same; ActiveCards same; HP same as at the fall; Flow.Phase Playing; FloorSeed differs; Flow never Over
[UnityTest] public IEnumerator AFallIsCountedInTheFloorRow() // one CSV row with outcome Fell and falls 1
[UnityTest] public IEnumerator InTwoPlayersOneFallingIsOutAndTheOtherPlaysOn()
[UnityTest] public IEnumerator InTwoPlayersBothFallingRestartsTheFloor()
[UnityTest] public IEnumerator AGripAcrossTheGapLetsGo() // oni holds a player across a door edge; apart: IsBusy false before the distance exceeds reach + 0.3 m; no one is pulled over the gap
[UnityTest] public IEnumerator AnOniPushedOutFallsAndComesBack() // MoveTo over a gap: disabled, then back standing in a room after 10 s
[UnityTest] public IEnumerator ACrateOverTheGapFallsAndIsGone()
```

- [ ] **Step 2: 跑測試確認失敗**

- [ ] **Step 3: 實作**

- [ ] **Step 4: 跑測試確認通過**

- [ ] **Step 5: Commit** `feat: falling into the abyss restarts the floor on a new map with nothing in hand`

---

### Task 7: 文件、全測試、Mac 版

**Files:** `CLAUDE.md`、`.opencode/skills/unity-graybox/SKILL.md`、`docs/design/decisions.md`（新增 D-075，狀態「草案，待使用者試玩確認」）、`docs/design/backlog.md`

- [ ] **Step 1:** 更新文件：架構段落加「每房自有牆門」「`RoomPlatform`」「`ReconfigDirector`」「墜落」。
- [ ] **Step 2:** 重建場景，`git diff` 只有 ID 變動的話 `git checkout Assets/Scenes/Graybox.unity`。
- [ ] **Step 3:** 跑 EditMode 全部與 PlayMode 全部**兩次**。Expected: 兩次都 0 失敗；有失敗就 `BLOCKED:`，附 `HIDENSEEK_SEED`。
- [ ] **Step 4:** 建 Mac 版：`-executeMethod HideNSeek.EditorTools.GrayboxMacBuilder.Build`，確認 `Result: Success`。
- [ ] **Step 5:** 錄第 3 層一次重組的第一人稱與俯視影片（比照 `PlayerBarricadeRecordingTests`，新增 explicit `RecordReconfiguration`），放進交付訊息給使用者看。
- [ ] **Step 6: Commit** `docs: the floor's reconfiguration`

---

## 要請使用者確認

**有門的邊，沒有門的那一側要怎麼辦？** 每條邊只有一扇門，拉開時門跟著 `RoomA` 走，`RoomB` 那側就是一個開口。本計畫的預設是：`RoomB` 開口在拉開期間由擋板封住，所以只有 `RoomA` 那側推門會掉下去。另一個做法是不封，走出去就掉，更危險也更省事。計畫 2 改成每房自有門之後，這個問題還會再調整一次。
