# 破牆碎塊 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 裂牆破開時，牆板碎成 20–30 塊真實的混凝土剛體落在兩側，可踢可推會發聲、不擋路，留到回合重置；其餘的牆是純視覺的粉塵。

**Architecture:** 切塊是 Core 的純幾何：牆面（寬 × 高）用抖動格點做 2D Voronoi，每格是凸多邊形，沿牆厚擠出成稜柱；從中抽出要成為剛體的幾塊，其餘只算粉塵。Runtime `Rubble` 把選中的稜柱做成 `MeshCollider`（convex）加 `PhysicalProp`（每塊自己的 `PhysicalPropSpec`，`StepOver` = 不進導航），落下、碰撞、噪音、傷害全走現有道具的路。`CrackedWall.Break()` 在打開牆板前生成碎塊。

**Tech Stack:** Unity 6000.3.10f1、NUnit（EditMode 只用 `HideNSeek.Core`）、PlayMode 測試。

**Spec:** 本對話 2026-11-09 使用者同意的方向（下面「模型」一節是全文）；相關 `docs/design/decisions.md` D-082、D-058、D-061。

## 模型（使用者 2026-11-09 同意「真的碎塊，但數量有限，而且不擋路」）

- 一面牆板約 2.3 m × 4 m × 0.24 m，兩側合計約 10 噸混凝土；全部做成 ≤ 35 cm 的塊會有一百多塊並堵死門洞。明說的模型：**只有 20–30 塊大塊是剛體，其餘碎成看得見但不碰撞的細砂與粉塵。**
- 每塊 ≤ 35 cm，質量 = 混凝土密度 2400 kg/m³ × 體積（約 10–50 kg），受重力落下；初速是設定值，不是量測值。
- 落地後留到回合重置；可被人、鬼（含 `OniFeet`）踢開推動；被推動或撞擊時照 `PhysicalProp` 規則發出噪音（`NoiseImpulse` 60 N·s：40 kg 的塊以走路 1.4 m/s 撞上約 56，安靜；跑步會響）。
- 砸到人照 `ImpactRules`（道具動量 170/690/1000）分級，不另訂傷害。
- 鬼的導航不算碎塊（`PhysicalPropSpec.StepOver`，比照倒下的轉門框）；碎塊落定後最高點不超過 `RigidCharacter.MaxStep` 0.35 m。

## 細砂（使用者 2026-11-09 選 B，「依照建議」）

- 破牆當下揚起一陣粉塵，散去後牆兩側地上留一片細砂貼花（深 1.5 m、寬同牆），留到回合重置。其餘約 10 噸混凝土由它代表。

## Global Constraints

- 規則與幾何放 Core，不得引用 UnityEngine；隨機一律 `SeededRandom.Derive(floorSeed, ...)`，同一道牆同一種子切法相同。
- 只有會移動的樓層有裂牆，第 1、2 層行為不變。
- 物理是明說的模型，不藏修正；門檻不因測試放寬；初速、摩擦等設定值在註解寫明「設定值」。
- 只有使用者說了才 commit、push、merge。
- 新 UI 字串（若有）只能用 Cubic 11 有的字形。

## 起始值（Core `RubbleRules`，可調）

| 常數 | 值 | 說明 |
|---|---|---|
| `ConcreteDensity` | 2400 kg/m³ | 普通混凝土 |
| `MaxPieceSize` | 0.35 m | 任一塊的最大尺寸（外形直徑與厚度都不超過） |
| `CellSpacing` | 0.26 m | 抖動格點間距，起始值；以 `MaxPieceSize` 測試為準調整 |
| `CellJitter` | 0.35 | 格點抖動，間距的比例 |
| `PiecesPerFace` | 10–15 | 每面牆板成為剛體的塊數（兩側合計 20–30；面向虛空只有一面） |
| `PushSpeed` | 1.2 m/s | 碎塊離開牆面的初速，朝離最後一擊遠的那側；設定值 |
| `MaxSpin` | 3 rad/s | 初始角速度上限；設定值 |
| `Friction` / `Restitution` | 0.6 / 0.1 | 混凝土對混凝土；設定值 |

## Review Focus

1. 回合重置：`ReconfigDirector.ResetFloor`（`GrayboxGame.cs` 約 1108 行）先於 `PhysicalProp.ResetToSpawn` 迴圈（約 1139 行），但 `Destroy` 在幀尾才生效，碎塊會被 `ResetToSpawn` 放回牆的位置懸在半空。`Rubble.ClearAll()` 必須先 `SetActive(false)`（`OnDisable` 立即從 `PhysicalProps` 移除）再 `Destroy`。→ Task 2 `ARoundResetTakesEveryPieceAway`。
2. 破牆時有人貼著牆面：碎塊從牆板厚度內生成，不能把人彈飛。→ Task 2 `ABodyAgainstTheWallIsNotThrown`。
3. 碎塊疊起來超過 0.35 m，人和鬼過不去，破了等於沒破。→ Task 2 `ThePiecesComeToRestLowEnoughToStepOver`（多種子）、`APlayerWalksThroughTheRubble`，並重跑 `OniBreaksCrackPlayTests`。
4. 面向虛空的裂牆：那一側沒有房，只生成有房那面的碎塊；落進虛空的照 `AbyssRules.FallY` 移除。→ Task 2 `ACrackFacingNothingOnlyLeavesPiecesOnItsRoomsSide`。
5. 凝膠爆破：碎塊應被 `BlastRules` 推得比踢開更遠，不是只受 `PushSpeed`。→ Task 2 `AGelThrowsThePiecesFurtherThanAKick`。

---

### Task 1: Core：切牆

**Files:**
- Create: `Assets/Scripts/Core/Map/RubbleCut.cs`（`RubbleRules` 常數、`RubblePiece`、`RubbleCut`）
- Test: `Assets/Tests/EditMode/RubbleCutTests.cs`

**Interfaces:**
- Produces:
  - `public readonly struct RubblePiece { IReadOnlyList<(float X, float Y)> Outline; (float X, float Y) Centroid; float Area; float Diameter; }` —— 牆面座標：X 沿牆從 −寬/2 到 +寬/2，Y 從地面往上；Outline 逆時針。
  - `RubbleCut.Cells(float width, float height, IRandom random) : IReadOnlyList<RubblePiece>` —— 抖動格點（`CellSpacing`、`CellJitter`）的 Voronoi，每格是矩形被各鄰點平分線半平面裁切（Sutherland–Hodgman）後的凸多邊形。
  - `RubbleCut.Choose(IReadOnlyList<RubblePiece> cells, IRandom random) : IReadOnlyList<RubblePiece>` —— 抽 `PiecesPerFace` 範圍內的塊數，不重複。
  - `RubbleRules.Mass(RubblePiece piece, float thickness) : float` = `ConcreteDensity * Area * thickness`。

- [ ] **Step 1: 寫失敗測試**（寬 2.3、高 4、厚 0.24）：
  - `EveryCellIsWithinTheMaxSize`：每格 `Diameter <= MaxPieceSize`，且厚度 0.24 ≤ `MaxPieceSize`。
  - `TheCellsTileTheFace`：面積和 = 2.3 × 4，誤差 < 0.5%；任兩格重心不在對方多邊形內。
  - `TheSameSeedCutsTheSameWay`：同種子兩次結果逐點相等；不同種子不同。
  - `ChooseTakesTenToFifteen`：50 個種子，回傳數都在 `[10, 15]`，無重複。
  - `APieceWeighsItsConcrete`：0.3 × 0.3 正方形、厚 0.24 → 51.84 kg（誤差 0.01）。
- [ ] **Step 2: 跑測試確認失敗**：`-testPlatform EditMode -testFilter HideNSeek.Tests.RubbleCutTests`，預期編譯失敗。
- [ ] **Step 3: 實作。** 只裁到距離 < 2 × `CellSpacing` 的鄰點即可（遠點的平分線切不到）；`Diameter` 取頂點兩兩最遠距離。若 `EveryCellIsWithinTheMaxSize` 不過，調小 `CellSpacing`，不要裁掉超大的格。
- [ ] **Step 4: 跑測試確認通過。** 存檔點。

### Task 2: Runtime：破牆生成碎塊

**Files:**
- Create: `Assets/Scripts/Runtime/Rubble.cs`
- Modify: `Assets/Scripts/Core/Physics/PropCatalog.cs`（`PropKind.Rubble` 加在 `Core/Map/PropBox.cs` 的 enum 尾端）、`Assets/Scripts/Runtime/CrackedWall.cs`（`Break()`）、`Assets/Scripts/Runtime/ReconfigDirector.cs`（`ClearCracks()`，在 `CrackedWall.ClearFallenSigns()` 旁）、`Assets/Scripts/Runtime/BreachGel.cs`（`Blast`）
- Test: `Assets/Tests/PlayMode/CrackedWallPlayTests.cs`（沿用它的 `LoadFloor`、`FindWall`、`Crack`）

**Interfaces:**
- Consumes: Task 1。
- Produces:
  - `PropCatalog.Rubble(float mass, float halfX, float halfZ, float height) : PhysicalPropSpec` —— `Kind = PropKind.Rubble`、`StepOver = true`、`CenterOfMassHeight = 0`（網格以重心為原點）、`Friction`/`Restitution` 取 `RubbleRules`。
  - `Rubble.Spawn(RoomEdgePanels panels, RoomMap map, IRandom random, Vector3 awayFrom) : int` —— 用牆板**關閉時**的框架（`ClosedMidLocal`、`OutwardLocal`、`Width`、`Height`、`Thickness`）把 `Choose` 的每塊做成稜柱網格（`MeshFilter` + 牆板材質 + convex `MeshCollider`，layer `GrayboxLayers.TallWall`，名字 `Rubble_*`），`PhysicalProp.Attach`，初速 `PushSpeed` 朝 `awayFrom` 的反側沿牆的法線、隨機角速度 ≤ `MaxSpin`；回傳塊數。父物件比照轉門籠（`Door.cs` 約 2135 行）。
  - `Rubble.All : IReadOnlyList<PhysicalProp>`、`Rubble.ClearAll()`（先 `SetActive(false)` 再 `Destroy`）。
  - `CrackedWall.Break()`：在 `own.Shatter()` 之前，對自己與對面（有的話）的牆板各呼叫一次 `Rubble.Spawn`，種子 `Derive(floorSeed, 0xB0B000UL ^ hash(room, edge))`，`awayFrom` = 最後一擊的位置（`TakeBlow` 的 `at`；記為欄位 `lastBlowAt`）。
  - `BreachGel.Blast`：半徑內的 `Rubble.All` 也照 `BlastRules.Impulse(distance, radius)` 加衝量（`Rigidbody.AddForce(..., ForceMode.Impulse)`）。

- [ ] **Step 1: 寫失敗測試**（第 3 層，種子 11；用 `crack.TakeBlow(WallStrength + MomentumFloor, ...)` 一次破牆，除非另寫）：
  - `ABrokenWallLeavesTwentyToThirtyPieces`：有房在對面的牆，破後 `Rubble.All.Count` 在 `[20, 30]`，每塊 `Spec.Kind == PropKind.Rubble`、`Spec.StepOver`、質量 = `RubbleRules.Mass`（誤差 1%）。
  - `ThePiecesComeToRestLowEnoughToStepOver`（`[Values(11UL, 12UL, 13UL, 14UL)]`）：破後 4 s，每塊速度 < 0.05 m/s，`Collider.bounds.max.y - 房間地面` ≤ `RigidCharacter.MaxStep`。
  - `RubbleIsNoObstacleForTheNavigation`：破牆前後 `RoomMap` 兩側房間的 prop 方塊數相同（碎塊不 `SetPropBlocks`）。
  - `APlayerWalksThroughTheRubble`：破後 3 s，`ScriptedPlayerInput` 從一側距牆 2 m 往前走，6 s 內到達另一側距牆 1.5 m。
  - `ARunIntoAPieceIsHeardAWalkIsNot`：一塊碎塊靜止，玩家以跑步 / 走路速度撞上，`map.NoiseLog` 有 / 沒有以該玩家為來源的新紀錄。
  - `ARoundResetTakesEveryPieceAway`：破後 `game.ResetRound()`，下一幀 `Rubble.All.Count == 0`、`PhysicalProps.All` 沒有 `Rubble` 種類、場景沒有名字開頭 `Rubble_` 的物件。
  - `ABodyAgainstTheWallIsNotThrown`：玩家膠囊貼著牆面（離面 0.26 m）時破牆，之後 1 s 內水平速度 < 1.5 m/s。
  - `ACrackFacingNothingOnlyLeavesPiecesOnItsRoomsSide`：面向虛空的裂牆破後，`Rubble.All.Count` 在 `[10, 15]`；3 s 後在虛空那側（牆外 > 0.5 m）的都已被移除或在 `FallY` 以下。
  - `AGelThrowsThePiecesFurtherThanAKick`：同一道牆分別用踢（`TakeBlow` 到破）與凝膠（`BreachGel.Create` 後等 `GelFuseSeconds` + 0.5 s）破，3 s 後碎塊到牆面的平均距離凝膠 > 踢。
- [ ] **Step 2: 跑測試確認失敗。**
- [ ] **Step 3: 實作。** 稜柱網格：外形頂點在牆板兩面各一圈，側面每邊一個四邊形，法線外向，三角形 ≤ 255（convex 上限）。生成位置在牆板厚度內，牆板隨後 `Shatter` 滑進兩側牆，所以碎塊與牆板不重疊。不加其他特例；若 `ThePiecesComeToRestLowEnoughToStepOver` 不過，回報量到的最高堆疊，BLOCKED 問使用者（不要偷偷改 `PushSpeed` 或刪塊）。
- [ ] **Step 4: 跑測試確認通過；再跑 `CrackedWallPlayTests`、`OniBreaksCrackPlayTests`、`CrackItemPlayTests`、`ReconfigDirectorPlayTests`。** 存檔點。

### Task 3: 粉塵與細砂（使用者選 B）

**Files:**
- Create: `Assets/Scripts/Runtime/RubbleDust.cs`
- Modify: `Rubble.cs`（`Spawn` 結尾呼叫）、`ReconfigDirector.ClearCracks()`
- Test: `CrackedWallPlayTests`

**Interfaces:**
- Produces: `RubbleDust.Burst(Vector3 middle, Vector3 normal, float width, float height)` —— 一次性 `ParticleSystem`（`Sprites/Default`，已在 Always Included Shaders），灰色、無碰撞、約 3 s 散去後自毀；另加 `RubbleDust.Grit(Room room, Vector3 middle, Vector3 normal, float width)`：兩側各一片地面貼花（深 1.5 m、寬同牆），掛在房間下隨房間移動，`RubbleDust.ClearAll()` 清除。

- [ ] **Step 1: 寫失敗測試**：`ABreakRaisesDust`（破後場景有一個播放中的粉塵 `ParticleSystem`，4 s 後不在）、`TheGritStaysUntilTheRoundIsReset`（兩側各一片細砂，房間移動後仍在房間地上，`ResetRound` 後消失）。
- [ ] **Step 2: 跑測試確認失敗；實作；跑測試確認通過。**
- [ ] **Step 3: 錄 demo 給使用者看**（`CrackDemoRecordingTests`，不 commit；需顯示卡），放大檢查碎塊落點、穿牆、浮空、粉塵後再寄。存檔點。

### Task 4: 收尾

- [ ] `CLAUDE.md` 裂牆段、`.opencode/skills/unity-graybox/SKILL.md` 裂牆段、`docs/design/decisions.md` D-082 各補一句碎塊模型與起始值。
- [ ] 全套 EditMode 與 PlayMode；失敗照實回報。
- [ ] 一次最終審查；重建 Mac 版交給使用者試玩。commit 與合併等使用者指示。
