# 碰撞計畫 3b：推、拖、搬與門照真實力學重做 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 把計畫 3（`22f964e`）裡為了湊結果而做的近似拿掉，推、拖、搬、門推物件、魔王繞路成本全部改由真實力學決定：力作用在真正的接觸點，大小受真實的人體力量與鞋底摩擦限制，運動交給 PhysX 或 F = m·a。

**Architecture:** 力量上限是資料（Core `StrengthSpec`，掛在 `BodySpec`），由人體力學資料推出；接觸與握持是「有上限的力」，作用力與反作用力同時加在物件與角色身上（物件用 `AddForceAtPosition`，角色用 `TakeImpulse`）。現有雙開扇門照碰撞推開物件（Task 4）；真正照力學傳力的鉸鏈門是另一種門（附錄，backlog B-020）。角色本身仍是 `CharacterController`（見「取捨 2」）。

**Tech Stack:** Unity 6000.3.10f1, C#, PhysX（Improved Patch Friction 已開）, NUnit EditMode/PlayMode。

**Spec:** `docs/superpowers/specs/2026-10-31-collision-and-interaction-design.md` §5.3、§5.7、§5.8、§7；計畫 3：`docs/superpowers/plans/2026-11-01-collision-plan-3-push-drag-carry.md`。

---

## 取捨（使用者 2026-11-02 的回答）

> 使用者 2026-11-02：「如果實在太難以達成，就讓我去判斷取捨。」

1. **門扇改成鉸鏈剛體、門弓器讓門關得慢（原 1、3）**：使用者定為**另一種門**（門弓器鉸鏈門），記在 backlog B-020 第 4 種，不取代現有的雙開扇門；原 Task 4 移出本計畫。現有雙開扇門碰到物件：**照碰撞推開**（使用者選，Task 4）。
2. **角色不是剛體**：待使用者回答（我補充說明後）。
3. （併入 1）
4. **魔王的手臂力量依體重放大**（使用者選）：肌肉力量與肌肉截面積成正比，截面積隨體重的 2/3 次方增加，所以手臂上限 = 人的數值 × (魔王體重 ÷ 70 kg)^(2/3)。標準（150 kg）1.66 倍，舉 41 kg；破壞者（220 kg）2.14 倍，舉 54 kg；潛行（65 kg）0.95 倍，舉 24 kg。（之前寫的破壞者 2.4 倍、59 kg 算錯了。）
5. **魔王只推不拖不搬**（照建議）；拖搬的行為記在 backlog B-025。
6. **推立著的單支鋼瓶會倒**（物理結果）：雙手伸直推時手在肩高（量出 1.41 m）；鋼瓶半徑 0.115 m，倒的條件 b/h = 0.08 遠小於摩擦係數 0.45，所以一推就倒；蹲下推也只到約 1 m，仍會倒，要等它倒地再滾著拖。小木箱推在箱頂 0.4 m：b/h = 0.5–0.63，摩擦 0.5，會滑或剛好在邊上。
7. **施力高度用量出的肩高**（照建議）：spec §5.7 寫胸口（例子 1.2 m），`BodySpec.ChestHeight` 1.0 m 是抓人用的規則帶；雙手伸直推的接觸在肩高。氣瓶組推倒門檻約 765 N，兩人合推 840 N 推得倒、一人 420 N 推不倒，和 spec 的結論一致。

---

## 參考資料（力量上限的來源）

| 量 | 值 | 來源與說明 |
|---|---|---|
| 鞋底對乾混凝土的靜摩擦 | μ = 0.8 | 橡膠對乾混凝土 0.8–1.0（[howwhy](https://howwhy.nfshost.com/motion/coefficients.html)、[mechref](https://mechref.org/sta/friction)、[Cambridge](https://stream.magd.cam.ac.uk/static-friction-equation)）；取低值，因為鞋底有花紋且地面有灰。推力不能超過 μ × 腳下的正向力（[Kroemer 1971](https://apps.dtic.mil/sti/tr/pdf/AD0720252.pdf) 的研究主題）。玩家 70 kg → 549 N，比腿力 420 N 大，所以平地上由腿力決定；之後有濕地板時這條才會起作用。 |
| 雙手在胸前撐住的力（搬） | 245 N（= 25 kg × g） | 你在 spec 同意的舉重上限 25 kg；NIOSH 搬舉公式的負荷常數 23 kg（[CCOHS](https://ccohs.gc.ca/oshanswers/ergonomics/niosh/assessing.html)）、靜態手臂舉力平均約 240 N（54 lb，[CDC/NIOSH 引用](https://stacks.cdc.gov/view/cdc/185483)）都在同一範圍。 |
| 雙手往回拉的力（拖） | 400 N | 成年男性最大等長拉力平均約 400 N（二手資料，[ergoweb](https://ergoweb.com/force-guidelines/) 一帶的整理；原始 Applied Ergonomics 研究未取得）。 |
| 手握住不滑脫 | 握力 1000 N × 手對物件 μ 0.5 = 500 N | 雙手最大握力平均 997 ± 176 N（[Human Movement 常模](https://hummov.awf.wroc.pl/Maximal-and-explosive-strength-normative-data-for-handgrip-test-according-to-gender,134269,0,2.html)）；手對金屬／木頭的摩擦取 0.5（我的估計，待確認）。比拉力 400 N 大，所以拖的時候是手臂先到上限，不是手滑。 |
| 門扇 | 每片 50 kg | 你在 D-058 定的（工業鋼門 40–60 kg；一般木門 20–36 kg）。 |
| 門弓器 | 關門力矩 18 N·m，90°→0° 約 5 秒 | EN 1154 第 3 級最小關門力矩 18 N·m，適用 ≤ 950 mm、≤ 60 kg 的門（[Briton 手冊](https://cdn.aws.toolstation.com/items/manual/manual-briton-door-closers.pdf)、[Union](https://www.uniononline.co.uk/uk/en/help-support/standards-and-legislation/en-1154)）。阻尼由關門時間推出：c = τ ÷ ω，ω = (π/2) ÷ 5 s ≈ 0.31 rad/s → c ≈ 57 N·m·s/rad（只在關門方向）。 |

---

## Global Constraints

- 不得有為了湊出某個結果而調的係數、時間窗、速度上限、移動的施力點或自訂成本倍數。每個數字要嘛來自上面的參考資料、要嘛來自物件規格（`PropCatalog`）、要嘛由力學公式推出。測試的預期值也由力學推出（例如由 `TipRules` 算出會不會倒），不是由「想要的手感」決定。
- 實作時遇到「照真實做會出問題」（例如 PhysX 不穩、角色被夾住、測試結果與力學推導不符），**停下來回報 BLOCKED**，附量到的數字與可能的取捨，由使用者決定；不得自己加修正。
- 規則不讀骨頭（D-039）；`BodySpec` 既有數值（質量、腿力、煞車力、量出的身體尺寸）不改。
- Improved Patch Friction 保持開啟（`ProjectSettings/DynamicsManager.asset`）。
- 分支 `collision-plan-3b`，從 `collision-plan-4`（`9ee95b5`）開。由協調者提交，子代理不 commit。
- D-059 改寫為新內容，狀態「實作中，待使用者確認」，不得寫已確認。

## Review Focus

1. 握著物件時角色被反作用力拉走：搬著 15 kg 箱子轉身、拖著 70 kg 鋼瓶衝刺，角色不能被拉得飛起或抖動（力有上限、加在角色的水平速度上）。測試在 Task 3。
2. （附錄的鉸鏈門才適用）門扇剛體被角色以外的東西卡住：門扇夾在倒下的氣瓶組與門框之間時，PhysX 不能讓門扇穿過門框或彈飛（鉸鏈角度限制 ±MaxAngle、門扇與牆碰撞）。測試在 Task 4。
3. （附錄的鉸鏈門才適用）偷看門縫（E）要照力學：手扶住門扇的力不超過手臂上限，門弓器的 18 N·m 不能把手推開（18 N·m ÷ 0.8 m 臂長 ≈ 23 N，遠小於上限）。測試在 Task 4。
4. 魔王推不動物件時不能原地卡住（§5.8）：成本由推動時間算出，推不動是牆。測試在 Task 5。
5. 雙人分割畫面兩人同時推同一個物件：兩份力相加（840 N > 765 N 推倒氣瓶組）。既有測試在計畫 3，Task 2 要保留並改成由 `TipRules` 推出預期。

---

### Task 1: 力量上限資料

**Files:**
- Create: `Assets/Scripts/Core/Character/StrengthSpec.cs`
- Modify: `Assets/Scripts/Core/Character/BodySpec.cs`（拿掉 `LiftLimit`，加 `Strength`）、`Assets/Scripts/Core/Physics/PushRules.cs`（`CanLift` 改由力量推）、`Assets/Scripts/Core/Ai/OniArchetypeDefinition.cs`（魔王的 `BodySpec` 在那裡組）
- Test: `Assets/Tests/EditMode/StrengthSpecTests.cs`、`Assets/Tests/EditMode/PushRulesTests.cs`

**Interfaces:**
- Produces: `StrengthSpec`（Core，不可變）：`HoldForce`（N，雙手在胸前撐住的力）、`PullForce`（N，雙手往回拉）、`GripForce`（N，握力）、`HandFriction`（手對物件 μ）、`SoleFriction`（鞋底 μ）；`StrengthSpec.Human` = 245 / 400 / 1000 / 0.5 / 0.8；`StrengthSpec.ScaledBy(float ratio)`（手臂三項乘 ratio，摩擦不變）；`StrengthSpec.ForMass(float mass)` = `Human.ScaledBy(Mathf.Pow(mass / 70f, 2f / 3f))`（Core 用 `System.Math.Pow`）。`BodySpec.Strength`：玩家 `Human`，魔王 `ForMass(Mass)`（取捨 4）。`PushRules.CanLift(BodySpec body, PhysicalPropSpec prop)` = `prop.Mass * g <= body.Strength.HoldForce`；`PushRules.TractionLimit(BodySpec body)` = `SoleFriction * Mass * g`；`PushRules.GripLimit(StrengthSpec s)` = `min(PullForce, GripForce * HandFriction)`。
- [ ] 失敗測試：`AHumanHoldsTwentyFiveKilos`（`CanLift` 對 24.9 kg 真、25.1 kg 假）、`OniArmsGrowWithBodyMass`（破壞者 `HoldForce` = 245 × (220/70)^(2/3) ≈ 525 N，±1 N）、`TractionOfAPlayerIsAboveItsDrive`（549 N > 420 N）、`DragIsLimitedByTheArmsNotTheGrip`（`GripLimit(Human)` = 400）。
- [ ] 實作、通過；拿掉 `LiftLimit` 的所有引用。

### Task 2: 推在真正的接觸點、拿掉推的近似

**Files:**
- Modify: `Assets/Scripts/Runtime/Physics/CharacterContacts.cs`、`Assets/Scripts/Runtime/PlayerController.cs`、`Assets/Scripts/Runtime/OniController.cs`
- Test: `Assets/Tests/PlayMode/PropPushPlayTests.cs`、`Assets/Tests/PlayMode/PropContactPlayTests.cs`

做法：
- 拿掉：施力點下移到重心一半（`CenterOfMassHeight * 0.5f`）、走路推力乘「想走速度 ÷ 跑速」、`PushFollowReach`、`PropMinClosing` 這個「低於 0.3 m/s 不算撞」的門檻（撞擊衝量照 `ContactImpulse`，速度小衝量自然小）。
- 施力點：雙手伸直推的接觸高度 = 量出的 `BodySpec.ShoulderHeight × BodySpec.Scale(當下高度)`（蹲下就變低；取捨 7），物件比這個高度矮時取物件頂邊。方向水平。
- 力的大小：`PushRules.ContactForce(min(drive × push, TractionLimit), ...)`，`drive` 是 `DriveForce × Effort`，`push` 是想走的方向對物件法線的分量；走路與跑步差別只來自 `Effort` 與想走的速度（`BodyMotion` 算出要多少力才能維持），不再額外縮放。
- [ ] 改測試預期為由 `TipRules.Predict` 算出：`AWalkingPlayerLeansOnTheArray` 改為「420 N 在 1.41 m 低於 765 N → 不倒」由 `TipRules` 斷言，PhysX 結果必須一致；`PushingAStandingCylinderToppleIt`（新：b/h < μ → 倒，站著與蹲著都是）；`PushingTheCrateSlidesOrTipsAsTipRulesSays`（新：結果與 `TipRules.Predict` 一致）；`TwoPlayersToppleTheArray` 保留。
- [ ] 實作、通過。任何既有測試因拿掉近似而失敗時，先用 `TipRules`／`ContactImpulse` 算出物理上的正確結果；正確結果與舊斷言不同就改斷言並在回報裡列出，與物理推導也不符就 BLOCKED。

### Task 3: 搬與拖改成有上限的手力

**Files:**
- Modify: `Assets/Scripts/Runtime/Physics/PropGrip.cs`、`Assets/Scripts/Runtime/PlayerController.cs`（拿掉 `PushRules.CarriedMass` 的使用）、`Assets/Scripts/Core/Physics/PushRules.cs`（拿掉 `CarriedMass`）
- Test: `Assets/Tests/PlayMode/PropGripPlayTests.cs`

做法：
- 搬：重力保持開著，不直接設速度。每個 `FixedUpdate` 在握點（`gripLocal`）對物件加一個彈簧阻尼力，朝手的目標位置（鏡頭前 0.55 m、1.0 m 高，沿用計畫 3 的位置）。彈簧與阻尼由「臨界阻尼、0.1 s 時間常數、以物件質量計」推出；**力的大小上限 = `HoldForce`**（向量長度，不是逐軸）。反作用力 −F × dt 以 `TakeImpulse` 加到角色的水平速度（垂直分量由腳下承受，不影響移動）。撐不住（需要的力持續 0.3 s 超過上限）就鬆手。
- 拖：拿掉繩子 `LimitRope`。握點朝手的位置拉，同樣的彈簧阻尼，上限 = `GripLimit`（400 N）；反作用力同樣加在角色身上，所以拖重物時角色自然變慢、轉彎變鈍（取代 spec 寫的「質量加上物件」，那是剛性連接的近似，**列在回報裡請使用者確認**）。
- 推：維持 Task 2 的接觸力（手不必抓住）；抓著往前推時施力點是握點。
- [ ] 失敗測試：`ACarriedCrateHangsUnderGravity`（搬著 15 kg 箱子不動時，箱子在手的目標下方的下垂量 = 由彈簧推出的 m·g ÷ k，誤差 < 0.01 m）、`ACarriedCrateSlowsTheTurn`（同一個轉身，搬箱子比空手的角速度小，因為反作用力）、`TooHeavyToHoldIsDropped`（25.5 kg 測試物件在 0.3 s 後鬆手）、`DraggingTheCylinderPullsAtMostFourHundredNewtons`（記錄每個 FixedUpdate 的拉力 ≤ 400 N + 1）、`DraggingSlowsThePlayer`（拖著 70 kg 鋼瓶的穩定速度 < 空手走路，數值由 400 N 減滾動阻力推出 ±15%）。
- [ ] 實作、通過；拿掉 `CarriedMass`、`LimitRope`、`RopeSlack`。

### Task 4: 現有雙開扇門照碰撞推開物件（使用者 2026-11-02 選）

拿掉計畫 3 的近似：力 × 槓桿上限 3 倍（`MaxLever`）、0.175 s 的第一下（`BlowSeconds`）、物件速度上限 2.5 m/s（`MaxPropSpeed`）、門開著時門扇與物件互不碰撞（`SyncPropCollisions` 的用途改掉，見下）。

做法（現有門不是剛體，接觸由我們照力學解，不交給 PhysX）：
- **第一下**：門扇碰到物件時，照計畫 2 推門那一下的同一條公式解一次碰撞：門扇在接觸點的等效質量 M_leaf = I ÷ r²（I = m·w²/3，r = 接觸點到鉸鏈的距離），推門者在門扇上的等效質量 = m_body × (r_body ÷ r)²（推門者的手仍貼在門扇上，與門扇一起動），物件在接觸點的等效質量 = 1 ÷ (1/m + (r_p × n)² / I_p)（含轉動）；e 取兩者較小的恢復係數。衝量以 `TakeImpulseAt` 加在物件接觸點，門扇與推門者依同一衝量減速（門的角速度與推門者的 `PlanarVelocity` 都扣）。
- **持續推**：之後每幀，推門者的出力經門扇傳到物件：接觸點上的力 = 推門者的推力 × (r_body ÷ r)（真實的力臂比，不設上限）；物件不動時這個力就壓在物件上（由摩擦擋住，傾倒由 PhysX 依力矩決定），門停在接觸角度（卡住）；物件動了，門的角度跟著物件接觸點的位置走（門扇不穿過物件，也不比物件跑得快）。
- 門扇與可動物件在 PhysX 裡照常碰撞的話，瞬移的門扇會把物件彈飛；所以 PhysX 裡兩者仍互相忽略，但阻擋與推動完全由上面的接觸解決定（`PropLimit` 找接觸點，保留）。這一點列在回報。
- [ ] 失敗測試：`TheFirstTouchMatchesTheInelasticSolution`（玩家跑 4.6 m/s 推門撞上門後的單支鋼瓶：鋼瓶得到的衝量與上面公式 ±15%）、`OnePlayerCannotShoveTheArray`（420 N × 力臂比 < 883 N 靜摩擦時，氣瓶組位移 < 0.01 m、門卡住；用實際的力臂比算出這個不等式成立才斷言）、`TheBreakerShovesTheArrayAndTheDoor`（重甲魔王衝撞：衝量足以克服摩擦 → 物件位移 > 0，門開過接觸角度）、`ALightPropIsPushedAlong`（小木箱：門持續推動它，門角度與木箱接觸點一致 ± 2°）。
- [ ] 實作、通過；`DoorPropPlayTests` 舊斷言（25°、41°、2.5 m/s 等）改成由公式推出的值並列在回報。

### Task 5: 魔王繞路成本由推動時間算

**Files:**
- Modify: `Assets/Scripts/Core/Map/RoomNavGrid.cs`、`Assets/Scripts/Core/Physics/PushRules.cs`
- Test: `Assets/Tests/EditMode/RoomNavGridTests.cs`、`Assets/Tests/PlayMode/PropNavigationPlayTests.cs`

**Interfaces:**
- Produces: `PushRules.ShoveSeconds(BodySpec body, PhysicalPropSpec prop, float distance)`：推得動時 a = (F − μ·m_p·g) ÷ (m_body + m_p)（F = `DriveForce`，不超過 `TractionLimit`），t = √(2d ÷ a)；推不動回傳 `float.PositiveInfinity`。`RoomNavGrid` 拿掉 `PushableCost` 6：一格可推物件的成本 = (`ShoveSeconds(body, prop, 物件沿路徑方向的寬度)` + 走過這格的時間) ÷ 走過這格的時間；無限大即牆。
- [ ] 失敗測試：`ShoveTimeOfTheCrateForTheStandardOni`（數值與公式一致）、`AnUnshiftablePropIsAWall`、`ACheapDetourBeatsShovingTheCylinder`（繞路多走的時間 < 推鋼瓶的時間 → 繞路）。
- [ ] 實作、通過；`PropNavigationPlayTests` 的魔王穿過木箱那條保留。

### Task 6: 文件與整體驗證

- [ ] `docs/design/decisions.md` 的 D-059 改寫成本計畫的內容（參考資料表、取捨的選擇、拿掉的近似），狀態「實作中，待使用者確認」；`CLAUDE.md` 的 Push, drag and carry 一條同步（拿掉 `CarriedMass`、`LiftLimit`、`PushFollowReach`、門槓桿等字樣）；`.opencode/skills/unity-graybox/SKILL.md` 同步。
- [ ] 完整 EditMode 與 PlayMode 通過；回報總數、每一條改過的既有斷言（舊值 → 新值 → 推導）、所有 BLOCKED 與取捨。

---

## 附錄：門弓器鉸鏈門草案（backlog B-020 第 4 種門，不在本計畫實作）

**Files:**
- Create: `Assets/Scripts/Runtime/Physics/HingedLeaf.cs`（`IPhysicalProp`）
- Modify: `Assets/Scripts/Runtime/Door.cs`、`Assets/Scripts/Core/Doors/SwingDoor.cs`（只保留門的「規則面」：噪音、偷看的意圖、路障、`IsClosed`/`IsJammed` 改由角度與角速度推出）、`Assets/Scripts/Runtime/PlayerPeek.cs`
- Test: `Assets/Tests/PlayMode/DoorTests.cs`、`Assets/Tests/PlayMode/DoorPropPlayTests.cs`、新 `Assets/Tests/PlayMode/HingedLeafPlayTests.cs`

**Interfaces:**
- Produces: `HingedLeaf : MonoBehaviour, IPhysicalProp`：`Rigidbody`（50 kg，慣量由門扇尺寸算，`PhysicalPropSpec` 由 `DoorDefinition.Leaf` 組）、`HingeJoint`（limits ±`MaxAngle`）、`Angle`（度）、`AngularSpeed`（度/秒）；註冊到 `PhysicalProps`，所以 `CharacterContacts.ResolveProps`／`PushProps`／`LimitIntoProps` 直接處理「人推門」與「門擋人」。門弓器：每個 `FixedUpdate` 加關門力矩 18 N·m（朝 0°）與只在關門方向的阻尼 c（57 N·m·s/rad，由 5 秒關門推出）。
- 拿掉：`Door.PropLimit`、`PushBlockingProp`、`SyncPropCollisions`、`BlowSeconds`、`MaxPropSpeed`、`MaxLever`、`DoorGeometry.MaxClearAngle` 對物件的使用；門扇與可動物件在 PhysX 裡正常碰撞。門扇與 `CharacterController` 之間的碰撞照現在讓門扇不擋移動（`Door.LeafLayer` 忽略 layer 0），由 `CharacterContacts` 處理兩邊的力。
- 偷看：手扶門扇的力 = 把門扇維持在偷看角度所需的力，上限 `HoldForce`；路障：鉸鏈 limits 鎖在 0°，被撞的次數規則不變。
- [ ] 失敗測試：`AClosedLeafComesBackInAboutFiveSeconds`（推開到 90° 放手，回到 < 2° 的時間 5 ± 1 s）、`ARunningPlayerOpensTheDoor`（角速度峰值與 `DoorLeaf.Kick` 的非彈性解一致 ±15%）、`TheArrayBehindTheDoorHoldsItForOnePlayer`（玩家持續推：門扇對氣瓶組的力 = 推力 × 鉸鏈槓桿，由 PhysX 自然得出；斷言門角度 < 由「420 N 推不動 883 N 靜摩擦」推出的接觸角度 + 2°）、`TheBreakerShovesTheArrayAndTheDoor`（重甲魔王衝撞：門開 > 接觸角度，物件位移 > 0）、`TheLeafNeverPassesTheFrame`（門扇夾在倒下的氣瓶組與門框之間 2 s，角度不超出 ±MaxAngle、門扇速度 < 10 rad/s）、`PeekHoldsAgainstTheCloser`（偷看 3 s 角度維持 20° ± 2°）。
- [ ] `DoorTests` 既有斷言中寫死角速度（240°/s、120°/s）的改成由力學推出的值，逐一列在回報裡。
- [ ] 實作、通過。
