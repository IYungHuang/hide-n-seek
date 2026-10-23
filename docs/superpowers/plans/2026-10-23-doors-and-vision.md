# 真的門與視野 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 把房間之間的開放缺口換成會擋視線、會發聲、可窺看的雙向擺盪門，並讓魔王有朝向與視野扇形，不再同房間自動發現玩家。

**Architecture:** 規則（視野扇形數學、門的開啟模型、`OniBrain` 感知變更）放 `HideNSeek.Core` 純 C#，先寫測試。Runtime 層只負責量測與呈現：門扇幾何（擋視線但不擋移動）、推門偵測、噪音記錄、魔王的朝向與掃視、玩家窺看。

**Tech Stack:** Unity 6000.3.10f1（Built-in RP、舊 Input Manager）、C#、NUnit（EditMode 與 PlayMode）。

**Spec:** `docs/superpowers/specs/2026-10-23-doors-and-vision-design.md`（含「審查後補充的決定」一節，兩節都是需求）。

## Global Constraints

- 規則放 `Assets/Scripts/Core`（`noEngineReferences`，不可引用 `UnityEngine`），亂數走 `IRandom`。
- 洞口寬度 1.8；窺看角度 8 度；門最大擺盪角約 90 度；窺看鍵 `E`；魔王視野扇形 120 度（半角 60）、距離 32；近身感知 1.5。
- 推門噪音：走路 0.1、跑步 0.35、衝刺 1.0；窺看噪音 0.05。聽力三級維持安靜 5、有聲 16、大聲 26，聽覺不受牆或門阻擋。
- 門扇碰撞體平常只擋視線、不擋移動；**只有被阻擋物卡住時**才暫時變成會擋移動的實體（推門者已在門扇掃過範圍內時不切換，避免夾人）。推門者短暫減速：倍率 0.6、約 0.35 秒（`DoorDefinition`）。魔王遇到卡住的門被減速到 0.25 倍，不被實體擋住。
- 魔王仍以房間圖尋路，所有相鄰房間共用的邊都是門。
- 魔王「不得閒置」不變量：唯一允許不前進的情況是 `Scan == true` 的短暫掃視。
- 每次改完要重新打包 Mac app 並告知使用者；遊戲內測試未做的部分要明說。
- 灰盒美術，不引入外部素材。慢速 PlayMode 測試要加 `[Timeout]` 並在報告中註明耗時。

## Review Focus

1. 玩家站在門洞中央時門正在擺盪：玩家不能被卡住或彈開（對應反目標）。
2. 魔王追人穿過門：不能停在門前，也不能因視野扇形沒有目標而閒置。
3. 玩家與魔王同時從門的兩側推：門的角度與噪音不能抖動或重複觸發。
4. 玩家窺看時魔王在同一道門推開：窺看狀態要正確結束，不能讓門卡在 8 度。
5. 回合重置（`ResetRound`）：所有門關閉、噪音記錄清空、玩家窺看狀態解除。
6. 門另一側站著玩家或魔王：門只能開到碰到他為止、推門者被擋住；阻擋物走開後門能完全打開；推門者本人站在門扇掃過範圍內時，門不能切成實體把人夾住。
7. 魔王恰好在玩家背後 1.2 公尺：近身感知要成立；在背後 3 公尺且玩家走路：不應發現。

---

## File Structure

| 檔案 | 責任 |
|---|---|
| `Assets/Scripts/Core/Ai/VisionCone.cs`（新） | 扇形視野的純數學 |
| `Assets/Scripts/Core/Ai/OniTypes.cs`（改） | 新增 `DoorNoise`、`OniIntent.Scan`、視野相關 `OniTuning` |
| `Assets/Scripts/Core/Ai/OniBrain.cs`（改） | 移除同房間自動發現；近身感知；門噪音；掃視 |
| `Assets/Scripts/Core/Doors/SwingDoor.cs`（新） | 門的開啟角度模型與噪音 |
| `Assets/Scripts/Core/Input/IPlayerInput.cs`、`Runtime/KeyboardMouseInput.cs`（改） | 新增 `Peek` |
| `Assets/Scripts/Runtime/IDoorBody.cs`（新） | 能推門的物體（玩家、魔王）的介面 |
| `Assets/Scripts/Runtime/Door.cs`（新） | 門的 MonoBehaviour：門扇幾何、推門偵測、噪音回報 |
| `Assets/Scripts/Runtime/DoorNoiseLog.cs`（新） | 近期門噪音的暫存 |
| `Assets/Scripts/Runtime/PlayerPeek.cs`（新） | 玩家窺看：找最近的門、保持門縫 |
| `Assets/Scripts/Runtime/GrayboxBootstrap.cs`（改） | 洞口變窄、建立門、接線 |
| `Assets/Scripts/Runtime/OniController.cs`、`PlayerController.cs`、`RoomMap.cs`、`GrayboxGame.cs`（改） | 視野量測、掃視、推門、重置 |
| `Assets/Tests/EditMode/*`、`Assets/Tests/PlayMode/*` | 各任務的測試 |

---

### Task 1: VisionCone（Core 數學）

**Files:**
- Create: `Assets/Scripts/Core/Ai/VisionCone.cs`
- Test: `Assets/Tests/EditMode/VisionConeTests.cs`

**Interfaces:**
- Produces: `public static class VisionCone { public static bool Contains(float originX, float originZ, float facingX, float facingZ, float targetX, float targetZ, float halfAngleDegrees, float range); }` 在 XZ 平面判斷；距離超過 `range` 為 false；目標與原點重合為 true；朝向零向量為 false。

- [ ] **Step 1: 寫失敗測試** `VisionConeTests`：朝 +Z、半角 60、距離 32，目標在 (0,10) 為 true、(0,40) 為 false（超距）、(0,-5) 為 false（背後）、(10,10) 為 true（45 度內）、(10,3) 為 false（約 73 度）、剛好 60 度邊界為 true；朝向零向量為 false。
- [ ] **Step 2: 執行確認失敗**（EditMode，`-testFilter VisionConeTests`），預期編譯失敗或測試失敗。
- [ ] **Step 3: 實作** `VisionCone.Contains`。以朝向與目標向量的夾角餘弦與 `cos(halfAngle)` 比較。
- [ ] **Step 4: 執行確認通過。**
- [ ] **Step 5: Commit** `git add Assets/Scripts/Core/Ai/VisionCone* Assets/Tests/EditMode/VisionConeTests*`，訊息 `Add VisionCone math`。

---

### Task 2: OniBrain 感知變更（視野、近身、門噪音、掃視）

**Files:**
- Modify: `Assets/Scripts/Core/Ai/OniTypes.cs`、`Assets/Scripts/Core/Ai/OniBrain.cs`
- Modify: `Assets/Tests/EditMode/OniBrainTests.cs`

**Interfaces:**
- Consumes: 現有 `PlayerObservation`（`Visible` 現在由轉接層以視野扇形加遮擋判斷；Core 不計算）。
- Produces:
  - `public struct DoorNoise { public RoomId RoomA; public RoomId RoomB; public float Loudness; public float Distance; }`
  - `OniIntent.Scan`（`bool`）
  - `OniTuning`：`CloseSenseRange = 1.5f`、`VisionHalfAngleDegrees = 60f`、`VisionRange = 32f`、`ScanSeconds = 1.5f`
  - `OniBrain.Tick(float deltaTime, RoomId oniRoom, IReadOnlyList<PlayerObservation> players, IReadOnlyList<DoorNoise> doorNoises)`；原本三參數版本保留，等於傳入空清單。

- [ ] **Step 1: 寫失敗測試**（`OniBrainTests`）：
  - `SamePlaceButBehindAndQuietIsNotSensed`：玩家同房間、不可見、距離 6、走路（`NoiseLevel` 0.1、`MovingRecently` false）→ 狀態 `Patrol`。
  - `CloseBehindIsSensedWithinCloseRange`：同上但距離 1.2 → 狀態 `Chase`。
  - `QuietNearbyInSameRoomIsStillHeard`：同房間距離 3、靜止（`NoiseLevel` 0.05）→ 被聽到（至少 `Investigate`）。這是維持「聽覺三級不變」的回歸測試。
  - `LoudDoorNoiseSendsOniToTheFarSideRoom`：魔王在 (0,0)，`DoorNoise{RoomA=(0,0),RoomB=(1,0),Loudness=1,Distance=20}` → `Investigate`，`NextRoom == (1,0)`。
  - `QuietDoorNoiseFarAwayIsIgnored`：`Loudness=0.05,Distance=12` → `Patrol`。
  - `ArrivingAtASearchGoalScansBeforeMovingOn`：調查狀態抵達目標後 `Scan == true` 約 1.5 秒（15 個 0.1 秒 tick），之後 `Scan == false` 且 `NextRoom != oniRoom`。
  - 改寫既有斷言：`NeverIdles...` 與 `ReachingPredictedRoom...` 等「不得閒置」斷言改為 `PursueDirect || Scan || NextRoom != at`；`PlayerInSameRoomIsPursuedDirectly` 改為玩家 `Visible = true`。
- [ ] **Step 2: 執行確認失敗。**
- [ ] **Step 3: 實作。** `IsSensed` 改為 `Visible || IsHeard || IsNearbyMovement || Distance <= CloseSenseRange`（不再含 `IsSameRoom`）。`Decide` 進入 Chase 的條件移除 `IsSameRoom`。`PursueDirect` 條件保留「同房間」或「可見且 10 以內」，但只在狀態已是 Chase 時成立。`IsHeard` 內部的同房間判斷保留。門噪音：以現有三級聽力（`Loudness >= 1` 用大聲範圍、`>= 0.2` 用有聲、否則安靜）比對 `Distance`；聽到且沒有玩家被感知時，進入 `Investigate`，目標為門兩側中不是魔王所在房間的那一個（兩個都不是時取路徑較短者），並以 `BeginSearch` 開始。掃視：`Investigate` 抵達目標時設 `scanUntil = clock + ScanSeconds`，期間 `Scan = true`、不改目標。
- [ ] **Step 4: 執行 EditMode 全部測試確認通過**（預期原有 50 加新增皆通過）。
- [ ] **Step 5: Commit** `Make oni sensing vision-based and add door noise and scanning`。

---

### Task 3: SwingDoor（Core 門模型）

**Files:**
- Create: `Assets/Scripts/Core/Doors/SwingDoor.cs`
- Test: `Assets/Tests/EditMode/SwingDoorTests.cs`

**Interfaces:**
- Produces:
  - `[Serializable] public sealed class DoorDefinition { float OpeningWidth = 1.8f; float MaxAngle = 90f; float OpenSpeed = 240f; float CloseSpeed = 120f; float PeekAngle = 8f; float PeekNoise = 0.05f; float NoiseThresholdAngle = 12f; }`
  - `DoorDefinition` 另含 `PushDragMultiplier = 0.6f`、`PushDragSeconds = 0.35f`。
  - `public struct DoorPush { public int Side; public float Loudness; }`（`Side` 為推的人所在的一側，-1、0、1；0 表示沒人推）
  - `public sealed class SwingDoor { SwingDoor(DoorDefinition definition); float Angle { get; } /*帶號角度，門朝推者的另一側擺盪*/ bool IsClosed { get; } bool IsJammed { get; } /*目標角度被 maxOpenAngle 截斷*/ void Tick(float deltaTime, DoorPush push, int peekSide, float maxOpenAngle); bool TryTakeNoise(out float loudness); void Reset(); }`（`maxOpenAngle` 為不碰到阻擋物時允許的最大絕對角度，無阻擋傳 `MaxAngle`）
  - `public static class DoorGeometry { public static float MaxClearAngle(float hingeX, float hingeZ, float closedDirX, float closedDirZ, float leafLength, float obstacleX, float obstacleZ, float obstacleRadius, int swingSign, float maxAngle); }` 回傳門扇朝 `swingSign` 方向擺盪、在碰到圓形阻擋物之前能開的最大角度（度）；阻擋物夠不到門扇則回傳 `maxAngle`。

- [ ] **Step 1: 寫失敗測試**（`SwingDoorTests`）：
  - 無人推時保持 `IsClosed`。
  - 從 `Side = +1` 推，0.5 秒內角度為負且 `abs` 接近 90；從 `Side = -1` 推則角度為正。
  - 放開後以 `CloseSpeed` 回彈到 `IsClosed`（約 0.75 秒）。
  - 推門越過 `NoiseThresholdAngle` 時，`TryTakeNoise` 恰好回傳一次 true 並帶 `Loudness`；繼續推或持續開著不重複。
  - 窺看（`peekSide = +1`，無推）穩定在 `abs(Angle) == 8` 左右，噪音只回報 `PeekNoise` 一次。
  - 兩側同時推：結果角度穩定（不抖動，後到者不覆蓋已開的方向，或以明確規則取其一，測試固定該規則）。
  - 推優先於窺看；`Reset()` 後 `IsClosed` 且無待取噪音。
  - `maxOpenAngle = 30` 時角度停在 30 且 `IsJammed`；放寬後繼續開到 90 且 `IsJammed` 為 false。
  - `DoorGeometryTests`：阻擋物在門扇正前方 0.5 公尺、半徑 0.3 → 回傳小於 90；遠離門扇 → 回傳 90；在門的反側 → 回傳 90；阻擋物緊貼鉸鏈 → 回傳接近 0 而不是負數。
- [ ] **Step 2: 執行確認失敗。**
- [ ] **Step 3: 實作** `SwingDoor`。目標角度：有推為 `-Side * MaxAngle`，否則有窺看為 `-peekSide * PeekAngle`，否則 0；以 `OpenSpeed`（增大）或 `CloseSpeed`（減小）逼近。
- [ ] **Step 4: 執行確認通過。**
- [ ] **Step 5: Commit** `Add SwingDoor model`。

---

### Task 4: 門的 Runtime 與場景建立

**Files:**
- Create: `Assets/Scripts/Runtime/IDoorBody.cs`、`Door.cs`、`DoorNoiseLog.cs`
- Modify: `GrayboxBootstrap.cs`（`DoorWidth`、`BuildHexWallEdge`、`BuildHexDoorFrame` 附近）、`RoomMap.cs`、`PlayerController.cs`、`OniController.cs`、`GrayboxGame.cs`
- Test: `Assets/Tests/PlayMode/DoorTests.cs`

**Interfaces:**
- Consumes: Task 3 的 `SwingDoor`、`DoorPush`、`DoorDefinition`。
- Produces:
  - `public interface IDoorBody { Vector3 Position { get; } Vector3 Velocity { get; } float PushLoudness { get; } float Radius { get; } void ApplyPushDrag(float speedMultiplier, float seconds); }`；`PlayerController` 實作（`PushLoudness` = `NoiseLevel`，半徑 0.35，速度由位移估計；減速倍率併入移動速度）；`OniController` 實作（巡邏 0.35，追逐 1.0，半徑 0.45；被卡住的門另外減速到 0.25）。
  - `public sealed class DoorNoiseLog { void Add(RoomId a, RoomId b, float loudness, Vector3 position); void Collect(Vector3 listener, List<DoorNoise> into); void Clear(); }`，事件保留約 0.5 秒。
  - `public class Door : MonoBehaviour { RoomId RoomA, RoomB; SwingDoor Model; bool IsJammed => Model.IsJammed; void Setup(DoorDefinition def, RoomId a, RoomId b, IReadOnlyList<IDoorBody> bodies, DoorNoiseLog log); void ForceClose(); void SetPeek(int side, bool on); }`。每幀：對推門者以外的每個 `IDoorBody` 用 `DoorGeometry.MaxClearAngle` 取最小值傳給 `SwingDoor.Tick`；推門時對推門者呼叫 `ApplyPushDrag`；`IsJammed` 時把門扇切到「擋移動」圖層（Default），解除或推門者已在掃過範圍內時切回 `LeafLayer`。
  - `RoomMap.Doors`（`IReadOnlyList<Door>`）。
  - 門扇所在圖層常數 `Door.LeafLayer = 6`；啟動時 `Physics.IgnoreLayerCollision(LeafLayer, 0)`，使門扇不擋 `CharacterController`，但射線與 `Linecast` 仍會打到。
- 洞口寬度：`GrayboxBootstrap.DoorWidth = 1.8f`。每條共用邊建立兩片門扇（高度 `WallHeight - 0.3`，轉軸在兩側門柱），兩片同向、遠離推者擺盪；推門偵測為「物體距門中點 1.0 內，且速度朝向門」。

- [ ] **Step 1: 寫失敗的 PlayMode 測試**（`DoorTests`，載入 `Graybox` 場景，停用魔王，用 `ScriptedPlayerInput` 驅動）：
  - `ClosedDoorBlocksLinecastButNotMovement`：門關著時，隔著門的兩個房間中心之間 `Physics.Linecast`（眼睛高度）會打到門扇；玩家走過門中點不被擋，且過程不卡住。
  - `WalkingIntoDoorOpensItAndLetsLinecastThrough`：玩家走向門，門角度超過 45 度後視線穿透；走過去後回彈到關閉。
  - `PushingDoorAddsOneNoiseEventWithGaitLoudness`：`DoorNoiseLog` 只多一筆，音量依檔位（走路 0.1、衝刺 1.0）。
  - `StandingInTheDoorwayNeverTrapsThePlayer`（Review Focus 1）：玩家站在門洞中央並來回推動，位置仍可自由移動。
  - `ResetRoundClosesAllDoors`（Review Focus 5）。
  - `OpeningWidthIsNarrow`：兩側門柱內緣距離約 1.8。
  - `PushingADoorSlowsThePusherBriefly`：推開門後約 0.35 秒內速度約為 0.6 倍，之後恢復。
  - `ObstacleBehindADoorJamsItAndBlocksThePusher`：門另一側站著一個 `IDoorBody`（測試用替身），玩家推門 → 角度停在小於 90、`IsJammed`、玩家被擋在門外；替身移開 → 門完全打開、玩家通過。
  - `DoorNeverSolidifiesAroundAPusherInsideTheSwingArea`：推門者已站在門扇掃過範圍內時不切成實體，玩家仍能自由移動。
- [ ] **Step 2: 執行確認失敗。**
- [ ] **Step 3: 實作** 上述 Interfaces。`GrayboxGame.ResetRound` 呼叫所有門的 `ForceClose()` 並 `DoorNoiseLog.Clear()`。`Bootstrap` 在 `BuildWalls` 內為每條有門的邊建立 `Door`（已有 `builtEdges` 去重），並在建好玩家與魔王後呼叫 `Door.Setup`。
- [ ] **Step 4: 執行確認通過**，並重跑全部既有 PlayMode 測試（魔王測試此時可能因視野未實作而失敗，列在 Task 5 處理；此步只要求 Door 測試與玩家測試通過）。
- [ ] **Step 5: Commit** `Add swinging doors that block sight but not movement`。

---

### Task 5: 魔王視野量測、朝向與掃視、推門

**Files:**
- Modify: `Assets/Scripts/Runtime/OniController.cs`
- Test: `Assets/Tests/PlayMode/OniVisionTests.cs`；改寫或移除 `Assets/Tests/PlayMode/OniChaseTests.cs` 中仰賴「同房間一定發現」的測試

**Interfaces:**
- Consumes: Task 1 `VisionCone.Contains`；Task 2 `OniBrain.Tick(..., doorNoises)`、`OniIntent.Scan`；Task 4 `DoorNoiseLog.Collect`、`IDoorBody`。
- `OniController` 以 `VisionCone.Contains(...)`（眼睛位置、`transform.forward`、`OniTuning` 的半角與距離）加 `Physics.Linecast`（眼睛到玩家頭部，遇牆或門扇為被擋）計算 `Visible`，視線每 0.1 秒更新一次。`Scan` 時以原朝向為中心左右各 60 度、約 90 度/秒來回轉頭。每幀把 `DoorNoiseLog.Collect(transform.position, list)` 的結果傳給 `brain.Tick`。

- [ ] **Step 1: 寫失敗的 PlayMode 測試**（`OniVisionTests`）：
  - `OniBehindPlayerDoesNotSeeWalkingPlayer`（Review Focus 6）：魔王面向遠離玩家，玩家走路、距離 4 公尺同房間 → 5 秒內不受傷、魔王未進入 Chase。
  - `OniNoticesPlayerWithinCloseRangeEvenFromBehind`：距離 1.2 → 被抓。
  - `OniFacingPlayerInSameRoomChasesAndCatches`：魔王面向玩家、距離 6 → 受傷。
  - `ClosedDoorBlocksOniSightButNotHearing`：玩家在門另一側，衝刺 → 魔王會前往調查；走路 → 不會。
  - `OniCrossesTheDoorWhileChasing`（Review Focus 2）：追逐穿過門不停滯，10 秒內抓到玩家。
  - `OniNeverIdlesExceptWhileScanning`：以固定幀率跑 60 秒隨機位置，魔王位置不動超過 2 秒且非掃視為失敗。
- [ ] **Step 2: 執行確認失敗。**
- [ ] **Step 3: 實作** 上述轉接邏輯，並讓 `OniController` 實作 `IDoorBody` 並登錄到門的 `bodies`。
- [ ] **Step 4: 執行 EditMode 與全部 PlayMode 確認通過**；舊的「安靜玩家在相鄰房間一定被抓」長測試改為「玩家可見時被抓」，並保留 `[Timeout]`。
- [ ] **Step 5: Commit** `Give the oni a vision cone, scanning, and door pushing`。

---

### Task 6: 玩家窺看

**Files:**
- Create: `Assets/Scripts/Runtime/PlayerPeek.cs`
- Modify: `Assets/Scripts/Core/Input/IPlayerInput.cs`（`PlayerInputFrame.Peek`）、`KeyboardMouseInput.cs`（`KeyCode.E`）、`PlayerController.cs`（窺看時檔位限制為走路）、`GrayboxBootstrap.cs`（接線）
- Test: `Assets/Tests/PlayMode/PeekTests.cs`

**Interfaces:**
- Consumes: Task 4 `Door.SetPeek(int side, bool on)`、`RoomMap.Doors`。
- Produces: `PlayerPeek.IsPeeking`；`PlayerController` 在 `IsPeeking` 時把檔位上限壓到 `Gait.Walk`。條件：離門中點 ≤ 1.5 公尺，且面向門中點的夾角 ≤ 45 度，才能開始窺看；離開範圍或放開 `E` 即結束。

- [ ] **Step 1: 寫失敗的 PlayMode 測試**（`PeekTests`）：
  - `HoldingPeekOpensAnEightDegreeCrack`：靠近門按住 `Peek`，門角度約 8 度；放開後關閉。
  - `PeekingForbidsSprint`：窺看期間 `CurrentGait` 不會是 Sprint。
  - `PeekCrackLetsALinecastThroughOnlyWhenAligned`：正對縫的射線穿透，偏離的被擋。
  - `OniFacingTheCrackSeesThePeekingPlayer`：魔王在另一側正對縫且面對面 → 進入 Chase；魔王背對 → 不會。
  - `PeekEndsIfTheOniPushesTheDoor`（Review Focus 4）：魔王推開同一道門後，窺看狀態結束且門之後正常回彈。
  - `PeekAbsentOutOfRangeOrNotFacing`：距離 2 公尺或背對門時按 `Peek` 無效。
- [ ] **Step 2: 執行確認失敗。**
- [ ] **Step 3: 實作** 以上介面。
- [ ] **Step 4: 執行確認通過。**
- [ ] **Step 5: Commit** `Add active door peeking`。

---

### Task 7: 整合、文件與打包

**Files:**
- Modify: `docs/design/decisions.md`、`docs/design/backlog.md`、`README.md`、`CLAUDE.md`、`.opencode/skills/unity-graybox/SKILL.md`、`Assets/Scripts/Runtime/GrayboxHUD.cs`（操作說明加 `E` 窺看）

- [ ] **Step 1: 跑全部 EditMode 與 PlayMode 測試**，記錄各自耗時與結果。
- [ ] **Step 2: 更新文件**：`decisions.md` 新增 D-026（真的門與擺盪門）、D-027（魔王視野）；`backlog.md` 將 B-002 拆成「門與視野（完成）」與「信念地圖與埋伏（待做）」；README 操作與目前狀態；CLAUDE.md 的 Assets/Scripts 結構、圖層 6、門與視野規則；技能文件的 Gameplay contracts。
- [ ] **Step 3: 重新打包 Mac app**（`GrayboxMacBuilder.Build`），確認 `Build Finished, Result: Success`，並確認 app 內 DLL 時間戳為新。
- [ ] **Step 4: 向使用者報告**：通過與未通過的測試、未實機驗證的項目、需試玩的重點（門的手感、窺看、魔王背對看不到）。
- [ ] **Step 5: Commit**（使用者核准後再推送）`Document doors and vision`。
