# 手電筒的物理（B-037）設計與計畫

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 手電筒的光從手上燈頭照出去、可開可關可強光閃，鬼看得到燈與光斑，強光閃照不照得暈照真實的光判斷（距離、遮擋、煙）。

**Architecture:** Core `FlashlightRules` 管開關／強光的輸入判定與「一個點被照得多亮」（反平方、光錐、煙的透過率）；Runtime `TacticalFlashlight` 把聚光燈掛在手上燈頭、處理開關與強光；鬼的感知（`OniController`）新增兩種證據：看到燈頭 = 看到玩家，看到夠亮的光斑 = 可疑跡象（像聲音一樣去查看）。

**Tech Stack:** Unity 6000.3.10f1、NUnit、PlayMode。

**Spec:** 本文件上半部（使用者 2026-11-09 在對話中的決定）；`docs/design/backlog.md` B-037。

## 使用者已決定（2026-11-09）

1. 光從手上手電筒的燈頭射出、跟著手，有陰影。
2. 強光閃照不照得暈，用真的光判斷：鬼在光錐內、燈頭到鬼眼之間無遮擋、鬼的眼睛看得到燈頭（燈頭在鬼的視野內）、光照距離平方變弱、穿過煙會被減弱（與煙擋視線用同一個濃度場 `SmokeAir.OpticalDepth`），太弱照不暈。
3. 手被占用或收起（踢牆、推拉、被抓等現有收起情況）→ 熄燈。
4. **鬼看得到光**：燈頭在鬼的視野內且無遮擋 = 看到玩家本人；只看到光打在牆或地上的亮點 = 可疑跡象，鬼去查看（像聽到聲音）；兩者都要夠亮（距離、煙）。強光閃很亮，一閃就讓附近看得到的鬼知道。
5. **手電筒預設關閉**；拿到或換到手電筒時是關的。**輕按 F（使用鍵）開關燈，長按 F 強光閃**（手把同一個使用鍵）。強光仍用一格電。

## 我的決定（可推翻）

- 長按門檻沿用 `ThrowTuning.TapSeconds` 0.2 s：放開時短於它 = 開關；按住到它 = 強光閃（按住當下觸發，不等放開）。
- 一般照明不耗電（維持現狀，只有強光耗一格）。
- 亮度單位：燈頭的光度 `Intensity`（一般 1、強光 `StrobeIntensity` 倍數 6），照到距離 d 的點的照度 = Intensity / d² × 光錐衰減 × e^(−煙光學厚度)。
- 門檻（設定值）：光斑讓鬼起疑 `SpotNoticeLux` 0.02（一般燈約 7 m 內的牆）；看見燈頭 `LampNoticeLux` 0.005（直視燈頭比看光斑敏感）；強光照暈 `DazzleLux` 0.15（強光約 6 m 內）。數字是設定值，寫在 Core 並註明。
- 光錐：一般 `BeamAngle` 40°，強光 55°（沿用現在的 `StrobeAngle`）。
- 鬼查看光斑：以光斑所在房間做 `ReportHeard` 等級的證據，走向光斑位置（與聽到聲音相同的優先順序規則）。看到燈頭：視同 `Visible`（玩家被看到）。
- 每 0.1 s 檢查一次鬼看光（與煙場同頻率），光斑取光錐中心一條射線打到的第一個表面點；一般燈與強光都檢查。
- 陰影：聚光燈開 `LightShadows.Soft`；手電筒的模型本身不投影給這盞燈（避免燈頭自遮）。

## Global Constraints

- Core 不引用 UnityEngine；隨機走 `IRandom`。
- 物理是明說的模型；設定值註明；不放寬門檻。
- UI 字串只用 Cubic 11 有的字形；HUD 提示改為「[F] 開關燈  長按 [F] 強光」（單人；兩人照現有樣式）。
- 只有使用者說了才 commit、push。

## Review Focus

1. 雙人：兩人各自的手電筒、各自的燈；鬼看到任一人的燈都算看到那個人 → Task 3 `AnOniSeesEitherPlayersLamp`。
2. 觀察模式（F3）或倒地、被抓時燈熄 → Task 2 `TheLightGoesOutWhenTheHandIsBusy`。
3. 換道具再換回來：燈是關的 → Task 2 `SwitchingBackFindsItOff`。
4. 燈照著煙：光被減弱，鬼看不到煙另一側的燈頭 → Task 3 `SmokeHidesTheLamp`。
5. 長按到強光後繼續按住不會重複閃 → Task 2 `HoldingDoesNotStrobeAgain`。

---

### Task 1: Core `FlashlightRules`

**Files:** Create `Assets/Scripts/Core/Items/FlashlightRules.cs`；Test `Assets/Tests/EditMode/FlashlightRulesTests.cs`

**Interfaces (Produces):**
- `FlashlightRules.Press(bool held, bool wasHeld, float heldSeconds, bool strobedThisPress) : FlashlightAction`（`None`/`Toggle`/`Strobe`）—— 放開且 heldSeconds < TapSeconds → Toggle；按住達 TapSeconds 且這次還沒強光 → Strobe。
- `FlashlightRules.Illuminance(float intensity, float distance, float angleOffAxisDeg, float beamAngleDeg, float smokeDepth) : float` —— intensity / max(d, 0.3)² × 錐內平滑衰減（軸上 1、邊緣 0）× e^(−smokeDepth)。
- 常數：`BeamAngle` 40、`StrobeAngle` 55、`NormalIntensity` 1、`StrobeIntensity` 6、`SpotNoticeLux` 0.02、`LampNoticeLux` 0.005、`DazzleLux` 0.15，全部註明設定值。

- [ ] 測試：`ATapTogglesAHoldStrobes`、`HoldingDoesNotStrobeAgain`、`LightFallsWithTheSquareOfDistance`、`OutsideTheBeamIsDark`、`SmokeDimsTheLight`（τ=2 → ×e⁻²）、`AStrobeDazzlesAtSixMetresNotAtTen`。先失敗，再實作，再通過。

### Task 2: Runtime：燈在手上、開關、強光

**Files:** Modify `Runtime/TacticalFlashlight.cs`、`Runtime/PlayerRig.cs`（使用鍵路由）、`Runtime/PlayerBodyView.cs`（取燈頭 transform：`TorchDirection` 已有，需燈頭位置）、`Runtime/GrayboxHUD.cs`（提示）；Test `Assets/Tests/PlayMode/FlashlightPlayTests.cs`

- 聚光燈掛在手上手電筒模型的燈頭（`PlayerBodyView` 的 torch；沒有身體模型時退回現在的鏡頭位置），方向 = `TorchDirection`；`LightShadows.Soft`；手電筒模型不投影。
- `TacticalFlashlight.IsOn`；預設 false；換到手電筒時 false；`Toggle()`；`TryStrobe()` 改用燈頭位置與方向，並照 Task 1 的照度判斷照暈：鬼在強光光錐內、燈頭到鬼眼無遮擋、鬼眼看得到燈頭（燈頭在鬼的 `VisionCone` 內，用 `OniController.SightDirection` 與 `VisionHalfAngle`）、照度 ≥ `DazzleLux`（煙用 `SmokeAir.OpticalDepth`）。
- 收起時熄燈（現有 `IsStowedForKick` 之外：推拉、被抓、觀察模式、倒地、出局）。

- [ ] 測試：`TheLampStartsOff`、`ATapTurnsItOnAndOff`、`AHoldStrobesOnce`、`HoldingDoesNotStrobeAgain`、`SwitchingBackFindsItOff`、`TheLightComesFromTheTorchHead`（燈的位置在手電筒模型燈頭 5 cm 內）、`TheLightGoesOutWhenTheHandIsBusy`、`AStrobeDazzlesAnOniThatSeesTheLamp`、`AStrobeDoesNotDazzleAnOniLookingAway`、`SmokeStopsTheStrobe`。

### Task 3: 鬼看得到光

**Files:** Modify `Runtime/OniController.cs`（感知）、必要時 `Core/Ai/OniTypes.cs`（`PlayerObservation` 加 `LampSeen` 或新增 `LightGlimpse` 證據）、`Core/Ai/OniBrain.cs`（光斑證據的處理，比照聲音）；Test `Assets/Tests/PlayMode/FlashlightPlayTests.cs`、`Assets/Tests/EditMode/`（若 Core 有新分支）

- 每 0.1 s：對每個開燈或正在強光的玩家，(a) 燈頭在鬼的視野錐內、無遮擋、照度 ≥ `LampNoticeLux` → 當作看到該玩家（`Visible`）；(b) 光錐中心射線打到的表面點在鬼的視野錐內、鬼到該點無遮擋、該點照度 ≥ `SpotNoticeLux` → 可疑跡象：以該點房間給 `ReportHeard` 等級的證據並走向該點（比照聽到聲音的優先順序）。煙用 `SmokeAir.OpticalDepth`（燈到點、點到鬼眼兩段都算）。
- 實作者自行決定把 (a)(b) 接進 `OniBrain` 的最小改動方式，但不得讓鬼得到玩家真實位置以外的資訊（只有燈頭位置或光斑位置）。

- [ ] 測試：`AnOniSeesALampInItsView`、`AnOniDoesNotSeeALampBehindAWall`、`AnOniGoesToLookAtALitSpot`、`AFarDimSpotIsNotNoticed`、`SmokeHidesTheLamp`、`ALampThatIsOffIsNotSeen`、`AnOniSeesEitherPlayersLamp`（雙人）、`AStrobeIsSeenByAnOniFacingIt`。

### Task 4: 收尾

- [ ] `CLAUDE.md`、`.opencode/skills/unity-graybox/SKILL.md`、`docs/design/decisions.md`（新 D-084，草案）、`docs/design/backlog.md` B-037 標記處理中；道具說明（`TacticalItemInfo` 手電筒）改寫：「輕按 F 開關燈，長按 F 強光閃（耗一格電）晃暈看著燈的魔王；開燈時魔王看得到燈和光斑」。
- [ ] 相關測試全跑（Flashlight*、ThrowAim、CrackItem、SmokeAir、OniSimulation）；截圖 `BodyScreenshotTests` 若有手電筒的鏡頭（顯示卡）。不 commit、不建置。
