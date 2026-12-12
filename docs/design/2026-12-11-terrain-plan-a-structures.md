# Plan A 詳細設計：房內空間隔斷與透視結構（Interior Structures & Sightline Partitioning）

- **狀態**：已定案（可進入 Phase A1 實作）
- **對應總計畫**：`docs/design/2026-12-11-terrain-richness-plan.md`（§3 Plan A）
- **日期**：2026-12-11
- **視覺定位**：1957 地下鑽探坑道 × 1965 冷戰地下觀測／地震儀設施（粗鋼筋混凝土、角鋼框架、工業鐵絲網、鑄鐵管線簇、花紋鋼板檢修台）

---

## 1. 目標與四條硬護欄檢核

目前六角房間（`HexRadius = 7.5m`、對邊內徑約 `12.99m`、層高 `4.0m`）內只有貼近六個角落的孤立道具（`PropPlanner` 擺在 `SpotRadius = 4.2m`），房間中央幾乎完全開闊，導致「進門一眼看穿整房、房內沒有微路線與視線遮蔽層次」。

Plan A 要在不破壞核心節奏的前提下，把每個房間升級為**有視線分區、有繞行微迴路、有高低與穿越不對稱性**的立體空間。所有設計嚴格遵守總計畫四條護欄：

| 硬護欄 | Plan A 的落地做法 |
|---|---|
| **1. 相容 20 秒地刺節奏** | 所有結構都是「行進中 0–1.2 秒即時讀懂與穿越」：無需開關或長按讀條；檢修平台跳下為即時動作（`0s`），攀爬複用 `ClimbRules.ClipSeconds ≈ 1.13s`；隔斷牆與圓柱讓玩家在跑動中就能切斷視線與繞柱。 |
| **2. 三方互動原則** | 每種結構都明確區分對 **倖存者**、**道具（投擲／手電／誘餌／煙霧）**、**三種鬼（Standard / Breaker / Stalker）** 的不同影響（詳見 §5 總表），絕非純視覺裝飾。 |
| **3. 相容移動房間重組（B-029）** | 所有房內結構以 `Room` 局部座標（local space）掛載為 `Room` 子物件，隨 `RoomPlatform` 平移與旋轉；生成階段以 `everyEdge = true` 驗證**六條邊全部可能成為門道**時的 `DoorwayClearance` 與 `RoomNavGrid` 連通性。 |
| **4. Core / Runtime 分離** | 結構幾何描述（位置、朝向、高度區間、透視屬性、可攀爬性）、擺放合法性檢查與導航阻擋轉換全部放在 `HideNSeek.Core`（純 C#、EditMode 單測）；Unity Runtime 只負責生成灰盒／美術網格、Collider Layer、視線 Raycast 遮罩與 `RoomPlatform` 掛載。 |

---

## 2. 空間幾何基準與角色體型約束

所有尺寸直接對齊現有程式碼數值，確保物理、導航與視線判定零落差：

### 2.1 六角房間空間分區（Room Local Space）

- **房間尺寸**：`HexGeometry` 外接半徑 `R = 7.5m`，對邊距離（內徑）`2 × R × √3/2 ≈ 12.99m`，層高 `WallHeight = 4.0m`。
- **六條門道保護帶（Doorway Exclusion Lanes）**：
  - 每條邊中點距離房心 `6.495m`，向房內延伸 `approach + DoorwayClearance.FurtherBack`（其中 Breaker 最寬：`ArmourHalfWidth = 0.47m`, `ShoulderHalfWidth = 0.79m`, `LegHalfWidth = 0.68m`；門道半寬 `0.9m` 或展開門扇 `LeafLength`）。
  - 依 `NavBlocks.DoorLanes(..., everyEdge: true)`，凡是可能參與 B-029 重組的房間，**六條邊中點向內至少 `2.6m`、半寬 `≥ 0.95m`（含 `TowerMargin = 0.1m`）的走廊帶禁止放置永久固定結構**。
- **三個可用佈局環帶**：
  1. **核心環（Core Ring, `r = 0.0m ~ 2.4m`）**：房間中央。適合放中島型結構（A-1 短隔斷、A-2 鐵絲網屏風、A-3 單柱／雙柱、A-4 中央檢修台），四周保留 `≥ 1.8m` 環形主通道（足以讓 Breaker `2 × 0.79m = 1.58m` 順暢通過）。
  2. **次內環（Mid Ring, `r = 2.0m ~ 3.8m`，偏離門軸線 `±30°` 對準六角頂點方向）**：適合放 L 型隔斷、對稱雙柱、半開卷閘隔牆、靠角檢修平台，與外牆之間留出繞行側道（`≥ 1.65m`）或僅限倖存者／Stalker 的窄縫（`0.95m ~ 1.15m`）。
  3. **外角區（Corner Ring, `r = 3.8m ~ 5.2m`）**：維持現有 `PropPlanner`（`SpotRadius = 4.2m`）與冷卻塔使用；當某角落已放置 Plan A 靠角結構時，將該角落加入 `takenCorners` 避免與既有道具重疊。

### 2.2 角色體型與判定高度矩陣（取自 `BodySpec.cs` / `ClimbRules.cs` / `RigidCharacter.cs`）

| 參數 | 倖存者 (Player) | Standard Oni | Breaker Oni | Stalker Oni | Plan A 設計運用 |
|---|---:|---:|---:|---:|---|
| 站立高度 `Height` | `1.80m` | `2.20m` | `2.30m` | `1.75m` | 房高 `4.0m`；平台 `0.75m` 上方仍有 `3.25m`，所有角色皆可站上不頂頭 |
| 蹲伏高度 `CrouchHeight` | `1.10m` | `1.10m` | `1.60m` | `0.85m` | `1.20m` 下緣卷閘：Player/Stalker/Standard 可過，**Breaker 無法過** |
| 滑鏟高度 `SlideHeight` | `0.60m` | `1.10m` | `1.60m` | `0.85m` | 滑鏟可快速穿過 `1.20m` 卷閘或躲入 `1.15m` 矮牆後 |
| 眼睛高度 `EyeHeight` | `1.65m` | 離地約 `1.70m` | 離地約 `1.80m` | 離地約 `1.50m` | 實測鬼的視線起點從膠囊中心往上算（Breaker 約 `1.80m`）；`1.10m` 矮牆可於中遠距離（`≥5m`）或貼牆蹲伏時遮蔽，近距離（`≤2m`）大鬼可居高臨下俯視看破 |
| 被視目標點 `SightTargetHeight` | `1.50m`（蹲 `~0.92m`） | — | — | — | 站立時頭肩露出 `1.10m` 矮牆（會被看見），蹲下後約 `0.92m`（中遠距離貼牆可隱蔽） |
| 最寬半寬 `ClearanceRadius` | `0.25m` | `0.67m`（肩） | `0.79m`（肩） | `0.32m` | 窄縫寬 `1.05m`：Player (`0.50m`) 與 Stalker (`0.64m`) 可過，HeavyOni (`1.34m+`) 必須繞路 |
| 自動跨階 `MaxStep` | `0.35m` | `0.35m` | `0.35m` | `0.35m` | 平台階梯每階 `≤ 0.25m` 可直接走上；平台總高 `0.75m` 不可直接跨上 |
| 攀爬上限 `ClimbRules.MaxLedge` | `1.25m` | 無攀爬 | 無攀爬 | 無攀爬 | `0.75m` 平台緣邊與 `0.95m` 檢修窗台皆在倖存者可攀爬範圍內，鬼無法翻越 |

---

## 3. 五種房內結構規格（A-1 至 A-5）

### A-1 工業隔斷牆（Industrial Partition Wall）

**美術意象**：1957–1965 地下設施的鋼筋混凝土矮牆／防爆鋼板隔板，附角鋼收邊與黃黑警戒條紋。

**兩種標準變體**：
1. **半高掩體隔斷（Half-Height Cover Partition）**
   - **尺寸**：寬 `2.2m ~ 3.2m`、厚 `0.50m`、高 `1.10m`（支援直段或 `2.2m × 1.8m` L 型轉角）。
   - **視線規則**：
     - 玩家**站立**（`SightPoint = 1.50m`）時，視線越過 `1.10m` 矮牆上緣 → **會被發現**；同時玩家站立可從 `1.65m` 眼高觀察矮牆另一側。
     - 玩家**蹲伏**（`SightPoint ≈ 0.92m`）或**滑鏟**（`0.50m`）時，**中遠距離（如 `≥ 5m`）或貼牆蹲伏可完全隱蔽**；但因實測高個子鬼眼高離地 `1.50m ~ 1.80m`，**近距離（如 `≤ 2m`）大鬼可從牆上方俯視看破**（此為正式玩法設計，迫使玩家拉開距離或搭配繞牆／翻越）。
   - **移動／攀爬**：高度 `1.10m ≤ ClimbRules.MaxLedge (1.25m)`、厚度 `0.50m`（儀器控制台矮台／厚混凝土矮牆），既能中遠距蹲伏遮蔽，又能讓玩家從任一側以既有 `PlayerClimb` 翻越甩開 HeavyOni。
2. **高隔斷牆（Tall Sightline Partition）**
   - **尺寸**：寬 `2.6m ~ 3.4m`、厚 `0.30m`、高 `2.60m`（頂部距離 `4.0m` 天花板留出 `1.40m` 開放空隙）。
   - **視線與物理**：完全切斷所有角色的站立視線與 `OniVisionFan`，迫使雙方都無法從門口一眼看穿房間對側。
   - **道具互動**：頂部 `1.40m` 空隙允許玩家**從牆後高拋誘餌、煙霧彈、閃光彈越過隔牆**（`ThrowAim` 拋物線自然越過 `2.6m`），在零暴露風險下聲東擊西。
   - **聲學／導航**：阻擋移動，註冊為 `WallBlock`；兩端必留至少 `1.8m` 通道（或一端 `1.8m` 主道 + 另一端 `1.05m` 窄道）。

---

### A-2 鐵絲網隔柵（See-Through Wire Mesh Barrier）

**美術意象**：冷戰地下庫房的鍍鋅菱形鋼絲網圍欄，配重型角鋼門框與底座擋板。

- **尺寸**：
  - 寬 `2.8m ~ 3.6m`、厚 `0.12m`。
  - 總高 `2.50m`：底部 `0.0m ~ 0.35m` 為實心踢腳鋼板（擋住貼地滑動物件與小箱子），`0.35m ~ 2.50m` 為透視鐵絲網；`2.50m ~ 4.0m` 頂部留空 `1.50m` 可高拋道具越過。
- **核心差異（視線穿透 × 物理阻擋）**：
  - **視線穿透**：鬼與玩家都可以隔著鐵絲網互相看見！`OniController.EvaluateSight` 與 `OniVisionFan` 的視線射線**穿過鐵絲網**，因此在網另一側看到紅／黃扇形視線掃過會產生極強的壓迫感。
  - **抓捕與移動阻擋**：`IsWalledOff`（抓捕與近距離感應檢查）與剛體碰撞**仍然被鐵絲網阻擋**，鬼無法隔網抓到玩家，也無法穿網直線追擊，必須繞到鐵絲網兩端缺口。
  - **手電強光穿透**：手電筒高光束／爆閃（Flashlight Stun）使用與視線相同的遮罩（`SightQueries`），因此玩家可以在隔網安全距離**隔網照射致盲追來的鬼**，爭取繞路或逃離時間。
  - **煙霧覆蓋**：在鐵絲網前丟煙霧彈，可暫時把「透視網」變成「實心視線屏障」（既有 `SmokeAir.Obscured` 已在 `EvaluateSight` 最前面生效，無需額外邏輯）。
  - **導航**：對 `RoomNavGrid` 而言是實心 `WallBlock`（鬼會自動規劃繞過網端的路徑）。

---

### A-3 承重圓柱／管線簇（Pillar & Pipe Cluster）

**美術意象**：直通地層的混凝土承重柱或捆綁多根工業冷卻管的管線井，局部外掛壓力錶與防撞黃黑護欄。

- **尺寸**：
  - 等效八角柱或圓柱碰撞體，直徑 `1.30m ~ 1.50m`（半徑 `0.65m ~ 0.75m`），高 `4.0m`（頂天立地）。
  - 在 `RoomNavGrid` 中以正交包圍盒或雙交叉 `WallBlock` 表達（`KeptInLanes = true`，比照現有 `Prop_CoolingTower` 規則）。
- **擺放模式**：
  - **單柱偏心**：位於半徑 `1.4m ~ 2.0m` 處（避開房心正中與所有門軸）。
  - **雙柱對稱**：兩柱相距 `3.4m ~ 4.2m`，夾在房間中軸兩側，形成「8 字形」繞柱迴路（looping）。
- **三方互動**：
  - **倖存者**：半徑小（`0.25m`）、加減速快（`DriveForce = 420N / 70kg = 6 m/s²`, `BrakeForce = 9 m/s²`），可貼柱急轉切斷鬼的視線並反向騙位。
  - **HeavyOni（Standard / Breaker）**：體寬大（`0.67m ~ 0.79m`）、轉向慣性重（`3.0 ~ 3.5 m/s²`），繞柱時外甩幅度大，速度自然受損；且玩家可利用柱子遮蔽手電光或躲避 Breaker 直線衝刺。
  - **Stalker**：體型靈活（`Radius = 0.32m`, `DriveForce/Mass = 7 m/s²`），繞柱速度接近玩家，迫使玩家不能單靠一根柱子無限溜 Stalker，必須搭配門、矮牆或道具。

---

### A-4 半層檢修平台與階梯／斜坡（Raised Inspection Platform）

**美術意象**：架高於地面之上的冷戰地震儀花紋鋼板檢修台，底座為工字鋼支架，單側附短斜坡／鋼梯，邊緣設有局部低矮防滑踢腳緣（無封閉高欄杆，保留可翻爬／跳下空間）。

- **尺寸與高度（關鍵數值）**：
  - **平台高度**：`0.75m`（嚴格介於 `RigidCharacter.MaxStep = 0.35m` 與 `ClimbRules.MaxLedge = 1.25m` 之間）。
  - **平台面積**：矩形 `3.0m × 2.2m` 或切角六邊形，提供足夠站位與轉身空間（上方淨空 `4.0m - 0.75m = 3.25m`，所有角色皆可站立不頂頭）。
  - **上下通道（單側坡道）**：一側接一條寬 `1.70m`、長 `2.40m` 的斜坡（坡度約 `17.3°`，或三級每階 `0.25m` 的寬台階），確保 Breaker（最寬 `1.58m`）也能沿坡道順暢上下，不卡導航。
  - **其餘三側緣邊**：垂直落差 `0.75m`，無欄杆封死。
- **三方互動（高低差的不對稱性）**：
  - **倖存者上平台**：可走坡道（無聲／正常步速），也可從任一垂直側**直接起跳站上**（因 `PlayerController.JumpHeight = 0.90m > 0.75m`，無需 1.13s 攀爬硬直，極度貼合 20 秒節奏）。
  - **倖存者下平台**：從任一垂直側**直接跳下**（`0s` 瞬發逃脫），但因為 `0.75m > RigidCharacter.MaxStep (0.35m)`，**會觸發 `PlayerController` 既有落地巨響**，立即吸引附近鬼隻調查（與 Plan B 聲學系統天然串聯；若想無聲離開就必須走坡道）。
  - **鬼的制約**：所有鬼都沒有攀爬能力，只能走單側坡道上下。玩家在平台上被追時，可等鬼走上坡道後直接從對側跳下，瞬間拉開一個坡道繞行的距離差！
  - **地刺互動（20 秒節奏加分）**：平台本體高於地面 `0.75m`，若地板地刺從 `y = 0` 升起（高度 `< 0.75m`），平台是否免疫地刺需要明確規則：
    - **硬護欄防龜縮**：為防止玩家站在平台上永久躲避 20 秒地刺，**平台表面同步配置聯動地刺孔（或受同房間地刺計時器覆蓋）**，保持「必須不斷移動換房」的核心張力，不把平台變成安全屋。
  - **視覺／道具優勢**：站上平台後玩家視角抬升至 `2.40m`，可越過房內 `1.15m` 矮牆甚至窺視鄰房門縫，也能獲得更好的拋物線投擲角度。

---

### A-5 半開卷閘隔牆與檢修窗（Half-Open Shutter & Pass-Through Window）

將現有「孤立在角落的 `LowPassage` 箱子」升級並融入真正的隔斷結構中，提供兩種內嵌於隔斷牆上的穿越口：

#### A-5a 半開卷閘（Half-Open Shutter）
- **結構**：鑲嵌在一段寬 `3.20m`、高 `2.60m` 的實心隔牆中央，開出寬 `1.80m`、下緣淨高 `1.20m` 的半開金屬卷閘口（上方 `1.20m ~ 2.60m` 為放下卡死的波紋鋼閘板；寬度對齊 `0.25m` 導航網格讓 `Standard Oni` 肩半寬 `0.67m` 可穩定蹲過）。
- **三方互動**：
  - **倖存者**：蹲走（`1.10m`）或滑鏟（`0.60m`）快速穿過；滑鏟穿越只需不到 1 秒，適合 20 秒節奏下的極限甩追。
  - **Breaker**：`CrouchHeight = 1.60m > 1.20m`，**完全被阻擋**，必須繞道隔牆另一側。
  - **Standard Oni**：`CrouchHeight = 1.10m ≤ 1.20m`，但下蹲姿勢轉換慢（`PostureSeconds = 0.5s`）且 `RoomNavGrid` 給予 `CrouchCost = 2f` 懲罰，穿越節奏明顯落後玩家。
  - **Stalker**：`CrouchHeight = 0.85m`、`PostureSeconds = 0.2s`，幾乎無阻礙緊追不捨，成為專剋玩家的低矮通道獵手。
- **與現有 `LowPassage` 的關係**：本結構複用同一套 `RoomNavGrid` 淨高判定（`OverheadClearance = 1.20m`），但因為是「隔牆中的通道」而非「孤立空箱」，鑽過去真的能把牆擋在鬼與自己之間，解決手交文件指出的「孤立 `LowPassage` 沒事不會去鑽」痛點。

#### A-5b 檢修窗（Pass-Through Service Window）
- **結構**：鑲嵌在一段寬 `2.8m`、高 `2.8m` 的隔牆中央，開出寬 `1.20m`、窗台高 `0.95m`、窗頂高 `2.15m`（淨高 `1.20m`）的無玻璃鋼框觀察窗。
- **三方互動**：
  - **視線與光線**：雙方可透過窗洞互看（`0.95m ~ 2.15m`），手電強光與投擲道具皆可直接穿窗而過；玩家蹲在窗台（`0.95m`）下時，頭頂低於窗台（`SightPoint ≈ 0.92m`）可躲避視線。
  - **倖存者翻越**：窗台高 `0.95m ≤ ClimbRules.MaxLedge (1.25m)`，窗洞淨高 `1.20m ≥ CrouchHeight (1.10m)`，玩家可透過 `PlayerClimb` 爬上窗台並蹲伏穿過（或後續接專用快速翻窗動作）。
  - **所有鬼**：無攀爬能力，皆無法翻窗，必須繞行隔牆兩端（但鬼看得到窗後的玩家，會立即鎖定並繞道包抄）。

---

## 4. Core / Runtime 架構設計

遵守「Core 純邏輯可單測、Runtime 負責引擎表現」的既有邊界。

### 4.1 `HideNSeek.Core` 新增模組（`Assets/Scripts/Core/Map/`）

1. **`InteriorStructureKind`（enum）**：
   - `HalfPartition`（A-1 矮牆／控制台）
   - `TallPartition`（A-1 高隔斷）
   - `WireMesh`（A-2 鐵絲網隔柵）
   - `Pillar`（A-3 承重圓柱）
   - `InspectionPlatform`（A-4 檢修平台，含坡道定義）
   - `HalfShutterWall`（A-5a 半開卷閘隔牆）
   - `ServiceWindowWall`（A-5b 檢修窗隔牆）

2. **`InteriorBlockSpec`（struct / immutable record）**：
   - 將任何房內結構拆解為一組「房間局部座標系」下的基本幾何塊（`LocalX`, `LocalZ`, `YawDegrees`, `HalfLength`, `HalfWidth`, `Bottom`, `Top`），並附帶四個純布林旗標：
     - `BlocksMovement`（寫入 `RoomNavGrid` 的 `WallBlock`）
     - `BlocksSight`（是否阻擋視線與手電；`WireMesh` 網格部為 `false`，底部踢腳板為 `true`）
     - `BlocksGrab`（是否納入 `IsWalledOff`；`WireMesh` 為 `true`）
     - `ClimbableTop`（是否允許 `PlayerClimb` 攀爬站上；`InspectionPlatform` / `HalfPartition` 為 `true`）
     - `WalkableRamp`（是否為坡道區塊；坡道不計為阻擋牆，而是在 `RoomNavGrid` 中維持可通行）
   - 提供 `ToWorldWallBlock(roomCenterX, roomCenterZ, roomYawDegrees)` 純函式：當 B-029 房間移動或旋轉 `60° × k` 後，可直接把局部塊轉為世界座標 `WallBlock`，零偏差對齊 `RoomNavGrid`。

3. **`RoomStructurePreset`（靜態圖樣庫）**：
   - 定義 6–8 種經過幾何驗證的「單房結構組合模板」（例如：中央雙柱、斜向鐵絲網＋矮牆、偏心檢修台、L 型半開卷閘隔間、檢修窗隔斷），供 Plan D 房間原型打包呼叫。
   - 每個模板同時回報佔用的角落索引 `OccupiedCorners`（`0..5`），直接傳給 `PropPlanner.Plan(..., takenCorners)`，避免既有可推道具與固定結構重疊。

4. **`InteriorPlacementValidator`（純 C# 驗證器，對應 EditMode 單測）**：
   - 輸入：一個房間的 `InteriorBlockSpec[]` 列表 + 所有鬼種 `OniArchetypeCatalog.All`。
   - 驗證項目（在 `everyEdge = true` 條件下，代表房間旋轉任意 `60°` 倍數皆成立）：
     1. **六邊門道淨空**：每條邊使用 Breaker（最寬）做 `DoorwayClearance.FreeApproach` 與 `AxisGap >= BreakerWidth + TowerMargin`，保證任何邊開門都不卡死。
     2. **全門連通性**：在 `RoomNavGrid` 上，從任意一條邊的進門點出發，皆存在路徑通往其他五條邊的進門點（對 Breaker 允許不蹲伏即連通，避免半開卷閘把房間一刀切成兩半鎖死 Breaker）。
     3. **高度與碰撞合理性**：所有塊皆在 `HexRadius - WallMargin` 內、頂高 `≤ 4.0m`、不與同房其他塊非法重疊。

### 4.2 Unity Runtime 改動點（`Assets/Scripts/Runtime/`）

1. **新增視線專用 Layer 與 Mask（`GrayboxLayers.cs`）**：
   - 新增 `public const int SeeThroughBarrier = 25;`（供 A-2 鐵絲網網格 Collider 使用）。
   - 保留 `GrayboxLayers.Queries = ~(1 << OniFeet.Layer);`（包含 Layer 25 → 移動、剛體、投擲碰撞、`IsWalledOff` 抓捕檢查全都被鐵絲網擋住）。
   - 新增 `public const int SightQueries = Queries & ~(1 << SeeThroughBarrier);`（排除 Layer 25）。
   - `OniController.EvaluateSight`、`OniVisionFan`、手電筒致盲判定改用 `SightQueries`；`OniController.IsWalledOff` 繼續使用 `Queries`（確保鬼看得到人但隔網抓不到人）。
   - *備註*：為避免 `LinecastIgnoringSelf` 破壞既有呼叫點，可加一個選用參數 `int mask = GrayboxLayers.Queries`。

2. **`NavBlocks.WallsAround(Room room)` 擴充**：
   - 目前只掃描 `GrayboxLayers.TallWall` 上名為 `Wall` / `DoorPost` / `Prop_CoolingTower` / `BreachedCorner_*` 的 `BoxCollider`。
   - 擴充讀取掛載於房間子物件上的 `InteriorStructureBlock` 元件（同時涵蓋 `TallWall` 與 `SeeThroughBarrier` Layer），直接把其 `Bottom`、`Top` 轉成 `WallBlock` 寫入 `RoomNavGrid`。
   - 對於 `HalfShutterWall`（下緣 `1.20m` 的上懸牆塊），`WallBlock.Bottom = 1.20f, Top = 3.0f`：
     - `RoomNavGrid` 會自動計算 `overhead = 1.20f`，讓 `Player`（`1.1m`）、`Stalker`（`0.85m`）、`Standard`（`1.1m`）以 `CrouchCost = 2f` 通過，並自動將 `Breaker`（`CrouchHeight = 1.6m`）標記為不可通行！完全複用現有引擎能力。

3. **移動房間重組（`RoomPlatform`）與上帝視角地圖（`MapWall`）**：
   - 所有 Plan A 結構都由新建的 `GrayboxInteriorStructures.cs` 生成為 `room.transform` 的子物件（靜態 Collider，無獨立 Rigidbody，隨 `RoomPlatform` 的 Kinematic Rigidbody 整體平移與旋轉）。
   - 同步生成對應的 `MapWall`（Layer 11，高度 `0.4m`）低矮輪廓，讓開局地圖預覽能清楚辨識房內結構（鐵絲網可用半透明／虛線材質區分，檢修平台用淺色低台區分）。
   - 地刺聯動：A-4 檢修平台頂面掛載與房間地刺同步的次級地刺視覺／傷害判定（或在平台中央開格柵槽讓地刺貫穿），防止平台成為地刺安全屋。

---

## 5. 三方互動總表（地形 × 倖存者＋道具 × 鬼種）

| 結構 | 倖存者機動與隱蔽 | 道具價值放大 | Standard Oni | Breaker Oni | Stalker Oni |
|---|---|---|---|---|---|
| **A-1 矮牆／控制台（1.10m）** | 中遠距離蹲伏遮蔽視線（近距離會被大鬼俯視看破）；站立可窺視；可 `PlayerClimb` 翻越 | 牆後靜步／蹲伏裝填道具或觀察動向 | 無法翻越、需繞行；拉開距離蹲下可切斷其視線 | 無法翻越、體寬轉向慢、但近牆可俯視看破 | 無法翻越但繞行極快，不能久蹲 |
| **A-1 高隔斷（2.60m）** | 完全斷視線，製造進門盲區與繞背路線 | **頂部 1.4m 空隙可盲拋誘餌／煙霧／閃光越牆** | 視線完全被截斷，需走進確認 | 同左，寬體繞行耗時 | 易利用高隔斷進行伏擊（Ambush） |
| **A-2 鐵絲網隔柵（2.50m）** | **看得見卻碰不到**；無法穿越，但可提早預判鬼路線 | **隔網手電強光致盲**；**頂部可拋物**；**網前丟煙霧瞬間轉實牆** | 隔網看到玩家即觸發追擊，但必須繞網端且無法隔網抓人 | 同左，繞網時間最長 | 看到後能高速繞網包抄，威脅極高 |
| **A-3 承重圓柱（Ø1.4m）** | 貼柱急轉斷視線、8 字繞柱拖時間 | 柱後藏身準備手電反打或丟誘餌反向引開 | 轉彎慣性大，繞柱容易被拉開 | 體型最大，繞柱速度懲罰最明顯 | 機動接近玩家，難以單靠柱子無限溜 |
| **A-4 檢修平台（0.75m）** | 任一側直接起跳上台；任一側瞬發跳下逃脫（**觸發落地聲響**）；高處視野佳 | 高點視野＋更佳投擲拋物線；故意跳下製造聲響引鬼 | 無法跳躍／攀爬，只能走單側坡道上下 | 只能走坡道，上下繞行距離差最大 | 只能走坡道，但移動快，逼迫玩家果斷跳下 |
| **A-5a 半開卷閘（下緣 1.20m）** | 蹲走或滑鏟（<1s）快速穿牆，把牆隔在身後 | 穿閘後在另一側放陷阱／誘餌 | 可蹲過但 `PostureSeconds = 0.5s` 節奏吃虧 | **完全無法通過**，被迫繞遠路 | **無壓力高速鑽過**（`0.85m`），專剋低通道逃生 |
| **A-5b 檢修窗（0.95m–2.15m）** | 蹲窗台下隱蔽；可爬窗翻越（1.13s） | **直接穿窗投擲／穿窗手電照射** | 看得到但無法翻窗，被迫繞牆 | 看得到但無法翻窗，繞行代價最大 | 無法翻窗，但繞牆極快 |

---

## 6. 驗收標準與測試規劃

### 6.1 EditMode 單元測試（純 C#，`HideNSeek.Core.Tests`）
1. **`InteriorPlacementValidatorTests`**：
   - 驗證所有預設 `RoomStructurePreset` 在 `0° / 60° / 120° / 180° / 240° / 300°` 六種旋轉角度下，皆通過 `DoorwayClearance`（含 Breaker 最寬體型）與六門互相連通檢查。
   - 驗證非法擺放（例如把隔斷牆擋死門軸，或把半開卷閘橫切整房導致 Breaker 無法連通兩側門）必被驗證器拒絕。
2. **`InteriorNavGridTests`**：
   - 驗證 `HalfShutterWall`（`Bottom = 1.20m`）在 `RoomNavGrid` 中：Player、Standard、Stalker 可通行（標記為 crouch cell），Breaker 不可通行。
   - 驗證 `InspectionPlatform` 坡道區域可通行、垂直側牆對鬼不可跨越。

### 6.2 PlayMode 整合測試（Unity 場景）
1. **鐵絲網視線與抓捕分離測試**：玩家與 Oni 分立 `WireMesh` 兩側 → `EvaluateSight` 回傳 `true`（看得到）、`IsWalledOff` 回傳 `true`（抓不到）、手電強光可致盲、Oni 路徑會自動繞過網端。
2. **檢修平台攀爬與落地聲測試**：玩家面對 `0.75m` 平台觸發 `PlayerClimb` 成功站上；從垂直邊走下觸發落地噪音事件；Oni 從坡道走上平台不卡死。
3. **B-029 移動房間重組測試**：包含 Plan A 結構的房間在 `RoomPlatform` 平移與旋轉 `60° / 120°` 後，結構與 `Room` 相對位置零漂移，重組後 `NavBlocks.WallsAround` 取得的新 `WallBlock` 與實際 Collider 完全吻合，Oni 尋路不穿牆也不卡門。

---

## 7. 分階段實作切分建議

為控制單次變更風險，Plan A 實作建議拆為三個垂直切片（每片皆可獨立跑完 EditMode + PlayMode 測試）：

- **Phase A1（骨架＋視線分離基礎）**：
  - `HideNSeek.Core`：`InteriorStructureKind`、`InteriorBlockSpec`、`InteriorPlacementValidator` + EditMode 單測。
  - `Runtime`：`GrayboxLayers.SeeThroughBarrier` / `SightQueries`、`NavBlocks` 擴充、`GrayboxInteriorStructures` 生成器（先上 **A-1 隔斷牆**、**A-2 鐵絲網**、**A-3 承重圓柱**）。
- **Phase A2（高低差與穿透隔牆）**：
  - 上 **A-4 檢修平台（含坡道＋地刺聯動）**、**A-5a 半開卷閘隔牆**、**A-5b 檢修窗隔牆**。
  - 補齊檢修平台與半開卷閘的 PlayMode 測試。
- **Phase A3（與既有道具去衝突＋房間重組驗證）**：
  - 將 `RoomStructurePreset.OccupiedCorners` 接入 `PropPlanner.Plan(..., takenCorners)`。
  - 跑通 B-029 房間移動／旋轉重組的 PlayMode 驗證，並交接給 Plan D（房間原型打包）使用。

---

## 8. 已確認決策紀錄

1. **A-4 檢修平台的地刺處理（已定案）**：平台表面同步覆蓋同房間地刺，維持 20 秒強制換房節奏，不讓平台成為永久安全屋。
2. **A-1 矮牆可翻越（已定案）**：採 `0.50m` 厚、`1.10m` 高的儀器台／厚矮牆，玩家可用既有 `PlayerClimb` 翻越甩開 HeavyOni。
3. **現有孤立 `LowPassage` 道具的去留（已於 Plan D §5 定案）**：由 A-5a 半開卷閘取代孤立版 `LowPassage`。
4. **通風管爬行與垂直爬梯預留（必做後續介面）**：除頂天立地的 A-3 圓柱外，其餘結構頂高維持 `≤ 2.60m`，保留天花板下 `2.80m ~ 4.00m` 給未來高架通風管爬行通道；A-3 圓柱與 A-4 檢修平台旁預留垂直爬梯掛點（皆避開六邊 `DoorwayClearance`）。
