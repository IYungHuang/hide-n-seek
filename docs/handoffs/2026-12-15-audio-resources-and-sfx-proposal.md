# 音效資源庫與全遊戲音源升級提案（`N-TAP-E` / `Hide-n-Seek`）

> **日期**：2026-12-15  
> **目標**：以真實收音（Real Foley）與電影級恐怖氛圍音源，分階段取代目前的程式合成音（Procedural Synth），全面對齊四篇章美學（特別是第一章 **1965 冷戰地下檔案設施** 的老式磁帶、潮濕混凝土與沉重工業機械聽感）。

---

## 一、可用音效／音訊資源網站清單

### 1. 上週瀏覽紀錄已收藏／拜訪資源
| 網站名稱 | 網址 | 定位與用途 | 授權／費用 |
|---|---|---|---|
| **Pixabay Sound Effects** | https://pixabay.com/sound-effects/ | **主力免費真實音效庫**（門聲、腳步、水滴、金屬撞擊、恐怖環境底噪、機械開關） | 免費、免版稅可商用（Pixabay Content License，無需署名） |
| **Google Flow Music** | https://www.flowmusic.app/ | AI 氛圍音樂與長段暗黑低頻配樂（標題畫面、教堂管風琴、深層焦慮 Drone） | Google 帳號可使用 |
| **Google AI Studio (Generate Speech)** | https://aistudio.google.com/generate-speech | 1965 廣播系統（PA 喇叭）語音、實驗室錄音帶旁白、低語幻聽 | 依 API / Studio 額度 |
| **Artlist** | https://artlist.io/ | 電影級高解析 SFX 與氛圍配樂（高品質金屬應力、Sub-bass 衝擊、怪物低吼） | 付費訂閱（若已有方案可優先使用） |

### 2. 推薦補充免費真實收音庫（極度契合 1965 冷戰恐怖）
| 網站名稱 | 網址 | 特色 | 授權注意 |
|---|---|---|---|
| **Freesound** | https://freesound.org/ | 全球最大真實現場收音（Foley）庫：真實生鏽鐵門、地下室回音、VHS 雜訊、喘息聲 | 篩選 **`Creative Commons 0 (CC0)`** 即可完全免署名商用 |
| **BBC Sound Effects** | https://sound-effects.bbcrewind.co.uk/ | 大量 1950–1980 年代真實老式工業機械、地鐵隧道、地下室滴水、老式磁帶機收音 | 個人／非營利免費；商業發行需改採購授權或僅作參考 |
| **Sonniss GDC Game Audio Bundles** | https://sonniss.com/gameaudiogdc | 歷年 GDC 免費釋出的 AAA 級遊戲音效包（數十 GB 真實錄音） | 完全免版稅可商用 |

---

## 二、既有音源掛載點（已接線，換檔即生效）

目前專案已在 `Assets/Resources/Audio/` 預留 9 個即插即用的 `.wav` 掛載點（由 [GrayboxAudio.cs](file:///Users/appgongyong/hide-n-seek/Assets/Scripts/Runtime/GrayboxAudio.cs) 與 [RoomAmbienceController.cs](file:///Users/appgongyong/hide-n-seek/Assets/Scripts/Runtime/RoomAmbienceController.cs) 自動載入；替換同名檔即可無痛升級，不需改程式碼）：

| 檔案名稱（`Assets/Resources/Audio/`） | 用途 | 類型 | 建議搜尋關鍵字（Pixabay / Freesound） | 優先度 |
|---|---|---|---|---|
| `amb_facility_bed.wav` | 全設施基底低頻空調／深層地下室壓迫嗡鳴 | 無縫循環（15–30s） | `underground bunker ambience`, `dark room tone hum`, `industrial drone` | **P0** |
| `amb_chapel_organ.wav` | 地下教堂（SubterraneanChapel）遠處失真管風琴＋大廳迴音 | 無縫循環（20–30s） | `dark church ambience`, `haunted pipe organ drone`, `cathedral reverb` | **P0** |
| `amb_lavatory_drips.wav` | 地下廁所／蓄水區潮濕瓷磚滴水＋排水管迴聲 | 無縫循環（15–25s） | `water drip echo basement`, `wet cave dripping`, `bathroom pipe drip` | **P0** |
| `amb_substation_hum.wav` | 停電變電站 60Hz 高壓變壓器嗡鳴＋偶發電弧劈啪 | 無縫循環（15–20s） | `electrical transformer hum`, `high voltage buzz spark`, `power room` | **P1** |
| `amb_atrium_fan.wav` | 中央通風井 11 公尺巨型風扇低頻切風聲 | 無縫循環（15–20s） | `giant industrial fan`, `ventilation shaft wind`, `turbine low rumble` | **P1** |
| `amb_observatory_tape.wav` | 觀測室 1965 盤式錄音帶轉動＋老舊日光燈安定器嘶鳴 | 無縫循環（15–20s） | `reel to reel tape hiss`, `fluorescent light buzz`, `vintage projector` | **P1** |
| `sfx_door_pneumatic.wav` | 防爆門／氣壓鐵門開關洩壓與重金屬鎖舌聲 | 單次（1.5–2.5s） | `heavy metal door open`, `bunker door hydraulic`, `iron gate creak` | **P0** |
| `sfx_metal_groan.wav` | B-029 設施房間移動／鋼結構受壓扭曲呻吟 | 單次（3–5s） | `metal groan ship hull`, `heavy steel creak horror`, `building shift` | **P0** |
| `sfx_flashlight_click.wav` | 手電筒／老式機械撥動開關清脆金屬喀嗒聲 | 單次（0.2–0.5s） | `flashlight switch click`, `heavy toggle switch`, `metal click` | **P0** |

---

## 三、建議新增／取代程式合成音的音源項目提案

目前 [GrayboxAudio.cs](file:///Users/appgongyong/hide-n-seek/Assets/Scripts/Runtime/GrayboxAudio.cs) 仍有大量核心聽覺回饋使用程式波形合成，這也是「聽起來仍偏廉價、不夠寫實」的主因。建議依體感衝擊度分三批導入真實 Foley 錄音：

### P0｜核心沉浸感（換完立刻脫胎換骨）
| 建議檔名 | 取代目標（`GrayboxAudio.cs`） | 場景與聽感描述 | 建議搜尋關鍵字 |
|---|---|---|---|
| `sfx_step_concrete_01..04.wav` | `footstepWalk` / `footstepSprint` | 膠底軍靴踩在潮濕水泥地（4 組隨機防機械重複感） | `boot footstep concrete`, `walking basement stone` |
| `sfx_step_metal_01..04.wav` | `footstepMetal` | 踩上貓道金屬格柵的清脆空心鐵板聲 | `footstep metal grate`, `catwalk steel steps` |
| `sfx_step_water_01..04.wav` | `footstepWater` | 踩過廁所／幫浦房積水的水花聲 | `footstep puddle water`, `wet floor splash` |
| `sfx_oni_step_heavy_01..03.wav` | `OniStepClip` | 魔王沉重拖行腳步＋微微地板震動（配合 `AudioOcclusion` 穿牆悶音超有壓迫感） | `heavy monster footsteps`, `giant thud walking` |
| `sfx_oni_breath_loop.wav` | `BreathClip` | 魔王潮濕、沙啞、近距離低頻喘息／喉音 | `creepy heavy breathing`, `monster growl breath` |
| `sfx_oni_alert_stinger.wav` | `alert` | 被魔王發現瞬間的低頻銅管／拉弦恐怖衝擊音（不要刺耳蜂鳴） | `horror stinger brass`, `jumpscare low hit`, `dark violin screech` |
| `sfx_door_bash_heavy.wav` | `doorBash` | 魔王重拳砸門／撞擊防爆鐵門的震撼迴音 | `metal door bang hard`, `pounding iron door` |
| `sfx_player_heartbeat_loop.wav` | 新增（近距離／低血量） | 魔王逼近時的悶沉心跳＋耳鳴低通濾波 | `heartbeat fast tense`, `muffled heartbeat horror` |

### P1｜互動寫實與 1965 錄影帶質感
| 建議檔名 | 取代目標 | 場景與聽感描述 | 建議搜尋關鍵字 |
|---|---|---|---|
| `sfx_vcr_clunk_play.wav` | `VcrDeployTransition` | VHS 錄影帶吞帶機械卡榫「喀嚓—嗡」＋短暫雪花雜訊 | `vhs tape insert`, `cassette deck clunk`, `vcr static burst` |
| `sfx_lamp_flicker_buzz.wav` | `DoorwayLampFlicker` | 門框防爆燈閃爍時同步的微弱日光燈安定器電流劈啪聲 | `fluorescent flicker buzz`, `electric bulb hum` |
| `sfx_lockpick_tick_01..03.wav` | `lockpickTick` / `lockSuccess` | 髮夾撥動老式鎖芯的細微金屬刮擦與「喀」解鎖聲 | `lockpick metal click`, `padlock unlock` |
| `sfx_vent_grate_open.wav` | `ventGrateOpen` / `ventClawScrape` | 掀開生鏽通風口鐵網與管道內攀爬刮擦聲 | `metal vent open`, `air duct crawl scrape` |
| `sfx_alarm_klaxon_1965.wav` | `alarmSiren` | 1965 冷戰地下防空洞低沉機械汽笛警報（取代高頻電子嗶嗶） | `vintage bunker alarm`, `industrial klaxon siren` |
| `sfx_gate_blast_open.wav` | `gateOpened` | 逃生防爆大門齒輪捲動＋重鐵滑開的厚重機械聲 | `heavy blast door open`, `industrial gear roll` |
| `sfx_spike_impale.wav` | `spikeImpale` / `damage` | 地板尖刺彈出金屬穿刺聲＋玩家悶痛喘息 | `metal spike trap`, `iron blade thrust` |
| `sfx_ui_crt_click.wav` | 選單／暫停介面 | 老式示波器／按鈕機械微動開關聲（搭配 1965 CRT 介面） | `vintage button switch`, `relay click`, `crt power on` |

### P2｜四篇章差異化與敘事張力（後續擴充）
| 篇章 | 建議追加音源方向 | 推薦生成／取得來源 |
|---|---|---|
| **Ch1（1965 檔案設施）** | 老式 PA 廣播失真語音、盤帶倒帶聲、遠處未知敲管聲 | Google AI Studio Speech + 電話濾波 + Pixabay |
| **Ch2（1978 冷戰擴建）** | 柴油發電機轟鳴、電報／電傳打字機滴答、無線電白噪音 | Freesound / BBC Sound Effects |
| **Ch3（現代隔離設施）** | 氣密門氣壓鎖、生物監測心電儀嗶聲、低溫液氮洩氣 | Pixabay / Artlist |
| **Ch4（深淵地獄層）** | 亞低頻深淵共鳴（25–50Hz）、扭曲反向人聲低語、骨裂與焦炭爆裂 | Google Flow Music + Freesound |

---

## 四、Unity 匯入規格與最佳實踐

1. **格式建議**：
   - 短音效（SFX，`< 5s`）：`44.1 kHz` / `16-bit` / **Mono** `.wav`（3D 空間音效必須為 **Mono**，Unity 的 3D 距離衰減與 `AudioOcclusion` 遮蔽才能正確定位左右耳）。
   - 長環境底噪（Ambience，`15–30s`）：`44.1 kHz` / `16-bit` / **Stereo** `.ogg` 或 `.wav`，確保頭尾已做 0.5–1 秒交叉淡入淡出（Crossfade）避免循環爆音。
2. **響度基準（Loudness）**：
   - 環境底噪峰值控制在 `-18 dBFS` 左右，保留動態餘裕給恐怖突發音與魔王腳步。
   - 突發事件／腳步／門聲正規化至 `-6 dBFS`～`-3 dBFS`，避免破音失真。
3. **Git LFS 規則**：
   - `.gitattributes` 已將 `*.wav *.mp3 *.ogg *.aif` 納入 Git LFS，直接放入 `Assets/Resources/Audio/` 即可，無須額外設定。

---

## 五、建議下一步執行順序

1. **先換掉 P0 的 6 個環境底噪 + 3 個既有 SFX**（`Assets/Resources/Audio/` 現成 9 檔直接替換，零程式碼風險）。
2. **接著補齊 P0 腳步聲、魔王腳步／喘息、重砸門、心跳與 VCR 進場機械聲**，並在 [GrayboxAudio.cs](file:///Users/appgongyong/hide-n-seek/Assets/Scripts/Runtime/GrayboxAudio.cs) 加上自動載入隨機變體（`_01.._04`）與微幅音高隨機（`pitch 0.94–1.06`），徹底消除重複感。
3. **最後將門框閃爍燈（`DoorwayLampFlicker`）接上微弱安定器電流聲**，達成真正的視聽一體恐怖體驗。
