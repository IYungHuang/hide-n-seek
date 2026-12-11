# Plan C 詳細設計：光影分區與剪影預警（Lighting Zones, Shadows & B-022）

- **狀態**：已定案（可進入 Phase C1 實作）
- **對應總計畫**：`docs/design/2026-12-11-terrain-richness-plan.md`（§4 Plan C）
- **關聯 Backlog**：`B-022`（光影作為玩法：影子預警、強弱光源）、`B-037`（實體手持手電筒 `FlashlightRules`）
- **日期**：2026-12-11
- **視覺定位**：1965 冷戰地下觀測設施的防爆籠燈（暖橘／冷白日光燈）、門縫斜切強光柱、斷電漆黑庫房、高壓管線蒸汽霧室（對應 `f02_sensor17_face`、`f04_missed_call`、`f05_reel8_reflection`、`v03_box3_hand_delivered`）

---

## 1. 目標與四條硬護欄檢核

現況中每個房間只有一盞完全不投影的 `PointLight`（`y = 3.4m, intensity = 0.65, shadows = None`）加上一盞垂直照下的全域 `DirectionalLight`，導致全圖亮度均勻、沒有影子情報、規則也完全不考慮明暗。

Plan C 將光影從純美術升級為**可判讀的預警情報與可主動操縱的戰術資源**，並針對 Unity Built-in RP（含手機端）訂出嚴格的投影燈預算：

| 硬護欄 | Plan C 的落地做法 |
|---|---|
| **1. 相容 20 秒地刺節奏** | 照明分區與長影子預警為**被動 0 秒瞬讀**（推門或瞥一眼牆面／門縫即知危險）；牆面配電開關採**單次輕拍（`0.2s` 瞬發，免長按）**，逃跑路過門邊就能順手拍熄電燈。 |
| **2. 三方互動原則** | 房間亮度直接縮放三種鬼的有效視距（且 Stalker 夜視優於 HeavyOni）；玩家在暗房面臨「開手電看清地刺／油漬 vs. 關燈隱身」的博弈；手電強光在暗房中對鬼的致盲與暴露對比更鮮明。 |
| **3. 相容移動房間重組（B-029）** | 房間燈具、配電開關與照明狀態全數掛載為 `Room` 子物件，隨 `RoomPlatform` 平移與旋轉；陰影投影池（Shadow Pool）以「距離玩家最近的 2–3 盞關鍵燈」動態啟用，重組後自動跟隨新鄰房更新，不依賴靜態烘焙（Baked Lightmap）。 |
| **4. Core / Runtime 分離** | 照明狀態機（含閃爍節奏）、有效視距縮放公式（`LightVisibilityRules`）、配電開關冷卻與噪音規則全數寫在 `HideNSeek.Core`（純 C# 單元測試）；Unity Runtime 負責動態 SpotLight 陰影池、門縫光柱、閃爍燈效與蒸汽霧渲染。 |

---

## 2. 四種房間照明狀態（C-1 至 C-4）

每個房間擁有一個核心照明狀態 `RoomLightMode`，決定環境照度 `AmbientLight`（`0.0 ~ 1.0`）與霧氣光學深度 `HazeDensity`：

### C-1 正常冷光／防爆燈房（Normal）
- **視覺**：冷白日光燈管或暖橘防爆籠燈穩定照明（`AmbientLight = 0.85`）。
- **規則**：作為基準房間，三種鬼維持 `100%` 原本視距（Standard `32m`、Breaker `28m`、Stalker `34m`）；玩家也能清楚辨識 Plan A 結構與 Plan B 地面材質（積水／油漬／碎石）。

### C-2 間歇閃爍防爆燈房（Flicker）
- **視覺**：老化冷戰日光燈／防爆籠燈伴隨微弱電流嗡鳴，以不規則但具週期規律的脈衝閃爍。
- **Core 確定性波形（`LightFlickerPattern`）**：
  - 由房間種子驅動的純函式 `Sample(float time)`，在 **亮段（`0.85`，持續 `1.8s ~ 3.2s`）** → **急閃預告（`0.35s` 兩次快閃）** → **暗段（`0.15`，持續 `1.2s ~ 2.0s`）** 之間循環。
- **三方互動**：
  - 玩家可趁**暗段**快速衝過開闊區或翻越 A-1 矮牆；但**亮段瞬間亮起**時，若沒進掩體會立刻被隔著 A-2 鐵絲網的鬼看見，製造強烈心理壓迫。
  - 手電筒在閃爍房可補足暗段視野，但也會在暗段暴露自身光束。

### C-3 斷電暗房（Blackout）
- **視覺**：頂燈完全熄滅（`AmbientLight = 0.05`），僅靠牆角微弱紅色指示 LED（`intensity = 0.15`, `range = 2.5m`）與門縫透入的鄰房餘光提供空間輪廓。
- **規則**：
  - 鬼的基礎視距大幅縮水（詳見 §3 視距表），但 **`CloseSenseRange`（`1.35m ~ 1.6m`）與聽覺距離完全不減**——貼臉或跑步踩碎石一樣會被抓。
  - **與手電筒（B-037 `FlashlightRules`）的黃金連動**：
    - 玩家關燈時享有暗房隱蔽紅利，但看不清地上的 B-3 油漬、B-2 碎石與 A-1 矮牆。
    - 玩家開燈時看清地形，但既有的 `FlashlightRules`（`LampNoticeLux = 0.005` / `SpotNoticeLux = 0.02`）會讓鬼立刻看見光斑或燈頭並鎖定玩家！
    - 在暗房裡對鬼觸發手電爆閃（`Strobe`），視覺與致盲反差最強（可加碼暗房爆閃致盲時長 `+20%`，見 §8 確認點）。

### C-4 蒸汽／塵霧低能見度房（Steam Haze）
- **視覺**：破裂高壓管線持續噴出低沉白霧，能見度隨距離平滑衰減（視覺霧效 + 局部管線噴氣粒子）。
- **規則（直接複用 `SmokeAir` 光學深度模型）**：
  - 房間附帶固定環境霧氣密度 `HazeOpticalDepthPerMeter = 0.18 / m`（遠低於煙霧彈的瞬間致盲濃度，但超過 `8m ~ 10m` 即大幅阻斷視線）。
  - 所有角色的視距與 `FlashlightRules.Illuminance` 的光束射程（`e^-smokeDepth`）同套公式自然縮短至約 `9m ~ 12m`（同房看得到、跨房看不穿）。
  - **三方互動**：壓縮鬼的遠距狙擊視野，放大 A-3 圓柱與 A-1 高隔斷的轉角驚嚇感；且手電筒在霧中反而容易形成散射光暈暴露位置。

---

## 3. 核心玩法規則：明暗對視距的影響（Core `LightVisibilityRules`）

為了不破壞 `OniBrain` 既有邏輯，明暗只透過一個純函式計算「目標所在位置的**有效視距倍率**」：

```
EffectiveVisionRange(OniArchetype, baseRange, targetLightLevel, targetFlashlightOn, hazeDepth)
```

### 3.1 暗度視距倍率表（無手電、無霧時）

| 目標處照度 `LightLevel` | 對應情境 | Standard Oni (`32m`) | Breaker Oni (`28m`) | Stalker Oni (`34m`) |
|---|---|---:|---:|---:|
| **`≥ 0.70`（明亮）** | C-1 正常房 / C-2 亮段 | `1.00x` (`32.0m`) | `1.00x` (`28.0m`) | `1.00x` (`34.0m`) |
| **`0.35`（昏暗）** | 牆角陰影 / 門縫弱光 | `0.60x` (`19.2m`) | `0.55x` (`15.4m`) | `0.75x` (`25.5m`) |
| **`≤ 0.10`（漆黑）** | C-3 斷電暗房 / C-2 暗段 | **`0.22x` (`7.0m`)** | **`0.20x` (`5.6m`)** | **`0.35x` (`11.9m`)** |

*(註：區間內做線性插值；任何時候有效視距下限不低於 `CloseSenseRange`)*

- **三種鬼的明暗性格差異**：
  - **Breaker**：在暗房幾乎變半盲（`5.6m`），玩家關燈蹲在 A-1 矮牆或 A-3 柱後極易騙過它。
  - **Standard**：暗房視距縮至 `7.0m`（約半個房間），給玩家充足的關燈繞行空間。
  - **Stalker**：夜視能力最強（`11.9m` 幾乎涵蓋整個房間），且對強光最脆弱（`FlashlightStunDuration = 3.5s`）——逼迫玩家面對 Stalker 時不能只靠關燈躲藏，必須善用手電爆閃反打！
- **玩家開手電覆寫**：當玩家開啟手電筒時，自身所在處的等效暴露照度下限強制拉高至 `0.75`（且既有 `FlashlightRules` 光斑／燈頭偵測照常運作），確保開燈必有代價。

---

## 4. 剪影預警與主動互動（C-5、C-6）

### C-5 門縫光柱與長影子預警（Shadow Telegraphing / B-022）

**核心體驗（對應 `f04_missed_call` 與 `v03_box3_hand_delivered`）**：
玩家站在暗房或轉角時，先看到**門框投射出的斜長光柱裡，一道巨大的鬼影（HeavyOni 寬肩／Stalker 細長輪廓）緩慢掃過地板或對面牆壁**，比正面遭遇早 `1.5 ~ 3 秒` 獲得預警！

**Built-in RP 效能友善實作方案（手機端 60fps 保底）**：
- **不用 PointLight 投影**（PointLight 投影需 6 面 Cubemap，開 3 盞就等於 18 次陰影繪製）。
- **改採「動態 SpotLight 陰影池（Shadow Pool）」**：
  - 全場景同時**最多啟用 2 盞投影 `SpotLight`**（硬上限可由畫質設定調為 1～3 盞），每盞僅需 1 面陰影貼圖（成本為 PointLight 的 1/6）。
  - **選燈策略（`ShadowLightPool`）**：
    1. 優先分配給「玩家當前所在房的**斜角防爆壁燈／低懸頂燈**」（仰角 `35° ~ 50°` 斜照向主要門道與房心，確保門內外經過的鬼在地板與牆面拉出 `2m ~ 4m` 長影子）。
    2. 次優先分配給「與當前房有門相連、且**鄰房亮而本房暗**（或有鬼正在接近門道）的鄰房門廊斜照 SpotLight」，讓門縫與半開門自然切出斜向光柱與鬼影！
  - 其餘遠距離房間的燈維持 `LightShadows.None`（或僅開輕量無影 PointLight 維持空間底光），遠房燈甚至在超過 2 格距離外平滑淡出關閉。
- **與 Plan B 積水聯動**：門縫光柱打在 B-1 積水區上時，強化鏡面高光反射，鬼影掃過水面時辨識度倍增。

### C-6 牆面配電開關（Wall Breaker Switch）

**美術意象**：冷戰地下設施門框旁的厚重鑄鐵拉閘配電箱（附微亮橘紅／綠指示小燈，暗房中也一眼找得到）。

- **擺放位置**：固定裝在房間內側**門框旁 `0.8m` 牆面上**（高 `1.35m`），完全不佔地板空間，絕不干擾 `DoorwayClearance` 與 `RoomNavGrid`。
- **操作規格（20 秒地刺友善）**：
  - 玩家靠近按互動鍵（`E`）**單次輕拍即刻切換**（`0s` 讀條，跑步路過也能拍到），在 `Normal ↔ Blackout` 間切換該房照明。
  - **拉閘聲響**：發出清脆金屬拉閘聲（`NoiseLevel = 0.45`，Noisy 檔 `14–20m`），會提醒鄰房鬼「這裡有人動了電閘」。
  - **冷卻時間**：每次切換後 `4.0 秒` 冷卻（防連點閃瞎畫面，且避免把開關當無限致盲器）。
- **三方互動**：
  - **倖存者逃生**：進房被追時順手拍熄頂燈 → 瞬間把重裝鬼視距從 `32m` 砍到 `7m`，立刻貼牆或翻過 A-1 矮牆甩掉視線！
  - **倖存者探路**：進入原本漆黑的 C-3 暗房，若不想暴露手電筒，也可以拍開房燈看清全房佈局與 Plan B 地面，代價是拉閘聲與整房變亮。
  - **鬼的反應**：Breaker / Standard 不會主動去開燈（保持規則單純），但會循拉閘聲前來調查；若房間原本是 C-2 閃爍房，配電箱標示為「故障短路（不可切換）」以保留該房特色。

---

## 5. Core / Runtime 架構設計

### 5.1 `HideNSeek.Core` 新增模組（`Assets/Scripts/Core/Map/` & `Rules/`）

1. **`RoomLightMode`（enum）**：`Normal`, `Flicker`, `Blackout`, `SteamHaze`。
2. **`RoomLightingState`（class，純 C# 狀態）**：
   - 屬性：`Mode`、`BaseAmbient`、`FlickerSeed`、`HazeDensity`、`HasBreakerSwitch`、`SwitchCooldownRemaining`。
   - 方法：
     - `CurrentLightLevel(float elapsedSeconds)`：回傳當下 `0..1` 照度（`Flicker` 模式呼叫純函式 `LightFlickerPattern.Sample(FlickerSeed, elapsedSeconds)`）。
     - `TryToggleBreaker(float now, out float noiseLevel)`：檢查是否有開關且不在冷卻中，切換 `Normal ↔ Blackout`，回傳 `true` 與拉閘噪音值 `0.45f`。
3. **`LightVisibilityRules`（static 純規則）**：
   - `EffectiveVisionRange(OniArchetype archetype, float baseRange, float targetLightLevel, bool targetFlashlightOn, float hazeOpticalDepth)`。
   - `DarkStrobeBonusMultiplier(float roomLightLevel)`：暗房（`LightLevel ≤ 0.15`）時回傳 `1.20f`（可設定參數），放大手電爆閃在暗房的戰術價值。

### 5.2 Unity Runtime 實作要點（`Assets/Scripts/Runtime/`）

1. **全域主光調整（`GrayboxBootstrap.cs`）**：
   - 將目前過亮的全域 `DirectionalLight`（`intensity = 1.15f`）大幅調低為微弱底光（例如 `0.12f` 或改用極低 `RenderSettings.ambientLight`），把照明主導權交給各房間的 `RoomLightingController`，否則暗房永遠黑不下來。
   - 開啟房間天花板（`GrayboxLayers.Ceiling`）阻擋上方雜光，確保每個房間的明暗對比乾淨俐落。
2. **`RoomLightingController`（掛載於 `Room` 上）**：
   - 持有 `RoomLightingState`，隨 `RoomPlatform` 移動旋轉。
   - 每個房間配置 1 盞主要照明燈（斜角懸吊防爆燈 `SpotLight` 或主 `PointLight`）+ 1 盞微弱應急紅 LED（斷電時保底輪廓）。
   - 提供 `SampleLightAt(Vector3 worldPos)` 給 `OniController.EvaluateSight` 呼叫。
3. **`ShadowLightPool`（全域單例管理，預算控管）**：
   - 每 `0.25s`（或玩家換房／房間重組完成時）重新挑選距離玩家最近的最多 `MaxShadowLights = 2` 盞房間主燈／門廊斜照燈開啟 `LightShadows.Soft`，其餘全部設為 `LightShadows.None`。
4. **`OniController.EvaluateSight` 接入**：
   - 計算 `targetLight = targetRoom.Lighting.CurrentLightLevel(Time.time)` 與兩點間的環境霧氣 `hazeDepth`，呼叫 `LightVisibilityRules.EffectiveVisionRange(...)` 取代原本寫死的 `Tuning.VisionRange`。
   - `OniVisionFan` 同步讀取該鬼在當前照明下的有效視距，讓玩家能從地面視線扇形的縮短**直覺驗證暗房真的有藏身效果**！
5. **`WallBreakerSwitch`（掛載於門旁牆面）**：
   - 實作現有互動介面，玩家按 `E` 觸發 `RoomLightingState.TryToggleBreaker`，同步播放拉閘音效、送出 `NoiseLog` 事件、切換燈光與指示燈色（綠＝通電、紅＝斷電）。

---

## 6. 驗收標準與測試規劃

### 6.1 EditMode 單元測試（`HideNSeek.Core.Tests`）
1. **`LightVisibilityRulesTests`**：
   - 驗證 `Normal`（`0.85`）下三種鬼維持 `100%` 視距；`Blackout`（`0.05`）下 Standard 縮至 `~7m`、Breaker `~5.6m`、Stalker `~11.9m`。
   - 驗證目標開啟手電筒時，暗房隱蔽加成失效（等效照度拉高至 `≥ 0.75`）。
   - 驗證 `SteamHaze` 霧氣深度隨距離平滑截斷有效視距，且永不低於 `CloseSenseRange`。
2. **`RoomLightingStateTests`**：
   - 驗證 `Flicker` 波形確定性（同種子同時間回傳一致照度，且同時覆蓋亮段與暗段）。
   - 驗證 `TryToggleBreaker` 在 `4.0s` 冷卻內拒絕重複觸發，冷卻後可正常切換並回傳 `0.45f` 噪音值。

### 6.2 PlayMode 整合測試（Unity 場景）
1. **暗房藏身 vs. 開燈暴露測試**：玩家關手電待在 `Blackout` 房距 Standard Oni `10m` 處 → `EvaluateSight` 為 `false`；玩家開啟手電筒後 → `EvaluateSight` 或 `FlashlightRules` 立即觸發偵測。
2. **配電開關即時切換測試**：玩家拍擊 `WallBreakerSwitch` 後房間瞬間變暗、`NoiseLog` 記錄拉閘聲、`OniVisionFan` 縮短。
3. **投影燈預算與 B-029 重組測試**：在多房地圖中同時啟用陰影的 `Light` 數量恆 `≤ MaxShadowLights (2)`；房間經 `RoomPlatform` 移動旋轉後，燈具與配電開關位置零漂移，陰影池正確切換到新鄰房。

---

## 7. 分階段實作切分建議

- **Phase C1（Core 規則＋明暗視距接入）**：
  - `HideNSeek.Core`：`RoomLightMode`、`RoomLightingState`、`LightFlickerPattern`、`LightVisibilityRules` + EditMode 單測。
  - `Runtime`：調低全域底光、`RoomLightingController`、`OniController.EvaluateSight` 與 `OniVisionFan` 接入。
- **Phase C2（動態陰影池＋門縫長影子＋配電開關）**：
  - `ShadowLightPool`（2 盞 SpotLight 硬上限）、斜角防爆燈佈光（實現 B-022 長影子預警）、`WallBreakerSwitch` 單次互動。
- **Phase C3（蒸汽霧室＋與 Plan A/B 視覺協同）**：
  - `SteamHaze` 霧氣粒子與光束散射表現、確認光柱打在 B-1 積水與穿透 A-2 鐵絲網時的剪影效果。

---

## 8. 已確認決策紀錄

1. **暗房手電爆閃（Strobe）致盲 `+20%` 時長（已定案）**：在 `Blackout`（`LightLevel ≤ 0.15`）房中對鬼觸發爆閃，致盲時長乘以 `1.20x`（作為可調參數保留於 `LightVisibilityRules`，未來可依不同鬼種微調倍率）。
2. **鬼第一版不主動開配電開關（已定案＋保留未來可變性）**：第一版僅對拉閘噪音產生調查行為，不主動操作開關；`WallBreakerSwitch` 與 `RoomLightingState` 保留獨立可由外部觸發的「復電／跳電」介面，未來可擴充為高階鬼主動復電、特定樓層事件或重組跳電。
3. **動態投影燈預設上限為 `2` 盞 SpotLight（已定案＋保留畫質可變性）**：`ShadowLightPool.MaxShadowLights` 預設為 `2`（保底 Built-in RP 手機端效能），並設計為可由畫質設定／平台配置調整（例如低階機 `1` 盞、桌面高畫質 `3` 盞）。
