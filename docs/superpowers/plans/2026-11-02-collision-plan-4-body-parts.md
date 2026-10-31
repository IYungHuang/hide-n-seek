# 碰撞計畫 4：身體部位不穿模、第一人稱的手被擋回 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 動畫中角色的四肢不穿進其他角色或場景物件；第一人稱自己的手與手上的道具碰到牆、物件、其他角色時往回收（spec §5.5）；所有魔王、所有抓握型態下，魔王網格都不進玩家眼睛 0.2 m 內（spec §7 最後一條、§10）。

**Architecture:** 只在畫面上（D-039）：Runtime 的 `BodyParts` 元件在模型載入時依骨頭建出部位膠囊（只是資料，不是 Collider，不進 PhysX），每幀動畫之後（`LateUpdate`，排在既有的姿勢與手部 IK 之後）用膠囊對膠囊、膠囊對碰撞體（`Physics.ComputePenetration` / `ClosestPoint`）找重疊，四肢用兩骨 IK 把末端推到接觸面外，肘膝保持原本的彎曲方向。規則不讀任何骨頭。

**Tech Stack:** Unity 6000.3.10f1, C#, NUnit PlayMode.

**Spec:** `docs/superpowers/specs/2026-10-31-collision-and-interaction-design.md` §5.5、§7、§9、§10。

## 不在這個計畫裡

- **魔王的抓握姿勢（spec §5.6）**：要在 Blender 做、經使用者看截圖同意。草稿在 `~/Downloads/3d準備/oni/HeavyOni_GrabPose_draft.blend`，截圖在 `docs/superpowers/reports/2026-11-02-overnight/`。使用者同意後另寫計畫 5（匯入姿勢、手落在玩家肩上）。
- 頭與軀幹不移動骨頭（spec §5.5：由規則膠囊保證）；量到重疊只記錄在測試裡。

## Global Constraints

- 規則不讀骨頭或部位膠囊（D-039）；部位層沒有 Collider、不改任何規則數值。
- 第一人稱的手與道具仍由手部鏡頭畫（`ViewmodelCamera`，FOV 60），只是位置被碰撞限制（spec §5.5，使用者同意）。
- 不用手調的 IK 數字讓它「看起來對」：推出的距離只由量到的重疊決定，外加一個固定的接觸間隙 `ContactGap` 0.01 m。
- 效能：雙人分割畫面＋兩隻魔王時，部位檢查每幀總花費 < 0.5 ms（用 `Stopwatch` 在 PlayMode 測試量，報告數字）。只檢查 3 m 內的角色與物件。
- 不 commit、不開分支。

## Review Focus

1. 手部 IK 與既有的姿勢 IK 疊加：`PlayerBodyView.SolveHands` 已經把手釘在鏡頭空間；牆的推回必須在它之後，而且不能讓手在兩個目標之間每幀抖動。
2. 衝刺時手臂擺動（`ArmPose.Sprint`）碰到牆：要被擋，但擺回來時不能卡住。
3. 第一人稱貼牆、看向地板、蹲下、滑行時，手不會跑進牆或地板。
4. 隊友看到的整個身體（`Body_Others`）也用同一套推回，不能自己看沒穿、隊友看到穿。
5. 魔王被打暈、抓握、拖行、甩出期間，部位推回不讓魔王的手抖動。

---

### Task 1: 部位膠囊資料

**Files:**
- Create: `Assets/Scripts/Runtime/BodyParts.cs`
- Modify: `Assets/Editor/BodyMeasure.cs`（量每個部位的半徑：以該骨頭為主權重的蒙皮頂點到骨頭線段的距離的 80 百分位）
- Test: `Assets/Tests/PlayMode/BodyPartsPlayTests.cs`、`Assets/Tests/EditMode/BodyMeasureTests.cs`

**Interfaces:**
- Produces: `BodyParts.Parts`（`IReadOnlyList<BodyPart>`：`Kind`（Head/Torso/UpperArm/LowerArm/Hand/UpperLeg/LowerLeg/Foot）、`Side`、`Start`、`End`（世界座標，每幀從骨頭讀）、`Radius`）；`BodyParts.All`（靜態註冊表）；`BodyParts.Attach(GameObject modelRoot, PartRadii radii)`。半徑表 `PartRadii` 每個模型一份（Survivor、HeavyOni、StalkerOni），由 `BodyMeasure` 量出、寫死在程式裡，`BodyMeasureTests` 在模型改了而數字沒更新時失敗（照 `TorsoHalfDepth` 的做法）。重甲魔王的半徑乘以 `OniLooks` 的縮放。

- [ ] 失敗測試：`EveryCharacterHasEightKindsOfParts`（玩家、三種魔王）、`PartsFollowTheBones`（播一幀動畫後，前臂膠囊兩端等於前臂與手骨的位置）。
- [ ] 實作、量測、通過。

### Task 2: 四肢推出（角色對角色、角色對物件／牆）

**Files:**
- Modify: `Assets/Scripts/Runtime/BodyParts.cs`（`ResolveLimbs()`，在所有角色的 `LateUpdate` 之後跑：一個 `[DefaultExecutionOrder(10000)]` 的 `BodyPartSolver`）
- Create: `Assets/Scripts/Runtime/BodyPartSolver.cs`
- Test: `Assets/Tests/PlayMode/BodyPartsPlayTests.cs`

做法：對每個四肢末端部位（前臂＋手、小腿＋腳），找與「其他角色的任何部位」或「牆、門扇、物件的碰撞體」的最大穿入深度 d 與方向 n；d > 0 時把末端目標點沿 n 移 d + `ContactGap`，用兩骨 IK（上臂＋前臂 / 大腿＋小腿）解，肘膝方向用原本的彎曲平面。同一個角色的部位不互相檢查。頭與軀幹只量不推。

- [ ] 失敗測試：
  - `AnOniSwingAtAWallKeepsItsHandOutside`：魔王貼牆播攻擊揮臂，每幀手部膠囊與牆的穿入深度 ≤ 0.02 m。
  - `TwoPlayersFaceToFaceDoNotInterpenetrateArms`：兩名玩家面對面 0.7 m 衝刺擺臂 2 秒，手臂部位互相穿入 ≤ 0.02 m。
  - `HeldPlayerEyeStaysClearForEveryOniAndStyle`：把 `GrabPlayTests.TheHeavyOniHoldingAPlayerStaysOutOfTheirView` 擴大到三種魔王 × `Pin`/`Mixed`/`Drag`（拖行與甩出階段也量），魔王網格（`SkinnedMeshRenderer.BakeMesh`）與玩家眼睛距離 > 0.2 m。這條若因為頭或軀幹（不是四肢）失敗，**不要改規則膠囊**，回報是哪個部位、多近。
  - `PartSolverCostIsSmall`：雙人＋兩隻魔王 120 幀，平均每幀 < 0.5 ms。
- [ ] 實作、通過。

### Task 3: 第一人稱自己的手被擋回

**Files:**
- Modify: `Assets/Scripts/Runtime/PlayerBodyView.cs`（`SolveHands` 之後：從肩到「手＋手上道具的尖端」做一次球形掃掠（半徑 = 手的部位半徑，道具用 `ItemGrips` 的尺寸），碰到牆、門扇、物件、其他角色的部位時，把手的目標沿肩→手的方向收回到接觸點前 `ContactGap`，再解一次兩骨 IK；道具跟著手走）
- Test: `Assets/Tests/PlayMode/FirstPersonHandsPlayTests.cs`

- [ ] 失敗測試：
  - `TheFlashlightStopsAtTheWall`：拿手電筒面對牆 0.3 m，手電筒尖端與牆的距離 ≥ 0（用碰撞體 `ClosestPoint` 量），手不在牆內。
  - `HandsComeBackWhenTheWallIsGone`：離開牆 1 m 後 0.3 秒內手回到原本的鏡頭空間位置（與 `RightHandTarget` 誤差 < 0.02 m）。
  - `SprintFistsAreStoppedByAWall`：貼牆衝刺（側面），拳頭部位不進牆。
- [ ] 實作、通過。

### Task 4: 文件與整體驗證

- [ ] `CLAUDE.md` 加一條 **Body parts (D-060)**；`docs/design/decisions.md` 加 D-060 草稿（實作中）；`.opencode/skills/unity-graybox/SKILL.md` 同步。
- [ ] 完整 EditMode 與 PlayMode 通過，記下總數與 Task 2 的效能數字。
