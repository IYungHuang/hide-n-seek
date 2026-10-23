# 本地雙人合作 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 兩人在同一台電腦左右分割畫面合作逃出迷宮：各自獨立的狀態與 HUD、開局共用的 45 度傾角地圖預覽、出局或逃出後的上帝視角，以及完美／成功／失敗的合作勝負；單人模式維持不變。

**Architecture:** 勝負與開局流程的規則放 `HideNSeek.Core`（純 C#，先寫測試）。Runtime 把「單一玩家」泛化成 `PlayerRig` 清單（單人是清單長度 1），魔王改為對每位存活玩家各產生一筆觀測。第二位玩家用官方 Input System 套件讀 DualSense，經 `IPlayerInput` 接入。地圖視角用低牆圖層與獨立攝影機。

**Tech Stack:** Unity 6000.3.10f1、C#、NUnit；新增 `com.unity.inputsystem`（只讀手把，Active Input Handling 設為 Both）。

**Spec:** `docs/superpowers/specs/2026-10-23-local-coop-design.md`（含「審查後補充的決定」一節，兩節都是需求）。

## Global Constraints

- 規則放 `Assets/Scripts/Core`（`noEngineReferences`，不引用 `UnityEngine`）。
- **單人模式的玩法與現在一致**；所有既有測試必須通過。因為新增了啟動選單與開局地圖，既有 PlayMode 測試要能略過它們：提供 `GrayboxBootstrap.SkipMenu`（靜態旗標，預設 false），PlayMode 測試組件用 `[SetUpFixture]` 在整個測試期間設為 true。
- 結果分級只在雙人出現：兩人逃出＝完美、一人＝成功、皆未逃出＝失敗；單人維持現有「逃脫」與「被抓」文字。
- 玩家出局＝生命歸零；出局或已逃出的玩家不能移動、不能推門、不觸發刺與房間倒數、不被魔王當目標、不製造噪音。
- 兩位玩家的生命、體力、傷勢、房間倒數、刺、噪音、窺看各自獨立；魔王仍只追最後被感知到的玩家（D-020）。
- 兩人從起點房間出生，左右各偏 1.5 公尺；身體互相碰撞；沒有友軍傷害。
- 只有一個 `AudioListener`（在第一位玩家的攝影機）；只有第一位玩家使用滑鼠視角與游標鎖定。
- 開局：選單（單人／雙人，滑鼠點或按 1、2）→ 共用全螢幕的 45 度傾角地圖預覽（可旋轉縮放、不限時、顯示房間與門、出口、出生點、不顯示魔王）→ 全部玩家準備好才開始；準備好之前魔王、倒數、計時都不動。
- DualSense 預設：左搖桿移動、右搖桿視角、R1 衝刺、L1 走路、叉叉跳躍、方塊窺看、選項鍵暫停、叉叉也用來按「準備好了」。
- 新增套件要在報告中明說；每次改完要重新打包 Mac app 並告知；沒實機驗證（尤其真實 DualSense）的要明說。

## Review Focus

1. 單人不變：沒有第二位玩家時，畫面、輸入、魔王、結果文字與既有測試都和現在一致。
2. 出局或逃出的玩家不得影響世界：房間倒數與刺、門的推動與噪音、魔王的感知與抓人、窺看。
3. 兩位玩家同一幀一個逃出一個被抓、或同時出局：回合只結束一次，結果分級正確。
4. 魔王的目標出局或逃出後：不閒置、不報錯，會改追另一位或回到搜索。
5. 攝影機：只有一個 `AudioListener`；游標只由第一位玩家鎖定；視窗縮放時左右分割仍正確。
6. 地圖視角：高牆不遮住房間內部（低牆圖層）、霧不影響地圖、旋轉縮放有上下限；活著的玩家看不到上帝視角的資訊。
7. 雙人模式沒有手把、手把中途拔掉：不得讓第二位玩家變成不動的幽靈導致卡死；要提示並可退回。
8. 雙人時暫停與重置：兩人都被暫停、重置後兩人都回出生點、狀態清空。

---

## File Structure

| 檔案 | 責任 |
|---|---|
| `Assets/Scripts/Core/Coop/CoopRound.cs`（新） | 各玩家狀態（存活／出局／已逃出）與合作結果分級 |
| `Assets/Scripts/Core/Coop/MatchFlow.cs`（新） | 選單 → 地圖預覽（各自準備）→ 進行中 → 結束 的階段機 |
| `Packages/manifest.json`、`ProjectSettings/ProjectSettings.asset`（改） | 新增 Input System、Active Input Handling = Both |
| `Assets/Scripts/Runtime/GamepadInput.cs`（新） | DualSense／手把的 `IPlayerInput` |
| `Assets/Scripts/Runtime/PlayerRig.cs`（新） | 一位玩家的所有元件、狀態、攝影機、身體 |
| `Assets/Scripts/Runtime/GrayboxGame.cs`、`GrayboxBootstrap.cs`、`ExitTrigger.cs`、`PlayerHealth.cs`（改） | 玩家清單、每人出局與逃出、依人數建立 |
| `Assets/Scripts/Runtime/OniController.cs`（改） | 對每位存活玩家觀測與抓人 |
| `Assets/Scripts/Runtime/SplitScreen.cs`、`GrayboxHUD.cs`（改） | 攝影機視口、每人 HUD |
| `Assets/Scripts/Runtime/MapView.cs`（新） | 45 度傾角地圖攝影機、低牆、旋轉縮放、上帝視角與旁觀切換 |
| `Assets/Scripts/Runtime/MatchController.cs`（新） | 選單、地圖預覽、準備、結果的畫面與階段切換 |
| `Assets/Tests/EditMode/*`、`Assets/Tests/PlayMode/*` | 各任務測試 |

---

### Task 1: CoopRound 與 MatchFlow（Core）

**Files:**
- Create: `Assets/Scripts/Core/Coop/CoopRound.cs`、`MatchFlow.cs`
- Test: `Assets/Tests/EditMode/CoopRoundTests.cs`、`MatchFlowTests.cs`

**Interfaces:**
- Produces:
  - `public enum PlayerStatus { Alive, Out, Escaped }`、`public enum CoopOutcome { InProgress, Perfect, Success, Failed }`
  - `public sealed class CoopRound { CoopRound(int playerCount); int PlayerCount { get; } PlayerStatus StatusOf(int playerId); void MarkOut(int playerId); void MarkEscaped(int playerId); int AliveCount { get; } bool IsOver { get; } CoopOutcome Outcome { get; } }`：只有活著的玩家可以被標記（已出局或已逃出者再次標記無效）；`IsOver` 在沒有存活者時為 true；單人時 `Outcome`：逃出＝`Success`、出局＝`Failed`。
  - `public enum MatchPhase { ModeSelect, MapPreview, Playing, Over }`
  - `public sealed class MatchFlow { MatchPhase Phase { get; } int PlayerCount { get; } void SelectPlayers(int count) /*1 或 2，只在 ModeSelect 有效，進入 MapPreview*/; void SetReady(int playerId, bool ready); bool AllReady { get; } void Tick() /*MapPreview 且 AllReady 則進入 Playing*/; void End() /*Playing → Over*/; void Restart() /*Over → MapPreview，準備狀態清空，人數不變*/; }`

- [ ] **Step 1: 寫失敗測試。** `CoopRoundTests`：兩人都逃出為 `Perfect`；一逃一出局為 `Success`（兩種順序）；兩人都出局為 `Failed`；有人存活時為 `InProgress` 且 `IsOver` 為 false；同一位玩家重複標記無效（先出局再逃出，仍是出局）；單人逃出為 `Success`、出局為 `Failed`；`StatusOf` 與 `AliveCount` 隨標記改變。`MatchFlowTests`：起始是 `ModeSelect`；`SelectPlayers(2)` 進入 `MapPreview`；人數不是 1 或 2 時無效；雙人時只有一人準備好 `Tick` 不進入 `Playing`，兩人都準備好才進入；單人一人準備就進入；`SetReady(id,false)` 可取消；`End` 後是 `Over`；`Restart` 回到 `MapPreview` 且準備狀態清空。
- [ ] **Step 2: 執行確認失敗**（EditMode，預期編譯失敗）。
- [ ] **Step 3: 實作。**
- [ ] **Step 4: 執行確認通過。**
- [ ] **Step 5: Commit** `Add CoopRound and MatchFlow rules`。

---

### Task 2: Input System 套件與 GamepadInput

**Files:**
- Modify: `Packages/manifest.json`、`ProjectSettings/ProjectSettings.asset`（`activeInputHandler: 2`）、`Assets/Scripts/Runtime/HideNSeek.Runtime.asmdef`（加入 `Unity.InputSystem` 參考）、`Assets/Tests/PlayMode/HideNSeek.Tests.PlayMode.asmdef`
- Create: `Assets/Scripts/Runtime/GamepadInput.cs`
- Test: `Assets/Tests/PlayMode/GamepadInputTests.cs`

**Interfaces:**
- Produces: `public sealed class GamepadInput : IPlayerInput { GamepadInput(UnityEngine.InputSystem.Gamepad pad); bool IsConnected { get; } PlayerInputFrame Read(); bool ReadyPressed(); bool PausePressed(); bool ToggleViewPressed(); bool Matches(Gamepad pad); public static GamepadInput FirstAvailable(); }`
- 對應：左搖桿→`MoveX`／`MoveY`；右搖桿→`LookX`／`LookY`（乘上固定比例使手感接近滑鼠，常數放在類別開頭）；R1→`Sprint`；L1→`Walk`；叉叉（`buttonSouth`）按下的那一幀→`Jump`；方塊（`buttonWest`）按住→`Peek`；選項鍵→`PausePressed`；叉叉→`ReadyPressed`；三角（`buttonNorth`）→`ToggleViewPressed`。手把中斷時回傳全零的 `PlayerInputFrame`。

- [ ] **Step 1: 寫失敗測試**（PlayMode，用 Input System 的虛擬手把 `InputSystem.AddDevice<Gamepad>()` 與 `InputSystem.QueueStateEvent`；每個測試結束移除裝置）：左搖桿推到 (1,0.5) 得到 `MoveX=1`、`MoveY=0.5`；右搖桿推右得到正的 `LookX`；按 R1 得到 `Sprint`、按 L1 得到 `Walk`；叉叉只在按下那一幀 `Jump` 為 true，下一幀為 false；方塊按住期間 `Peek` 為 true；沒有手把時 `FirstAvailable()` 為 null；手把被移除後 `Read()` 回傳全零且 `IsConnected` 為 false；`PausePressed`、`ReadyPressed`、`ToggleViewPressed` 各自只在按下那一幀為 true。
- [ ] **Step 2: 執行確認失敗**（套件尚未安裝，編譯失敗）。
- [ ] **Step 3: 安裝套件並實作。** 在 `manifest.json` 加入 `com.unity.inputsystem`（取與 Unity 6000.3 相容的 1.x 最新穩定版，並在 ledger 記錄版本）；`ProjectSettings.asset` 的 `activeInputHandler` 設為 2（Both）；兩個 asmdef 加入 `Unity.InputSystem`。批次模式開專案確認 `Library` 重建成功、沒有編譯錯誤。
- [ ] **Step 4: 執行確認通過**，並重跑全部 EditMode 與 PlayMode 測試，證明舊的鍵盤滑鼠輸入與所有既有測試不受影響。
- [ ] **Step 5: Commit** `Add Input System for gamepads and GamepadInput`。

---

### Task 3: PlayerRig 與每位玩家的出局／逃出

**Files:**
- Create: `Assets/Scripts/Runtime/PlayerRig.cs`
- Modify: `GrayboxGame.cs`、`GrayboxBootstrap.cs`、`ExitTrigger.cs`、`PlayerHealth.cs`、`PlayerPeek.cs`、`PlayerPressure.cs`（必要處）
- Test: `Assets/Tests/PlayMode/CoopPlayersTests.cs`、`Assets/Tests/PlayMode/SetUpFixture.cs`

**Interfaces:**
- Consumes: Task 1 `CoopRound`、`PlayerStatus`。
- Produces:
  - `public class PlayerRig : MonoBehaviour { int Id; PlayerController Controller; PlayerHealth Health; PlayerPressure Pressure; PlayerStamina Stamina; PlayerPeek Peek; Camera Camera; PlayerStatus Status { get; } bool IsActive => Status == PlayerStatus.Alive; void SetOut(); void SetEscaped(); void ResetForRound(Vector3 spawn); }`：`SetOut`／`SetEscaped` 停用移動（`PlayerController.enabled = false`、`CharacterController.enabled = false`）、釋放窺看與房間倒數、從所有門的 `IDoorBody` 清單移除、隱藏第一人稱以外的身體顯示（若有）。
  - `GrayboxGame.Players`（`IReadOnlyList<PlayerRig>`）、`GrayboxGame.Round`（`CoopRound`）；原本的 `Player`／`Health`／`Pressure`／`Stamina` 保留為 `Players[0]` 的捷徑；`GrayboxGame.OnPlayerDown(PlayerRig rig, string source)`、`GrayboxGame.PlayerEscaped(PlayerRig rig)`；回合在 `Round.IsOver` 時結束；單人時文字與現在相同。
  - `GrayboxBootstrap.SkipMenu`（`public static bool`，預設 false）。
  - 每位玩家有可見的身體（灰盒膠囊，不同顏色），只對**其他**玩家的攝影機可見（圖層加攝影機剔除遮罩）。

- [ ] **Step 1: 寫失敗測試**（先建立 `SetUpFixture.cs`，在 PlayMode 測試組件開始時把 `GrayboxBootstrap.SkipMenu = true`，結束時還原）：`SinglePlayerStillHasOneRigAndTheOldShortcuts`（`Players.Count == 1`、`Player == Players[0].Controller`）；`TwoPlayerModeBuildsTwoRigsSpawnedSideBySide`（以雙人啟動：兩位玩家相距約 3 公尺、都在起點房間、各有獨立的 `PlayerHealth`、`PlayerPressure`、`PlayerStamina`）；`OnePlayersDamageDoesNotTouchTheOther`（對其中一位 `TakeDamage`，另一位生命、傷勢、倒數不變）；`ASurvivorOutOrEscapedCannotMoveOrTriggerRooms`（`SetOut` 後送移動輸入位置不變；其房間倒數不再增加；不在任何門的 `Bodies` 清單中）；`BothPlayersOutEndsTheRoundOnceAsFailure`、`BothEscapingIsPerfect`、`OneEscapeOneOutIsSuccessInEitherOrder`（含「同一幀」兩個都處理）；`SinglePlayerCaughtStillSaysCaught`（文字不變）；`ResetRoundRestoresBothPlayers`（兩人都回到各自出生點、狀態與生命清空、`Status` 回到 `Alive`）。
- [ ] **Step 2: 執行確認失敗。**
- [ ] **Step 3: 實作。** 雙人模式用一個靜態設定 `GrayboxBootstrap.PlayerCount`（預設 1）決定建立幾個玩家；選單（Task 7）會設定它。
- [ ] **Step 4: 執行確認通過**，並重跑全部既有 PlayMode 測試（單人）確認沒有退步。
- [ ] **Step 5: Commit** `Generalize the game to a list of player rigs with per-player out and escape`。

---

### Task 4: 魔王對多位玩家

**Files:**
- Modify: `Assets/Scripts/Runtime/OniController.cs`
- Test: `Assets/Tests/PlayMode/OniCoopTests.cs`

**Interfaces:**
- Consumes: Task 3 的 `GrayboxGame.Players`、`PlayerRig.IsActive`。
- `OniController.Observe()` 為每位**存活**玩家各產生一筆 `PlayerObservation`（`PlayerId = rig.Id`，各自的距離、視野判斷、噪音、移動、檔位、超時）；`TryCatch()` 對範圍內每位存活玩家各自判定；`EvaluateSight()` 保留，增加可選參數 `PlayerRig target = null`（預設第一位存活玩家）；`OniController.Player`／`PlayerHealth`／`PlayerPressure` 保留為第一位玩家的捷徑。

- [ ] **Step 1: 寫失敗測試**：`TheOniSeesTheVisiblePlayerAndIgnoresTheHiddenOne`（兩位玩家，一位在魔王視野內、一位在牆後：魔王的目標是前者）；`TheOniSwitchesToTheMostRecentlySensedPlayer`（原本追 A，B 發出大聲噪音後切換到 B，不來回抖動：5 秒內切換次數不超過 2）；`AnOutPlayerIsNeverChasedOrCaughtAgain`（一位出局後，魔王靠近他不會扣他的血，也不再以他為目標）；`WhenTheTargetEscapesTheOniDoesNotIdleOrThrow`（追逐中目標逃出，魔王在 3 秒內改為搜索或追另一位，不原地不動超過 2.5 秒、無例外）；`TwoPlayersDoNotMakeTheOniStandStill`（兩人隨機走動 60 秒，魔王不閒置，沿用既有的不得閒置判斷）；單人情境的既有魔王測試不變。
- [ ] **Step 2: 執行確認失敗。**
- [ ] **Step 3: 實作。**
- [ ] **Step 4: 執行確認通過**，並重跑所有魔王相關 PlayMode 測試。
- [ ] **Step 5: Commit** `Let the oni sense and catch each active player`。

---

### Task 5: 左右分割畫面與每人 HUD

**Files:**
- Create: `Assets/Scripts/Runtime/SplitScreen.cs`
- Modify: `GrayboxBootstrap.cs`、`GrayboxHUD.cs`、`PlayerController.cs`（滑鼠視角只給第一位）、`GrayboxGame.cs`（游標鎖定）
- Test: `Assets/Tests/PlayMode/SplitScreenTests.cs`

**Interfaces:**
- Produces: `public static class SplitScreen { static Rect ViewportFor(int playerIndex, int playerCount); }`：單人回傳 (0,0,1,1)；雙人第一位 (0,0,0.5,1)、第二位 (0.5,0,0.5,1)。`PlayerRig.Camera.rect` 依它設定；只有第一位的攝影機有 `AudioListener`；`GrayboxHUD` 對每位玩家在自己的半個畫面內繪製（左上、右上）；回合結果與暫停畫面置中。第二位玩家的輸入來源為 `GamepadInput`（Task 2）；第一位為 `KeyboardMouseInput`。

- [ ] **Step 1: 寫失敗測試**：`SinglePlayerFillsTheScreen`；`TwoPlayersSplitLeftAndRight`（兩個攝影機的 `rect` 不重疊、合起來鋪滿）；`OnlyOneAudioListenerExists`（場景中 `AudioListener` 恰好一個，在第一位玩家身上）；`OnlyPlayerOneReadsTheMouse`（只有第一位的 `InputSource` 是 `KeyboardMouseInput`；第二位在沒有手把時 `Read()` 全零且不拋例外）；`EachPlayerHasItsOwnHudNumbers`（第二位受傷不改變第一位 HUD 讀到的生命）；`AspectIsCorrectInEachHalf`（攝影機 `aspect` 依半個視口計算）。
- [ ] **Step 2: 執行確認失敗。**
- [ ] **Step 3: 實作。**
- [ ] **Step 4: 執行確認通過。**
- [ ] **Step 5: Commit** `Add left/right split screen with per-player HUD and input`。

---

### Task 6: 地圖視角（45 度傾角）、上帝視角與旁觀

**Files:**
- Create: `Assets/Scripts/Runtime/MapView.cs`
- Modify: `GrayboxBootstrap.cs`（建立低牆）、`PlayerRig.cs`（出局後的視角）
- Test: `Assets/Tests/PlayMode/MapViewTests.cs`

**Interfaces:**
- Produces:
  - 低牆：每段牆（與門柱）另外建立一份高約 0.4 公尺、沒有碰撞體的版本，放在 `MapWalls` 圖層；玩家攝影機的剔除遮罩排除 `MapWalls`，地圖攝影機的遮罩包含 `MapWalls`、排除高牆的圖層。
  - `public class MapView : MonoBehaviour { Camera Camera { get; } void Frame(Bounds mazeBounds); void Rotate(float degrees); void Zoom(float delta); float Yaw { get; } float Distance { get; } float TiltDegrees => 45f; }`：透視攝影機，傾角固定 45 度，繞迷宮中心旋轉；縮放距離有上下限；`OnPreRender`／`OnPostRender` 暫時關掉霧。
  - 上帝視角：出局或已逃出的玩家，他那半邊的攝影機改用 `MapView`（視口為那半邊），顯示另一位玩家（身體標記）、所有魔王與其視野扇形；按「切換視角」（鍵盤 Tab／DualSense 三角）在上帝視角與「旁觀隊友第一人稱」之間切換。活著的玩家的攝影機不使用地圖視角。

- [ ] **Step 1: 寫失敗測試**：`MapCameraTiltsFortyFiveDegreesAndFramesTheWholeMaze`（攝影機的俯角約 45 度；迷宮的所有房間中心都在視錐內）；`RotateAndZoomAreClamped`（連續縮放不超出上下限；旋轉任意角度不例外）；`LowWallsExistWithoutColliders`（`MapWalls` 圖層的牆沒有碰撞體、高度小於 1 公尺）；`PlayerCamerasDoNotRenderLowWalls`、`MapCameraDoesNotRenderTallWalls`（剔除遮罩正確）；`AnOutPlayersHalfShowsTheMapAndALivePlayersDoesNot`（出局者的攝影機啟用 `MapView`，活著者不會）；`ToggleSwitchesBetweenMapAndSpectating`；`GodViewShowsOnisAndTheTeammate`（地圖攝影機的剔除遮罩包含魔王與玩家身體的圖層）；`FogIsOffWhileTheMapCameraRenders`。
- [ ] **Step 2: 執行確認失敗。**
- [ ] **Step 3: 實作。**
- [ ] **Step 4: 執行確認通過。**
- [ ] **Step 5: Commit** `Add the 45 degree map view, god view and spectating`。

---

### Task 7: 開局選單、地圖預覽、準備與結果

**Files:**
- Create: `Assets/Scripts/Runtime/MatchController.cs`
- Modify: `GrayboxGame.cs`（階段閘門）、`GrayboxHUD.cs`、`OniController.cs`、`OniDirector.cs`、`PlayerController.cs`、`PlayerPressure.cs`、`Door.cs`（凍結條件）
- Test: `Assets/Tests/PlayMode/MatchFlowRuntimeTests.cs`

**Interfaces:**
- Consumes: Task 1 `MatchFlow`、Task 2 `GamepadInput.ReadyPressed`、Task 6 `MapView`。
- Produces: `GrayboxGame.Flow`（`MatchFlow`）；`GrayboxGame.IsSimulationRunning`（`Flow.Phase == MatchPhase.Playing && !IsPaused && !RoundOver`）；所有原本檢查 `IsPaused || RoundOver` 的地方改用它，使選單與地圖預覽期間魔王、倒數、門與玩家都不動。`MatchController` 負責：選單（單人／雙人，滑鼠點或 1／2；選雙人但沒有手把時顯示提示並要求先接上手把或改單人）、全螢幕地圖預覽（旋轉縮放：滑鼠拖曳與滾輪、手把右搖桿與扳機；各自「準備好了」鍵，第一位用 Enter 或畫面按鈕、第二位用叉叉）、結果畫面（雙人顯示完美／成功／失敗，並可重新開始）。`GrayboxBootstrap.SkipMenu` 為 true 時，建立完立即以目前的 `PlayerCount`（預設 1）進入 `Playing`。

- [ ] **Step 1: 寫失敗測試**：`WithMenuSkippedTheGameStartsPlayingAtOnce`（既有行為）；`WithTheMenuOnNothingMovesBeforeBothAreReady`（`SkipMenu = false`：魔王位置、房間倒數、門都在 5 秒內不變；`Phase` 為 `ModeSelect`）；`ChoosingTwoPlayersBuildsTwoRigsAndShowsTheMapPreview`；`TwoPlayerStartNeedsBothReady`（只有一位準備好 5 秒後仍是 `MapPreview`；兩位都準備好才 `Playing`）；`TwoPlayersWithoutAGamepadAreToldAndCannotStartRaw`（沒有手把時第二位無法準備好，`Phase` 停在 `MapPreview`，提示欄位非空）；`SinglePlayerStartsWithOneReady`；`TheResultScreenGradesTheCoopOutcome`（雙人結束後顯示的文字對應完美、成功、失敗）；`RestartReturnsToMapPreviewAndResetsBothPlayers`；`PausingFreezesBothPlayersAndTheOni`。
- [ ] **Step 2: 執行確認失敗。**
- [ ] **Step 3: 實作。**
- [ ] **Step 4: 執行確認通過**，並重跑全部測試。
- [ ] **Step 5: Commit** `Add the start menu, map preview with ready-up, and coop results`。

---

### Task 8: 整合、文件與打包

**Files:**
- Modify: `docs/design/decisions.md`、`docs/design/backlog.md`、`README.md`、`CLAUDE.md`、`.opencode/skills/unity-graybox/SKILL.md`

- [ ] **Step 1: 跑全部 EditMode 與 PlayMode 測試**，記錄各自結果與耗時；確認單人情境的既有測試沒有退步。
- [ ] **Step 2: 更新文件：** `decisions.md` 新增 D-033（本地雙人合作、分級勝負、被抓出局、暫不救援）、D-034（左右分割與每人獨立狀態）、D-035（開局共用地圖預覽、45 度傾角、上帝視角與旁觀）、D-036（Input System 只讀手把、Both、DualSense 預設按鍵）；`backlog.md` 把 B-005 標為已實作待試玩，並新增「連線多人、救援卡、遊戲內標記、第二位玩家聲音」等後續項目；README 的操作與狀態；CLAUDE.md 的玩家清單、階段閘門、地圖視角與輸入說明；技能文件的玩法規則。
- [ ] **Step 3: 重新打包 Mac app**，確認 `Build Finished, Result: Success` 與 DLL 時間戳，並確認打包後的 app 仍包含 Input System（檢查 `Managed` 目錄）。
- [ ] **Step 4: 向使用者報告：** 通過與未通過的測試、新增的套件與版本、**沒有用真實 DualSense 驗證**的部分（只用虛擬手把測試）、需要試玩的重點（左右分割手感、地圖預覽、上帝視角提醒、兩人分頭時魔王的行為、DualSense 的視角速度與按鍵）。
- [ ] **Step 5: Commit**（使用者核准後再推送）`Document local coop`。
