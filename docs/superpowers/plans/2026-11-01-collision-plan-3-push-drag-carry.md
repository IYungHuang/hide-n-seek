# 碰撞計畫 3：推、拖、搬與力的傳遞 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 角色可以有意識地持續推、拖、搬場景物件，門會透過門扇推動擋在後面的物件，魔王把推得動的物件當成高成本而不是牆（spec §5.7）。

**Architecture:** 力怎麼算放在 Core（純函式 `PushRules`，沿用 `TipRules` 的資料），物件怎麼動仍由 PhysX 決定（plan 2 的原則）。Runtime 每幀把「施力 × 時間」用 `ForceMode.Impulse` 加到剛體上（Update 裡加力，不能用 `ForceMode.Force`：一個 FixedUpdate 之間有幾個 Update 就會加幾次）。角色這一側仍由 `BodyMotion` 驅動，只是推、拖、搬時質量加上物件的份額，並繼續用 `CharacterContacts.LimitIntoProps` 不讓身體跑得比物件快。

**Tech Stack:** Unity 6000.3.10f1, C#, NUnit (EditMode/PlayMode), PhysX rigidbodies.

**Spec:** `docs/superpowers/specs/2026-10-31-collision-and-interaction-design.md` §5.7, §5.8, §6, §7（「氣瓶擋門」「刻意推倒」兩條）。前一個計畫：`docs/superpowers/plans/2026-11-01-collision-plan-2-props-and-doors.md`。

## Global Constraints

- Core (`Assets/Scripts/Core`) 不得引用 `UnityEngine`；規則不讀外觀（D-039）。
- 物件的運動由 PhysX 決定；Core 公式只推導數值與做測試，不另外裁決結果。
- 新物件 = `PropCatalog` 一筆資料（＋外形），不在程式裡依物件種類分支（除了外形建造）。
- 玩家舉重上限 25 kg（spec §5.7，使用者同意）。
- 操作：按住滑鼠右鍵／手把左扳機（LT）抓住面前的物件，放開就鬆手；按住時往前是推、往後是拖，夠輕就搬起（spec §8 第 4 條）。
- UI 字串只能用 Cubic11 字型裡有的字（`TerminalThemePlayTests` 會掃）。
- 所有會動的東西檢查 `GrayboxGame.IsSimulationRunning`。
- PlayMode 測試在 `PlayModeSetUp` 裡關掉物件生成（`PropsEnabled = false`），自己生成要測的物件（照 `PropArenaTests` 的做法）。
- 不 commit、不開分支（協調者負責）。

## 協調者替使用者做的決定（報告時列出，等使用者確認）

1. **新物件兩種**（spec §5.7 提到但 §6 表沒有的）：
   - `SingleCylinder` 單支鋼瓶：直徑 0.23 m、高 1.45 m、70 kg（50 公升裝滿）、重心 0.70 m、μ 0.45、e 0.3、可動。立著是圓柱；倒地後能滾（PhysX 的 `CapsuleCollider` 或圓柱網格會自己滾），滾動阻力照投擲罐的做法另加（係數見 Task 2）。
   - `SmallCrate` 小木箱：0.5 × 0.4 × 0.4 m、15 kg、重心 0.20 m、μ 0.5、e 0.2、可動、搬得起。
2. **擺放**：每個房間在原本的物件抽完之後，再用同一個亂數抽 0 或 1 個「散件」（`SingleCylinder` 或 `SmallCrate` 各半），放在還空著的角落。原本的抽法完全不變（既有種子的佈局不變）。死路房間只放搬得起的散件（`SmallCrate`），因為搬得起的東西不會把唯一的門封死。
3. **推、拖、搬的手部姿勢**沿用已核准的 `push` 姿勢（`ArmPose.Push`，雙手向前），不新做 Blender 姿勢。搬起時物件掛在雙手前方 0.55 m、胸口高。
4. **魔王**：推得動的物件（魔王出力 > 靜摩擦）在魔王的房間尋路格裡是高成本格，不是牆；推不動的仍是牆。魔王不會拖或搬。
5. **門推物件**：門扇碰到可動物件時，物件吃到的力 = 推門者出力 × 槓桿比（推門者到鉸鏈的距離 ÷ 物件接觸點到鉸鏈的距離）；門開到物件目前允許的角度為止，推不動就卡住（沿用 `IsJammed`）。門扇本身與物件之間不讓 PhysX 碰撞（門扇是瞬移的非剛體，交給 PhysX 會把物件彈飛）。

## Review Focus

1. 抓著物件被魔王抓住、被撞倒、出局、按暫停、換層：一定要放手，物件不能留在「被抓住」狀態（不受重力或懸空）。
2. 搬著物件穿牆：搬起的物件是剛體被拉向手前的點，不能是瞬移，否則會穿牆；靠牆時物件被牆擋住，玩家照樣能走。
3. 兩名玩家同時推同一個 200 kg 氣瓶組：合力 840 N 要推得倒（spec §7），一個人 420 N 推不倒也推不動。
4. 門後的氣瓶組：一名玩家推門推不開（門卡住），重甲魔王推得開；倒地的單支鋼瓶只讓門變慢。
5. 魔王遇到擋路的可動物件不能原地卡住：推得動就推過去，推不動就繞路（魔王不允許停著不動）。

---

### Task 1: Core `PushRules` 與新物件資料

**Files:**
- Create: `Assets/Scripts/Core/Physics/PushRules.cs`
- Modify: `Assets/Scripts/Core/Map/PropBox.cs`（`PropKind` 加 `SingleCylinder`, `SmallCrate`；`PropShapes` 加尺寸常數與 `Boxes` 分支）
- Modify: `Assets/Scripts/Core/Physics/PropCatalog.cs`（兩筆資料）
- Modify: `Assets/Scripts/Core/Character/BodySpec.cs`（`LiftLimit`：玩家 25，魔王 0）
- Test: `Assets/Tests/EditMode/PushRulesTests.cs`, `PropCatalogTests.cs`

**Interfaces:**
- Produces:
  - `PushRules.ContactForce(float drive, float bodyMass, PhysicalPropSpec prop) -> float`：身體推得動時傳給物件的法向力 N。推不動（drive ≤ μ·m·g）時回 drive（全部壓在物件上，由 PhysX 的靜摩擦擋住）。推得動時 N = f + m_p·(drive − f)/(m_b + m_p)，f = μ·m_p·g（兩者一起加速）。
  - `PushRules.CanLift(BodySpec body, PhysicalPropSpec prop) -> bool`：prop.Movable 且 prop.Mass ≤ body.LiftLimit。
  - `PushRules.CanShift(float drive, PhysicalPropSpec prop) -> bool`：prop.Movable 且 drive > μ·m·g（等同 `TipRules.SteadyPushSlides`，直接呼叫它）。
  - `PushRules.CarriedMass(BodySpec body, PhysicalPropSpec prop, GripMode mode) -> float`：`Carry` = body.Mass + prop.Mass；`Drag`/`Push` = body.Mass + prop.Mass（一起動時）；`None` = body.Mass。
  - `enum GripMode { None, Push, Drag, Carry }`（Core）。
  - `BodySpec.LiftLimit`（float，玩家 25，所有魔王 0）。
  - `PropKind.SingleCylinder`, `PropKind.SmallCrate`；`PropShapes.SingleCylinderRadius` 0.115, `SingleCylinderHeight` 1.45, `SmallCrateHalfX` 0.25, `SmallCrateHalfZ` 0.20, `SmallCrateHeight` 0.40。`Boxes` 對兩者各回一個方塊（圓柱用外接方塊）。
  - `PhysicalPropSpec.RollingResistance`（float，預設 0；`SingleCylinder` 0.02 = 鋼瓶在水泥地的滾動阻力係數）。

- [ ] **Step 1: 寫失敗測試** `PushRulesTests`：
  - `OnePlayerCannotShiftTheGasCylinderArray`：`CanShift(420, For(GasCylinder))` 為 false（μmg = 0.45·200·9.81 ≈ 883 N）。
  - `TwoPlayersToppleTheArrayWithASteadyPush`：`TipRules.SteadyPushTopples(For(GasCylinder), 840, 1.41, +X)` 為 true；`(420, 1.41, +X)` 為 false。（spec §7「刻意推倒」；若以肩高 1.41 m 算出的門檻與 spec 的 1.2 m 推導不同，以這個測試的實際結果為準並在回報中寫出門檻值。）
  - `APlayerCanDragTheSingleCylinderButNotLiftIt`：`CanShift(420, SingleCylinder)` true（μmg ≈ 309 N），`CanLift(Player, SingleCylinder)` false。
  - `APlayerLiftsTheSmallCrate`：`CanLift(Player, SmallCrate)` true；`CanLift(Standard oni, SmallCrate)` false。
  - `ContactForceSharesTheAcceleration`：drive 420、body 70、SmallCrate 15 kg：N = f + 15·(420 − f)/85，f = 0.5·15·9.81；斷言誤差 0.5 N。推不動時 `ContactForce(420, 70, GasCylinder)` == 420。
- [ ] **Step 2: 跑 EditMode 確認失敗**（編譯錯誤也算）。
- [ ] **Step 3: 實作** 上面的介面與資料；`PropCatalogTests` 加兩筆新資料的斷言（質量、可動）。
- [ ] **Step 4: 跑 EditMode 全部通過。**

### Task 2: 新物件的外形、擺放與滾動

**Files:**
- Modify: `Assets/Scripts/Runtime/GrayboxProps.cs`（建造兩種新外形：鋼瓶 = 灰綠圓柱 + `CapsuleCollider`（或凸面圓柱 `MeshCollider`，照投擲罐 `ThrowableCanister` 的做法）、小木箱 = 棕色方塊 + `BoxCollider`；都掛 `PhysicalProp`）
- Modify: `Assets/Scripts/Runtime/Physics/PhysicalProp.cs`（`RollingResistance > 0` 時，碰地且在滾動的剛體每個 FixedUpdate 加反向角速度阻力，照 `ThrowableCanister` 的滾動阻力寫法：係數 × g / 半徑）
- Modify: `Assets/Scripts/Core/Map/PropPlanner.cs`（散件，見決定 2）
- Test: `Assets/Tests/EditMode/PropPlannerTests.cs`、`Assets/Tests/PlayMode/PhysicalPropPlayTests.cs`

- [ ] **Step 1: 失敗測試**：
  - EditMode `ExistingLayoutsAreUnchangedByLooseProps`：同一種子下，`Plan` 回傳的前 N 筆（原本那些）與加散件前相同（用一個寫死的種子，先在改動前記下結果）。
  - EditMode `DeadEndRoomsOnlyGetLiftableLooseProps`：20 個種子，死路房間的所有物件 `!Movable || CanLift(Player, spec)`。
  - EditMode `EveryRoomHasAtMostOneLooseProp`。
  - PlayMode `AToppledSingleCylinderRollsAndStops`：橫放鋼瓶給 1.5 m/s 側向滾速，3 秒內停下、滾的距離 > 0.5 m（比同速滑動遠）。
- [ ] **Step 2: 確認失敗。**
- [ ] **Step 3: 實作。** 散件在 `Ensure` 呼叫之後抽：每個房間 `random.NextInt(2)` 決定有沒有，再 `random.NextInt(2)` 選種類，角落從還空著的裡抽。
- [ ] **Step 4: EditMode + 相關 PlayMode 通過。**

### Task 3: 持續推（任何身體）

**Files:**
- Modify: `Assets/Scripts/Runtime/Physics/CharacterContacts.cs`（新的 `PushProps(IPhysicalBody body, Vector3 wantedPlanar, float drive, float dt)`，靜態，由控制器在 `LimitIntoProps` 之前呼叫）
- Modify: `Assets/Scripts/Runtime/PlayerController.cs`, `Assets/Scripts/Runtime/OniController.cs`（呼叫它；推的時候 `BodyMotion` 用 `PushRules.CarriedMass`）
- Test: `Assets/Tests/PlayMode/PropPushPlayTests.cs`

**Interfaces:**
- Consumes: `PushRules.ContactForce`, `IPhysicalProp.TakeImpulseAt`, `IPhysicalBody.ShoulderPoint`。
- Produces: `CharacterContacts.PushProps(...) -> IPhysicalProp`（回傳正在推的物件，沒有回 null）；`IPhysicalBody` 不改。

推的條件：身體在 `PropContactSlack` 內貼著物件、想走的方向朝向物件（wanted·n > 0.1 m/s）、接觸的相對速度 < `PropMinClosing`（大於的話是撞擊，由 `ResolveProps` 處理）。施力 = `ContactForce(drive × max(0, wantedDir·n), ...)` 沿法線，作用在 `ShoulderPoint` 對物件的最近點；每幀 `TakeImpulseAt(n × force × dt, point, body)`。推得動時身體速度由 `LimitIntoProps` 限制在物件速度，所以自然一起動。

- [ ] **Step 1: 失敗測試**（`PropArenaTests` 的場地）：
  - `OnePlayerLeansOnTheArrayAndNothingMoves`：玩家貼著 200 kg 氣瓶組往前走 3 秒，物件位移 < 0.05 m、沒倒。
  - `TwoPlayersPushTheArrayOver`：兩名玩家並排貼著同一面往前推，5 秒內 `IsToppled`。
  - `APlayerPushesTheSmallCrateAlong`：推 3 秒，箱子移動 > 1.5 m，玩家速度 < 自己的跑速（被拖慢）。
  - `TheBreakerPushesTheArrayAside`：重甲魔王（660 N）貼著氣瓶組往前推 3 秒（不助跑），氣瓶組移動 > 0.1 m 或倒下。（660 < 883 時這條預期失敗 → 改斷言「不動」，並在回報中寫明：spec 說重甲型「推得開」指的是撞，不是持續推。）
- [ ] **Step 2: 確認失敗。**
- [ ] **Step 3: 實作。**
- [ ] **Step 4: 新測試 + `PropContactPlayTests` + `PropImpactPlayTests` 通過。**

### Task 4: 抓住、拖、搬（玩家）

**Files:**
- Modify: `Assets/Scripts/Core/Input/IPlayerInput.cs`（`PlayerInputFrame.GripHeld`：按住）
- Modify: `Assets/Scripts/Runtime/KeyboardMouseInput.cs`（`Input.GetMouseButton(1)`）、`GamepadInput.cs`（`pad.leftTrigger.isPressed`）
- Create: `Assets/Scripts/Runtime/Physics/PropGrip.cs`（玩家身上的元件，每個 `PlayerRig` 一個）
- Modify: `Assets/Scripts/Runtime/PlayerRig.cs`（建立 `PropGrip`、在被抓 / 倒地 / 出局 / 逃出 / `ResetRound` / 換層時 `Release()`）
- Modify: `Assets/Scripts/Runtime/PlayerController.cs`（`BodyMotion` 用 `PushRules.CarriedMass(body, prop, grip.Mode)`）
- Modify: `Assets/Scripts/Runtime/PlayerBodyView.cs`（`GripMode != None` 時手部模式用 `push` 姿勢，進度 0、`pulled` 0；道具、被抓、瞄準優先）
- Test: `Assets/Tests/PlayMode/PropGripPlayTests.cs`

**Interfaces:**
- Produces: `PropGrip.Mode`（`GripMode`）、`PropGrip.Held`（`IPhysicalProp` 或 null）、`PropGrip.Release()`、`PropGrip.Reach` const 0.9 m（肩到物件最近點的水平距離上限）。

行為：
- 按下時，找 `PhysicalProps.All` 中可動、`ClosestPoint(ShoulderPoint)` 水平距離 ≤ `Reach`、在視線前方 60° 內最近的一個；沒有就什麼都不做（按住也不重找，放開再按才重找）。
- `CanLift` → `Carry`：剛體保持非 kinematic，每個 FixedUpdate 用速度驅動拉向「相機前 0.55 m、胸口高」的點（目標速度 = 距離差 / 0.1 s，力上限 = 物件重 + 玩家出力），角速度阻尼調高；物件被牆擋住就停在牆邊。物件離目標點 > 0.6 m（卡住或被撞開）就自動放手。搬著時 `LimitIntoProps` 忽略這個物件（不然會擋住自己）。
- 不能搬 → 往前走是 `Push`（Task 3 的路徑），往後或側向走是 `Drag`：在抓住的點施力朝向玩家，力 = `ContactForce(drive × 往後的程度, ...)`，身體與抓點的距離不能超過抓住時的距離 + 0.1 m（像繩子：超過就把玩家的速度沿那個方向限制成抓點的速度）。推不動的物件拖不動，玩家就停住。
- 放開按鍵 → `Release()`：物件保留當下速度。

- [ ] **Step 1: 失敗測試**：
  - `HoldingRightMouseLiftsTheSmallCrate`：腳本輸入 `GripHeld`，面對小木箱 0.6 m，0.5 秒後箱子離地 > 0.5 m、在玩家前方。
  - `ACarriedCrateDoesNotPassThroughAWall`：搬著箱子走向牆 2 秒，箱子中心與牆面距離 ≥ 箱子半深 − 0.02。
  - `ReleasingDropsTheCrate`：放開後 1 秒箱子落地。
  - `DraggingTheSingleCylinderBackwards`：抓住倒地鋼瓶往後走 3 秒，鋼瓶跟著移動 > 1 m，玩家比空手慢。
  - `TheArrayCannotBeDragged`：抓氣瓶組往後走 2 秒，物件位移 < 0.05 m，玩家位移 < 0.15 m。
  - `BeingGrabbedLetsGo`：搬著箱子時呼叫 `PlayerGrab.Begin`（照 `GrabPlayTests` 的做法），`PropGrip.Mode == None`。
- [ ] **Step 2: 確認失敗。**
- [ ] **Step 3: 實作。**
- [ ] **Step 4: 新測試 + `GrabPlayTests` + `ThrowAimPlayTests` + `BodyViewPlayTests`（若有）通過。**

### Task 5: 門推物件（力的傳遞）

**Files:**
- Modify: `Assets/Scripts/Runtime/Door.cs`（`MaxOpenAngle` 加上 `PhysicalProps.All`；可動物件被門扇推）
- Test: `Assets/Tests/PlayMode/DoorPropPlayTests.cs`

**Interfaces:**
- Consumes: `IPhysicalProp.ClosestPoint`, `TakeImpulseAt`, `PushRules.ContactForce`, `DoorGeometry.MaxClearAngle`。

做法：門扇與所有物件碰撞體 `Physics.IgnoreCollision`（物件生成或門建好時設定一次）。每幀對擺動路徑上的每個物件，以物件碰撞體在門扇高度（0.9 m）的最近點當作圓（半徑取該點到物件中心的水平距離與 0.1 的較小值，或直接用足跡外接方塊的四個角各算一次 `MaxClearAngle` 取最小），得到門扇最多能開到的角度。固定物件：只限制角度。可動物件：若推門者想開得更大，對物件施力 = 推門者出力（`Effort.DriveForce`）× 推門者到鉸鏈距離 ÷ 接觸點到鉸鏈距離，方向為門扇在接觸點的切線方向；物件動了，下一幀角度上限自然變大。

- [ ] **Step 1: 失敗測試**：
  - `TheArrayBehindADoorJamsItForOnePlayer`：氣瓶組立在門扇開門路徑上 0.3 m 處，玩家推門 3 秒，門角度 < 25°、`IsJammed` 為 true。
  - `TheBreakerOpensTheDoorAgainstTheArray`：同場景重甲魔王推門（從 3 m 外以追逐速度衝來），門最後 > 45°。
  - `ASingleCylinderOnlySlowsTheDoor`：倒地鋼瓶在路徑上，玩家推門，2 秒內門 > 60°，但比沒有鋼瓶時慢（同時間角度較小）。
  - `TheDoorNeverFlingsAProp`：任何情況下物件速度 < 3 m/s。
- [ ] **Step 2: 確認失敗。**
- [ ] **Step 3: 實作。**
- [ ] **Step 4: 新測試 + `DoorTests` + `TurnstileMazeTests` 通過。**

### Task 6: 魔王把推得動的物件當成高成本

**Files:**
- Modify: `Assets/Scripts/Core/Map/RoomNavGrid.cs`（格子有成本：牆 = 不可走、`Costly` = 可走但每格成本 × `PushableCost` 6）
- Modify: `Assets/Scripts/Runtime/RoomMap.cs`（`SetPropBlocks` 帶上「推得動與否」，依呼叫者的出力判斷；最簡單：`PropBox` 帶 spec 的 `Mass`/`Friction`，`RoomNavGrid` 建格時用該魔王的 drive 判斷）
- Modify: `Assets/Scripts/Runtime/OniController.cs`（建格時把自己的 `Effort.DriveForce` 傳進去）
- Test: `Assets/Tests/EditMode/RoomNavGridTests.cs`、`Assets/Tests/PlayMode/PropNavigationPlayTests.cs`

- [ ] **Step 1: 失敗測試**：
  - EditMode `APushableBoxIsCostlyNotSolid`：推得動的方塊所在格可走但成本較高；有等長的空路時走空路；唯一的路經過它時會走過它。
  - PlayMode `TheOniPushesASmallCrateOutOfTheWay`：走廊唯一的路上放小木箱，魔王追玩家時 6 秒內通過（箱子被推開）。
  - PlayMode（既有）倒下的氣瓶組仍讓魔王繞路（標準魔王 525 N 推不動 200 kg）。
- [ ] **Step 2: 確認失敗。**
- [ ] **Step 3: 實作。**
- [ ] **Step 4: `OniSimulationTests`、`PropNavigationPlayTests`、`RoomNavGridTests` 通過。**

### Task 7: 提示、文件

**Files:**
- Modify: `Assets/Scripts/Runtime/GrayboxHUD.cs`（單人：面前有可抓的物件時，畫面中下方一行小字 `[右鍵] 抓住`；手把 `[LT] 抓住`；抓著時 `搬起` / `推` / `拖`。字必須在 Cubic11 裡）
- Modify: `docs/design/decisions.md`（D-059 草稿，狀態「實作中」，列出上面五個協調者決定並註明「待使用者確認」）、`CLAUDE.md`（Architecture 加一條 **Push, drag and carry (D-059)**）、`.opencode/skills/unity-graybox/SKILL.md`（同步合約）
- Test: `TerminalThemePlayTests`（既有）

- [ ] **Step 1:** 加提示與文件。
- [ ] **Step 2:** 完整 EditMode 與 PlayMode 都通過（記下總數）。
