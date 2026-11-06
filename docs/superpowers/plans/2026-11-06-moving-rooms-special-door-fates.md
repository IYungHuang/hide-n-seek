# 移動房間 — 特殊門的命運

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans (this project runs one implementer per the user's workflow: no commits by the implementer; on any problem stop with `BLOCKED:` + options + recommendation). Steps use checkbox (`- [ ]`) syntax.

**Goal:** 第 3 層起，房間移動會真的破壞特殊門：單向閘轟然倒下，捲門和防爆門隨警報自動開、靠攏後關，各有 50% 關不回去，同時保證鬼不會被特殊門關住，而且不憑空多出門。第 1、2 層房間不動，開局會切斷鬼路的特殊門改成普通門。

**Architecture:** 門的命運是純規則，放在 Core 的 `DoorFates`（擲損壞、挑倒閘、補鬼路），結果寫回 `RoomDoors`（新種類 `Hole`、新旗標 `StuckOpen`）。`Door` 只負責演出（自動開關、卡住彈回、倒下）；倒下的門框和籠子是真物理 `PhysicalProp`。`ReconfigDirector` 在警報開始和靠攏停穩時觸發，改完再重建導航。

**Tech Stack:** Unity 6000.3.10f1，Built-in RP，NUnit EditMode / PlayMode。

**Spec:** 本計畫的「定案規則」（使用者在 2026-11-06 的對話中定案，「照這樣寫」）；接在 `2026-11-05-moving-rooms-plan-2-rearrange.md`（D-080）之後，延伸 `docs/superpowers/specs/2026-11-04-moving-rooms-design.md`。

## 定案規則

**單向閘**
- 裝在這次有移動的房間上、且這條邊正在使用的單向閘，靠攏停穩時脫落倒下，留下空門洞，人和鬼都能走。只跟著散開再靠攏、沒換位的房間不算。
- 整個移動期間（散開到靠攏）這些閘燈狂閃、有金屬吱嘎聲。
- 真物理倒下，朝房內傾倒；站太近會被砸，用現有 `ImpactRules` 分級；巨響記入噪音，附近的鬼會來查看。
- 朝向空格的閘掉進深淵，留下能摔下去的洞口；鬼不走這裡。
- 籠子和轉子撞斷後是可推開的殘骸；門柱和橫樑平躺成跨得過的矮檻。

**捲門和防爆門（全層）**
- 警報開始時自動打開（不看鑰匙、搖桿、保險絲），移動中維持開著，燈號琥珀。
- 靠攏停穩後每道各擲一次 50%：正常就關回去並恢復原本的鎖；損壞就試著關、卡住、彈回全開，之後常開。
- 關到碰到人就停住，等人走開再繼續關，不造成傷害（捲門碰到頭、防爆門碰到身體）。
- 玩家已經打開的門不參與開關，也不擲損壞。
- 朝向空格的門壞掉就是通往深淵的洞。

**牆段與門不再瞬間切換（使用者 2026-11-06 同意併入）**
- 移動樓層的牆段（`Plug`）改成左右兩片，滑進兩旁的牆裡，也滑回來，像電梯門。
- 對面的門要接上時：靠攏一開始就滑開（1.5 s），玩家看到對面的門靠過來。要補回的牆：靠攏停穩後滑回。
- 滑回時碰到身體就停，等人走開再繼續，不造成傷害、不推人。原本以 1.5 m/s 把人帶走的 `PlugCloser` 移除。
- 兩邊都有門、只留一道時：輸掉那道的門板滑進牆裡；門框留到靠攏停穩才隱藏（兩個門框剛好重疊，看不出少一個）。分開時反過來。捲門和防爆門循環中本來就開著，停穩時隱藏即可。

**保底**
- 擲完後若鬼的路仍不通，挑一道這次開過的門判定損壞（外觀相同）；沒有這種門才讓單向閘倒下。
- 開局路就不通的，那道門從一開始就是壞的（捲門、防爆門常開；單向閘是倒地殘骸）。
- 舊修復「唯一通路是單向閘或鎖著的防爆門就換成普通門」改走同一套：單向閘倒下、防爆門卡開。
- **第 1、2 層（使用者 2026-11-06 選定「換成普通門」）：** 房間不動，沒有損壞演出。特殊門選定後，若鬼的路不通，把連接不同連通塊的特殊門改成普通門，直到全通。實測開局切斷比例：第 1 層 11/40、第 2 層 33/40；平均改掉 0.3、1.65 道，平均剩 2.7、2.6 道特殊門。

## 不做的事

- 走不到出口時新建普通門（`Repair` 的第一選擇）：這次不動，之後由另一份計畫的裂牆取代（使用者 2026-11-06 的方向）。
- 兩邊都是特殊門、輸掉的單向閘在沒移動的房間上：維持瞬間切換；Task 0 的掃描要印出頻率。
- 第 1、2 層：不做自動開關、倒下和損壞，單向閘外形不變；只做上面的開局保底。
- 邊緣攀住對面地板：只量，不改規則（Task 5）。

## Global Constraints

- `HideNSeek.Core` 無 `UnityEngine` 參考；亂數走該層種子的 `IRandom`，重開本層結果相同。**每道門自己擲一次**，種子由移動次數、`RoomId`、邊號導出，不受其他門是否參與影響（玩家先開了別道門，也不改變這道門的結果）。
- 損壞機率 `DoorFates.JamChance` = 0.5。
- 自動開關不寫入 `DoorNoiseLog`，卡住也不寫（全層同時響會洗掉鬼的判斷）；只有單向閘倒下寫，loudness 1。
- 鬼仍讀真實新地圖（計畫 3 才改）。
- 不手改 `.unity`；測試擺放角色用 `MoveTo`；UI 字串只用字型內的字。
- 物理模型公開寫在註解：門框 250 kg、籠子 60 kg 是設定值，不是量測值。其他手調補償一律不加；量到不對就 `BLOCKED:`。
- 分支 `moving-rooms-2`。實作者不 commit；推送和合併等使用者說。

## Review Focus

1. 有人站在關閉中的門下，或鬼正走過：門停住、無傷害，人走開後才關完。→ Task 2 `AClosingGrateStopsAtAHeadAndFinishesWhenItLeaves`、`AClosingBulkheadWaitsForTheBodyInTheDoorway`
2. 自動循環中或壞掉、倒下後才死亡重置或摔落：每道門回到本層開局狀態，殘骸消失。→ Task 4 `ResettingAfterTheFatesPutsEveryDoorBack`、`ResettingMidCycleLeavesNoDoorHalfOpen`
3. 第 6 層兩次移動：已壞的不再擲，空門洞留著，殘骸跟著房間走。→ Task 4 `TheSecondMoveLeavesBrokenDoorsBrokenAndWrecksOnTheirRoom`
4. 玩家在循環中刷卡或搖搖桿，或循環前已打開門：循環不被打斷，已開的門原樣留著且不擲。→ Task 2 `InteractingDuringTheCycleChangesNothing`、`ADoorThePlayerOpenedSitsOutTheCycle`
5. 殘骸擋住路或倒向固定道具：Breaker 仍能通過，倒向另一側。→ Task 3 `ABreakerWalksThroughAfterACollapse`、`ATurnstileFallsAwayFromAFixedProp`
6. 牆段滑到一半時死亡重置或摔落、或有人站在牆段位置：重置無動畫回到開局，碰到人就停且不傷人。→ Task 4b `ResettingMidSlideLeavesEveryWallAsTheFloorBegan`、`AClosingWallStopsAtABodyAndFinishesWhenItLeaves`

---

### Task 0: 先量損壞頻率

**Files:**
- Test: `Assets/Tests/EditMode/DoorFatesSweep.cs`（`[Explicit]`，於 Task 1 完成後執行）

**內容：** 第 3、4、6 層 × 種子 1–200，只用 Core（`RoomDoorPlanner`、`ArrangementConnectivity.Repair`、`ReconfigPlanner`、`DoorFates`）跑完該層所有移動，輸出一張表：開局需要破壞門的樓層比例；每次移動卡開幾道、倒下幾道、保底多破壞幾道；最後一次移動後，特殊門還完好的比例。

- [ ] Task 1 完成後執行，把表貼進最終回報。若完好比例明顯低於使用者聽到的估計（第 3–5 層約一半、第 6 層起約 25 %），**停下回報 `BLOCKED:`**，不自行改機率。

---

### Task 1: Core：空門洞、卡開與命運規則

**Files:**
- Create: `Assets/Scripts/Core/Map/DoorFates.cs`
- Modify: `Assets/Scripts/Core/Map/RoomDoors.cs`、`ArrangedLayout.cs`、`ArrangementConnectivity.cs`
- Test: `Assets/Tests/EditMode/DoorFatesTests.cs`；修改 `ArrangedLayoutTests.cs` 中斷言「換成普通門」的測試

**Interfaces — Produces:**
- `EdgeDoorKind.Hole`：單向閘倒下後留下的洞。`ArrangedLayout.Rank(Hole)` = 0（對面有真門就用真門）；其他判斷與有門相同（對面有房 `Open`，朝空格 `FacesNothing`）。
- `RoomDoors.StuckOpen(RoomId, int)` / `SetStuckOpen(RoomId, int, bool)`，`CopyFrom`、`Clone` 都要帶。
- `ArrangementConnectivity.CanWalk`：`Hole` 雙向可走；`StuckOpen` 的防爆門可走（不看 `Locked`）。
- `ArrangementConnectivity.Repair`：`convert` 分支不再改成 `Swing`，改為：`Turnstile` → `Hole`；`Bulkhead` → `SetStuckOpen(true)` 且 `SetLocked(false)`。回傳值只含新建的普通門。
- `sealed class DoorFateResult { List<(RoomId Room, int LocalEdge)> Fallen; List<(RoomId Room, int LocalEdge)> Jammed; }`
- `static class DoorFates`：
  - `const float JamChance = 0.5f`
  - `bool CanOniWalk(RoomDoors doors, ResolvedEdge edge)`：`Open` 且門是 `Swing` 或 `Hole`，或 `StuckOpen` 的 `Rollup` / `Bulkhead`。
  - `bool OnisCanReachEverywhere(ArrangedLayout layout, RoomDoors doors)`：所有房間在 `CanOniWalk` 的圖上連成一塊。
  - `IReadOnlyList<(RoomId Room, int LocalEdge)> TurnstilesThatWillFall(FloorArrangement arrangement, RoomDoors doors, IReadOnlyList<RoomMove> moves)`：把 `moves` 套到 arrangement 的複本，回傳移動房間上 `HostsDoor` 的 `Turnstile`。之後 `Repair` 只會加排名較低的普通門，所以這份名單不會變。
  - `DoorFateResult AfterMove(ArrangedLayout layout, RoomDoors doors, IReadOnlyList<(RoomId Room, int LocalEdge)> falling, IReadOnlyList<(RoomId Room, int LocalEdge)> cycled, ulong floorSeed, int moveIndex)`
  - `DoorFateResult AtFloorStart(ArrangedLayout layout, RoomDoors doors, ulong floorSeed)`：只做保底，候選是所有 `Rollup` / `Bulkhead`。
  - `IReadOnlyList<(RoomId Room, int LocalEdge)> OpenWaysOnAStillFloor(ArrangedLayout layout, RoomDoors doors, ulong floorSeed)`：當 `OnisCanReachEverywhere` 為假，候選 = 連接不同連通塊的 `Turnstile` / `Rollup` / `Bulkhead`，依 `(RoomId, 邊號)` 排序後用該層種子導出的亂數挑一道，改成 `Swing`、`SetLocked(false)`、`layout.Refresh()`，重複到全通或沒有候選。回傳改掉的門。

`AfterMove` 依序：
1. `falling` 全部 → `Hole`。
2. `cycled` 每道用 `SeededRandom.Derive(floorSeed, Hash(moveIndex, room, edge))` 各擲一次 `JamChance`，中了就 `SetStuckOpen(true)`、`SetLocked(false)`。
3. 當 `OnisCanReachEverywhere` 為假：候選 = 連接不同連通塊、`Open`、在 `cycled` 內且未壞的門；有就挑一道卡開；沒有就挑連接不同連通塊的 `Turnstile` 倒下；兩者都沒有就停（不丟例外）。候選先依 `(RoomId, 邊號)` 排序，再用 `Derive(floorSeed, moveIndex)` 挑。

**Test（EditMode，名稱與斷言）：**
- `ATurnstileOnAMovedRoomFalls`、`ATurnstileOnAStillRoomStands`（無保底需求時）
- `AHoleIsWalkedBothWaysByPeopleAndOnis`、`AHoleFacingNothingIsNotAWayForAnyone`
- `AboutHalfTheCycledDoorsJam`：1000 道門、固定種子，中獎數在 450–550。
- `TheSameSeedJamsTheSameDoors`
- `ADoorsFateDoesNotDependOnTheOtherCycledDoors`：`cycled` 少一道時，其餘門的結果不變。
- `TurnstilesThatWillFallUsesTheNewArrangement`
- `RoomsCutOffBySpecialDoorsGetAWayForTheOni`：**兩間以普通門相連、對外全是特殊門**的情況，結果 `OnisCanReachEverywhere` 為真（單間檢查會漏掉這例）。
- `TheBackstopPrefersACycledDoorOverATurnstile`、`WithNoCycledDoorTheBackstopFellsATurnstile`
- `AtFloorStartOnlyDoesWhatTheOniNeeds`：鬼路已通時結果為空。
- `OnAStillFloorACuttingSpecialDoorBecomesASwingDoor`：結果 `OnisCanReachEverywhere` 為真；鬼路已通時不改任何門；同種子結果相同；改掉的門數等於原連通塊數減 1。
- `TheRepairNoLongerTurnsASpecialDoorIntoASwingDoor`
- `CloneAndCopyFromCarryStuckOpen`

- [ ] 寫測試，跑 `-testFilter DoorFatesTests`，確認因型別不存在而失敗。
- [ ] 實作，修改舊測試的期望，跑全部 EditMode，確認 0 失敗。

---

### Task 2: `Door`：捲門與防爆門自動開關、卡住

**Files:**
- Modify: `Assets/Scripts/Runtime/Door.cs`、`GrayboxAudio.cs`
- Test: `Assets/Tests/PlayMode/DoorCyclePlayTests.cs`

**Interfaces — Produces（`Door`，只對 `RollupGrate` / `BulkheadDoor` 有效，其他種類什麼都不做）：**
- `bool BeginAutoOpen()`：已打開（`IsGrateLifted` / `bulkheadTargetOpen`）或 `IsStuckOpen` 回傳 false 且不動；否則開始開啟、回傳 true。捲門速度沿用 `CrankDuration`，防爆門沿用 `BulkheadSlideSpeed`。
- `void CloseAfterCycle()`：關回去，恢復循環前的鎖與電力顯示。
- `void JamOpen()`：卡住演出後常開。
- `void SetStuckOpenNow()`：無演出直接常開（開局用）。
- `bool IsCycling`、`bool IsStuckOpen`。
- `void ResetCycle(bool stuckAtStart)`：回到開局狀態，無演出。
- `CanOniPass()`：`IsStuckOpen` 且非 `FacesNothing` 回傳 true；循環中維持現有判斷（門全開才過）。
- 朝外或朝空格的門也參與循環：`BeginAutoOpen` 照開，壞掉就是通往深淵的洞。警報那 10 秒、散開前就會露出深淵，這是刻意的。
- 已無鎖門機制（使用者 2026-11-06 取消，`SetSealed`/`IsSealed`/`UnsealAll` 已移除）；`Door.FacesNothing` 只讓 `CanOniPass` 為假。
- `GrayboxAudio.PlayDoorJam()`：程序合成的金屬卡死聲。

**規定：**
- 循環中與常開時，`UpdateRollupGrate` / `UpdateBulkheadDoor` 不處理互動；動畫照走。
- 捲門關閉：踏板下方到目標之間（寬 1.8 m、深 0.4 m）有 `Rigidbody` 非 kinematic 的身體就停在原處。重疊查詢用 `GrayboxLayers.Queries`。
- 防爆門關閉：兩片門內緣之間有這種身體就停；自動關閉時實心擋板到進度 < 0.05 才啟用。
- `JamOpen` 捲門：落下 0.2 m，上下抖兩次，回全開；防爆門：關到進度 0.85，抖兩次，回全開。兩者最後碰撞體都不擋路。火花用短暫 `ParticleSystem`，材質 `Sprites/Default`；防爆門螢幕變暗。
- 循環中燈號／螢幕琥珀（`TacticalUI.Notice` 的色值），不用新字串。

**Test（PlayMode）：**
- `AutoOpenLiftsTheGrateWithNoCrank`、`AutoOpenOpensTheBulkheadWithNoCardOrPower`
- `AfterCloseTheLockIsBack`：關回後無卡片不能開。
- `AClosingGrateStopsAtAHeadAndFinishesWhenItLeaves`：站立玩家在門下，踏板底 > 頭高、HP 不變；`MoveTo` 離開後 3 s 內全關。
- `AClosingBulkheadWaitsForTheBodyInTheDoorway`：同上。
- `AJammedDoorEndsWideOpenAndAnOniCanPass`：Breaker 身體通得過，`CanOniPass` 為真。
- `AJammedDoorFacingNothingStaysOpenAndIsNoWayForAnOni`
- `InteractingDuringTheCycleChangesNothing`、`ADoorThePlayerOpenedSitsOutTheCycle`
- `ResetCycleLeavesNoDoorHalfOpen`

- [ ] 寫測試，跑 `-testPlatform PlayMode -testFilter DoorCyclePlayTests`，確認失敗。
- [ ] 實作，跑到通過；再跑 `-testFilter Door`，確認沒有弄壞既有門測試。

---

### Task 3: 單向閘倒下

**Files:**
- Modify: `Assets/Scripts/Runtime/Door.cs`、`PhysicalProp.cs`、`GrayboxProps.cs`（若需要）、`GrayboxAudio.cs`；`Assets/Scripts/Core/Physics/PropCatalog.cs` 與 `PropKind` 所在檔
- Test: `Assets/Tests/PlayMode/TurnstileCollapsePlayTests.cs`；`Assets/Tests/EditMode/` 內 `PropCatalog` 相關測試（若列舉所有種類）

**Interfaces — Produces：**
- `PropKind.TurnstileFrame`：250 kg，`HalfX` 1.05、`HalfZ` 0.15、`Height` 2.7，`PhysicalPropSpec.StepOver = true`（新欄位，`PhysicalProp` 不登記導航方塊；只限躺平高度 ≤ `RigidCharacter.MaxStep`）。
- `PropKind.TurnstileCage`：60 kg，半徑 0.72、長 2.4，`RollingResistance` 0.02，可推動，會登記導航方塊。
- `Door.StartCollapseWarning()` / `StopCollapseWarning()`：燈狂閃、循環吱嘎聲（`GrayboxAudio.PlayTurnstileCreak`）。
- `Door.Collapse(bool outward)`：演出倒下。`outward` 為朝門外（朝向空格）；否則由 `CollapseSide()` 決定倒向。
- `int Door.CollapseSide()`：回傳 +1 / -1（沿 `Normal`）。先試門所屬房間；該側 2.1 × 2.9 m 的倒下範圍內有固定碰撞體（非本門與本邊的牆）就試對側；兩側都有就倒向門所屬房間。
- `Door.LayDown()`：無演出，直接成為倒地殘骸（開局用）。
- `bool Door.IsCollapsed`；`CanOniPass()` 在 `IsCollapsed` 且非 `FacesNothing` 時為真。
- `Door.ResetCollapse()`：銷毀殘骸，單向閘恢復。
- `GrayboxAudio.PlayTurnstileCollapse()`。

**做法（模型公開寫在 `Door.Collapse` 註解）：**
- **會移動樓層（`Reconfigures`）的單向閘**，`HeaderBox` 深度從 0.6 改成 0.3 m，`Indicator_*` 跟著移到 ±0.16。原因：躺平後高度要低於 `MaxStep` 0.35 才跨得過。第 1、2 層的單向閘不變。
- `Collapse` 關掉原有柱、梳、籠、轉子、`Wall_OniTurnstileBarrier` 的顯示與碰撞；`UpdateTurnstile` / `UpdateTurnstilePassage` 不再執行；生成兩個 `PhysicalProp`。本邊的門框零件（`FrameParts`）留著。
- **門框**（柱、梳、橫樑）：底邊以 `HingeJoint` 連房間 `Rigidbody`（螺栓剪斷前的轉軸），初始角速度 0.5 rad/s，轉到 70° 時移除關節，之後自由落地。靜止後移除它的 `Rigidbody`，碰撞體掛到當時腳下那間房，成為房間複合剛體的一部分，和牆一樣（`StepUp` 才踩得上去；若留自己的 kinematic 剛體，站在上面的人讀到的地面不是 `RoomPlatform`，第二次移動會滑掉）。靜止後不再是 `PhysicalProp`。忽略與本門、本邊牆和門框零件的碰撞。
- **籠子與轉子**：同時以 1 m/s 朝倒下方向推出，膠囊碰撞體，動力學，不登記為固定物。與門框互相忽略碰撞。
- 寫入 `noiseLog.Add(RoomA, RoomB, 1f, Midpoint, null)`，播巨響，靠近者 `PlayerController.Jolt`。
- 砸傷走現有路徑：`PhysicalProp.OnCollisionEnter` → `IImpactReceiver.TakeImpact`。不調數字。

**Test（PlayMode）：**
- `ACollapseLeavesAWalkableHole`：玩家走過，門框跨得過。
- `ABreakerWalksThroughAfterACollapse`：Breaker 走得過去，時限 20 s；種子 1–5，含籠子可能擋在門口的情況（靠推開）。
- `ATurnstileFallsAwayFromAFixedProp`
- `SomeoneInThePathIsHit`：倒下路徑上的玩家受傷，紀錄並印出分級（`COLLAPSEHIT tier=...`）；只斷言至少 `Graze`。
- `OutwardItFallsIntoTheAbyss`：朝空格時兩個殘骸都銷毀，洞口可摔落。
- `TheCrashIsHeard`：`DoorNoiseLog` 多一筆 loudness 1。
- `LyingFrameIsNoHigherThanAStep`：頂部 ≤ `RigidCharacter.MaxStep`。

- [ ] 寫測試，跑 `-testFilter TurnstileCollapsePlayTests`，確認失敗。
- [ ] 實作，跑到通過。再跑 `-testFilter Turnstile`，確認 `TurnstileMazeTests` 仍通過。
- [ ] 若 Breaker 種子中有被殘骸擋死的情況，**停下回報 `BLOCKED:`**（附數字），不自行調質量或把殘骸縮小。

---

### Task 4: `ReconfigDirector` 接線、開局保底與重置

**Files:**
- Modify: `Assets/Scripts/Runtime/ReconfigDirector.cs`、`RoomEdgeApplier.cs`、`GrayboxBootstrap.cs`
- Test: `Assets/Tests/PlayMode/DoorFatesPlayTests.cs`；調整 `RoomEdgeApplierPlayTests.cs`、`ReconfigSwapPlayTests.cs` 中依賴舊「換成普通門」的部分

**Interfaces：**
- Consumes：Task 1 的 `DoorFates`，Task 2、3 的 `Door` 方法。
- Produces：
  - `RoomEdgeApplier.ApplyFates(RoomMap map)`：依 `RoomDoors` 同步實體門。`Hole` 且未 `IsCollapsed` → `Collapse(outward: 該邊 FacesNothing)`；`StuckOpen` 且未 `IsStuckOpen` → 在循環中 `JamOpen()`，否則先開再卡。之後 `layout.Refresh()`、`Refresh(map, false)`。

**流程：**
- `to == Warning`：每道顯示中的 `Rollup` / `Bulkhead` 呼叫 `BeginAutoOpen()`，回傳 true 的記入 `cycled`（`(RoomId, localEdge)`）。
- `BeginMove()`：`moves` 決定後，`falling = DoorFates.TurnstilesThatWillFall(...)`，對這份名單 `StartCollapseWarning()`。吱嘎作響的就是會倒的，不在靠攏時重算。
- `CommitMove()`：維持現狀；`Repair` 可能已把門寫成 `Hole` / `StuckOpen`，實體要等到靠攏。
- `Closing → Idle`：`SnapHome` 之後依序 `DoorFates.AfterMove(layout, doors, falling, cycled, floorSeed, Done)` → `ApplyFates` → 其餘 `cycled` 呼叫 `CloseAfterCycle()` → `CloseWalls` → `RebuildAfterMove()` → `ForgetRoute`。`cycled` 是依 `(RoomId, 邊號)` 排序的 `List`。
- `GrayboxBootstrap`（非 `Reconfigures` 樓層）：特殊門寫入 `roomDoors` 的迴圈之後、緊接的 `arranged.Refresh()` 處呼叫 `DoorFates.OpenWaysOnAStillFloor(arranged, roomDoors, runSeed)`。建門與道具生成都在其後，所以被改掉的門不會生成，只有它需要的搖桿、鑰匙卡、保險絲也不會生成。
- `ResetFloor()`：每道門 `ResetCycle(firstDoors.StuckOpen(...))`、`ResetCollapse()`，開局就是 `Hole` 的再 `LayDown()`；清空 `cycled`。移除 `RoomEdge.Stashed` 與 `RoomEdgeApplier.Apply` 中「替換特殊門」的分支（已無人走到）。
- `GrayboxBootstrap`（`Reconfigures` 樓層，`Repair` 之後、建門之前）：`DoorFates.AtFloorStart(arranged, roomDoors, runSeed)`。導演在之後的 `AttachPlatforms` 才複製 `firstDoors`，所以重置會保留開局的破壞；測試要釘住這點。建門時 `Hole` 蓋單向閘後 `LayDown()`，`StuckOpen` 建門後 `SetStuckOpenNow()`。`LayDown` 要在導航建立之前。

**Test（PlayMode，第 3 或第 6 層，用 `TriggerNow`）：**
- `WarningOpensEverySpecialDoorOnTheFloor`：含沒移動的房間。
- `AfterTheMoveEachCycledDoorIsClosedOrJammed`
- `OnlyMovedRoomsTurnstilesFall`（鬼路已通的配置）
- `OnisNeverStandInARoomTheyCannotLeave`（既有測試）：擴大為第 3、6 層 × 種子 1–8，並加上 3 層種子 7（前次失敗的 Room_1_2）。
- `AFloorThatStartsCutOffForTheOniStartsWithABrokenDoor`：第 3 層種子 7；回合重置後那道門仍然是壞的，鬼路仍通。
- `TheTurnstilesThatCreakAreTheOnesThatFall`
- `OnStillFloorsOnisCanReachEveryRoom`：第 1、2 層 × 種子 1–20，`PropsEnabled = true`，`RoomMap.CanOniPassBetween` 的圖連成一塊，房間數等於全部（含第 2 層種子 7，原有鬼困在 1 間房）。
- `NoCrankOrCardForADoorThatWasReplaced`：掃同一批種子，場上沒有捲門就沒有 `ManualCrank`，沒有防爆門就沒有該層鑰匙卡和保險絲。
- `StillFloorsKeepSomeSpecialDoors`：掃同一批種子，輸出每層平均剩餘特殊門數；第 2 層平均低於 2 道時回報 `BLOCKED:`（實測約 2.6）。
- `ResettingAfterTheFatesPutsEveryDoorBack`、`ResettingMidCycleLeavesNoDoorHalfOpen`
- `TheSecondMoveLeavesBrokenDoorsBrokenAndWrecksOnTheirRoom`：第 6 層。
- `TheSameSeedBreaksTheSameDoorsAfterAReset`
- `ARealFloorComesThroughAMove`（既有）：仍通過，殘骸不算入既有的邊界檢查時要在測試註明。

- [ ] 寫測試，跑 `-testFilter DoorFatesPlayTests`，確認失敗。
- [ ] 實作，跑 `-testFilter "Reconfig|DoorFates|RoomEdge|Falling"`，確認通過。
- [ ] 若 `OnisNeverStandInARoomTheyCannotLeave` 仍有失敗，查明原因；與特殊門無關的回報 `BLOCKED:`，不放寬門檻。

---

### Task 4b: 滑動牆段與退場的門

**Files:**
- Create: `Assets/Scripts/Runtime/RoomEdgePanels.cs`
- Modify: `Assets/Scripts/Runtime/RoomEdge.cs`、`RoomEdgeApplier.cs`、`RoomMap.cs`（移除 `PendingPlugs`、`PlugCloser` 相關）、`GrayboxBootstrap.cs`、`Door.cs`、`ReconfigDirector.cs`、`NavBlocks.cs`（若讀 `Plug`）
- Test: `Assets/Tests/PlayMode/RoomEdgeSlidePlayTests.cs`；改寫 `RoomEdgeApplierPlayTests.AWallReturningOnSomeoneInAnOpeningPutsThemInTheRoom` 與其他讀 `PlugOn`／`PlugCloser` 的測試

**Interfaces — Produces：**
- `RoomEdgePanels`（`Reconfigures` 樓層每條有 `Plug` 的邊一個）：兩片各 1.15 m 寬的牆，碰撞體屬於房間複合剛體，合起來與舊 `Plug` 同位置同大小；打開時各往外滑 1.15 m，藏進 `WallLeft/WallRight` 內（厚度比牆略薄 1 cm，避免 z-fighting）。
  - `float Progress`（0 關、1 開）、`void Open()`、`void Close()`、`void Snap(bool open)`、`bool IsMoving`。`Seconds` = 1.5。
  - 在 `FixedUpdate` 移動。關閉時用 `GrayboxLayers.Queries` 查兩片之間與前方：有 `Rigidbody` 非 kinematic 的身體就停在原處，身體離開才繼續（和 Task 2 捲門同一套判斷，抽成共用方法）。
- `RoomEdge.PlugOn` 改為「目標是關」；新增 `RoomEdge.PlugFullyShut`。靜止樓層（1、2 層）牆段維持一整塊，行為不變。
- `RoomEdgeApplier.Refresh(map, false)`：開牆改呼叫 `Open()`；要補回的牆留到 `CloseWalls` 才 `Close()`。`Refresh(map, true)`（建樓層）和重置用 `Snap`。`PlugClearSpeed`、`PlugCloser`、`PendingPlug` 全部移除。
- `Door.Withdraw()`／`Door.Restore()`（只對 `StandardSwing`）：門板設 kinematic、碰撞體關閉，畫面上 1.5 s 沿自己的方向滑進牆裡；`Restore` 反向，結束時回到鉸鏈上關著。`bool IsWithdrawn`。`DoorShown` 為假的門，開局就在 withdrawn 狀態。
- `RoomEdge.SetState` 的門框分開：`SetFrameShown(bool)` 與門板狀態各自控制。

**流程（`ReconfigDirector`）：**
- `BeginMove`：輸掉的門的門框顯示（此時兩框重疊，無跳動），門板仍 withdrawn。
- `CommitMove`（靠攏開始）：`Refresh` → 這次要開的牆 `Open()`；這次輸掉的擺動門 `Withdraw()`；這次贏回來或朝空格的門 `Restore()`。
- `Closing → Idle`：輸掉的門隱藏門框；`CloseWalls` → 要補回的牆 `Close()`。`RebuildAfterMove` 的導航依目標狀態（`PlugOn`）建，不等滑完。
- `ResetFloor`：全部 `Snap` / 無動畫回到開局。

**Test（PlayMode，第 3 或第 6 層）：**
- `AWallSlidesOpenAsTheRoomsClose`：靠攏開始後 2 s 內 `Progress` = 1，途中可取到 0 與 1 之間的值。
- `AClosingWallStopsAtABodyAndFinishesWhenItLeaves`：玩家站在牆段位置，HP 不變、位置不被移動超過 5 cm；`MoveTo` 離開後 3 s 內全關。鬼也一樣。
- `ALosingDoorsLeavesSlideAwayAndItsFrameStaysUntilTheRoomsDock`
- `ANewWinnerDoorSlidesBackAndWorks`：玩家能推開走過。
- `ABreakerWalksThroughAfterAWallSlidOpen`
- `TheFloorStartsWithWallsInPlaceWithNoAnimation`：開局第一幀 `Progress` 已到位。
- `ResettingMidSlideLeavesEveryWallAsTheFloorBegan`
- `StillFloorsKeepOnePieceWalls`：第 1、2 層牆段仍是一整塊。

- [ ] 寫測試，跑 `-testFilter RoomEdgeSlidePlayTests`，確認失敗。
- [ ] 實作，跑 `-testFilter "RoomEdge|Reconfig|TurningRoom|Falling"`，確認通過。
- [ ] 若 `ReconfigSwapPlayTests.EveryRoomReachesTheExitAfterAMove` 或 `ARealFloorComesThroughAMove` 因滑動時間失敗，查明原因；不得把滑動時間改短來過關，回報 `BLOCKED:`。

---

### Task 5: 跳門實測、文件與全套驗證

**Files:**
- Create: `Assets/Tests/PlayMode/EmergencyJumpPlayTests.cs`、`DoorFatesRecordingTests.cs`
- Modify: `CLAUDE.md`、`docs/design/decisions.md`、`.opencode/skills/unity-graybox/SKILL.md`

**Interfaces：** Consumes 全部前面任務；不產生新執行期介面。

**實測（`[Explicit]`，只紀錄不斷言，不得用來調參）：**
- `MeasureSprintJumpAcrossTheGap`：對齊的門口兩側，間距 2、3、4、4.4 m，起跳速度 走路、跑步、衝刺，房間靜止與散開中各一輪；輸出 `JUMPGAP gap=.. speed=.. moving=.. result=landed|fell`。
- `MeasureGrabbingTheFarEdge`：剛好跳不到時，`PlayerClimb` 是否攀住；輸出 `JUMPEDGE result=climbed|fell`。

**錄影（`[Explicit]`，圖形，`HIDENSEEK_SHOTS`）：** `RecordACollapse`、`RecordAJam`（第一人稱＋旁觀）。

- [ ] 跑兩個實測和 Task 0 的掃描，把結果貼進最終回報。
- [ ] `CLAUDE.md`：在 D-080 之後加一段「特殊門的命運（D-081，草案）」，寫規則、`DoorFates`、`Hole`、`StuckOpen`、倒下模型、第 1、2 層的開局保底、滑動牆段與退場的門（`RoomEdgePanels`、`Door.Withdraw`）；更新 `ArrangementConnectivity` 舊敘述（換成普通門、`Stashed`）。
- [ ] `decisions.md`：加 D-081，**狀態為草案**，引用使用者的選擇（2026-11-06）；同步修改 D-080 中「改成普通門」的句子，註明已被取代。
- [ ] `SKILL.md`：同步門的行為。
- [ ] 跑全套 EditMode、PlayMode。已知不穩定測試失敗時單獨重跑並回報；其他失敗要查。
- [ ] 重新產生場景（`GrayboxSceneBuilder.Build`）。Mac app 由主持人重建，實作者不跑（玩家可能正在玩）。
- [ ] 確認工作區沒有 `Assets/InitTestScene*.unity`。最終回報列出：實際行為、偏離計畫之處與玩家看得到的後果、未驗證項目。
