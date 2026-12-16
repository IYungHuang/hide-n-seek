# 12 層地下設施場景、建築美學、材質與光影 — 完整設計規格書

- **日期**：2026-12-16
- **狀態**：正式基線（Baseline v1.0，對齊 commit `2421854` 實機現況與 12 層後續藍圖）
- **配套文件**：
  - 動作與角色生態規格：`docs/handoffs/2026-12-16-traversal-and-12floor-faction-ecology-spec.md`
  - 音效資源與 Foley 提案：`docs/handoffs/2026-12-15-audio-resources-and-sfx-proposal.md`
  - AI 資產生成成本紀錄：`docs/handoffs/2026-12-15-asset-generation-cost-log.md`
  - 強制工藝護欄：`.agents/skills/environment-craft-guardrails/SKILL.md`

---

## 一、核心空間哲學：去六角籠與動態迷宮相容

### 1.1 「六角格降級為底層機械骨架」
- **設計原則**：迷宮底層仍以六角格網運作（完整保留 `B-029` 房間旋轉、平移與結構重組機制），但視覺上**不再每個房間都裸露六角籠外觀**，而是刻意交錯兩種空間語言：
  1. **顯露六角（機械原始區）**：重生電梯井、通風中樞、鍋爐核心等工業重地，保留冷峻六角結構與金屬走道。
  2. **去六角 90° 建築化（生活／醫療／檔案／宗教區）**：透過 `RoomInteriorShell.cs` 在 `r = 5.45m` 構築三層封角假牆（每角合併為單一 `BoxCollider` 以壓低物理開銷），搭配 `3.18–3.68m` 降板吸音天花板（`AcousticCeilingTile`）與菱形鐵板門檻（`RustedDiamondPlate`），徹底消除 120° 尖角。
- **可窺視死角微景（Peekable WireMesh Dioramas）**：封角假牆後方的三角形機械夾層不浪費，改裝 Deferred 原生 2K PBR 鐵絲網（`WireMesh` Cutout），內置接地管線、舊儀器與病患／職員遺留物，提供冷戰設施的空間層次與詭異偷窺感。

### 1.2 大小房混編、主題性與 `B-029` 變形規則
- **小房（單格）**：允許較自由的儲藏／雜物堆放，製造壓迫感與掩體變化。
- **大房／打通巨廳（2–3 格相鄰打通，Mega-Chambers）**：**必須具備明確主題與前／中／焦點三層縱深構圖**（前景門框／垂吊物 → 中景成組功能家具如長椅、隔離病床、檔案櫃 → 焦點光源與主敘事物件），禁止隨機亂灑箱子或冷卻塔。
- **英雄敘事房隔離**：`SubterraneanChapel`（地下教堂）與 `QuarantineWard`（隔離病房／標本室）嚴格排除隨機冷卻塔與雜物生成。
- **`B-029` 變形相容**：所有裝飾件、封角牆、地板覆層與微粒皆掛載於各 `Room` 節點下（`room.transform`），隨房間旋轉／位移同步移動；進入 Floor 3+ 動態重組時，大廳可錨定為區域核心、週邊標準單格環繞變形。

---

## 二、四篇章時代演進 × 12 層垂直下潛總表

遊戲整體橫跨 4 個時代視覺篇章（`ChapterVisualPreset.cs`）與 12 層深度，美學從「冰冷寫實冷戰工務抑鬱」隨深度逐步過渡到「潮濕腐朽＋超自然儀式／標本異化」，並向現代／地獄演變：

| 樓層 | 對應視覺篇章 | 主導空間原型（優先權重） | 地下教堂（全層恆定錨點）裂變階段 | 光影與材質基調 |
| :--- | :--- | :--- | :--- | :--- |
| **F1–F3** | **Ch1：1965 類比檔案帶**（冷戰工務抑鬱） | 員工宿舍／餐廳（`Utility` 交替）、淹水鍋爐與管線迷宮（`FloodedPump`）、廁所淋浴間（`SubterraneanLavatory`）、鑽探隧道（`DrillingTunnel`） | **Stage 1（完整肅穆）**：石磚地面與祭壇完好、暖燭光＋緩慢飄散香煙與浮塵 | 壓低灰綠環境光 `(0.24, 0.26, 0.24)`、3900K 舊鈉燈／日光燈、濃厚 1965 銀鹽單色顆粒（`0.032`）與掃描線（`0.22`） |
| **F4–F5** | **Ch1 → Ch2 過渡**（1978 冷戰監控） | 磁帶檔案庫與觀測室（`Observatory`）、深層機房、初級隔離區 | **Stage 2（潮濕傾頹）**：牆面水漬蔓延、部分長椅傾倒移位、燈光不穩 | 環境色溫微轉冷青、顆粒與掃描線略微收斂（`0.024 / 0.18`） |
| **F6–F8** | **Ch2 → Ch3 過渡**（冷冽收容與解剖標本） | 隔離病房／冷庫解剖室與標本槽（`QuarantineWard`）、高安全機櫃走廊、多層貓道（`SplitLevelCatwalk`） | **Stage 2.5（霧氣與異化）**：冷霧侵入祭壇、燭火轉冷／微紅、空間壓迫感加劇 | 臨床青白螢光＋高濕度釉面磚反光、畫面走向現代銳利乾淨（Ch3 顆粒降至 `0.012`、掃描線 `0.08`） |
| **F9–F12** | **Ch4：潮濕腐朽＋地獄異化終章** | 全場深度腐朽、坍塌結構、淹水與有機／儀式異化混合區 | **Stage 3（坍塌裂變）**：碎石瓦礫砸落長椅、深淵紅暗高反差光影、與三方自相殘殺生態共振 | 高對比 `1.24`、深紅暗影環境光 `(0.22, 0.09, 0.07)`、訊號崩壞式重顆粒（`0.038`）與強暗角 |

---

## 三、渲染管線、五階 PBR 粗糙度與地板分層規範

### 3.1 不可退讓的渲染基線
- **Color Space**：`Linear`（`m_ActiveColorSpace: 1`）
- **Rendering Path**：`Deferred`（`m_DefaultRenderingPath: 3`, `m_LightsUseLinearIntensity: 1`）
- **Tonemapping**：ACES Filmic，**禁止任何硬黑位抬升**（避免暗角落洗成灰藍）。
- **CRT 後製演進**（`RetroIndustrialPostProcess.shader`）：
  - 採用 **1965 單色亮度加權銀鹽顆粒（Silver-Halide Luma Grain）**：保留第一章濃厚時代顆粒，但顆粒附著在中灰與高光，極暗處自然收斂、不噴彩色數位雪花。
  - 無訊號故障時關閉水平抖動；**禁止在 `GrayboxHUD` 疊加第二層 GUI 掃描線**（避免摩爾紋）。
- **反射探針（`MazeReflectionProbe`）**：`resolution = 256`、`boxProjection = true`、`intensity = 1.25f`，開局渲染一次（零影格開銷），確保金屬門框與管線抓出冷冽邊緣高光。

### 3.2 五階材質粗糙度錨點（`TerrainArtCatalog.ResolveGlossMapScale`）
為避免全場物件像乾燥粉筆／硬紙板，所有 PBR 材質嚴格拉開 5 個粗糙度階層（同時嚴守六角底板低明度 `0.16–0.24`、零 `_EMISSION`）：
1. **Tier 1（濕地／油漬／濕潤釉面磚／玻璃）**：`_GlossMapScale = 0.90`（暗處的鏡面反光錨點）
2. **Tier 2（拉絲鋼／菱形鐵板／金屬格柵／捲門／管線）**：`_GlossMapScale = 0.78`
3. **Tier 3（水磨石地板／舊琺瑯漆／木質家具道具）**：`_GlossMapScale = 0.64–0.56`
4. **Tier 4（乾燥水泥／風化教堂石材／吸音天花板）**：`_GlossMapScale = 0.28`
5. **Tier 5（剝落灰泥牆／碎石瓦礫／重鏽面）**：`_GlossMapScale = 0.16`

### 3.3 地板垂直分層高度表（徹底根除 Z-Fighting）
| 層級 | 元件 | 本地 Y 高度 |
| :--- | :--- | :--- |
| L0 | 六角底板磚（`Floor_Hazard_Tile` / `Floor_Safe_Tile`） | `0.000 – 0.022 m` |
| L1 | 房型專屬地板覆層（`RoomFloorOverlay`：水磨石／教堂石磚等） | `0.032 m` |
| L2 | 排水溝與地槽（Trenches） | `0.038 m` |
| L3 | 門洞菱形鐵板門檻（`RustedDiamondPlate`） | `0.042 m` |
| L4 | 地表動態區（`RoomSurfaceLayer`：積水／油漬／碎石／格柵） | `0.044 m+` |
| L5 | 淋浴間積水與專屬薄水層 | `0.048 m` |

---

## 四、照明、門框導引與環境呼吸感規範

### 4.1 門框防爆燈與「目標房型色碼」（`DoorwayVestibule.cs`）
- **實體結構**：使用 2K PBR `ExplosionProofLamp.fbx` 垂直吊掛於鑄鐵法蘭＋90° L 支架，緊貼 `BunkerDoorFrame` 上鋼樑（`y = 3.44m, z = 0.50m`），直接點亮燈具原生 `BulbGlass` 網格，搭配向下 `SpotLight`＋局部 `PointLight`＋細微 `VolumetricLightShaft`。
- **100% 啟用＋壓迫閃爍**：所有門洞（含 `ExitGate`）皆有實體燈，約 35% 具備鎮流器微閃（`DoorwayLampFlicker`）。
- **色碼導引邏輯**：門燈顏色**預告門後的目標房型（`acrossArchetype`）**，採高飽和工業信號玻璃色（避開 ACES 去飽和後糊成一片），讓玩家在沒有地圖的情況下透過光色推斷相鄰房間功能。

### 4.2 房內主光與空氣動態（零載入負擔）
- **主陰影聚光燈（`RoomShadowSpot`）**：標準房 `spotAngle = 82°`、`innerSpotAngle = 28°`、`intensity = 3.8`（教堂 `72° / 24°`, `intensity = 4.2`），兼顧電影感明暗與避免貓道／地板過曝白三角；天花板主燈具對齊 `CeilingHeight - 0.14f`（`5.4m` 挑高拱頂）且置於 `GrayboxLayers.Ceiling`。
- **微動態呼吸感（`RoomAtmosphereParticles.cs`）**：
  - 全房輕量光束浮塵（每房上限 `28` 顆，共用程序化軟圓點貼圖，零外部 I/O）。
  - 潮濕／淹水／教堂房型加入 `prewarm = false`（零開局卡頓）管線水滴（上限 `6` 顆拉伸水珠）。
  - 懸吊主燈具與主聚光燈掛載 `HangingLampSway`（`±0.65°–0.95°` 低頻微擺），讓陰影隨空間微微呼吸。

---

## 五、道具物理規則與場景資產盤點

### 5.1 物理接地與防穿模鐵律
- **Neutral Parent 規則**：所有 Blender 匯出 FBX 道具皆置於中性父節點下（由父節點承擔 `localPosition`、`yaw` 與直立 `BoxCollider`），嚴格保留 Prefab 原生 `localRotation`（防止 `-90° X` 躺地）。
- **真實碰撞與可站立性**：`RoomHeroSetpieces.cs` 的 `SpawnCatalogProp` 為道具加上精確公制 `BoxCollider`（如 `0.83m` 餐廳桌、`0.68m` 瓦礫堆），玩家無法穿模幽靈家具，且可起跳站上桌面／碎石堆躲避或跨越。
- **非重疊防穿模檢查**：生成前執行 `Physics.CheckBox` 避讓柱體、門框與既有大型道具，無法退讓時自動跳過，杜絕柱穿桌。
- **3D 標識規範**：嚴禁 `TextMesh`（`GUI/Text Shader` 會穿透牆壁），一律使用深度測試的 `Standard` Cutout 貼片（`+8mm` 貼牆）。

### 5.2 現有已落地場景資產（已匯入並壓縮至 9,500 面 / 1024²）
- **6 套無縫建築 PBR 材質**（`Assets/Resources/Terrain/Textures/`）：
  `PeelingOlivePlaster`、`AcousticCeilingTile`、`TerrazzoInstitutionalFloor`、`StainedGlazedTile`、`WeatheredCathedralStone`、`RustedDiamondPlate`
- **Batch 1（5 件生活／工務道具）**：
  `PipeValveManifold`、`IronBunkBed`、`MessHallTableBench`、`InstitutionalSinkUnit`、`ConcreteDebrisPile`
- **Batch 2（5 件檔案／醫療／重門道具）**：
  `ReelToReelMainframe`、`SteelArchiveRack`、`AutopsyExamTable`、`BioSpecimenTank`、`WheelBulkheadDoor`

### 5.3 後續場景擴充缺口（對應 F4–F12 實裝）
| 優先級 | 項目 | 用途與對應樓層 |
| :---: | :--- | :--- |
| **P0** | **12 層垂直下潛生成器（`FloorDescentPlanner`）** | 依目前樓層 `1..12` 自動切換 `ChapterVisualPreset`、房型權重（F1–3 宿舍鍋爐 → F4–8 檔案解剖 → F9–12 腐朽異化）與教堂 3 階段裂變 |
| **P1** | **共用 2K 敘事污漬／痕跡 Decal 圖集** | 牆角水痕、血漬拖痕、冷戰編號漆印、教堂異化符文（單張圖集低 DrawCall 覆蓋全場） |
| **P1** | **Batch 3 教堂裂變與深層異化道具（4–5 件）** | 傾倒破損長椅、碎裂聖像／祭壇殘骸、腐朽有機管線叢、異化錄音帶堆（供 F6–F12 教堂 Stage 2/3 與地獄層使用） |
| **P2** | **1965 磁帶換捲／電梯下潛過場層** | 若 12 層大型切換載入時間超過 `1.2s`，以融入式過場畫面或短影片遮蔽載入 |

---

## 六、UI 介面、地圖策略與視覺驗收流程

1. **禁止出發前劇透地圖**：`GrayboxGame.RevealMapInPreview = false`；部署畫面頂部完全淨空，只留底部出發列與 `[Esc] 返回`，地圖探索保留為遊戲內玩法機制。
2. **冷白 P4 銀鹽統一介面**：全 UI 統一為 1965 冷白銀鹽色系（`#D6E0E6`）＋暗緋紅 `REC` 燈（零螢光薄荷綠）；探索期間 `HP/STA` 平靜 2.5 秒自動淡出、道具說明僅在切換／撿取 3.2 秒或按 `Tab` 時顯示；獨立 3.55 秒靜態致敬《Half-Life》側臉開機片頭（`BootIntroSplash.cs`）。
3. **強制實機驗收閉環**：任何場景、燈光、Shader 或材質改動，必跑 `VisualAuditCaptureTests`（不加 `-nographics` 真實 Metal GPU 截圖）＋ `LivePlaytestQaTests`，並以 `read_file` 人工檢視實機 PNG，確認無躺地道具、無穿牆文字、無地板 Z-fighting、無暗部雪花後，才重編 `Builds/macOS/Hide-n-Seek.app`。
