# 角色身體與外觀分離 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans (inline) to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 判定用的身體尺寸集中成 `BodySpec`，外觀變成可替換的 `ICharacterView`，灰盒膠囊成為其中一個實作；玩法與既有測試完全不變。

**Architecture:** `BodySpec`、`CharacterPose`、姿態規則放 `HideNSeek.Core`（純 C#）。控制器讀 `BodySpec`、每幀組 `CharacterPose` 送給掛在同一個 GameObject 上的 `ICharacterView`。灰盒外觀 `GrayboxCharacterView` 在同一物件下建立子物件（膠囊、`Eyes`），取代 `GrayboxBootstrap` 手工拼的外觀。

**Tech Stack:** Unity 6000.3.10f1、C#、NUnit。

**Spec:** `docs/superpowers/specs/2026-10-24-body-and-view-separation-design.md`

## Global Constraints

- 既有測試**不改**就必須通過；新增的測試只能增加。EditMode 目前 156 通過、PlayMode 127 通過（各另有 2、1 個手動診斷測試略過）。
- `BodySpec` 預設值等於現在程式裡的數字：玩家 `Radius 0.35, Height 1.8, CameraHeight 1.65, SightTargetHeight 1.5, ChestHeight 1.0`；魔王 `Radius 0.45, Height 2.2, EyeHeight 0.8, EyeForward 0, CatchReach 1.4`。
- 魔王根物件不再縮放（`localScale` 為 1）；膠囊視覺為子物件，縮放 `(Radius*2, Height/2, Radius*2)`；`Eyes` 是根物件的**直接子物件**，本地位置 `(0, 0.55, 0.45)`、縮放 `(0.72, 0.154, 0.18)`、沒有碰撞體（既有 `TheOniHasEyesOnItsFront` 要求）。魔王防穿牆的觸發膠囊半徑 = `Body.Radius`、高 = `Body.Height`（等同原本根縮放後的 0.45／2.2）。
- 魔王與其所有子物件放 `GrayboxLayers.Oni`；玩家身體標記放 `GrayboxLayers.FirstBody + 索引`，且只在多人時建立；單人外觀與行為不變。
- 外觀不含碰撞體或剛體；規則程式不讀外觀的 `Renderer`、`Animator`、子物件名稱。
- 不配置每幀記憶體。不改玩法、數值、AI、輸入。
- 每個任務結束都跑相關測試；最後跑全部 EditMode 與 PlayMode，重新打包 Mac app。本機 commit，**不推送**。

## Review Focus

1. 魔王判定尺寸沒有被改：眼睛高度、視線目標、抓人距離、防穿牆膠囊、門的半徑與重構前一致（既有魔王、門、穿牆測試是證據）。
2. 魔王根不縮放後，視野扇形、呼吸聲、`Eyes`、隱藏圖層與重構前一致。
3. 單人沒有身體標記、沒有上帝視角；雙人標記仍只被對方看見。
4. 沒有外觀時一切照常；換不同 `BodySpec` 時所有判定跟著新尺寸。
5. 程式裡不再有散落的身體尺寸魔術數字。

---

### Task 1: BodySpec 與姿態規則（Core）

**Files:**
- Create: `Assets/Scripts/Core/Character/BodySpec.cs`、`CharacterPose.cs`
- Test: `Assets/Tests/EditMode/BodySpecTests.cs`、`CharacterPoseTests.cs`

**Interfaces:**
- Produces:
  - `[Serializable] public sealed class BodySpec { float Radius, Height, EyeHeight, EyeForward, SightTargetHeight, ChestHeight, CatchReach, CameraHeight; static BodySpec Player(); static BodySpec Oni(); }`
  - `public enum PoseMode { Idle, Walk, Run, Sprint, Patrol, Investigate, Chase, Ambush, Exhausted, Out, Escaped }`
  - `public struct CharacterPose { PoseMode Mode; float Speed01; float TurnRate; bool HurtPulse; }`
  - `public static class CharacterPoses { static PoseMode ForPlayer(Gait gait, PlayerStatus status); static PoseMode ForOni(OniState state, bool exhausted); static float Speed01(float speed, float maxSpeed); }`

- [ ] **Step 1: 寫失敗測試。** `BodySpecTests`：`Player()` 與 `Oni()` 的每個欄位等於 Global Constraints 的數字（魔王 `SightTargetHeight` 1.5、`ChestHeight` 1.0、`CameraHeight` 0 不使用但有預設 1.65 無妨——只測列出的欄位）；兩次呼叫回傳不同實例（改一個不影響另一個）。`CharacterPoseTests`：`ForPlayer(Idle/Walk/Run/Sprint, Alive)` 對應同名；`Out` 與 `Escaped` 狀態壓過步態；`ForOni(Patrol/Investigate/Chase/Ambush, false)` 對應同名；`ForOni(任何狀態, true)` 為 `Exhausted`，但 `Ambush` 且 exhausted 仍為 `Ambush`（埋伏優先）；`Speed01(2.52, 4.59)` 約 0.549、超過 max 夾在 1、max 為 0 時為 0、負值為 0。
- [ ] **Step 2: 跑 EditMode 確認失敗（編譯失敗）。**
- [ ] **Step 3: 實作**上述型別（`Gait`、`PlayerStatus`、`OniState` 已在 Core）。
- [ ] **Step 4: 跑 EditMode 確認通過。**
- [ ] **Step 5: Commit** `Add BodySpec and character pose rules`。

---

### Task 2: 判定改讀 BodySpec

**Files:**
- Modify: `PlayerController.cs`、`OniController.cs`、`OniVisionFan.cs`、`GrayboxBootstrap.cs`、`PlayerRig.cs`（必要處）
- Test: `Assets/Tests/PlayMode/BodySpecPlayTests.cs`

**Interfaces:**
- Consumes: Task 1 `BodySpec`。
- Produces: `PlayerController.Body`、`OniController.Body`（`public BodySpec`，預設 `BodySpec.Player()` / `BodySpec.Oni()`）。魔王的 `EyeHeight`、`PlayerHeadHeight`、`CatchDistance` 公開欄位移除，改讀 `Body`。`IDoorBody.Radius` 兩者都回傳 `Body.Radius`。

- [ ] **Step 1: 寫失敗測試**（PlayMode，單人場景；魔王的 `enabled` 依需要關閉）：`TheBodySpecsStartAsTodaysNumbers`（玩家 `CharacterController` 高 1.8、半徑 0.35、中心高 0.9、攝影機本地高 1.65；魔王 `Body.Radius` 0.45）；`ADifferentOniBodyChangesWhatTheRulesUse`：把魔王 `Body` 改成 `Radius 0.9, EyeHeight 1.6, EyeForward 0.5, CatchReach 3` 後 (a) `((IDoorBody)oni).Radius` 為 0.9；(b) 玩家在 2.5 公尺外正面、牆外無遮擋時，`CatchReach` 3 會抓到（凍結速度、玩家血量 999 檢查被扣血）而預設 1.4 不會；(c) 眼睛位置用新數字：把一塊矮牆（高 1 公尺的立方體，放在魔王與玩家之間、離魔王 1 公尺）放著，預設 `EyeHeight 0.8` 看不到、`EyeHeight 1.6` 看得到（`EvaluateSight`）；`APlayerBodyChangesTheCameraAndTheTargetHeight`：改玩家 `Body.CameraHeight` 與 `SightTargetHeight` 後，攝影機本地高度跟著、魔王的視線以新的高度瞄準（玩家身後放 1.2 公尺高的矮牆於魔王與玩家間，`SightTargetHeight` 1.5 看得到、0.9 看不到）。
- [ ] **Step 2: 跑確認失敗。**
- [ ] **Step 3: 實作。** 控制器持有 `Body`；`OniController` 的眼睛位置 = `position + up*EyeHeight + forward*EyeForward`；視線目標高度用目標玩家的 `Body.SightTargetHeight`；`IsWalledOff` 的胸口用目標的 `Body.ChestHeight`；`TryCatch` 用 `Body.CatchReach`；`ResolveScenery` 的查詢膠囊半線段 = `Body.Height/2 - Body.Radius`、半徑 = `Body.Radius`，觸發膠囊 `radius = Body.Radius`、`height = Body.Height`（魔王根不再縮放，見 Task 4，兩者同時成立前此步驟先維持現有根縮放並保留 `0.5/2` 的觸發膠囊，Task 4 再改）；`OniVisionFan` 眼睛位置改用 `Body`；`GrayboxBootstrap` 建玩家 `CharacterController` 與攝影機時讀 `Body`。
- [ ] **Step 4: 跑 `BodySpecPlayTests` 與全部 PlayMode 通過。**
- [ ] **Step 5: Commit** `Read body sizes from BodySpec`。

---

### Task 3: 姿態與外觀介面

**Files:**
- Create: `Assets/Scripts/Runtime/ICharacterView.cs`
- Modify: `PlayerController.cs`、`OniController.cs`、`PlayerRig.cs`
- Test: `Assets/Tests/PlayMode/CharacterViewTests.cs`

**Interfaces:**
- Consumes: Task 1 `CharacterPose`、`CharacterPoses`。
- Produces: `public interface ICharacterView { void Apply(in CharacterPose pose, float deltaTime); }`；`PlayerController.Pose`、`OniController.Pose`（`CharacterPose`，每幀更新）；控制器每幀用 `GetComponentsInChildren<ICharacterView>`（快取於 `Awake`／`Setup` 後第一次使用，不每幀配置）呼叫 `Apply`。

- [ ] **Step 1: 寫失敗測試**：`ARecordingViewGetsTheOnisPose`（在魔王物件上加一個測試用 `ICharacterView` 元件，記錄最後一次姿態；魔王巡邏時 `Mode == Patrol`、追逐時 `Chase`、`Stamina.Tick(9,true)` 後追逐中為 `Exhausted`、埋伏為 `Ambush`；`Speed01` 在 0 到 1 之間；靜止為 0）；`ARecordingViewGetsThePlayersPose`（加在玩家上：靜止 `Idle`、前進 `Run`、`Walk` 鍵為 `Walk`、`SetOut()` 後 `Out`、`SetEscaped()` 後 `Escaped`；剛受傷的那一段 `HurtPulse` 為 true）；`NothingBreaksWithoutAnyView`（把魔王與玩家上現有外觀元件全部移除或本來沒有，跑 3 秒，沒有例外、位置照常變）。
- [ ] **Step 2: 跑確認失敗。**
- [ ] **Step 3: 實作。** `PlayerController` 在 `Update` 尾端組出姿態：`Mode` 用 `CharacterPoses.ForPlayer(CurrentGait, rig 狀態)`（沒有 rig 時視為 Alive）、`Speed01` 用實際水平速度比目前步態最大速度（Idle 為 0）、`TurnRate` 用本幀 yaw 變化／deltaTime、`HurtPulse` 為 `Time.time - Health.LastDamageTime < 0.25`；`PlayerRig.SetOut/SetEscaped` 後也送一次姿態（凍結的控制器不會 Update）。`OniController` 在 `Update` 尾端：`Mode = ForOni(State, Stamina.IsExhausted)`、`Speed01 = Speed01(Velocity 水平大小, ChaseSpeed)`、`TurnRate` 用 yaw 變化。
- [ ] **Step 4: 跑 `CharacterViewTests` 與全部 PlayMode 通過。**
- [ ] **Step 5: Commit** `Send a CharacterPose to character views every frame`。

---

### Task 4: 灰盒外觀取代手工拼的外觀

**Files:**
- Create: `Assets/Scripts/Runtime/GrayboxCharacterView.cs`
- Modify: `GrayboxBootstrap.cs`（`CreateOnis`、`AddOniFace`、`CreatePlayerBody`）、`OniController.cs`（觸發膠囊改用 `Body`）、`PlayerRig.cs`（`Body` 指向外觀根）
- Test: `Assets/Tests/PlayMode/GrayboxViewTests.cs`

**Interfaces:**
- Consumes: Tasks 1–3。
- Produces: `public sealed class GrayboxCharacterView : MonoBehaviour, ICharacterView { public enum Kind { Oni, PlayerMarker }; public void Build(Kind kind, BodySpec body, Material bodyMaterial, Material eyeMaterial, int layer); }`

- [ ] **Step 1: 寫失敗測試**：`TheOniIsAnEmptyRootWithAGreyboxViewChild`（魔王根 `localScale` 為 (1,1,1)、根上沒有 `MeshRenderer`、有 `GrayboxCharacterView`、有名為 `Eyes` 的直接子物件且無碰撞體、有一個膠囊視覺子物件其尺寸 = `(Radius*2, Height/2, Radius*2)`、所有子物件在 `Oni` 層）；`TheOnisPhysicalSizeIsUnchanged`（用 `Physics.ComputePenetration` 或 `OverlapCapsule` 驗證防穿牆觸發膠囊的世界半徑 0.45、世界高 2.2：`CapsuleCollider` 的 `radius * lossyScale` 與 `height * lossyScale`）；`TheViewCanBeSwappedForAnythingThatTakesPoses`（移除 `GrayboxCharacterView` 的所有視覺子物件後，既有魔王追逐、抓人流程（`OniChaseTests` 的情境之一：玩家在視野內、魔王追到並扣血）仍然成立——可在新測試裡複製最小情境）；`TwoPlayerMarkersStayHiddenFromTheirOwnCamera`（雙人場景，標記由灰盒外觀建，仍在 `FirstBody + 索引` 層，自己的攝影機剔除遮罩看不到、對方看得到；單人沒有標記）。
- [ ] **Step 2: 跑確認失敗。**
- [ ] **Step 3: 實作。** `CreateOnis` 改為 `new GameObject("Oni_n")`（不再 `CreatePrimitive`），加 `GrayboxCharacterView.Build(Kind.Oni, ...)`（膠囊子物件、`Eyes` 子物件）；`OniController.Setup` 的觸發膠囊改 `radius = Body.Radius`、`height = Body.Height`；刪除 `AddOniFace`；`CreatePlayerBody` 改用外觀 `Kind.PlayerMarker`（膠囊縮放 `(Radius*2, Height/2, Radius*2)`，本地位置 `(0, Height/2, 0)`，等同原本 (0.7, 0.9, 0.7) 於 `Radius 0.35, Height 1.8`）；`OniVisionFan` 的圖層與呼吸聲、`Oni` 層設定改為遞迴套用於整個魔王根。`GrayboxCharacterView.Apply` 目前不做動畫（灰盒沒有可動的部位），但保留簽章；若姿態為 `Exhausted`，眼睛橫桿縮放降為 0.7 倍作為可見的灰盒表現。
- [ ] **Step 4: 跑 `GrayboxViewTests` 與全部 EditMode、PlayMode 通過。**
- [ ] **Step 5: Commit** `Move the greybox look into GrayboxCharacterView`。

---

### Task 5: 清理、文件與打包

**Files:**
- Modify: `docs/design/decisions.md`（D-039）、`docs/design/backlog.md`（新增 B-012：模型 prefab 接入流程、`Animator` 外觀、第一人稱手臂）、`CLAUDE.md`、`.opencode/skills/unity-graybox/SKILL.md`

- [ ] **Step 1: 搜尋散落的魔術數字。** `grep` 玩家與魔王相關檔案中的 `0.35f`（半徑用途）、`0.45f`（半徑用途）、`1.65f`、`1.5f`（頭高用途）、`0.8f`（眼高用途）、`1.4f`，確認只剩 `BodySpec` 預設值與其他用途（如噪音值 0.35 是音量、不是尺寸）；殘留的尺寸用途改讀 `Body`。
- [ ] **Step 2: 跑全部 EditMode 與 PlayMode。**
- [ ] **Step 3: 更新文件**（D-039：身體與外觀分離；CLAUDE.md 架構與灰盒外觀、`BodySpec`、`ICharacterView`；技能文件）。
- [ ] **Step 4: 重新打包 Mac app**，確認 `Build Finished, Result: Success`。
- [ ] **Step 5: Commit** `Document the body/view separation`。
