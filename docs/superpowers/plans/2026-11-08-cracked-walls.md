# 裂牆與破牆 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 房間移動把牆擠裂，玩家可按住連踢破牆，形成很吵的捷徑；路被切斷時裂牆取代移動途中新建的門。

**Architecture:** 裂縫是 Core `RoomDoors` 上一個獨立標記，不是門種類，所以 `ArrangedLayout` 仍把它當牆，鬼的地圖不變；玩家的連通判定才算它。破牆後那條邊變成現有的 `EdgeDoorKind.Hole`。Runtime 的 `CrackedWall` 累積破壞，踢、撞擊、撬棍、凝膠都走同一入口。

**Tech Stack:** Unity 6000.3.10f1、NUnit（EditMode 只用 `HideNSeek.Core`）、PlayMode 測試。

**Spec:** `docs/design/decisions.md` D-082；相關 D-075、D-080、D-081、D-058、D-061。

## Global Constraints

- 規則放 Core，不得引用 UnityEngine；隨機一律走 `SeededRandom.Derive(floorSeed, ...)`。
- 只有會移動的樓層（`ReconfigRules.CountFor(floor) > 0`）有裂牆；第 1、2 層行為完全不變。
- 空手永遠破得了；鬼的路不依賴裂牆（`DoorFates.CanOniWalk` 不算裂縫）。
- 物理是明說的模型，不藏修正；門檻不因測試放寬。
- 只有使用者說了才 commit、push、merge。下面的「存檔點」是任務邊界，不代表自動 commit。
- 第一人稱姿勢在 Blender 製作，截圖經使用者同意；不調 IK 數字。
- UI 字串只能用 Cubic 11 有的字形（`TerminalThemePlayTests`）。
- 分支：`cracked-walls`，從 commit 後的墜落與死亡工作開出。

## 起始值（都在 Core `CrackRules`，使用者試玩後可改）

| 常數 | 值 | 說明 |
|---|---|---|
| `WallStrength` | 450 kg·m/s | 累積動量達此值即破 |
| `MomentumFloor` | 40 kg·m/s | 單次低於此值不算，且每次都先扣掉 |
| `KickMomentum` | 130 kg·m/s | 扣掉門檻後每腳 90，5 腳破（腿約 11 kg × 約 12 m/s，含身體跟進；明說的模型） |
| `KickSeconds` | 1.2 s | 每腳間隔，共 6 s |
| `KickLoudness` | 0.8 | 每腳噪音 |
| `KickReach` | 1.1 m | 離牆面多近可踢，朝向 60° 內 |
| `PryMomentum` / `PrySeconds` / `PryLoudness` | 190 / 0.8 s / 0.35 | 撬棍：3 下、2.4 s、較安靜 |
| `GelFuseSeconds` / `GelLoudness` / `GelBlastRadius` | 3 s / 1.0 / 2.0 m | 凝膠：一次破牆；半徑內受 `Hit` 傷害 |
| `ExtraCrackChance` | 0.25 | 移動過的房間，每條「兩側都有房、沒有門」的牆裂開的機率 |
| `DeadZoneDepth` / `DeadZoneWidth` | 2.0 m / 3.0 m | 牆前地刺失效區 |
| `BashMomentum` / `BashSeconds` | 由 `Mass × PatrolSpeed` / 該種類 `DoorBashCooldown` | Breaker 敲牆 |

角色身體撞牆不算破壞（否則衝刺兩次比踢還快）。只算道具撞擊和鬼的敲擊。

## Review Focus

1. 兩人同時踢同一面牆：進度相加，只破一次。
2. 正在踢時房間開始移動：踢停止，進度保留，`Idle` 才能再踢。
3. 破牆時另一側有人或道具：板片消失不把人卡進牆，道具不懸空。
4. 裂牆的房間之後被移開：裂縫跟著牆走；面向虛空的裂牆破開後是通往深淵的洞。
5. 回合重置與重試樓層：裂縫、破壞值、失效區、破口全部回到樓層開始的樣子。

---

### Task 1: Core：裂縫標記與連通

**Files:**
- Create: `Assets/Scripts/Core/Map/CrackRules.cs`
- Modify: `Assets/Scripts/Core/Map/RoomDoors.cs`, `ArrangementConnectivity.cs`
- Test: `Assets/Tests/EditMode/CrackRulesTests.cs`

**Interfaces:**
- Produces: `RoomDoors.Cracked(RoomId, int) : bool`、`SetCracked(RoomId, int, bool)`（`CopyFrom`、`Clone` 要帶上）；`CrackRules` 常數；`CrackRules.Damage(float momentum) : float`（`max(0, momentum - MomentumFloor)`）；`CrackRules.ExtraCracks(ArrangedLayout, RoomDoors, IReadOnlyList<RoomMove>, IRandom) : IReadOnlyList<(RoomId, int)>`；`ArrangementConnectivity.Repair(layout, doors, exitRoom, random, bool crackInsteadOfDoor = false)`。

- [ ] **Step 1: 寫失敗測試** `FiveKicksBreakAWall`（`Damage(KickMomentum) * 5 >= WallStrength`，4 腳不到）、`ABlowUnderTheFloorDoesNothing`、`ACrackIsAWayForThePlayerNotTheOni`（裂縫的牆：`RoomsThatReach` 算通，`OnisCanReachEverywhere` 不算）、`TheLayoutStillCallsACrackAWall`（`EdgeState.Wall`，`Neighbors` 不含對面）、`ACrackFacingNothingIsNoWay`、`RepairCracksWhenAsked`（`crackInsteadOfDoor` 為 true：回傳空的新門清單、牆被標記、每房都到得了出口）、`RepairStillBuildsDoorsByDefault`、`ExtraCracksOnlyOnWallsOfMovedRoomsWithARoomAcross`、`ExtraCracksAreTheSameForTheSameSeed`。
- [ ] **Step 2: 跑測試確認失敗**：`-testPlatform EditMode -testFilter HideNSeek.Tests.CrackRulesTests`，預期編譯失敗。
- [ ] **Step 3: 實作。** `CanWalk` 的牆邊：`edge.State == EdgeState.Wall`、`edge.Across` 有值、兩側任一有裂縫時回 true；標記記在被選中的房間那條邊。`Repair` 中 `fresh` 分支在 `crackInsteadOfDoor` 時改標記裂縫。
- [ ] **Step 4: 跑測試確認通過。** 存檔點。

### Task 2: Runtime：裂牆元件與破牆

**Files:**
- Create: `Assets/Scripts/Runtime/CrackedWall.cs`
- Modify: `ReconfigDirector.cs`（`CommitMove`、樓層重置）、`RoomEdgeApplier.cs`、`RoomEdge.cs`、`RoomEdgePanels.cs`、`RoomMap.cs`
- Test: `Assets/Tests/PlayMode/CrackedWallPlayTests.cs`

**Interfaces:**
- Consumes: Task 1。
- Produces: `RoomMap.CrackNear(Vector3 point, Vector3 facing, float reach) : CrackedWall`；`CrackedWall.TakeBlow(float momentum, float loudness, Vector3 at, IDoorBody source)`、`Damage01 : float`、`IsBroken : bool`、`Break()`、`Room`、`LocalEdge`、`Midpoint`、`Normal`；`RoomEdgePanels.Shatter()`（立刻全開，不滑動）。

- [ ] **Step 1: 寫失敗測試**（`GrayboxBootstrap.StartFloor = 3`，用 `ReconfigDirector.Settle` 與 `RoomEdgeApplier.Apply` 布置）：`AMoveThatCutsTheWayCracksAWallInsteadOfBuildingADoor`（`DoorBuiltLater` 全 false）、`ACrackShowsOnlyOnceTheRoomsHaveDocked`、`BlowsAddUpToABreak`、`TwoPlayersKickingBreakItOnce`、`ABrokenWallIsWalkedBothWaysByPeopleAndOnis`（變 `Hole`，鬼的網格與路線更新）、`APlayerInTheWayIsNotStuckInAWallThatBreaks`、`ACrackMovesWithItsRoomAndFacingNothingBreaksOntoTheAbyss`、`AnEdgeThatGotADoorHidesItsCrack`、`ARoundResetPutsEveryCrackBack`、`FloorsOneAndTwoHaveNoCracks`。
- [ ] **Step 2: 跑測試確認失敗。**
- [ ] **Step 3: 實作。** `CommitMove` 呼叫 `Repair(..., crackInsteadOfDoor: true)` 再加 `CrackRules.ExtraCracks`（`Derive(floorSeed, 0xC40000UL + Done)`）；`CloseWalls` 之後才啟用裂牆。裂痕先用程式產生的深色折線貼片，兩側都貼，隨 `Damage01` 增加，只在板片全關時顯示（避開 5 mm 貼片 z-fighting，同 `RoomEdgePanels` 標牌做法）。`Break()`：標 `Hole`、清裂縫、兩側 `Shatter()`、`layout.Refresh()`、`RoomEdgeApplier.Refresh`、`map.RebuildAfterMove()`、`ForgetRoute`、喚醒附近剛體、碎片音效與 8 m 內 `Jolt`，並寫一次響度 1 的噪音。`Hole` 在沒有 `Door` 的邊上要能運作，測試要涵蓋。
- [ ] **Step 4: 跑測試確認通過。** 存檔點。

### Task 3: 通用地刺失效區

**Files:**
- Create: `Assets/Scripts/Core/Rules/SpikeDeadZone.cs`
- Modify: `Room.cs`、`RoomHazard.cs`、`PlayerPressure.cs`、`CrackedWall.cs`
- Test: `Assets/Tests/EditMode/SpikeDeadZoneTests.cs`、`Assets/Tests/PlayMode/SpikeDeadZonePlayTests.cs`

**Interfaces:**
- Produces: Core `SpikeDeadZone(float x, float z, float dirX, float dirZ, float depth, float width)`，`Contains(float x, float z) : bool`（房間本地座標）；`Room.AddDeadZone(SpikeDeadZone)`、`ClearDeadZones()`、`IsDeadZone(Vector3 world) : bool`。

- [ ] **Step 1: 寫失敗測試**：`InsideIsDead`、`BehindTheWallIsNot`、`PastTheDepthIsNot`（EditMode）；`NoSpikeDamageInTheZoneButTheClockRuns`（`DamagePerTick` 不扣、`Cycle` 照走、超時噪音照發）、`SpikesInTheZoneStayDown`、`TheZoneStaysAfterTheWallBreaks`、`TheZoneTurnsWithItsRoom`、`ARoundResetClearsTheZones`（PlayMode）。
- [ ] **Step 2: 跑測試確認失敗。**
- [ ] **Step 3: 實作。** `PlayerPressure` 第 264 行的 `IsTouchingFloorSpikes()` 同時判斷失效區；裂牆啟用時為**兩側房間**各加一區，尺寸取 `DeadZoneDepth`、`DeadZoneWidth`。
- [ ] **Step 4: 跑測試確認通過。** 存檔點。

### Task 4: 按住連踢

**Files:**
- Create: `Assets/Scripts/Runtime/WallKick.cs`
- Modify: `Assets/Scripts/Core/Input/IPlayerInput.cs`、`KeyboardMouseInput`、`PadSlotInput`、`PlayerRig.cs`、`PlayerPeek.cs`、`GrayboxHUD.cs`
- Test: `Assets/Tests/PlayMode/WallKickPlayTests.cs`

**Interfaces:**
- Consumes: Task 2 的 `CrackNear`、`TakeBlow`。
- Produces: `WallKick.IsKicking`、`KickPhase : float`（0-1，動作用）、`WallKick.Tick(bool held)`；沿用開門縫的按鍵（`E` / 手把同鍵），面向裂牆時踢，面向門時仍是開門縫。

- [ ] **Step 1: 寫失敗測試**：`HoldingKicksEveryKickSeconds`、`LettingGoStopsAndKeepsTheDamage`、`EveryKickIsANoiseAnOniHears`（`DoorNoiseLog` 有紀錄，巡邏鬼轉向）、`FacingADoorThePeekStillWins`、`TooFarOrFacingAwayDoesNothing`、`GrabbedOrKnockedDownStopsTheKick`、`TheRoomsMovingStopsTheKick`（`ReconfigPhase` 非 `Idle`）、`ObservingOrOutCannotKick`。
- [ ] **Step 2: 跑測試確認失敗。**
- [ ] **Step 3: 實作。** 踢時身體站住（比照 `PlayerController` 對 `IsBusy` 的處理，但不阻擋放開後移動）；每腳 `PlayerController.Jolt`、手把震動、耗體力 5（Stamina 不足仍可踢，空手永遠破得了）。HUD 單人一行提示 `[E] 踢牆`／`[LT]` 對應鍵，字形需通過 `TerminalThemePlayTests`。這一任務沒有動作，身體先不動。
- [ ] **Step 4: 跑測試確認通過。** 存檔點，**請使用者試玩手感**（`Builds/macOS` 重建，`-startFloor 3`），依回饋調起始值再往下。

### Task 5: 撞擊與 Breaker

**Files:**
- Modify: `CrackedWall.cs`、`PhysicalProp.cs`、`OniController.cs`、`Assets/Scripts/Core/.../OniArchetypeCatalog`
- Test: `Assets/Tests/PlayMode/CrackImpactPlayTests.cs`

**Interfaces:**
- Produces: `OniArchetypeDefinition.BreaksCracks : bool`（只有 Breaker 為 true）；`OniController.BashingCrack : CrackedWall`。

- [ ] **Step 1: 寫失敗測試**：`APropHittingTheWallAddsItsMomentum`（`PhysicalProp.OnCollisionEnter` 的 質量 × 接近速度，走 `TakeBlow`）、`APlayerRunningIntoItDoesNothing`、`ABreakerChasingAcrossACrackBreaksThrough`（玩家在相鄰房、中間只有裂牆、鬼處於追逐）、`AStalkerGoesRound`、`ABreakerOnPatrolLeavesCracksAlone`、`AnOniBashIsLoud`。
- [ ] **Step 2: 跑測試確認失敗。**
- [ ] **Step 3: 實作。** `OniBrain` 與 `ArrangedLayout` 不動：由 `OniController` 在 `BreaksCracks`、處於追逐、玩家最後已知房間隔著本房一面裂牆時，走到牆前（比照門的對齊點），每 `DoorBashCooldown` 敲一次，動量 = `Body.Mass × PatrolSpeed`。沿用推門姿勢，不新增動作。
- [ ] **Step 4: 跑測試確認通過；再跑 `OniDoorApproachPlayTests`、`MapDoorwayPlayTests`。** 存檔點。

### Task 6: 踢牆動作

**來源：** 使用者提供的 Mixamo "Mma Kick"（`~/Downloads/Mma Kick.fbx`），複製成 `Assets/Art/Characters/Survivor/Animations/KickWall.fbx`。
量測（Blender，骨架）：46 影格 1.53 s；右腳踢，第 18 影格（0.60 s）最遠，腳尖在 -Y 方向 1.26 m；腳踝最高 0.74 m；腳踝最快約 8 m/s；頭最低降到 1.30 m；髖往前 0.25 m；支撐腳滑動約 0.2 m 側向、0.1 m 前後；起訖是格鬥站姿、雙手護臉。
待解：為配合 `KickSeconds` 1.2 s，播放倍率約 1.28（命中約 0.47 s）；站在離牆面約 1.2 m 處腳底才剛好碰牆，比這更近要先退後，比照 `PlayerPeek` 走近的做法；手持物品時手臂怎麼處理，要截圖給使用者決定。

**Files:**
- Modify: `Assets/Editor/SurvivorImport.cs`（`OneShotClips`、狀態 `KickWall`、trigger）、`PlayerBodyView.cs`、`BodyScreenshotTests.cs`

- [ ] **Step 1:** 匯入 clip，先量測來源與遊戲內的關節旋轉，確認重定向沒有走樣（見 feedback：先比對來源）。
- [ ] **Step 2:** `KickPhase` 對齊動作的觸牆影格，把 `KickSeconds` 內的命中時間改成從 clip 量到的值。
- [ ] **Step 3:** 新增 `BodyScreenshotTests.KickShots`（`[Explicit]`，自己視角與隊友視角），把截圖給使用者看，等同意；只看外觀不跑全套。

### Task 7: 撬棍與破牆凝膠

**阻塞：** 需要使用者提供兩個 Meshy 模型。

**Files:**
- Modify: `Assets/Scripts/Core/Items/TacticalItem.cs`（`PickupType.Crowbar = 12`、`BreachGel = 13`，名稱、描述、`CaptureEffect`）、`GrayboxBootstrap.cs`（隨機道具清單第 2680 行附近，只在會移動的樓層）、`PlayerRig.cs`、`ItemGrips.cs`、`tools/blender/grip_poses.py`
- Test: `Assets/Tests/PlayMode/CrackItemPlayTests.cs`

- [ ] **Step 1: 寫失敗測試**：`TheCrowbarBreaksFasterAndQuieter`（3 下、響度 0.35、不消耗）、`TheGelGoesOffAfterItsFuseAndThePlayerCanWalkAway`、`TheGelHurtsWhoeverStaysClose`、`TheGelOnlySticksToACrack`（其他地方不消耗）、`ItemsOnlyAppearOnFloorsThatMove`。
- [ ] **Step 2: 跑測試確認失敗；實作；跑測試確認通過。** 模型走 `tools/blender/import_item.py` → `ItemModelImport.Build`，握法用同一個閉合拳頭規則。
- [ ] **Step 3:** 握法截圖給使用者同意。存檔點。

### Task 8: 收尾

- [ ] `CLAUDE.md` 加一段裂牆；同步 `.opencode/skills/unity-graybox/SKILL.md`。
- [ ] 全套 EditMode 與 PlayMode；失敗照實回報。
- [ ] 一次最終審查；重建 Mac 版交給使用者試玩。commit 與合併等使用者指示。
