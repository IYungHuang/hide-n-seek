# 碰撞計畫 3b（剛體角色版）：搬、拖、門推物件、魔王繞路照真實力學 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 把計畫 3（`22f964e`）剩下為了湊結果而做的近似拿掉。角色已經是剛體（D-061，`rigid-characters` 的 `061b7b2`），所以搬、拖、門推物件、魔王繞路成本都改成「有上限的力」，由 PhysX 算運動。

**Architecture:** 手和物件之間是一條有力量上限的彈簧阻尼，作用力與反作用力同時加在兩個剛體上，跟被魔王抓住用的是同一套（`PlayerGrab.FixedUpdate`，抽成共用的 `GripSpring`）。現有雙開扇門的門扇從運動學剛體改成鉸鏈上的動態剛體：門的規則照舊決定「想轉多快」，可用的扭力由推門的人決定，碰到物件就由 PhysX 照碰撞推開或卡住。真正的門弓器鉸鏈門仍是另一種門（附錄，backlog B-020）。

**Tech Stack:** Unity 6000.3.10f1, C#, PhysX（Improved Patch Friction 開著）, NUnit EditMode/PlayMode。

**Spec:** `docs/superpowers/specs/2026-10-31-collision-and-interaction-design.md` §5.3、§5.7、§5.8、§7；計畫 3：`docs/superpowers/plans/2026-11-01-collision-plan-3-push-drag-carry.md`；剛體角色：`docs/superpowers/plans/2026-11-02-rigid-body-characters.md`、D-061。

---

## 已經做完的（剛體角色計畫，不再做）

- 舊 Task 1 的大部分：`StrengthSpec`（Human 245/400/1000 N、手 μ 0.5、鞋底 μ 0.8；魔王依 (體重/70)^(2/3) 放大）、`BodySpec.Strength`、`PushRules.GripLimit`、`BodyMotion.TractionLimit`、`BodyMotion.BrakeAccel`。
- 舊 Task 2：推改成肩高的手臂碰撞體（`PushHands`），由 PhysX 傳力；拿掉了 `PushProps`、施力點下移、走路推力縮放、`PushFollowReach`、`PropMinClosing`。
- 被抓住：有上限的彈簧阻尼（0.1 s 臨界阻尼，上限 = 魔王的 `GripLimit`）。

## 白話先講：做完之後仍然不是真的

1. **手和物件之間是一條彈簧，不是手指。** 握點固定在抓到的那一點，手不會沿物件滑動；彈簧的硬度由「0.1 s 臨界阻尼」決定（跟被抓用同一個數，是模型的選擇，不是量出來的）。力超過手的上限時，彈簧只出到上限，物件就落後或下垂。
2. **搬著的東西不會撞到自己。** 搬著時物件和自己的膠囊互不碰撞（手在身體前面，膠囊是直筒，不互相忽略的話箱子會卡進膠囊）。
3. **現有雙開扇門仍由規則決定想轉多快。** 物理決定的是「推得動多少」：可用扭力 = 推門者的出力 × 力臂；關門用的扭力見取捨 A。真正被人用身體撞開、門弓器拉回的門是另一種門（附錄）。
4. **魔王沒有推的動畫（B-025），所以用胸口碰物件。** 本計畫不改這點；破門者撞倒氣瓶組那條測試仍然略過，頂門推氣瓶組那條在 Task 3 重新算預期。

## 取捨（使用者 2026-11-01 回答：A、B、C 都照建議）

- **A. 門自己關回去的力從哪來。** 現在的門照規則以 120°/s 關回去，沒有力的來源。門扇變成動態剛體之後，關門要有扭力。
  - **建議：** 用 EN 1154 第 3 級門弓器的最小關門力矩 18 N·m（參考資料表），規則的 120°/s 當成這個扭力下的最高速度。代價：50 kg、0.93 m 的門扇轉動慣量約 14.4 kg·m²，18 N·m 從靜止加速到 120°/s 要約 1.7 s，所以門關得比現在慢（現在一放手就是 120°/s）；擋在門後的東西會被 18 N·m 推，推不動就停住。
  - 另一個選項：關門不受力限制（運動學），只有開門受推門者的力限制。比較省事，但門關上時會無限大力地把物件推開，不是真的。
- **B. 搬著的物件撐不住時何時鬆手。** 舊計畫寫「需要的力持續 0.3 s 超過上限就鬆手」，0.3 s 是我隨手訂的時間窗。
  - **建議：** 不用時間窗。手離握點的距離超過手臂長（`BodySpec.ArmReach`）就鬆手：彈簧只出到上限，物件會往下掉、離開手，等距離超過手臂伸直的長度，手就是抓不住了。
- **C. 拖重物時角色的感覺。** spec 寫「拖時質量加上物件」，那是把人和物件當成一整塊的近似。改成彈簧後，拖 70 kg 鋼瓶時角色會被拉慢、轉彎變鈍，但不是精確的「質量相加」。
  - **建議：** 照彈簧的結果，不另外加質量；這會改 spec §5.3 的一句話，請你確認。

---

## 參考資料（力量上限的來源）

| 量 | 值 | 來源與說明 |
|---|---|---|
| 鞋底對乾混凝土的靜摩擦 | μ = 0.8 | 橡膠對乾混凝土 0.8–1.0；取低值（鞋底有花紋、地面有灰）。已在 `StrengthSpec.SoleFriction`。 |
| 雙手在胸前撐住的力（搬） | 245 N（= 25 kg × g） | spec 同意的舉重上限 25 kg；NIOSH 搬舉公式負荷常數 23 kg、靜態手臂舉力平均約 240 N。已在 `StrengthSpec.HoldForce`。 |
| 雙手往回拉的力（拖） | 400 N | 成年男性最大等長拉力平均約 400 N（二手資料）。已在 `StrengthSpec.PullForce`。 |
| 手握住不滑脫 | 1000 N × 手 μ 0.5 = 500 N | 雙手最大握力平均 997 ± 176 N；手對金屬／木頭 μ 0.5 是我的估計（待確認）。比拉力大，所以拖的時候手臂先到上限。 |
| 門扇 | 每片 50 kg，長 0.93 m | D-058；轉動慣量 I = m·L²/3 ≈ 14.4 kg·m²。 |
| 門弓器 | 18 N·m | EN 1154 第 3 級最小關門力矩（≤ 950 mm、≤ 60 kg 的門）。取捨 A 才用到。 |

---

## Global Constraints

- 不得有為了湊結果而調的係數、時間窗、速度上限、移動的施力點或自訂成本倍數。每個數字要嘛來自上面的參考資料、要嘛來自物件規格（`PropCatalog`）或量出的身體（`BodySpec`）、要嘛由力學公式推出。測試的預期值也由力學推出，不是由想要的手感決定。
- 照真實做會出問題時（PhysX 不穩、角色被夾住、門扇彈飛、測試結果與推導不符），**停下來回報 BLOCKED**，附量到的數字與可能的取捨，由使用者決定；不得自己加修正。
- 規則不讀骨頭（D-039）；`BodySpec` 既有數值（質量、腿力、煞車力、量出的尺寸）不改。
- 物理位置一律用剛體位置（`PhysicalPosition`），測試放置角色用 `MoveTo`，等待用遊戲秒數或 `WaitForFixedUpdate`，不用幀數（物理是 50 Hz）。
- 測試不把人或物件放在規則的邊界上（例如剛好在聽得到的距離、剛好在抓得到的距離）；預期值要留出由推導算出的餘量。
- 分支 `collision-plan-3b-rigid`，從 `rigid-characters`（`061b7b2`）開。由協調者提交，子代理不 commit。
- D-059 改寫為新內容，狀態「實作中，待使用者確認」，不得寫已確認。

## Review Focus

1. 搬著 15 kg 小木箱轉身、跑步：角色不能被拉飛或抖動，箱子不能穿過牆（彈簧力有上限，箱子 `ContinuousDynamic`）。測試在 Task 2。
2. 門扇夾在倒下的氣瓶組與門框之間：門扇不能穿過門框或彈飛（鉸鏈角度限制、門扇速度有上限由扭力推出）。測試在 Task 3。
3. 偷看門縫（E）時門扇維持在偷看角度：關門扭力 18 N·m ÷ 0.93 m ≈ 19 N，遠小於手的上限，手扶得住。測試在 Task 3。
4. 魔王推不動物件時不能原地卡住（§5.8）：推不動的成本是無限大，就是牆。測試在 Task 4。
5. 雙人同時推同一個氣瓶組：兩份力相加（840 N > 765 N 推倒）。`TwoPlayersToppleTheArray` 保留，預期由 `TipRules` 推出。

---

### Task 1: 舉得動由手力決定，拿掉 `LiftLimit` 與 `CarriedMass`

**Files:**
- Modify: `Assets/Scripts/Core/Character/BodySpec.cs`（拿掉 `LiftLimit`）、`Assets/Scripts/Core/Physics/PushRules.cs`（`CanLift` 改由手力推，拿掉 `CarriedMass`）
- Test: `Assets/Tests/EditMode/PushRulesTests.cs`

**Interfaces:**
- Produces: `PushRules.CanLift(BodySpec body, PhysicalPropSpec prop)` = `prop.Movable && prop.Mass * g <= body.Strength.HoldForce`。魔王的 `HoldForce` 依體重放大（標準 41 kg、破壞者 54 kg、潛行 24 kg），但魔王不搬（B-025），這條只影響玩家。
- [ ] 失敗測試：`AHumanHoldsTwentyFiveKilos`（24.9 kg 真、25.1 kg 假）、`TheCrateIsLiftedTheCylinderIsNot`（15 kg 真、70 kg 假）。
- [ ] 實作、通過；拿掉 `LiftLimit`、`CarriedMass` 的所有引用。

### Task 2: 搬與拖改成有上限的手力彈簧

**Files:**
- Create: `Assets/Scripts/Runtime/Physics/GripSpring.cs`
- Modify: `Assets/Scripts/Runtime/Physics/PropGrip.cs`、`Assets/Scripts/Runtime/PlayerGrab.cs`（改用 `GripSpring`，行為不變）、`Assets/Scripts/Runtime/PlayerController.cs`（拿掉 `LimitRope` 的呼叫）
- Test: `Assets/Tests/PlayMode/PropGripPlayTests.cs`、`Assets/Tests/PlayMode/GrabJointPlayTests.cs`（既有，必須照舊通過）

**Interfaces:**
- Produces: `GripSpring.Force(Vector3 error, Vector3 relativeVelocity, float mass, float seconds, float limit) -> Vector3`：臨界阻尼彈簧 F = m·ω²·error − 2·m·ω·v（ω = 1 / seconds），長度上限 `limit`。`mass` 是兩個剛體的折合質量（一邊不動或是運動學時就是另一邊的質量）。`GripSpring.Seconds` = 0.1（被抓用的同一個數）。
- 搬：重力開著，不直接設速度。每個 `FixedUpdate` 在握點對物件 `AddForceAtPosition(F)`，目標 = 鏡頭前 0.55 m、1.0 m 高（沿用計畫 3）；F 包含撐住重力（目標誤差裡自然有），上限 `HoldForce`；反作用力 −F 的水平分量加在玩家剛體上（垂直分量由腳下承受）。轉正：物件的轉向照舊朝玩家面向（這是手扭轉物件，本計畫不給它力矩上限，列在回報）。
- 拖：拿掉 `LimitRope`、`RopeSlack`、`ropeLength`。握點朝手的位置（玩家前方 `TorsoHalfDepth + ArmReach × ReachBend`、肩高）拉，同樣的彈簧，上限 `GripLimit`（400 N）；反作用力加在玩家剛體上。
- 鬆手：手到握點的距離 > `BodySpec.ArmReach` 時鬆手（取捨 B）；其餘鬆手條件照舊（被抓、倒地、出局、逃出、暫停、重置、物件消失）。
- [ ] 失敗測試：`ACarriedCrateSagsByItsWeight`（搬著 15 kg 箱子站著不動，箱子比目標低 m·g ÷ k，k = m·ω²，±0.01 m）、`TooHeavyToHoldFallsOutOfTheHands`（25.5 kg 測試物件：彈簧出到 245 N 撐不住，物件下沉到離手超過手臂長後鬆手；斷言鬆手前每一步的力 ≤ 245 N + 1）、`DraggingTheCylinderPullsAtMostFourHundredNewtons`（每個 FixedUpdate 的拉力 ≤ 400 N + 1）、`DraggingSlowsThePlayer`（拖著 70 kg 鋼瓶的穩定速度 < 空手走路，數值由「腿力 − 鋼瓶滾動阻力」推出 ±15%）、`ACarriedCrateNeverPassesAWall`（搬著箱子往牆走 2 s，箱子沒有穿進牆）。
- [ ] 實作、通過；`GrabJointPlayTests` 不改斷言照舊通過。

### Task 3: 現有雙開扇門的門扇變成鉸鏈上的動態剛體，照碰撞推開物件

**Files:**
- Modify: `Assets/Scripts/Runtime/Door.cs`
- Test: `Assets/Tests/PlayMode/DoorPropPlayTests.cs`、`Assets/Tests/PlayMode/DoorTests.cs`（既有）

**Interfaces:**
- 每片門扇：動態 `Rigidbody`（50 kg，慣量由門扇尺寸算）＋ `HingeJoint`（軸在鉸鏈、limits = 規則的開門範圍），`useMotor`：`targetVelocity` = 規則這一步想要的角速度（`SwingDoor` 照舊算），`force` = 可用扭力：
  - 開門：推門者的出力（`IPushSource.PushForce`）× 推門者到鉸鏈的力臂（水平距離，真實力臂，不設上限）。
  - 關門：18 N·m（取捨 A），規則的關門速度 120°/s 是馬達的目標速度。
  - 偷看：維持偷看角度所需的扭力，上限 = `HoldForce` × 手到鉸鏈的力臂。
- 規則的角度改讀真實的鉸鏈角度（`SwingDoor` 的 `Angle` 由門扇剛體同步，`IsJammed` = 想轉但轉不動）；噪音、偷看、路障、`IsClosed` 照舊由規則判斷。
- 拿掉：`PushBlockingProp`、`MaxLever`、`BlowSeconds`、`MaxPropSpeed`、`SyncPropCollisions`（門扇與物件在 PhysX 裡正常碰撞）、`PropLimit` 對開門角度的限制（物件擋住就是 PhysX 擋住）。`DoorLeaf.Kick`（計畫 2 推門那一下）改由 PhysX 的碰撞取代時，列在回報。
- 保留：身體明顯在門扇線上時那片門扇對那個人暫時不擋（`UpdateLeafContacts`），門扇在 `FixedUpdate` 裡跑。
- [ ] 失敗測試：`OnePlayerCannotShoveTheArray`（推門者 420 N × 力臂比，接觸點的力低於氣瓶組 883 N 靜摩擦時：氣瓶組位移 < 0.01 m、門卡住；用實際力臂比先算出這個不等式成立才斷言）、`ALightCrateIsPushedAlong`（小木箱：門持續推動它，門角度與木箱接觸點一致 ± 2°）、`TheLeafNeverPassesTheFrame`（門扇夾在倒下的氣瓶組與門框之間 2 s，角度不超出 limits、角速度 < 規則最高速度 + 10%）、`PeekHoldsTheLeaf`（偷看 3 s 角度維持 ± 2°）、`TheDoorClosesUnderItsOwnTorque`（18 N·m：推開到 90° 放手，回到 < 2° 的時間由扭力與慣量推出 ± 15%）。
- [ ] 取消略過 `DoorPropPlayTests.TheBreakerOpensTheDoorAgainstTheArray`，預期改成由「破壞者出力 × 力臂比對 883 N 靜摩擦」推出（推得動就斷言門開過接觸角度，推不動就斷言卡住）。
- [ ] `DoorTests` 中寫死角速度、開門時間的斷言，未受阻擋時應照舊通過（馬達目標速度就是規則的速度）；受影響的逐一列出舊值 → 新值 → 推導。

### Task 4: 魔王繞路成本由推動時間算

**Files:**
- Modify: `Assets/Scripts/Core/Map/RoomNavGrid.cs`、`Assets/Scripts/Core/Physics/PushRules.cs`
- Test: `Assets/Tests/EditMode/RoomNavGridTests.cs`、`Assets/Tests/PlayMode/PropNavigationPlayTests.cs`

**Interfaces:**
- Produces: `PushRules.ShoveSeconds(BodySpec body, PhysicalPropSpec prop, float distance)`：F = min(`DriveForce`, `BodyMotion.TractionLimit(body)`)，推得動時 a = (F − μ·m_p·g) ÷ (m_body + m_p)，t = √(2d ÷ a)；推不動回傳 `float.PositiveInfinity`。`RoomNavGrid` 拿掉 `PushableCost` 6：一格可推物件的成本 = (`ShoveSeconds(body, prop, 物件沿路徑的寬度)` + 走過這格的時間) ÷ 走過這格的時間；無限大就是牆。`RoomNavGrid` 建構時接收 `BodySpec`（取代現在只收 `driveForce`）。
- [ ] 失敗測試：`ShoveTimeOfTheCrateForTheStandardOni`（數值與公式一致）、`AnUnshiftablePropIsAWall`、`ACheapDetourBeatsShovingTheCylinder`（繞路多走的時間 < 推鋼瓶的時間 → 繞路）。
- [ ] 實作、通過；`PropNavigationPlayTests` 的魔王推開木箱那條保留。

### Task 5: 文件與整體驗證

- [ ] `docs/design/decisions.md` 的 D-059 改寫成本計畫的內容（參考資料表、取捨 A／B／C 的答案、拿掉的近似），狀態「實作中，待使用者確認」；D-061 補一句「搬、拖、門已改成有上限的力」；`CLAUDE.md` 的 Push, drag and carry 與 Doors 兩條同步（拿掉 `CarriedMass`、`LiftLimit`、`LimitRope`、門槓桿、`BlowSeconds`、`MaxPropSpeed`、`SyncPropCollisions`、`PushableCost` 等字樣）；`.opencode/skills/unity-graybox/SKILL.md` 同步。
- [ ] 完整 EditMode 與 PlayMode 通過；不穩的測試連跑 3 次確認；回報總數、每一條改過的既有斷言（舊值 → 新值 → 推導）、所有 BLOCKED 與取捨。
- [ ] 重新打包 Mac 版。

---

## 附錄：門弓器鉸鏈門（backlog B-020 第 4 種門，不在本計畫實作）

跟 Task 3 的差別：門扇沒有規則馬達，完全由身體的碰撞推開（推門者的膠囊和手臂碰撞體直接頂門扇），門弓器每個 `FixedUpdate` 加 18 N·m 關門扭力與只在關門方向的阻尼 c ≈ 57 N·m·s/rad（由 5 秒關門推出）。噪音由門扇角速度推出；偷看由手的彈簧（`GripSpring`，上限 `HoldForce`）扶住門扇。測試草案：`AClosedLeafComesBackInAboutFiveSeconds`（5 ± 1 s）、`ARunningPlayerOpensTheDoor`（角速度峰值與非彈性碰撞解 ± 15%）、`TheBreakerShovesTheArrayAndTheDoor`、`TheLeafNeverPassesTheFrame`、`PeekHoldsAgainstTheCloser`。
