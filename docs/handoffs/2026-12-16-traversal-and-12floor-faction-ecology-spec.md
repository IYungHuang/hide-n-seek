# 梯子／管道動作系統與 12 層三方陣營劣化生態 — 完整開發規格書

- **日期**：2026-12-16
- **狀態**：待核准（Draft v1.0）
- **適用範圍**：`hide-n-seek`（Unity `6000.3.10f1` Built-in RP / Linear / Deferred）
- **核心設計前提**：
  1. **四篇章時代演進**：Ch1（1965 類比檔案帶）→ Ch2（1978 冷戰監視器）→ Ch3（2019 現代收容設施）→ Ch4（地獄異化終章）。
  2. **12 層生態劣化**：不是單純的「鬼抓人」，而是隨深度崩壞、具備逃亡、提醒、純聽聲攻擊與三方自相殘殺的活體地下生態。
  3. **效能與載入守則**：所有新增角色與動畫須嚴格控管多邊形、貼圖記憶體與同場 AI 預算；若後續 12 層大型切換出現 `> 1.2s` 載入延遲，必配「1965 錄影帶換捲／電梯下潛」融入式過場（可支援自製短片掛載）。

---

## 一、模組 A：梯子與管道爬行動作系統（Traversal & Kinesthetics）

### 1.1 現有資產與程式基礎
- **玩法控制腳本**：
  - `Assets/Scripts/Runtime/PlayerLadder.cs`（已實作掛梯、緩慢靜音爬、衝刺急滑、跳下、頂部接軌通風管）
  - `Assets/Scripts/Runtime/PlayerVentCrawl.cs`（已實作進管、壓低姿勢、前後移動、開柵欄掉落）
  - `Assets/Scripts/Core/Map/VentsAndLadders.cs`（`LadderRules` / `VentCrawlRules` 速度與噪音核心規則）
- **既有動作動畫檔**（`Assets/Art/Characters/Survivor/Animations/`）：
  - 梯子：`LadderClimb.fbx`、`LadderClimbTop.fbx`、`ClimbUp.fbx`
  - 管道：`LowCrawl.fbx`、`CrawlFast.fbx`、`CrawlBack.fbx`
  - 潛行魔王管道爬行：`Assets/Art/Characters/Animations/Stalker/Stalker_Crawl_Left.fbx`、`Stalker_Crawl_Right.fbx`

### 1.2 梯子攀爬（Ladder）落地規格
| 狀態 | 觸發條件 | 動畫與機位演出 | 玩法與噪音回饋 |
| :--- | :--- | :--- | :--- |
| **Mount（上梯對齊）** | 面向梯子且距離 `<= 1.35m` 按互動鍵 `[E]` | 0.22s 平滑插值將玩家對齊梯面法線（取消瞬移），收起手持道具至腰間（不阻擋視野） | 觸發金屬握把輕響 |
| **Climb（攀爬／靜止）** | `W/S` 上下移動；`Ctrl/C` 靜音慢爬；`S + Shift` 雙手急滑 | `LadderClimb` 依垂直位移推進 normalizedTime，**靜止時定格於梯級不空轉**；第一人稱加入左右手交替節奏微晃（`±1.4° roll`、`±0.035m bob`） | 每次換手觸發金屬梯級聲，噪音寫入 `CurrentNoiseLevel`（會驚動 F4+ 聽聲病患） |
| **LookAround（爬梯回頭）** | 攀爬中移動滑鼠／右搖桿 | 水平視角限制在梯面法線 `±115°`、俯仰 `-55°..+75°`，讓玩家能**回頭偷看身後是否被魔王逼近** | 無額外噪音 |
| **ClimbTop（翻頂上平台）** | 接近 `TopY - 0.12m` 且持續按 `W` | 若頂端銜接貓道／平台：播放 0.45s `LadderClimbTop` 平滑向前跨步落地；若頂端直通通風口：直接平滑轉入 `VentCrawl` | 翻頂落地輕微喘息＋金屬甲板聲 |
| **EmergencyDrop（緊急跳下）** | 攀爬中按 `[Space]` | 立即放手並施加微幅背離梯面推力（`+2.0m/s up`, `-1.2m/s back`），掉落高度 `> 2.6m` 觸發落地硬直與大噪音 | 大幅噪音波（立即吸引鄰房魔王與聽聲病患） |

### 1.3 管道爬行（Vent Crawl）落地規格
| 階段 | 運作規格 |
| :--- | :--- |
| **進出平滑過渡** | 進管時以 `0.28s` 平滑壓低相機高度至 `0.55m` 並同步縮小膠囊碰撞體（取消直接瞬移 `Rigid.position = EntryWorld` 的跳格感）。 |
| **三段動畫映射** | 依輸入速度與方向驅動 `SurvivorLocomotion`：`前進慢爬 → LowCrawl`、`前進急爬（Shift）→ CrawlFast`、`後退 → CrawlBack`；靜止時播放微幅呼吸伏姿。 |
| **狹窄幽閉體感** | 進管後相機 FOV 從 `72°` 平滑收窄至 `64°`，手掌撐地節奏帶動低頻鏡頭微傾（`±1.8°`）與金屬風管共鳴摩擦聲。 |
| **柵欄窺視與掉落** | 抵達 `GrateWorld` 尚未開柵欄時，允許玩家透過百葉孔向下觀察房間內的魔王／病患／修女；按 `[E]` 靜音鬆開扣鎖（慢）或 `[Space]` 直接踹開掉落（快但發出巨響）。 |

---

## 二、模組 B：12 層三方陣營生態與劣化演進系統

### 2.1 四大陣營定義（`EntityFaction`）
將現有 `OniBrain`（僅支援 `Oni → Player` 單向追捕）升級為資料驅動的 **陣營關係與感官架構**：

```mermaid
flowchart LR
    S["Survivor (玩家)"]
    O["FacilityOni (設施魔王群)"]
    P["DegradedPatient (病患派)"]
    D["DivineDegraded (教會神性劣化派)"]

    O -- "F1-F12 主動獵殺" --> S
    O -- "F1-F3 追捕獵殺" --> P
    O -- "F1-F3 追捕驅趕" --> D
    D -. "F1-F3 聲音提醒/逃避" .-> S
    P -- "F4-F12 純聽聲被動反擊" --> S
    D -- "F6-F8 被動反擊 / F9-F12 主動追捕" --> S
    D == "F9-F12 神性劣化・自相殘殺" ==> O
```

### 2.2 12 層深度劣化演進總表
| 樓層 | 時代與空間基調 | 地下教堂狀態 | 設施魔王派（`FacilityOni`） | 教會神性劣化派（`TallNun_v1` / `DarkPriest_v1`） | 病患派（`HeavyMale/FemalePatient_v1`） |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **F1–F3** | Ch1 冷戰工務抑鬱（宿舍／鍋爐／機房） | **階段 1**：結構完整、燭火微明 | 數量少（1–2 隻），基礎巡邏與視聽追捕；**同時追捕玩家、病患與教會角色** | **逃避＋提醒期**：躲避魔王，玩家多數時候**只聞其聲**（低語、祈禱、輕敲門提醒魔王方位），遭遇魔王會逃離 | **受害獵物期**：驚慌逃竄、躲藏或被魔王當場追殺（強化殘酷生態感），不主動攻擊玩家 |
| **F4–F5** | Ch2 檔案與標本過渡（磁帶庫／隔離病房） | **階段 2**：潮濕傾頹、長椅移位 | 數量增至 2–3 隻，巡邏半徑與主動搜索頻率上升 | **蹤跡目擊期**：開始離開教堂核心、在走廊與陰影中出現短暫目擊殘影與異常痕跡，仍不主動追殺 | **劣化萌芽期**：開始出現**純聽聲被動攻擊**（視覺盲鈍，對奔跑／開門／水花／摔落聲產生短距離暴走反擊） |
| **F6–F8** | Ch2→Ch3 深層收容與冷庫標本 | **階段 2.5**：霧氣侵蝕、經文異化 | 數量 3–4 隻，具備夾擊與守點主動性 | **被動攻擊期**：對進入領地、近距離直視或干擾儀式者發動高壓反擊；不再協助提醒玩家 | **聽聲強化期**：聽覺半徑與衝撞傷害隨層數提高，仍嚴格維持**安靜蹲行可無傷繞過**的博弈規則 |
| **F9–F12** | Ch3→Ch4 潮濕腐朽＋超自然地獄異化 | **階段 3**：坍塌裂變、深淵反差 | 數量多且全面主動獵殺，進入高劣化形態 | **全面神性劣化＋三方自相殘殺**：主動追捕玩家，且**無差別追捕並撕咬普通魔王**；玩家可刻意引誘兩派互咬趁亂脫身 | **狂暴聽聲群聚期**：對任何聲響極度敏感（包含兩派魔王互咬的巨響，可能引發局部混戰） |

### 2.3 核心 AI 狀態擴充設計（`Assets/Scripts/Core/Ai/`）
新增純 C# 核心模組（便於 EditMode 單元測試）：
1. **`EntityEcologyProfile.cs`**：依 `(EntityFaction faction, int floor)` 回傳該層行為參數：
   - `AggressionMode`：`FleeAndWarn`、`StalkTrace`、`PassiveSoundOnly`、`PassiveTerritorial`、`ActiveHunt`、`ApexHuntAll`
   - `VisionWeight`（病患 F4+ 設為 `0.05` 近盲）、`HearingThreshold`（隨層數遞減＝更敏感）、`CanTargetFactions`（位元遮罩，支援三方互咬）。
2. **`FactionTargetResolver.cs`**：統一計算實體在視野／聽覺範圍內的目標清單（取代目前寫死只抓 `PlayerRig` 的迴圈）：
   - 支援「玩家引爆噪音 → 吸引病患衝向噪音點」
   - 支援「F1–F3 魔王追逐病患／修女」
   - 支援「F9–F12 神性劣化體鎖定普通魔王展開衝突（互咬期間雙方短暫轉移注意力，提供高階戰術逃生窗口）」。
3. **教堂提醒機制（F1–F3）**：
   - 當 `TallNun_v1` 或 `DarkPriest_v1` 處於 `FleeAndWarn` 階段且偵測到 `FacilityOni` 位於玩家鄰房時，觸發低頻空間語音／鐘響／門板輕叩提示，並從陰影處撤離。

---

## 三、模組 C：角色資產盤點與新角色擴充計畫

### 3.1 現有 5 位 4K 角色（已就緒，階段 2 立即掛載）
全部採用 `Canonical Humanoid v1` 骨架＋Layer-1 4K PBR＋Layer-2 獨立 3D 眼球（`EyeLookAtController`）：
1. **`MaleSurvivorBase_v1`** → 玩家主角（P1，全面取代舊版灰盒 Survivor；接上爬梯／爬管／持物／眼球注視）。
2. **`TallNun_v1`** → 教堂神性劣化派（高挑剪影、長袍、F1–F12 四階段行為演變）。
3. **`DarkPriest_v1`** → 教堂神性劣化派（深層儀式壓迫、低頻音場、F9–F12 主導三方獵殺）。
4. **`HeavyMalePatient_v1`** → 病患派（F1–F3 逃亡獵物 → F4+ 純聽聲重裝反擊）。
5. **`HeavyFemalePatient_v1`** → 病患派（與男病患輪替／成對配置於隔離病房與宿舍層）。

### 3.2 劇情與生態缺口 — 新角色補完清單（Colab `Hunyuan3D-2mv` 管線）
為了支撐完整的 12 層劇情體驗與三方生態，建議按以下優先級補齊 **6 位新角色**：

| 優先級 | 角色代號 | 陣營／定位 | 外觀與時代設計方向 | 建議登場樓層 |
| :---: | :--- | :--- | :--- | :--- |
| **P0** | **`LeadSuitDriller_v1`** | **設施原生重型魔王** (`FacilityOni`) | 1965 破損鉛衣防護服／裂鏡防毒面具＋重型鑽探工具，呼應地下鑽井與冷戰事故 | F1–F12（主力魔王） |
| **P0** | **`ContainmentStalker_v1`** | **設施原生潛行魔王** (`FacilityOni`) | 纖長非人收容失控體，四肢修長、可鑽通風管與貼牆窺視（直接套用現有 `Stalker_Crawl` 動畫） | F2–F12（快慢互補） |
| **P1** | **`FemaleSurvivor_v1`** | **玩家 P2／失蹤同梯** (`Survivor`) | 1965 檔案紀錄員／女操作員防寒工裝，供雙人協力 P2 區分外觀與錄影帶遺體敘事 | 全樓層 |
| **P1** | **`FacilityArchivist_v1`** | **設施職員劣化體** (`DegradedPatient` / 中立轉敵) | 破損冷戰工務服／白袍＋胸前掛帶錄音機，於檔案室／宿舍呈現早期逃亡者或中層異化巡邏 | F1–F8 |
| **P2** | **`AsylumOrderly_v1`** | **隔離病房醫護異化體** (`FacilityOni`) | 汙漬橡膠圍裙與舊式電療／手術器械，強化 F4–F8 隔離病房與標本室壓迫感 | F4–F8 |
| **P2** | **`AbyssalVessel_v1`** | **深淵終極劣化體** (`FacilityOni` / Ch4) | F9–F12 與第四章地獄風專屬終極形態，呼應設施最底層異化核心 | F9–F12 |

> [!NOTE]
> 所有新角色生成前須先確認參考圖並將生成成本寫入 `docs/handoffs/2026-12-15-asset-generation-cost-log.md`；臉部高精度拓撲維持「最終拋光階段 Head-Body Split（頭身分離）」路線（詳見 `docs/handoffs/2026-12-14-character-head-body-split-roadmap.md`）。

---

## 四、效能、記憶體與載入時間守則
1. **同場活躍上限**：單層同時啟用角色總數上限建議 `<= 6`（例：F1–3 為 1–2 魔王 + 1 教會 + 2 病患；F9–12 為 3 魔王 + 2 教會 + 1 病患），避免蒙皮網格（SkinnedMeshRenderer）與物理運算拖慢影格。
2. **LOD 與遠房降頻**：距離玩家超過 2 格房間的 AI 降低思考頻率至 `4 Hz` 並關閉次要眼球注視與微動腳步 IK。
3. **預載與融入式過場**：
   - 5 位既有角色 Prefab 材質與網格採集中快取，切層時不重複 `Instantiate` 貼圖。
   - 若導入多角色＋12 層動態裝潢後，樓層切換時間超過 `1.2s`，實裝 **「1965 磁帶換捲／電梯下潛」過場層**（支援掛載使用者生成的短影片或程序化 CRT 換帶畫面），徹底消除卡頓感。

---

## 五、分階段施作與驗收計畫

| 階段 | 施作內容 | 驗收方式 |
| :---: | :--- | :--- |
| **Phase 1：梯子與管道動作落地** | 接通 `PlayerLadder` / `PlayerVentCrawl` 的 `LadderClimb`、`LadderClimbTop`、`LowCrawl`、`CrawlFast`、`CrawlBack` 動畫、第一人稱抓握／匍匐機位平滑、爬梯限角回頭、柵欄窺視與音效噪音回饋 | `VentsAndLaddersTests` + `VentsAndLaddersPlayTests` 全過＋實機操作驗證 |
| **Phase 2：陣營生態骨架＋5 角色實裝** | 實作 `EntityEcologyProfile` 與 `FactionTargetResolver`；將 `MaleSurvivorBase_v1`、`TallNun_v1`、`DarkPriest_v1`、`HeavyMalePatient_v1`、`HeavyFemalePatient_v1` 正式掛載進 Runtime；跑通 F1–F3（逃避／提醒）、F4–F8（純聽聲病患／被動教會）、F9–F12（三方自相殘殺） | 新增 EditMode 陣營／劣化規則單元測試＋PlayMode 三方互動驗證＋實機 GPU 截圖檢查角色比例與打光 |
| **Phase 3：P0 新魔王生成與替換** | 透過 Colab 生成 `LeadSuitDriller_v1` 與 `ContainmentStalker_v1`，綁定 `Canonical Humanoid v1` 並無縫替換佔位魔王骨架 | `character-anim-pipeline` 視覺驗收＋實機 GPU 截圖＋重編 macOS App |
| **Phase 4：P1/P2 角色擴充與樓層過場** | 補齊 `FemaleSurvivor_v1`、`FacilityArchivist_v1` 等角色；視實測載入耗時掛載 1965 電梯／磁帶換捲過場 | 全套 PlayMode 回歸＋macOS 實機 12 層壓力測試 |
