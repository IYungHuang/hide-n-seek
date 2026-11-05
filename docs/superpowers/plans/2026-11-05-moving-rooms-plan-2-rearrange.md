# 移動房間 — 計畫 2：房間真的換位

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans (this project runs one implementer per the user's workflow: on any problem stop with `BLOCKED:` + options + recommendation). Steps use checkbox (`- [ ]`) syntax.

**Goal:** 第 3 層起，整層拉開後房間真的旋轉、繞環、滑進空格，收攏時門對上新鄰居，玩家走得到出口，地圖真的不一樣了。

**Architecture:** `RoomId` 從此只代表「房間是誰」，建圖時等於它最初的格子；新的 Core `FloorArrangement` 記每間房現在在哪一格、轉了幾個 60°，每房自己的門列在 `RoomDoors`，`ArrangedLayout`（一個 `IMapLayout`）從這兩者算出誰通誰。實體上每間房每條邊有固定的三段牆（左、右、中間的「塞子」）和最多一扇門，收攏時依計算結果開關。規則在 Core，移動與物理在 Runtime。

**Tech Stack:** Unity 6000.3.10f1，Built-in RP，NUnit EditMode / PlayMode。

**Spec:** `docs/superpowers/specs/2026-11-04-moving-rooms-design.md`；接在計畫 1（`2026-11-04-moving-rooms-plan-1-spread-and-fall.md`）之後。

## 計畫 2 不做的事

- 鬼的認知地圖（計畫 3）。**本計畫結束時鬼讀的是真實新地圖，等於知道新配置**，這是規格列的失敗樣子之一，要到計畫 3 才解決。鬼的信念地圖以 `RoomId` 為鍵，所以「它記得的房間」會跟著房間移動，不用清。
- 配置道具（計畫 4）。

## 使用者已同意的三點（2026-11-05，「照做，開工」）

1. **第 3 層起沒有破門**（牆上破洞＋倒地門框）。破洞 3.6 m 寬，對面的開口只有 2.3 m，換位後對不起來。建議先拿掉，要保留就得讓每條邊都能開 3.6 m 的洞。第 1–2 層不變。
2. **有低矮通道（`PassageInfo`）的房間可以換位，不旋轉**：通道資料和格子都是沿世界軸算的，旋轉要另外重寫。
3. **人和鬼跟著房間轉**：站在旋轉的房間上，身體朝向也轉 60°（腳帶著身體），第一人稱視角會跟著轉。這是物理上正確的，但可能會暈；做完先給你看。

## Global Constraints

- 第 1、2 層玩法不變：不加 `Rigidbody`、不重組；門數、門的種類、位置與今天相同。既有 PlayMode 測試跑第 1 層，必須照常通過。
- 第 3 層起每一側有門的機率 42%（`RoomDoorPlanner.DoorChance` 0.42），一條邊任一側有門就開，兩側都沒有才是牆。
- 收攏後所有房間都走得到出口，不通就在斷開處多開一扇普通擺動門。只保證玩家，不保證鬼。
- 特殊門（單向閘、捲門、防爆門）跟著房間走；為了開路新開的都是普通擺動門；鎖著的防爆門在連通計算裡算不通，單向閘只算順向。
- 朝外或朝空格的門靜止時封死；拉開中不上鎖，推得開，外面是深淵。外緣的邊維持牆，出口除外。
- 出口房只能換到另一個外緣格，且轉到出口門仍朝外，否則不動它。
- 間距：拉開後 `SpreadGap` 4.4 m；相鄰格間距 13 m → 17.4 m。**環 = 一圈 6 間繞中心各前進一格；空格 = 滑進相鄰空格；不做 3 間互鄰輪轉、不做兩間對調**（規格的幾何表）。
- 時間：拉開 6 s、換位 `SwapSeconds` 6 s、收攏 6 s，取代舊的停留 4 s；計時只在 `IsSimulationRunning` 走；第二次重組從目前的配置接著算。
- `HideNSeek.Core` 無 `UnityEngine` 參考；亂數走該層種子的 `IRandom`；不寫手調補償。不手改 `.unity`。測試擺放角色用 `MoveTo`。
- 新分支 `moving-rooms-2`（從 `moving-rooms-1` 開）。推送和合併等使用者說。

## Review Focus

1. 有人站在開口裡，收攏時那裡要變回牆：人被推回房內，不卡在牆裡、不被彈飛。→ Task 6 `AWallReturningOnSomeoneInAnOpeningPutsThemInTheRoom`
2. 換位途中暫停、死亡重置或掉下去重來：解除暫停從同一點繼續；重置後每間房回到本層最初的格子和方向，門也回原狀。→ Task 7 `ResettingMidSwapRestoresTheFirstArrangement`、`PausingMidSwapResumesWhereItWas`
3. 第 6 層兩次重組：第二次從第一次換完的位置算，不是從最初的。→ Task 7 `TheSecondMoveStartsFromWhereTheFirstLeftThem`
4. 兩人抓在一起時房間換位、轉動：超過手臂距離就鬆手；抓握距離不因房間換了家而算錯。→ Task 5 `AGripAcrossTurningRoomsLetsGo`
5. 窺門或推著門時，那扇門被封死或藏起來：手放開，不留下卡住的狀態；搬著箱子站在旋轉的房間上，箱子跟著走。→ Task 6 `SealingADoorBeingPeekedLetsGo`、Task 5 `ACarriedCrateRidesATurningRoom`

---

### Task 1: Core：房間在哪一格、轉了幾次

**Files:**
- Create: `Assets/Scripts/Core/Map/HexCell.cs`、`FloorArrangement.cs`、`RoomDoors.cs`、`ArrangedLayout.cs`
- Test: `Assets/Tests/EditMode/ArrangedLayoutTests.cs`

**Interfaces — Produces:**
- `readonly struct HexCell { int Q, R; HexCell Step(int worldEdge); }`：用 `MazeTopology.EdgeOffsets` 的順序。
- `enum EdgeDoorKind { None, Swing, Turnstile, Rollup, Bulkhead, Exit }`
- `sealed class RoomDoors`：`EdgeDoorKind this[RoomId room, int localEdge] { get; set; }`，`IEnumerable<RoomId> Rooms`。`bool Locked(RoomId, int localEdge)`／`SetLocked`（防爆門還沒打開）。
- `sealed class FloorArrangement`：`FloorArrangement(IEnumerable<RoomId> rooms)`（每間房的格子 = 它的座標，轉 0）；`HexCell CellOf(RoomId)`；`int TurnOf(RoomId)`（0..5）；`bool TryRoomAt(HexCell, out RoomId)`；`int WorldEdge(RoomId, int localEdge)` = `(localEdge + TurnOf) % 6`；`int LocalEdge(RoomId, int worldEdge)`；`void Place(RoomId, HexCell, int turn)`（兩間疊同一格丟例外）；`FloorArrangement Clone()`。
- `enum EdgeState { Wall, Open, Sealed }`（`Sealed`：這側有門但對面沒有房間）。
- `readonly struct ResolvedEdge { RoomId Room; int LocalEdge; RoomId? Across; int AcrossLocalEdge; EdgeState State; bool HostsDoor; }`：`HostsDoor` 指這側的門就是這條邊用的那一扇；兩側都有門時 `RoomId` 較小的那側（先比 Q 再比 R）。
- `sealed class ArrangedLayout : IMapLayout`：`ArrangedLayout(FloorArrangement, RoomDoors)`；`IReadOnlyList<ResolvedEdge> Edges(RoomId)`；`void Refresh()` 依目前配置重算。`TryGetNeighbor(room, edgeIndex, …)` 的 `edgeIndex` 是**世界邊**；`TryContinue` 沿世界方向走。`Exit` 不算通往鄰房。單向閘：`Neighbors` 仍兩向都列（與今天 `MazeTopology` 同樣，由門擋），連通計算在 Task 2 分方向。

- [ ] **Step 1: 寫會失敗的測試**

```csharp
[Test] public void UntouchedItAnswersLikeTheMazeTopology() // 20 個種子的 ProceduralHoneycombGenerator：每間房 Neighbors、每條邊 TryGetNeighbor、TryContinue 與 MazeTopology 完全相同
[Test] public void TurningARoomTurnsItsDoors() // 房間東側（localEdge 5）有門、東鄰無門：未轉時兩房相通；Place 同格 turn=1 後 WorldEdge(5)==0，原東鄰不通、(0,1) 方向的鄰房相通
[Test] public void ADoorOnEitherSideOpensTheEdge() // A 有門 B 沒有：Open，A.HostsDoor true、B.HostsDoor false
[Test] public void TwoDoorsOnOneEdgeHostTheLowerId() // 兩側都有門：Open，只有較小 RoomId 那側 HostsDoor
[Test] public void ADoorFacingNothingIsSealed() // 外緣或空格：State == Sealed，Neighbors 不含任何房
[Test] public void ContinuingFollowsCellsNotIds() // 三間排一線後把中間換成別的房：TryContinue(a, m, out next) 給的是現在在那一格的房
[Test] public void TwoRoomsOnOneCellThrow()
```

- [ ] **Step 2: 跑測試確認失敗**

Run: `Unity -batchmode -nographics -projectPath "$(pwd)" -runTests -testPlatform EditMode -testFilter ArrangedLayoutTests -testResults results.xml`。Expected: 編譯失敗（型別不存在）。

- [ ] **Step 3: 實作上述介面**

`MazeTopology` 不動（產生器還要回傳它）；`ArrangedLayout` 不包它，用 `RoomDoors` 算。

- [ ] **Step 4: 跑測試確認通過**

- [ ] **Step 5: Commit** `feat: where each room is and which way it is turned`

---

### Task 2: Core：每房 42% 的門與連通修補

**Files:**
- Create: `Assets/Scripts/Core/Map/RoomDoorPlanner.cs`、`ArrangementConnectivity.cs`
- Test: `Assets/Tests/EditMode/RoomDoorPlannerTests.cs`

**Interfaces — Consumes:** Task 1。**Produces:**
- `static RoomDoors RoomDoorPlanner.Plan(IReadOnlyList<RoomId> rooms, IRandom random)`：每間房每條邊獨立以 `DoorChance` 0.42 擲骰，種類 `Swing`。特殊門由 Runtime 既有規則選定後寫回。
- `static RoomDoors RoomDoorPlanner.FromTopology(MazeTopology)`：第 1–2 層用；每條開著的邊只在 `RoomId` 較小的一側放 `Swing`。
- `static IReadOnlyList<(RoomId Room, int LocalEdge)> ArrangementConnectivity.Repair(ArrangedLayout, RoomDoors, RoomId exitRoom, IRandom)`：回傳新開的門（已寫進 `RoomDoors`，已 `Refresh`）。

**演算法（已定）：** 從出口房反向 BFS，只走「從那間房走得到這間房」的邊：`Swing`/`Rollup` 雙向；`Turnstile` 只順向（門所在房 → 對面）；`Bulkhead` 上鎖時不通。還有房間不在集合裡時，列出所有「集合外房間 ↔ 集合內房間」的牆邊，用 `random` 選一條，在集合外那間放 `Swing`，重算，直到全部都在。沒有任何候選（理論上地圖不連續）就回傳已開的並讓呼叫端丟例外。

- [ ] **Step 1: 寫會失敗的測試**

```csharp
[Test] public void AboutTwoEdgesInThreeEndUpOpen() // 4×4、200 個種子，內部邊 Open 比例在 0.62..0.71（1 - 0.58^2 = 0.664）
[Test] public void TheDensityHoldsAfterRearranging() // 同一份 RoomDoors，隨機換位 50 次，Open 比例仍在 0.62..0.71（換位不會越換越通）
[Test] public void AfterRepairEveryRoomReachesTheExit() // 300 個種子含 carve 後地圖與隨機轉向：反向 BFS 涵蓋所有房
[Test] public void ALockedBulkheadDoesNotCountAsAWay() // 唯一通路是上鎖防爆門：Repair 另開一扇
[Test] public void ATurnstileCountsOneWayOnly() // 只有逆向可達：Repair 另開一扇；順向可達：不開
[Test] public void RepairOpensOnlyWhatItMust() // 已連通時回傳空
[Test] public void TheSameSeedOpensTheSameDoors()
[Test] public void FloorsOneAndTwoKeepTheirDoors() // FromTopology 的 ArrangedLayout 與 MazeTopology 相同
```

- [ ] **Step 2: 跑測試確認失敗。Step 3: 實作。Step 4: 跑測試確認通過。**

- [ ] **Step 5: Commit** `feat: rooms decide their own doors and every room reaches the exit`

---

### Task 3: Core：這次誰換位

**Files:**
- Create: `Assets/Scripts/Core/Map/ReconfigPlanner.cs`
- Test: `Assets/Tests/EditMode/ReconfigPlannerTests.cs`

**Interfaces — Consumes:** Task 1。**Produces:**
- `readonly struct RoomMove { RoomId Room; HexCell From; HexCell To; int FromTurn; int ToTurn; }`
- `readonly struct ReconfigAmount { int Turns; int Rings; int Slides; static ReconfigAmount For(int floor); }`：第 3 層 `3,0,0`；第 4–5 層 `2,1,1`；第 6 層起 `2,2,3`。這是資料，只改這裡就能調。
- `static IReadOnlyList<RoomMove> ReconfigPlanner.Plan(FloorArrangement, RoomDoors, RoomId exitRoom, int exitLocalEdge, ISet<RoomId> noTurn, ReconfigAmount, IRandom)`。不改輸入的配置。每間房最多參與一個動作。
- `static (float X, float Z, float YawDegrees) ReconfigPlanner.PoseAt(RoomMove, float travel01, Func<HexCell,(float X,float Z)> spreadPlace)`：直線內插位置，轉向走最短方向。

**規則（已定）：**
- 環：中心格有房或空都可，六個鄰格都有房；一圈同向各進一格；環與環不共用房。放不下就少放。
- 空格：一間房滑進相鄰空格；同一空格只滑入一次。
- 轉：`noTurn` 之外的房，轉 ±1 或 ±2（各 60°）。
- 出口房：要動時，目標格必須有一個「外面沒有房」的世界邊，並把 `ToTurn` 設成出口門對著那條邊；環也一樣，找不到就換一組；轉的動作同樣檢查。動不了就不動它。

- [ ] **Step 1: 寫會失敗的測試**

```csharp
[Test] public void AFloorThreeMoveIsMostlyTurns() // 全滿 4×4：Plan(For(3)) 恰 3 個轉、沒有換格
[Test] public void ARingMovesSixRoomsOneStepRound() // 每個 To 是下一個 From，都相鄰
[Test] public void NoMoveEverPutsTwoRoomsThroughEachOther() // 300 個種子、地圖 4×4/3×5/4×5/5×5：取樣 40 個 travel01，任兩間房的正六邊形（中心距上用 SAT）不相交，房寬 13 m，拉開後間距 17.4 m
[Test] public void NoTwoRoomsEndOnOneCell() // 同樣種子，Place 全部不丟例外
[Test] public void TheExitAlwaysEndsFacingOut() // 同樣種子：出口門的世界邊對面沒有房
[Test] public void ARoomWithAPassageNeverTurns() // noTurn 的房 ToTurn == FromTurn
[Test] public void ASmallMapTakesWhatFits() // 3×5 要 2 環：不例外，環數 <= 能放下的
[Test] public void TheSameSeedPlansTheSameMoves()
```

- [ ] **Step 2: 跑測試確認失敗。Step 3: 實作。Step 4: 跑測試確認通過。**

- [ ] **Step 5: Commit** `feat: which rooms turn, ring and slide in a move`

---

### Task 4: 每間房每條邊的三段牆與自己的門

全樓層同一套結構，**這一步還不移動東西**。

**Files:**
- Create: `Assets/Scripts/Runtime/RoomEdge.cs`
- Modify: `Assets/Scripts/Runtime/Room.cs`、`GrayboxBootstrap.cs`（`Build`、`RebuildFloor`、`BuildWalls`、`BuildHexWallEdge`、`BuildWallRun`、`BuildOwnedWall`、`PlaceCoolingTower`、`PropPlanner` 的呼叫、`CreateFloorPickups`）、`Door.cs`、`RoomMap.cs`
- Test: `Assets/Tests/PlayMode/RoomEdgePlayTests.cs`；`MapDoorwayPlayTests`、`RoomOwnershipPlayTests`、`TurnstileMazeTests` 要照常過

**Interfaces — Consumes:** Task 1、2。**Produces:**
- `Room`：`RoomEdge[] Edges`（`localEdge` 0..5，建圖時方向）；`Vector2Int Coord` 從此只當身分；`HexCell Cell`、`int Turn`。
- `RoomEdge`：`GameObject WallLeft, WallRight, Plug`、`Door Door`（可 null）、`GameObject Frame`（門柱＋門楣，可 null）；`void SetState(bool plugOn, bool doorShown)`。Plug 物件名字仍是 `Wall`（`NavBlocks` 認這個名字），寬度 = 開口 `DoorWidth + 2 * DoorPostWidth` 2.3 m。
- `Door`：`Normal`、`Direction` 改成從 `transform` 算（`transform.TransformDirection(local…)`），房間轉了才會對；`void Reassign(RoomId a, RoomId b)`；`void SetSealed(bool)`（門扇回到關閉角並設為運動學、`CanOniPass` false、窺門與推門放手；解除時還原）。
- `GrayboxBootstrap`：`layout` 型別不變但實體是 `ArrangedLayout`；`FloorArrangement Arrangement`、`RoomDoors Doors` 交給 `RoomMap`（`map.Arrangement`、`map.RoomDoors`）。

**做法（已定）：**
- `BuildWalls` 對每間房每條邊各做一次：左右兩段與塞子都由該房擁有。兩房相鄰的邊，每房半厚（`WallThickness/2`，內退 1/4 厚），和計畫 1 相同。外緣邊：**第 1–2 層維持整厚**（這幾層不會移動）；**會重組的樓層也用半厚**，因為外緣邊之後可能變內部。
- 開著的邊，兩側塞子都關；門、門框掛在 `RoomDoors` 說有門的那一側。第 1–2 層 `FromTopology`；第 3 層起 `RoomDoorPlanner.Plan`，再用 `ArrangementConnectivity.Repair`。
- `FindExitPerimeterEdge` 在 `Plan` 之後找；出口邊標 `EdgeDoorKind.Exit`。
- 特殊門的選法沿用今天的候選程式碼，選中後把該門房的 `EdgeDoorKind` 改掉；單向閘掛在入口房。
- 第 3 層起不做破門。
- 重組樓層上**固定家具和冷卻塔不能擋任何一條邊的門軸**，因為任一條邊之後都可能變門：`PlaceCoolingTower`、`PropPlanner` 的固定家具對全部 6 條邊檢查 `DoorwayClearance`，不只現有的門。
- 蓋完呼叫 `ArrangedLayout.Refresh`，朝外的門 `SetSealed(true)`。

- [ ] **Step 1: 寫會失敗的測試**

```csharp
[UnityTest] public IEnumerator EveryRoomHasSixEdgesEachWithAWallOrAnOpening() // 第 1 層與第 3 層：每條邊 WallLeft/Right 存在；Plug.activeSelf == (ResolvedEdge.State == Wall)
[UnityTest] public IEnumerator FloorOneIsTheSameMapAsBefore() // 固定種子：門數、每扇門的 Midpoint 與 RoomA/RoomB、每個 RoomMap.Nearest 取樣點的房間，與 MazeTopology 給的相同
[UnityTest] public IEnumerator AClosedEdgeHasNoGapALaterOpenedOneHasTheFullOpening() // 第 3 層：對 Wall 邊從房內射線擋得住（3 條，左右中）；把塞子關掉後中間射線穿過，兩側仍擋
[UnityTest] public IEnumerator ADoorFacingOutIsSealedAndDoesNotOpen() // 把人推向朝外的門 2 秒：角度 0、門沒有進 map.Doors
[UnityTest] public IEnumerator EverySideCanBecomeADoorForEveryOni() // 第 3 層 17 個種子：每間房 6 條邊 DoorwayClearance.FreeApproach 對最寬的鬼都成立
```

- [ ] **Step 2: 跑測試確認失敗。Step 3: 實作。Step 4: 跑測試確認通過，並跑 `MapDoorwayPlayTests`、`RoomOwnershipPlayTests`、`TurnstileMazeTests`、`DoorTests`。**

- [ ] **Step 5: Commit** `feat: each room edge has its own walls and door`

---

### Task 5: 房間會轉，上面的東西跟著轉

**Files:**
- Modify: `Assets/Scripts/Runtime/RoomPlatform.cs`、`RigidCharacter`、`PlayerController.cs`、`OniController.cs`、`PlayerGrab.cs`
- Test: `Assets/Tests/PlayMode/TurningRoomPlayTests.cs`

**Interfaces — Produces:**
- `RoomPlatform`：`void MoveTo(Vector3 offset, float yawDegrees)`（舊的單參數版 yaw 0）；`Quaternion HomeRotation`；`void SetHome(Vector3 position, Quaternion rotation)`；`float YawRate`（度/秒）；`PointVelocity(p)` = `Velocity + ω × (p - 房心)`。用 `Body.MoveRotation`。
- `RigidCharacter.GroundVelocity` 讀 `PointVelocity(腳下)`；新增 `float GroundYawRate`。
- 玩家與鬼的朝向每個實體步加上 `GroundYawRate * dt`（人跟著地板轉）。
- `PlayerGrab` 的分離距離改成**兩房世界位置差相對抓住當下的變化**（不再用 `Offset`，`Home` 現在會變）。

- [ ] **Step 1: 寫會失敗的測試**

```csharp
[UnityTest] public IEnumerator SomeoneStandingOnATurningRoomStaysOnItsSpot() // 距房心 4 m 站著，房間 6 s 轉 60°：人落在同一個房內座標 ±0.3 m、朝向跟著轉 60° ±5°
[UnityTest] public IEnumerator ACrateRidesByFriction() // 距房心 3 m 的箱子，同上，房內座標位移 < 0.5 m
[UnityTest] public IEnumerator ACarriedCrateRidesATurningRoom() // 搬著箱子：沒有掉、仍在手上
[UnityTest] public IEnumerator ADoorTurnsWithItsRoom() // 門的 Normal 與 Hinge 轉 60°，轉完門扇角度 < 3°
[UnityTest] public IEnumerator AGripAcrossTurningRoomsLetsGo() // 鬼與人分站兩房，兩房分開超過手臂可伸直的距離：鬆手；同一房內轉動：不鬆手
[UnityTest] public IEnumerator ASurvivorIsNotToppledByAGentleTurn() // 6 s 轉 60° 的向心加速度低於 BalanceRules.TopplingAccel，不觸發 Stagger
```

- [ ] **Step 2: 跑測試確認失敗。Step 3: 實作。Step 4: 跑測試確認通過，並跑 `RidingPlatformPlayTests`、`RoomPlatformPlayTests`。**

- [ ] **Step 5: Commit** `feat: rooms turn and what stands on them turns too`

---

### Task 6: 收攏時套用門與牆

**Files:**
- Create: `Assets/Scripts/Runtime/RoomEdgeApplier.cs`
- Modify: `Assets/Scripts/Runtime/RoomMap.cs`、`Room.cs`、`Door.cs`、`PlayerPeek`
- Test: `Assets/Tests/PlayMode/RoomEdgeApplierPlayTests.cs`

**Interfaces — Consumes:** Task 1、2、4。**Produces:**
- `static void RoomEdgeApplier.Apply(RoomMap map, IReadOnlyList<(RoomId Room, int LocalEdge)> newDoors)`：
  - 每條 `ResolvedEdge`：`Wall` → 塞子開；`Open` → 塞子關，`HostsDoor` 的門顯示並 `Reassign(房, 對面)`、解除封死，另一扇藏起來；`Sealed` → 塞子關（門擋著）、門 `SetSealed(true)`、`Reassign(房, 房)`（`GetDoorBetween` 因此查不到）。
  - `map.Doors` 只留顯示且未封死的；`Room.Neighbors` 依 `ArrangedLayout` 重建；所有現存的身體（`map` 目前的 `IDoorBody`）加到新出現的門上。
  - `newDoors` 用既有的 `CreateDoor`＋`BuildHexDoorFrame` 在房間的邊上當場蓋普通擺動門。
- `static void RoomEdgeApplier.UnsealAll(RoomMap)`：拉開開始時呼叫，封死的門解開，推得開。
- `RoomMap.AddDoorBody` 記下身體清單，新門才知道要加誰。

- [ ] **Step 1: 寫會失敗的測試**

```csharp
[UnityTest] public IEnumerator ADoorMeetingAWallCutsItOpen() // A 的門轉去對 B 的牆：B 的塞子關了、人從 A 走到 B 走得過去
[UnityTest] public IEnumerator AWallMeetingAWallIsSolid() // 兩側都沒門：走不過，射線擋住
[UnityTest] public IEnumerator TwoDoorsOnOneEdgeShowOne() // 較小 id 的顯示，另一扇 activeSelf false，人走得過
[UnityTest] public IEnumerator ADoorTurnedOutIsSealed() // 朝外：推不動；UnsealAll 後推得動，走出去會掉
[UnityTest] public IEnumerator AWallReturningOnSomeoneInAnOpeningPutsThemInTheRoom() // 人站在要關的開口正中：Apply 後 1 秒內人完全在某一房內，速度 < 2 m/s，沒有卡在牆內（CapsuleCast/Overlap 無重疊）
[UnityTest] public IEnumerator SealingADoorBeingPeekedLetsGo() // PlayerPeek 握著門：封死後握不住，IsPeeking false，沒有例外
[UnityTest] public IEnumerator ARepairDoorIsAnOrdinaryDoorEveryBodyMeets() // newDoors 蓋的門：推得開、鬼的 CanOniPass true、在 map.Doors
[UnityTest] public IEnumerator TheOldTurnstileStillGoesOneWay() // 單向閘房轉後：入口側進得去，出口側擋住（沿用 TurnstileMazeTests 的走法）
```

- [ ] **Step 2: 跑測試確認失敗。Step 3: 實作。Step 4: 跑測試確認通過。**

- [ ] **Step 5: Commit** `feat: docking opens and closes the walls and doors`

---

### Task 7: 導演真的換位

**Files:**
- Modify: `Assets/Scripts/Core/Map/ReconfigSchedule.cs`（`ReconfigPhase.Holding` 改名 `Swapping`，`HoldSeconds` 改 `SwapSeconds` 6）、`Assets/Scripts/Runtime/ReconfigDirector.cs`、`GrayboxGame.cs`；測試裡的舊名一起改
- Test: `Assets/Tests/EditMode/ReconfigScheduleTests.cs`、`Assets/Tests/PlayMode/ReconfigSwapPlayTests.cs`

**Interfaces — Consumes:** Task 1、3、5、6。**Produces:**
- `ReconfigDirector`：`IReadOnlyList<RoomMove> CurrentMoves`；`FloorArrangement FirstArrangement`（本層最初，重置用）。
- `Func<HexCell, Vector3> SpreadPlace` = 格子的世界位置離 `middle` 再放大 `1 + SpreadGap/RoomWidth`。

**流程（已定）：**
- **拉開開始：** `RoomEdgeApplier.UnsealAll`；`ReconfigPlanner.Plan` 算好本次移動（種子 = 該層種子 ^ 第幾次）；拉開以各房目前的格子算。
- **換位中：** 有動作的房 `MoveTo` 到 `PoseAt(move, Travel01)`，其他房停在拉開位置。
- **收攏開始：** 把 `RoomMove` 寫進 `FloorArrangement`（`Place`），`ArrangedLayout.Refresh`，`ArrangementConnectivity.Repair`，`RoomEdgeApplier.Apply`。此時才動牆，所以開口外還是深淵，收攏中看得到新鄰居靠過來。
- **收攏完：** 每房 `SetHome(新格位置, 轉向)`、`SnapHome`；`room.Cell`、`room.Turn` 更新。
- **`ResetFloor`：** 配置回 `FirstArrangement`、`RoomDoors` 回本層最初（Repair 蓋的門移除）、`Apply`、全部 `SnapHome`。
- **`RestartFloorAfterFall`：** 換新種子重建，舊物件全丟，不需特別處理。

- [ ] **Step 1: 寫會失敗的測試**

```csharp
[Test] public void TheSwapReplacesTheHold() // Spread 6 → Swapping 6 → Closing 6，Done +1
[UnityTest] public IEnumerator AfterAMoveTheRoomsAreWhereTheArrangementSays() // 第 3 層 TriggerNow 跑完：每間房 transform 位置 == 格子世界位置（±0.01）、yaw 相對最初差 Turn*60（±0.5°）
[UnityTest] public IEnumerator ATurnedRoomsEdgesFaceWhereTheRulesSay() // 這個測試定下 yaw 的正負：Turn=1 後，localEdge 的牆中點位於房心往 WorldEdge(localEdge) 方向（±0.1 m）；每個 Open 邊兩側的牆中點重合（±0.01）
[UnityTest] public IEnumerator DuringASwapNoRoomTouchesAnother() // 第 6 層 5×5，每 0.2 s 檢查任兩房的外接間距 > 0
[UnityTest] public IEnumerator EveryRoomReachesTheExitAfterAMove() // 第 3、6 層各 6 個種子：真實人物沿 ArrangedLayout 的路徑從最遠的房走到出口門前（鬼關掉、道具關掉、防爆門避開），途中沒有掉落
[UnityTest] public IEnumerator TheSecondMoveStartsFromWhereTheFirstLeftThem() // 第 6 層兩次：第二次 RoomMove.From == 第一次的 To
[UnityTest] public IEnumerator ResettingMidSwapRestoresTheFirstArrangement() // Swapping 中 ResetRound：格子、轉向、塞子、map.Doors 全回最初，Repair 蓋的門消失
[UnityTest] public IEnumerator PausingMidSwapResumesWhereItWas() // 暫停 2 s，房間不動；解除後從同一 travel 繼續
[UnityTest] public IEnumerator FloorTwoHasNoDirector() // 第 2 層 Reconfig == null，房間沒有 Rigidbody
```

- [ ] **Step 2: 跑測試確認失敗。Step 3: 實作。Step 4: 跑測試確認通過，並跑 `ReconfigDirectorPlayTests`、`FallingPlayTests`。**

- [ ] **Step 5: Commit** `feat: rooms really change places during a move`

---

### Task 8: 鬼和導航認得新地圖

**Files:**
- Modify: `Assets/Scripts/Runtime/RoomMap.cs`、`ReconfigDirector.cs`、`OniController.cs`（`GridFor` 的版本、`doorFits`、進行中的路徑）、`Physics/AnchoredProp.cs`、`Physics/PhysicalProp.cs`、`GrayboxBootstrap.cs`（`InscribedTowerBox` 改成可重算）
- Test: `Assets/Tests/PlayMode/ReconfigNavPlayTests.cs`

**Interfaces — Produces:**
- `void RoomMap.RebuildAfterMove()`：`PropVersion++`；每個固定家具依**目前世界姿勢**重新登記。`PropBox` 是軸對齊的：固定家具轉過後取包住它的軸對齊方塊（寧可多擋一點）；冷卻塔用 `InscribedTowerBox(position, yaw)`；會動的 `PhysicalProp` 立刻重新登記；`PassageInfo` 平移到新位置（這種房不旋轉，所以只平移）。收攏完呼叫一次。
- `OniController.ForgetRoute()`：丟掉 `inDoorwayTransit`、`waypointRoom`、`nextReplanAt`、走到一半的門。收攏完呼叫一次。

規格：「導航資料收攏後重建一次即可，因為移動中沒有人規劃路線」。鬼的 `RoomPathing` 讀 `map.Layout`（同一個 `ArrangedLayout`，已刷新）。

- [ ] **Step 1: 寫會失敗的測試**

```csharp
[UnityTest] public IEnumerator AfterAMoveAnOniWalksThroughANewlyOpenedDoor() // 目標房只能經新開的門到：鬼巡邏 30 s 內穿過那扇門
[UnityTest] public IEnumerator AnOniDoesNotWalkIntoAWallThatUsedToBeADoor() // 舊門變牆：沒有持續推牆超過 2 s（side-step 或 stuck 計數）
[UnityTest] public IEnumerator ATurnedRoomsPropsAreWhereTheGridThinks() // 轉過的房，固定家具處 RoomNavGrid.IsBlocked true，原來的位置（若已空）false
[UnityTest] public IEnumerator OnisNeverStandInARoomTheyCannotLeave() // 第 3、6 層 6 個種子、每層 1 次重組後 45 s：每隻鬼有移動（總位移 > 5 m），沒有掉落
[UnityTest] public IEnumerator SomeoneIsCaughtAcrossANewDoor() // 鬼看到玩家隔著新開的門：追得到（不被舊資料擋住）
```

- [ ] **Step 2: 跑測試確認失敗。Step 3: 實作。Step 4: 跑測試確認通過，並跑 `OniSimulationTests`、`MapDoorwayPlayTests`。**

- [ ] **Step 5: Commit** `feat: onis and navigation follow the new arrangement`

---

### Task 9: 收尾

- [ ] **Step 1: 錄影。** 擴充 `ThirdPersonRecordingTests` 或新增 `ReconfigSwapRecordingTests`（`[Explicit]`，要圖形）：第 6 層上方鏡頭拍整層拉開、繞環、旋轉、收攏；第一人稱拍站在旋轉房間上。給使用者看視角轉動（上面第 3 點，使用者要看過才算）。

- [ ] **Step 2: 文件。** `CLAUDE.md` 的 Moving rooms 段更新（`RoomId` 只代表身分、`FloorArrangement`、`RoomEdge`、`RoomEdgeApplier`、換位流程、不再有 Holding）；`docs/design/decisions.md` 新增 D-080（草案，列出上面三點與 Claude 的預設）；`.opencode/skills/unity-graybox/SKILL.md` 若有房間固定不動的合約就更新。

- [ ] **Step 3: 全部測試。** EditMode、PlayMode 各跑完整一次，貼結果。第 1 層的測試不應因本計畫改寫（除了 `Holding` 改名）。

- [ ] **Step 4: 重建 Mac 版** 並告訴使用者。

- [ ] **Step 5: Commit** `docs: moving rooms plan 2 in CLAUDE.md and the decisions`
