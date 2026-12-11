# Plan B 詳細設計：地面材質與聲學／機動帶（Floor Surfaces, Acoustics & Traction）

- **狀態**：已定案（可進入 Phase B1 實作）
- **對應總計畫**：`docs/design/2026-12-11-terrain-richness-plan.md`（§4 Plan B）
- **前置依賴**：與 Plan A 可平行開發；A-4 檢修平台表面直接套用 B-4 金屬格柵材質
- **日期**：2026-12-11
- **視覺定位**：1957 地下鑽探坑道（積水滲漏、碎石瓦礫、鑽機冷卻油漬）× 1965 冷戰地下觀測設施（花紋鋼板／金屬格柵走道）

---

## 1. 目標與四條硬護欄檢核

Plan A 建立了「房內空間骨架與視線遮蔽」，Plan B 則在**零額外按鍵負擔**的前提下，讓「走哪條線、快跑還是慢走、要不要滑鏟」本身成為每秒都在發生的高頻戰術決策。

| 硬護欄 | Plan B 的落地做法 |
|---|---|
| **1. 相容 20 秒地刺節奏** | 所有地面材質在踩踏瞬間即刻生效、離開即刻恢復，無需互動鍵或停頓；同時與 20 秒地刺形成張力——例如地刺倒數最後 3 秒，玩家要決定「冒險快跑踩碎石／積水引鬼」還是「走較遠的乾燥繞路」。 |
| **2. 三方互動原則** | 每種材質同時作用於 **倖存者（聲響／抓地／滑鏟加成）**、**道具（落地聲倍率／水面反光）** 與 **三種鬼（聽覺門檻／大體積打滑外甩／腳步聲暴露位置）**。 |
| **3. 相容移動房間重組（B-029）** | 地面材質帶（`FloorSurfaceZone`）以**房間局部座標（local space）**定義（圓形／膠囊帶／多邊形 Patch），隨 `RoomPlatform` 平移與旋轉；查詢時將世界座標經 `RoomPlatform.ToLocal` 轉回房間局部座標即可零偏差命中。 |
| **4. Core / Runtime 分離** | 材質屬性表（`SurfaceKind`、`SurfaceProfile`）、局部座標查詢（`FloorSurfaceMap`）、聲響計算（`SurfaceAcousticRules`）與牽引力縮放（`BodyMotion.TractionLimit` / `SlideRules`）全數放在 `HideNSeek.Core`（純 C# 單元測試）；Unity Runtime 負責地貼／材質表現、腳步聲切換與水花／油痕粒子。 |

---

## 2. 與現有系統的數值對齊

Plan B 直接銜接 `HideNSeek.Core` 既有的**三段噪音階梯**與**鞋底牽引力物理**，不另造平行的假數值系統：

### 2.1 現有聲學階梯（取自 `PlayerController.cs`、`OniTypes.cs`、`OniBrain.cs`）

| 噪音檔位 | `NoiseLevel` 區間 | 既有觸發動作（乾燥混凝土） | Standard 聽距 | Breaker 聽距 | Stalker 聽距 |
|---|---|---|---:|---:|---:|
| **Quiet（靜音）** | `≤ 0.20`（`NoiseThreshold`） | 靜止 (`0.05`)、蹲行 (`0.05`)、**慢走 (`0.10`)** | `5m`（同房） | `4m` | `7m` |
| **Noisy（有聲）** | `0.21 ~ 0.89` | 跑步 (`0.35`)、高處下落中 (`0.65`) | `16m`（鄰房） | `14m` | `20m` |
| **Loud（巨響）** | `≥ 0.90` | 衝刺 (`1.0`)、滑鏟 (`1.0`)、落地撞擊 (`1.0`)、掙扎 (`1.0`) | `26m`（跨兩房） | `24m` | `32m` |

> **設計關鍵**：玩家在乾燥混凝土上「慢走 = `0.10`（Quiet）」、「跑步 = `0.35`（Noisy）」、「衝刺 = `1.0`（Loud）」。Plan B 透過不同材質**精準推動步態跨越 `0.20` 或 `0.90` 門檻**，讓玩家憑直覺就能掌握每種地面的安全步態。

### 2.2 現有鞋底牽引力物理（取自 `BodyMotion.cs`、`StrengthSpec.cs`、`SlideRules.cs`）

- `BodyMotion.TractionLimit(body) = body.Strength.SoleFriction * body.Mass * Gravity`（目前 `SoleFriction = 0.8f`）。
- `BodyMotion.LegForce` 已自動將推力與煞車力夾在 `TractionLimit` 內；因此只要加入地面摩擦係數 `surfaceFriction`（預設 `1.0f`），**所有角色（含三種鬼）的加速、煞車、急轉都會以真實物理自動打滑**，完全不需要 hack 速度上限。
- `SlideRules.Step` 目前以 `SlideTuning.Friction = 4.0f m/s²` 減速；乘上 `surfaceSlideFriction` 後，低摩擦地面自然形成高速長滑鏟。

---

## 3. 四種地面材質規格（B-1 至 B-4）

基準地面為 **Concrete（乾燥混凝土，預設值）**：噪音倍率 `1.0x`、抓地係數 `1.00`、滑鏟摩擦 `1.00`、移速上限 `1.00`。

### B-1 積水滲漏區（Standing Water / Puddle）

**美術意象**：鑽探坑道滲水或冷卻管滴漏形成的淺積水區（深 `2–4 cm`），表面有明確高光反光與微弱水波紋，邊緣帶深色潮濕混凝土暈染。

- **聲學規則（跨門檻變化）**：
  - 蹲行：`0.05 → 0.12`（**維持 Quiet**，唯一能安靜涉水的步態）
  - 慢走：`0.10 → 0.30`（**跨越 `0.20` 進入 Noisy**，水花聲會傳到鄰房！）
  - 跑步：`0.35 → 0.65`（Noisy 上段，清晰踏水聲）
  - 衝刺／滑鏟／跳落：`1.0`（Loud，伴隨大範圍水花音效與視覺噴濺）
- **機動與物理**：
  - `TractionFactor = 0.88`（輕微濕滑，不致於失控）、`SpeedCapFactor = 0.94`（輕微涉水阻力，不影響 20 秒逃離）。
- **三方互動**：
  - **倖存者**：想靜音過積水必須蹲行（慢），或直接繞過積水邊緣；逃命時衝過去沒問題但必暴露方位。
  - **鬼（雙向情報！）**：Standard / Breaker 踩進積水時發出低沉厚重的踏水音效（玩家可在鄰房靠聽覺判斷大鬼位置）；Stalker 聽距高達 `20m`（Noisy），在積水房附近走路極易引來 Stalker。
  - **道具與光影（接 Plan C）**：高光澤水面反射防爆燈、手電筒與鬼經過時的黑影倒影；投擲誘餌落入水中發出清脆落水聲（噪音半徑 `+20%`）。
  - **視覺回饋**：角色離開積水區後，在乾燥地板留下持續 `4 秒` 的淡濕腳印（純視覺／未來可作追蹤提示）。

---

### B-2 碎石／瓦礫帶（Gravel & Drilling Rubble）

**美術意象**：1957 地下鑽探坑道崩落的粗碎石、混凝土碎塊與鑽渣，色澤偏灰黃粗糙、邊緣有散落小石粒，與平滑混凝土形成一眼可辨的顆粒對比。

- **聲學規則（高速重懲罰）**：
  - 蹲行：`0.05 → 0.10`（Quiet）
  - 慢走：`0.10 → 0.18`（**剛好壓在 `0.20` 以下，仍屬 Quiet**——允許玩家站立慢走安全通過！）
  - 跑步：`0.35 → 0.95`（**直接跳進 Loud 檔 `24–32m`**！碎石急踩聲極響）
  - 衝刺／滑鏟／跳落：`1.0`（Loud）
- **機動與物理**：
  - `TractionFactor = 0.92`、`SlideFrictionFactor = 1.35`（在碎石上滑鏟摩擦力大、距離明顯縮短，不適合滑鏟逃生）。
- **三方互動**：
  - **倖存者**：與積水形成鮮明對比——積水懲罰「走路」、碎石允許「慢走」但重懲「跑步」。在 20 秒地刺逼近時，玩家必須在「慢走省聲」與「硬跑搶門」間做即時權衡。
  - **鬼**：重裝鬼（Standard / Breaker）踩過碎石有明顯碾壓嘎吱聲，暴露巡邏路徑。
  - **道具**：投擲誘餌／硬物落地在碎石帶時噪音放大至 Loud（`≥ 0.95`），成為把遠處鬼拉離門口的絕佳落點。

---

### B-3 油漬／冷卻液滑帶（Oil / Coolant Slick）

**美術意象**：冷卻塔、氣瓶或鑽機底座滲出的深黑／暗綠虹彩油膜，強鏡面高光且邊緣油亮黏稠，一眼能看出「踩上去會滑」。

- **物理牽引力與機動（核心賣點）**：
  - `TractionFactor = 0.30`（接入 `BodyMotion.TractionLimit`）：
    - **Player (`70kg`)**：牽引加速度由 `7.8 m/s²` 降至 `2.35 m/s²`，急轉彎與急煞車會自然漂移約 `1.2m ~ 1.8m`。
    - **Standard (`150kg`) / Breaker (`220kg`)**：原本慣性就大（`BrakeAccel` 較低），進入油漬後高速轉向會明顯**外甩滑過彎口**，玩家可刻意引重裝鬼進油漬再急轉脫身！
    - **Stalker (`65kg`)**：同樣受 `0.30` 牽引力限制，但因質量輕、速度快，高速撲擊進油漬時也會滑過頭，給玩家喘息空檔。
  - **滑鏟加成（`SlideFrictionFactor = 0.35`）**：
    - `SlideTuning.Friction` 由 `4.0 m/s²` 降至 `1.4 m/s²`，搭配 `MaxSeconds` 上限（油漬滑行可延長至 `1.6s`），讓倖存者可以**衝刺切入油漬直接發動超長滑鏟**，高速穿過整條走廊或一口氣滑穿 Plan A 的 **A-5a 半開卷閘**！
- **聲學規則**：
  - 黏滑路面略微吸音：`NoiseMultiplier = 0.85`（慢走 Quiet、跑步仍 Noisy），但急轉打滑超過牽引極限時播放短促鞋底摩擦音。
- **三方互動**：
  - **倖存者**：高風險高回報——走錯線會急煞不及撞牆，但會用滑鏟的玩家能把它變成逃生加速道。
  - **道具**：可推物件（如小箱子、氣瓶）在油漬上滑動阻力降低（`PropBox.Friction × 0.35`），更容易被推開或滑行更遠。

---

### B-4 金屬格柵／花紋鋼板（Metal Grating / Decking）

**美術意象**：1965 冷戰觀測室的檢修地溝蓋板與 **A-4 檢修平台** 頂面，工業菱形花紋鋼板或鏤空鐵格柵。

- **聲學規則（清脆金屬回響）**：
  - 蹲行：`0.05 → 0.12`（Quiet）
  - 慢走：`0.10 → 0.25`（**進入 Noisy**，金屬步履聲清脆）
  - 跑步：`0.35 → 0.70`（Noisy 高段）
  - 衝刺／跳落：`1.0`（Loud，強烈金屬撞擊迴響）
- **機動與物理**：
  - `TractionFactor = 1.05`（防滑花紋抓地極佳）、`SlideFrictionFactor = 1.15`。
- **三方互動**：
  - **鬼的聽覺雷達**：Standard 與 Breaker 踩上金屬格柵時發出全場最具辨識度的沉重金屬轟鳴（玩家即使不看畫面也能瞬間分辨「大鬼在檢修台／格柵房上」）。
  - **與 Plan A 整合**：A-4 檢修平台頂面與坡道預設掛載 `SurfaceKind.MetalGrating`，讓「上平台換視野 vs. 暴露金屬腳步聲」形成自然代價。

---

## 4. 材質數值總表

| 材質 (`SurfaceKind`) | 蹲行噪音 | 慢走噪音 | 跑步噪音 | 衝刺／落地 | 抓地係數 `Traction` | 滑鏟摩擦 `SlideFriction` | 移速係數 `SpeedCap` | 誘餌落地噪音倍率 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| **Concrete（基準）** | `0.05` (Q) | `0.10` (Q) | `0.35` (N) | `1.00` (L) | `1.00` | `1.00` | `1.00` | `1.0x` |
| **B-1 Water（積水）** | `0.12` (Q) | **`0.30` (N)** | `0.65` (N) | `1.00` (L) | `0.88` | `0.80` | `0.94` | `1.2x` |
| **B-2 Gravel（碎石）** | `0.10` (Q) | `0.18` (Q) | **`0.95` (L)** | `1.00` (L) | `0.92` | `1.35` | `0.96` | `1.4x` |
| **B-3 OilSlick（油漬）** | `0.05` (Q) | `0.09` (Q) | `0.30` (N) | `1.00` (L) | **`0.30`** | **`0.35`** | `1.00` | `0.8x` |
| **B-4 MetalGrating（金屬）** | `0.12` (Q) | **`0.25` (N)** | `0.70` (N) | `1.00` (L) | `1.05` | `1.15` | `1.00` | `1.3x` |

*(註：Q = Quiet `≤0.20`；N = Noisy `0.21–0.89`；L = Loud `≥0.90`)*

---

## 5. Core / Runtime 架構設計

### 5.1 `HideNSeek.Core` 新增與修改（`Assets/Scripts/Core/Map/` & `Character/`）

1. **`SurfaceKind`（enum）與 `SurfaceProfile`（readonly struct）**：
   - 存放 §4 數值表（`SurfaceCatalog.For(SurfaceKind)`），包含 `NoiseFor(Gait, bool isMoving, bool isLoudAction)` 純函式、`TractionFactor`、`SlideFrictionFactor`、`SpeedCapFactor`、`PropImpactNoiseFactor`。
2. **`FloorSurfaceZone`（struct，房間局部座標）**：
   - 支援兩種輕量幾何形狀（皆可 O(1) 判定點是否在區內，無需 Unity Physics）：
     - `Circle`（`LocalX, LocalZ, Radius`）：適合積水窪、油漬攤。
     - `OrientedBox`（`LocalX, LocalZ, YawDegrees, HalfLength, HalfWidth`）：適合碎石帶、金屬格柵走道、A-4 檢修平台頂面。
   - 附帶 `Priority`（整數，預設 `MetalGrating > OilSlick > Water > Gravel > Concrete`）與 `MinHeight / MaxHeight`（讓高 `0.75m` 的 A-4 平台頂面可以精準覆寫為 `MetalGrating`，而平台底層地面維持原本材質）。
3. **`FloorSurfaceMap`（純 C# 查詢器）**：
   - `SurfaceKind Sample(float localX, float localZ, float localY)`：掃描該房間的 `FloorSurfaceZone` 列表，回傳命中的最高優先度材質，未命中則回傳 `Concrete`。
   - 因為輸入是房間局部座標，**B-029 房間無論怎麼平移或旋轉 `60° × k`，都不必重建材質資料**！
4. **物理函式小幅擴充（向後相容預設值 `1f`）**：
   - `BodyMotion.TractionLimit(BodySpec body, float surfaceTraction = 1f)`
   - `BodyMotion.LegForce(Planar current, Planar wanted, BodySpec body, float effort, float dt, float surfaceTraction = 1f)`
   - `BodyMotion.BrakeAccel(BodySpec body, float surfaceTraction = 1f)`（讓 Oni 轉角減速規劃 `ApproachSpeed` 視需求可選用真實抓地力或保留原本預估——**刻意保留 Oni 依乾燥地面預估轉角速度**，才能讓大鬼真的在油漬上煞車不及外甩，製造有趣且可利用的破綻！）
   - `SlideRules.Step(Planar velocity, float deltaTime, SlideTuning tuning, float surfaceSlideFriction = 1f)`

### 5.2 Unity Runtime 實作要點（`Assets/Scripts/Runtime/`）

1. **`RoomSurfaceLayer` 元件（掛載於 `Room` 上）**：
   - 持有該房的 `FloorSurfaceMap`，提供 `SampleWorld(Vector3 worldPos)`（透過 `RoomPlatform.ToLocal` 轉換後查詢）。
   - 生成對應的地面視覺貼片（略高於地板 `y = 0.008m ~ 0.015m` 的 Mesh Decal／薄片，無 Collider 避免干擾 `MaxStep` 步伐判定；掛為 `Room` 子物件隨 `RoomPlatform` 移動）。
   - 同步在 `MapWall` / 地圖預覽層繪製低飽和色塊（藍灰＝積水、土黃＝碎石、暗紫黑＝油漬、淺灰網格＝金屬格柵），讓開局地圖也能讀出高風險地面。
2. **`PlayerController` 接入**：
   - 每個 `FixedUpdate` 查詢腳下 `SurfaceProfile`：
     - `MovementNoiseLevel` 改交由 `SurfaceProfile.NoiseFor(...)` 計算（保留 `IsStruggleNoisy / IsLandingNoisy / IsSlideNoisy → 1f` 覆寫）。
     - `BodyMotion.LegForce` 傳入 `surface.TractionFactor`；`SlideRules.Step` 傳入 `surface.SlideFrictionFactor`；移動速度上限乘上 `surface.SpeedCapFactor`。
   - 腳步聲 `PlayFootstep` 依 `SurfaceKind` 切換對應音效組（水聲／碎石聲／油滑聲／金屬聲）。
3. **`OniController` 接入**：
   - `FixedUpdate` 查詢腳下 `SurfaceProfile`，將 `surface.TractionFactor` 傳入 `BodyMotion.LegForce`（使鬼在油漬上真實打滑外甩）。
   - 鬼的腳步音效系統同步依 `SurfaceKind` 切換（特別強化 HeavyOni 在積水、碎石、金屬格柵上的低頻踏步聲，讓玩家能用耳朵定位鬼）。
4. **佈局覆蓋率上限（防過載）**：
   - 單一房間的特殊材質覆蓋面積建議控制在 **20%～45%**（除 Plan D 特定原型如「積水泵房」可達 60%），並且**至少保留一條可繞行或可慢走通過的乾燥／低風險替代線**，避免玩家毫無選擇只能硬踩。

---

## 6. 驗收標準與測試規劃

### 6.1 EditMode 單元測試（`HideNSeek.Core.Tests`）
1. **`SurfaceAcousticRulesTests`**：
   - 驗證四種材質在各步態下是否精準落在預期的 Quiet / Noisy / Loud 檔位（特別驗證：積水慢走 `> 0.20`、碎石慢走 `≤ 0.20` 且跑步 `≥ 0.90`、金屬慢走 `> 0.20`）。
2. **`BodyMotionTractionTests`**：
   - 驗證 `surfaceTraction = 0.30f` 時，Player 與 HeavyOni 的 `LegForce` 被正確夾限，煞車距離明顯拉長；`SlideRules.Step` 在 `surfaceSlideFriction = 0.35f` 時滑行距離顯著增加。
3. **`FloorSurfaceMapTests`**：
   - 驗證局部座標查詢、圓形／旋轉矩形命中、重疊優先度（`MetalGrating > OilSlick > Water > Gravel`）與 `MinHeight / MaxHeight` 高度分層（A-4 平台頂面與底面互不干擾）。

### 6.2 PlayMode 整合測試（Unity 場景）
1. **聲學引鬼測試**：玩家在積水房慢走觸發鄰房 Oni 進入 Investigate；在碎石房慢走不觸發、改為跑步立即觸發遠距 Oni 調查。
2. **油漬打滑與滑鏟測試**：玩家與 Breaker 在油漬上急轉產生預期漂移；玩家在油漬上衝刺滑鏟的滑行距離明顯大於乾燥混凝土。
3. **B-029 移動房間重組測試**：包含地面材質帶的房間經 `RoomPlatform` 平移並旋轉 `120°` 後，`RoomSurfaceLayer.SampleWorld` 仍精準對應旋轉後的視覺貼片位置，無座標偏移。

---

## 7. 分階段實作切分建議

- **Phase B1（Core 規則＋物理／聲學接入）**：
  - `HideNSeek.Core`：`SurfaceKind`、`SurfaceProfile`、`FloorSurfaceZone`、`FloorSurfaceMap`、`BodyMotion` / `SlideRules` 係數參數 + EditMode 單測。
  - `Runtime`：`RoomSurfaceLayer`、`PlayerController` 與 `OniController` 接入（含油漬物理與聲學判定）。
- **Phase B2（視覺表現＋音效分流＋A-4 聯動）**：
  - 四種地面材質的灰盒／PBR 地貼材質（高光水面、粗糙碎石、虹彩油漬、花紋金屬板）、腳步聲分流、踩水濕腳印與水花粒子、A-4 檢修平台自動綁定 `MetalGrating`。

---

## 8. 已確認決策紀錄

1. **油漬開放「超長滑鏟加速」（已定案）**：油漬將 `SlideTuning.Friction` 降至 `0.35x`，讓玩家可將危險油漬反向利用為高速滑鏟通道（同時急轉煞車仍受 `Traction = 0.30` 打滑制約）。
2. **Oni 在油漬上的「煞車不及外甩」（已定案）**：刻意讓 Oni 的轉角預估維持乾燥參數（不提前減速），引重裝鬼進油漬時能真實滑過彎口，強化三方互動破綻。
3. **積水「離開後 4 秒濕腳印」（已定案＋保留未來可變性）**：第一版實作為純視覺回饋（不影響鬼 AI 追蹤）；資料結構預留可設定開關／時間戳（例如 `WetFootprintTrail` 座標與殘留秒數），保留未來擴充為「Stalker 可追蹤濕腳印線索」或「隨樓層／難度動態開啟」的可變性。
