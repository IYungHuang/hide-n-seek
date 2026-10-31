# 角色改成剛體膠囊 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 玩家與魔王從「我們自己算位置的膠囊」改成 PhysX 裡有質量的剛體膠囊，角色與角色、角色與物件、角色與牆之間的推、擠、撞、夾全部由物理引擎兩邊一起算。

**Architecture:** 每個角色一個 `Rigidbody`（質量 = `BodySpec.Mass`，旋轉鎖住保持直立，朝向用 `MoveRotation`）加 `CapsuleCollider`（大小照 `BodySpec`、隨姿態縮放）。腿只做一件事：在 `FixedUpdate` 對身體施加水平力，大小照 `BodyMotion` 的出力／煞車力，上限再加上鞋底摩擦 μ·m·g；重力、碰撞、被推、推別人都交給 PhysX。抓住與拖行改成兩個剛體之間有力量上限的關節。規則（看見、聽見、抓握判定、掙扎）照舊讀角色的位置與速度，只是那些值改由 PhysX 算出。

**Tech Stack:** Unity 6000.3.10f1, C#, PhysX（Improved Patch Friction 已開）, NUnit EditMode/PlayMode。

**Spec:** `docs/superpowers/specs/2026-10-31-collision-and-interaction-design.md` §3（本計畫推翻其中「角色仍是 CharacterController」那一條，使用者 2026-11-02 選）、§5.3、§5.4、§5.7；之後的 `docs/superpowers/plans/2026-11-02-collision-plan-3b-real-mechanics.md` 會建立在本計畫上。

---

## 先用白話講：做完之後哪裡仍然不是真的

> 使用者 2026-11-02 要求：之後任何物理計畫，先講清楚哪裡不是真的、玩家會看到什麼差別。

1. **身體仍是一根膠囊，手腳沒有實體。** 撞擊、擠壓、被夾只發生在膠囊上；手臂伸出膠囊碰到東西，只由畫面上的部位層（D-060）把手推開，不會有力。例外是 Task 5 的「推的手」：推物件時在肩高加一塊手臂碰撞體，力才作用在手上。
2. **永遠站著，不會被撞倒。** 膠囊的傾斜被鎖住（不然一走就倒）。被撞到「站不穩」仍由規則判定（現在的 `KnockdownRules`、`ImpactRules` 等級），倒地是動畫；倒地時身體仍是一根直立的膠囊（只是不能動）。真的會倒的身體是之後的主動布娃娃。
3. **腿的力是一個推身體的水平力，不是腳踩地的摩擦。** 膠囊對地板本身設成零摩擦（否則膠囊會被地板黏住、拖著走）；走、跑、煞車照 `BodyMotion` 的出力，但上限多了一條真實限制：鞋底摩擦 μ 0.8 × 體重 × g（玩家 549 N）。所以被大力推時角色會照力學被推走，腳下不會「釘住」。
4. **掙扎仍是規則。** 被抓住時兩人之間是有力量上限的關節（魔王的手抓不住就鬆脫），但掙扎進度、壓制、摔倒的判定（`GrabStruggle`、`KnockdownRules`）是規則數值，不是兩個身體真的角力。
5. **身體與物件、牆、彼此之間沒有摩擦。** 角色碰撞體的摩擦設 0（理由同 3），所以肩膀貼著箱子滑過時不會把箱子帶著轉。真實的人與箱子之間有摩擦。

## 會變的玩法手感（試玩要看）

- 重的魔王真的會把玩家擠開、壓在牆上；兩個玩家會互相擋路、可以合力把對方推過去。
- 倒在地上的單支鋼瓶（直徑 0.23 m）：以前角色會自動跨過去（`CharacterController` 有 0.3 m 台階），剛體膠囊遇到它會被頂住或把它踢滾開。地圖目前全是平地，沒有其他台階；跳（`Jump`）照舊能跳過去。
- 移動改到 `FixedUpdate`（每秒 50 次）並開插值，鏡頭不會抖，但輸入到動作的延遲最多多 20 ms。

## Global Constraints

- 不得有為了湊結果而調的係數、時間窗、速度上限或自訂倍數；每個數字來自 `BodySpec`、物件規格、計畫 3b 的參考資料表，或由公式推出。測試的預期值由力學推出。
- 照真實做出問題（PhysX 不穩、角色卡住、彈飛、測試與推導不符）就 **BLOCKED**，附量到的數字與可能的取捨，交給使用者決定；不得自己加修正。
- `BodySpec` 既有數值（質量、出力、煞車力、半徑、高度、量出的身體尺寸）不改；規則（看見、聽見、抓握判定、掙扎、傷害等級）數值不改。
- 規則不讀骨頭（D-039）。
- 分支 `rigid-characters`，從 `collision-plan-3b`（`782a702`）開。子代理不 commit。
- 新的決定寫成 D-061 草稿（實作中，待使用者確認），不得寫已確認。

## Review Focus

1. 牆角與門框：剛體膠囊卡在兩面牆的夾角或門框邊時不能抖動或穿牆（`collisionDetectionMode` 連續、插值）。測試在 Task 2。
2. 雙人分割畫面兩名玩家互推、同時擠進一扇門：兩邊照質量互推，不會一人被彈飛（恢復係數 0.2）。測試在 Task 2。
3. 被抓時：關節不得讓兩個剛體抖動或把人拉進魔王身體裡（關節目標距離 = `GrabGeometry.HoldDistance`）。測試在 Task 4。
4. 暫停與選單：`Time.timeScale` 0 時剛體靜止，恢復後不帶著累積的力衝出去。測試在 Task 2。
5. 旋轉柵門、偷看、矮通道、蹲下與滑行縮放膠囊：縮放不能把角色彈起或卡進天花板（`PostureState` 的頭頂空間仍照舊）。測試在 Task 2。

---

### Task 1: 腿的力（Core）

**Files:**
- Modify: `Assets/Scripts/Core/Character/BodyMotion.cs`
- Create: `Assets/Scripts/Core/Character/StrengthSpec.cs`（從計畫 3b Task 1 搬來，內容不變：`Human` 245/400/1000/0.5/0.8、`ScaledBy`、`ForMass` 依體重 2/3 次方）
- Modify: `Assets/Scripts/Core/Character/BodySpec.cs`（加 `Strength`）
- Test: `Assets/Tests/EditMode/BodyMotionTests.cs`、`Assets/Tests/EditMode/StrengthSpecTests.cs`

**Interfaces:**
- Produces: `BodyMotion.LegForce(Planar current, Planar wanted, BodySpec body, float effort, float dt) -> Planar`：要讓水平速度在這一步往 `wanted` 走所需的力，加速方向上限 `DriveForce × effort`、減速方向上限 `BrakeForce`（與現在 `Step` 的分法一致），總長度上限 `TractionLimit = Strength.SoleFriction × Mass × g`；永遠不超過「一步就到 `wanted`」所需的力（不過衝）。`BodyMotion.Step` 保留（等價於 `current + LegForce × dt / Mass`），既有測試不改。
- [ ] 失敗測試：`LegForceMatchesStep`（同輸入，`current + LegForce·dt/m` = `Step` 的結果）、`LegForceNeverExceedsTraction`（把 `DriveForce` 設成 2000 N，結果長度 ≤ 0.8·m·g）、`LegForceDoesNotOvershoot`、`OniArmsGrowWithBodyMass`、`AHumanHoldsTwentyFiveKilos`。
- [ ] 實作、通過。

### Task 2: 玩家是剛體

**Files:**
- Modify: `Assets/Scripts/Runtime/PlayerController.cs`、`Assets/Scripts/Runtime/GrayboxBootstrap.cs`（建玩家時）、`Assets/Scripts/Runtime/PlayerCameraBob.cs`、`Assets/Scripts/Runtime/PlayerRig.cs`、`Assets/Scripts/Runtime/PlayerPressure.cs`、`Assets/Scripts/Runtime/BodyParts.cs`、`Assets/Scripts/Runtime/BodyPartSolver.cs`、`Assets/Scripts/Runtime/PickupItem.cs`、`Assets/Scripts/Runtime/Door.cs`（旋轉柵門的 `IgnoreCollision` 對象改成膠囊）
- Test: 新 `Assets/Tests/PlayMode/RigidPlayerPlayTests.cs`；既有 PlayMode 全部

**Interfaces:**
- Produces: `PlayerController.Body`（`Rigidbody`）、`PlayerController.Capsule`（`CapsuleCollider`）、`PlayerController.IsGrounded`（腳下 `SphereCast`，半徑 = 膠囊半徑 × 0.9、距離 = 0.05 m）、`PlayerController.Teleport(Vector3)`（設 `Rigidbody.position`、速度歸零、`Physics.SyncTransforms`）。`PlanarVelocity` 改為讀 `Rigidbody.linearVelocity` 的水平分量。`IPhysicalBody.TakeImpulse` 改成 `Rigidbody.AddForce(impulse, ForceMode.Impulse)`。
- 做法：拿掉 `CharacterController`。`Rigidbody`：質量 `Body.Mass`、`constraints = FreezeRotation`、`interpolation = Interpolate`、`collisionDetectionMode = ContinuousDynamic`、重力開。`CapsuleCollider` 的物理材質：摩擦 0、恢復係數 `Body.Restitution`（0.2），combine 都用 Minimum。輸入照舊在 `Update` 讀；移動在 `FixedUpdate`：`AddForce(LegForce, ForceMode.Force)`。跳：`AddForce(up × m × √(2·g·JumpHeight), Impulse)`。蹲下、滑行：改膠囊 `height`/`center`（`PostureState` 照舊決定高度）。滑行的減速照 `SlideRules`（換成力）。暫停時（`timeScale` 0）不施力。
- 拿掉：`PlayerController.ResolveWithOni`／`ResolveOniCollisions`（PhysX 處理），`minMoveDistance`、`stepOffset` 相關程式。
- [ ] 失敗測試：`APlayerReachesRunSpeedLikeBodyMotionSays`（加速曲線與 `BodyMotion.Step` 積分 ±5%）、`APlayerStaysOnTheFloorAndJumps`（跳高 = `JumpHeight` ±5%）、`TwoPlayersPushEachOther`（一人站著、一人以跑速撞上：兩人速度變化照恢復係數 0.2 的碰撞解 ±15%）、`APlayerDoesNotJitterInACorner`（貼牆角推 2 s，位置抖動 < 0.005 m、不穿牆）、`PauseFreezesTheBody`（暫停 1 s 後恢復，第一個 FixedUpdate 速度 = 暫停前）、`CrouchUnderALowCeilingDoesNotPopUp`。
- [ ] 跑完整 PlayMode。舊測試因移動方式不同而失敗時：先判斷是測試寫死了舊控制器的行為（例如 `controller.Move` 的一步位移）還是真的壞了；前者改成由力學推出的預期並列在回報，後者修；判斷不了就 BLOCKED。

### Task 3: 魔王是剛體

**Files:**
- Modify: `Assets/Scripts/Runtime/OniController.cs`、`Assets/Scripts/Runtime/GrayboxBootstrap.cs`（建魔王時）
- Test: 新 `Assets/Tests/PlayMode/RigidOniPlayTests.cs`；既有魔王相關 PlayMode

**Interfaces:**
- Produces: `OniController.Body`／`Capsule`，同 Task 2 的設定（質量照原型，重甲破壞者 220 kg）。尋路與 `RoomNavGrid` 照舊給出想走的速度，`FixedUpdate` 用 `LegForce` 推身體。
- 拿掉：`ResolveScenery`、`ResolveAllies`、`ResolvePlayers`、`ResolveGround`、`KeepOnlyWhatMoved`、`Drive` 裡直接改 `transform.position` 的部分；`CharacterContacts.Resolve`（角色對角色，由 PhysX 處理）。`CharacterContacts.Contacted` 事件保留，改由角色的 `OnCollisionEnter`（`collision.impulse.magnitude`）發出，`OniController.TryCatch` 在接觸後讀到的速度就是 PhysX 碰撞後的速度。
- [ ] 失敗測試：`TheBreakerShovesAPlayerAside`（220 kg 以追擊速度撞上站著的玩家：玩家被撞的速度變化照碰撞解 ±15%，魔王幾乎不減速）、`ALightOniIsShovedByARunningPlayer`（潛行 65 kg 被 70 kg 跑者撞：照碰撞解）、`AnOniPinsAPlayerAgainstAWall`（魔王持續推：玩家停在牆上，魔王對玩家的接觸力 ≈ 魔王 `LegForce`，±15%）、`OnisNeverIdle`（既有：魔王不得停著不動）。
- [ ] 跑完整 PlayMode，處理方式同 Task 2。

### Task 4: 抓住與拖行是關節

**Files:**
- Modify: `Assets/Scripts/Runtime/PlayerGrab.cs`、`Assets/Scripts/Runtime/OniController.cs`
- Test: `Assets/Tests/PlayMode/GrabPlayTests.cs`、新 `Assets/Tests/PlayMode/GrabJointPlayTests.cs`

**Interfaces:**
- Produces: 抓住時在魔王與玩家的剛體之間加一個 `ConfigurableJoint`：錨點在魔王胸前，目標距離 = `GrabGeometry.HoldDistance(oni, target)`，水平方向線性驅動的 `maximumForce` = 魔王的 `Strength.GripLimit`（由 `ForMass` 推出），垂直不約束（重力照常）。掙扎時玩家照常用腿推（`LegForce`），推力超過魔王手的上限就會被拉開——這是物理上的「掙脫」，但**掙扎進度與判定仍以 `GrabStruggle` 為準**（上面「不是真的」第 4 條），兩者不一致時以規則為準並記錄。拖行：關節目標點隨 `DragTarget` 走，速度 2 m/s 由驅動的目標速度給，不再用 `character.Move`。甩出：拆掉關節、給玩家一次衝量 = 拖行速度 × 玩家質量（照現在 `Flung` 的速度）。
- 拿掉：`PlayerGrab.Pull`、拖行裡的 `character.Move`／`DragMove`。
- [ ] 失敗測試：`AHeldPlayerStaysAtTheHoldDistance`（抓住 2 s，兩人距離 = `HoldDistance` ± 0.03 m、不抖動 < 0.01 m/幀）、`TheGripHasALimit`（把魔王的握力上限設成 50 N 做測試，玩家用腿推就被拉開）、`DragMovesThePairTowardTheNextRoom`（既有 D-052 的斷言保留）、`HeldPlayerEyeStaysClearForEveryOniAndStyle`（計畫 4 的測試保留通過）。
- [ ] 實作、通過。

### Task 5: 物件、門與推的手

**Files:**
- Modify: `Assets/Scripts/Runtime/Physics/CharacterContacts.cs`、`Assets/Scripts/Runtime/Physics/PhysicalProp.cs`、`Assets/Scripts/Runtime/Physics/PropGrip.cs`、`Assets/Scripts/Runtime/PlayerController.cs`、`Assets/Scripts/Runtime/Door.cs`
- Test: `Assets/Tests/PlayMode/PropContactPlayTests.cs`、`PropPushPlayTests.cs`、`PropGripPlayTests.cs`、`PhysicalPropPlayTests.cs`、`DoorTests.cs`、`DoorPropPlayTests.cs`

做法：
- 拿掉 `CharacterContacts.ResolveProps`、`PushProps`、`LimitIntoProps` 與 `PhysicalProp.OnCollisionEnter` 裡「修正引擎反彈」的部分：角色與物件都是剛體，PhysX 直接算。物件撞人的傷害仍走 `ImpactRules.Grade`，動量用 PhysX 給的 `collision.impulse`。
- **推的手**：角色前方肩高（`BodySpec.ShoulderHeight × Scale`）有一塊手臂碰撞體（寬 = 肩寬、深 = 0.1 m，屬於角色的剛體，所以力經由手傳給身體），只在「想往前走而且前方 `PropGrip.Reach` 內有物件或門扇」時啟用（人會伸手去推），否則關掉。手的碰撞體摩擦 0.5（手對物件，計畫 3b 參考資料）。
- 門：門扇照舊忽略角色層（雙開扇門不是剛體），推門照現在的 `IDoorBody`；旋轉柵門照 Task 2 換成膠囊。
- 計畫 3 的近似這裡不動（施力點下移、走路縮放等），由計畫 3b 拿掉；本 Task 只換掉角色這一側的碰撞路徑。若拿掉 `PushProps` 後計畫 3 的測試失敗，照 Task 2 的處理方式判斷、列在回報。
- [ ] 失敗測試：`ASlidingCrateShovesThePlayer`（無摩擦滑行的木箱撞上站著的玩家：雙方速度變化照碰撞解 ±15%）、`PushingWithTheHandsActsAtTheShoulder`（推氣瓶組時接觸點高度 = 肩高 ± 0.05 m，用 `OnCollisionStay` 的接觸點量）、`APlayerCannotWalkThroughAProp`。
- [ ] 實作、通過。

### Task 6: 文件與整體驗證

- [ ] `docs/design/decisions.md` 加 D-061 草稿（實作中，待使用者確認）：上面「哪裡仍然不是真的」五條原文、手感變化、拿掉的程式；spec §3 那一條旁註「2026-11-02 使用者改為剛體膠囊，見 D-061」。`CLAUDE.md`：Inertia（D-040）、Physical bodies（D-057）、Grab（D-051/052）、Props（D-058）各條同步；`.opencode/skills/unity-graybox/SKILL.md` 同步。
- [ ] 完整 EditMode 與 PlayMode 通過；回報總數、每一條改過的既有斷言（舊值 → 新值 → 推導）、所有 BLOCKED。
- [ ] 重新打包 Mac 版。

---

## 之後：計畫 3b 怎麼接

本計畫做完後，計畫 3b 要改寫（不是照原文做）：Task 1（力量資料）已在本計畫 Task 1 完成；Task 2 的「推在真正的接觸點」由本計畫的推的手取代；Task 3 的搬與拖改成角色剛體與物件剛體之間有力量上限的關節（不再是手動加反作用力）；Task 4（雙開扇門照碰撞推物件）與 Task 5（魔王成本）照舊。
