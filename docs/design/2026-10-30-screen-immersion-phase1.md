# 螢幕沉浸感提升 第一階段 — CRT 螢幕本體與 HUD 裝置化

- 日期：2026-10-30
- 狀態：討論中（設計稿，尚未實作；數值都是起點，要靠試玩調）
- 範圍：只做「螢幕看起來像一台機器」。玩法狀態連動與鏡頭光學留到第二階段。
- 相關決策：D-007（難在猜路線）、D-008（原創）、D-039（規則不讀外觀）
- 相關 backlog：B-018（已實作的 CRT 後處理，本文件是它的續作）、B-022（本文件）
- 相關程式：`Assets/Art/Shaders/RetroIndustrialPostProcess.shader`、`Assets/Scripts/Runtime/RetroIndustrialCameraEffect.cs`、`Assets/Scripts/Runtime/GrayboxHUD.cs`、`Assets/Scripts/Runtime/TacticalUI.cs`、`Assets/Scripts/Runtime/GrayboxBootstrap.cs`、`Assets/Scripts/Runtime/SplitScreen.cs`

> 這份文件只整理方向與切法。確認後的規則再寫進 [decisions.md](decisions.md)；數字都靠試玩調。
> 第二階段（畫面與玩法連動、鏡頭光學）見 §14，本文件不實作。

---

## 1. 為什麼要改

B-018 的 CRT 後處理已經做得相當完整，但它現在的作用是「一層很漂亮的濾鏡」，不是「一台機器」。差別在於：

- 螢幕永遠亮著。遊戲開始、換層、出局、回到選單，畫面都是同一個亮度，沒有任何開關機的物理感。
- 螢幕外是純黑。`bezel <= 0.0001` 時 shader 直接 `return fixed4(0.015, 0.016, 0.019)`，沒有玻璃厚度、外殼、螺絲、銘牌。
- 玻璃反光是固定座標的一坨光斑（`glarePos = float2(0.5, 0.28)`），不隨時間或視角動，看久了像貼紙。
- 訊號只會「雪花干擾」，沒有失鎖（h-hold / v-hold 跑掉）這種整機行為。
- HUD 是乾淨的平面文字，浮在 CRT 之上。它不像長在裝置裡的讀數，比較像一層網頁疊圖。

結果是：玩家知道「有個濾鏡」，但不會覺得「我正在看一台 1965 年的監控螢幕」。第一階段要補的就是這層實體感。

## 2. 現況盤點

| 項目 | 現況 | 檔案 |
| --- | --- | --- |
| 渲染管線 | Built-in RP，沒有 URP、沒有 Post Processing 套件 | `ProjectSettings/GraphicsSettings.asset` |
| 全螢幕效果 | 唯一一個：`OnRenderImage` + `HideNSeek/RetroIndustrialPostProcess` | `Assets/Art/Shaders/RetroIndustrialPostProcess.shader` |
| 掛載位置 | 每位玩家相機、觀戰相機各一個實例 | `GrayboxBootstrap.cs:1369`、`:1394` |
| 既有通道 | 球形畸變、bezel 遮罩、掃描線、磷光條紋、色度塗抹、磁帶滾動、60Hz 閃爍、雜訊、干擾爆發、受傷紅閃、心跳暗角、警報色差 | 同上 |
| HUD | IMGUI，畫在所有相機之後 | `GrayboxHUD.onGUI`（`GrayboxHUD.cs:226`） |
| HUD 與 CRT 的關係 | **HUD 在 shader 之上，完全不受 CRT 影響** | — |
| 分割畫面 | `SplitScreen.PixelRect(i, count, w, h)` 給每半邊；CRT 與 HUD 都各自獨立 | `GrayboxHUD.cs:254` |
| 選單畫面 | `ModeSelect` 時沒有任何相機 → 黑底 + IMGUI 選單 | `MatchController.OnGUI` |
| 地圖預覽 | `MapView` 全螢幕相機，**沒有** CRT 效果 | `MapView.Create`、`GrayboxGame.ShowPreview` |
| 樣式庫 | `TacticalUI`（玻璃面板、色票、進度條、程序化貼圖） | `TacticalUI.cs` |
| 字體 | 沒有字體資產，用 IMGUI 內建字型 | — |

兩個關鍵事實決定了做法：

1. **HUD 不受 CRT 影響**，所以「讓 HUD 也像在螢幕裡」不能靠 shader，只能靠 HUD 自己畫（掃描線疊圖、裝置外框）。
2. **每半邊各自獨立**，所以「一人出局只熄他一邊」是免費的，只要狀態掛在 `PlayerRig` 上。

## 3. 原則（不能違反）

- **只改看到的，不改規則**（D-039）。所有新狀態都掛在 Runtime 外觀層，Core 規則不讀。
- **不新增套件、不換管線**。維持 BiRP + `OnRenderImage` + IMGUI。
- **每半邊獨立**。雙人分割時兩台螢幕互不污染。
- **無障礙優先**。既有的 `減少畫面晃動`（V，`PlayerCameraBob.ReduceMotion`）必須同時壓低新增的閃爍、滾動與開機序列；另外新增一檔「螢幕特效：完整／簡化」。
- **效能不倒退**。新增通道不得增加 texture tap，只增加 ALU；目標 1080p 雙人分割全開 ≥ 60 fps。
- **原創**（D-008）。不要複製任何既有作品的招牌畫面（例如特定遊戲的死亡雜訊帶）。開機掃掠是所有 CRT 的共同物理現象，做通用版本即可。

## 4. 第一階段 A：CRT 螢幕本體

### A1 電源時序（Power Sequence）

現在螢幕永遠是「已開機」。加上兩個物理動作：

```
Off ──WarmUp 0.45s──► On ──Collapse 0.32s──► Off
                        │
                        └─ 常駐：電壓呼吸、交錯掃描
```

- **WarmUp**：從中央一條水平亮線（1–2 px，白偏藍）展開成整面；展開途中亮度 overshoot 到 1.35 倍再回到 1.0；同時帶極輕微的垂直抖動。這正是 CRT 電子束掃開的視覺記憶。
- **Collapse**：整面壓成亮線 → 收成中央白點 → 殘光（afterglow）0.35 s 緩慢熄滅。殘光不是淡出黑，而是偏青的餘暉。
- **觸發點**（全部集中在 `CrtScreen`，由 `GrayboxGame` 與 `MatchController` 呼叫）：
  - 啟動：應用程式開跑 → `MenuScreen` 暖機（見 §6）
  - 選人數：Menu 失鎖 → 切到 Map 訊號源 → 重新鎖定
  - 開始遊戲：Map 收束 → `PlayerScreen` 暖機
  - 換層：`AdvanceFromIntermission` → Collapse 接 WarmUp（0.32 s 黑，比直接切換更有「重新對準訊號」的感覺）
  - 出局：`OnPlayerDown`（該玩家）→ Collapse，之後面板停在一條細亮線上（像待機）
  - 回選單：`BackToMenu` → `PlayerScreen` Collapse → `MenuScreen` 暖機
- **暫停不關機**。太頻繁會煩；暫停改為「同步凍結」——畫面靜止但仍保留輕微 flicker 與掃描線。
- **測試安全**：`CrtScreen.Enabled` 靜態開關，`PlayModeSetUp` 關掉（照 `PlayerCameraBob.Enabled` 的慣例），避免既有 PlayMode 的畫面斷言被開機黑畫面影響。

### A2 外殼與邊框（Housing）

現在邊框是死黑。拆成三層，全部程序化，不加貼圖：

1. **內緣玻璃厚度**：superellipse 邊界內側 2.2% 寬的暗帶 + 內側一圈 fresnel 亮邊。這是「厚玻璃」的來源，也是現在最缺的一層。
2. **外殼**：`(0.015, 0.016, 0.019)` 換成帶極淡橫向拉絲與 hash 雜訊的深灰（亮度只到 0.03 左右，不能亮，否則分割畫面時邊框會搶戲）。
3. **細節**：四角螺絲（圓 + 十字）、右下小銘牌（一段低亮度色塊，不解析成真文字）。

### A3 動態反光與污損

- **主光暈**：位置隨 `_Time` 以 0.03 幅度極慢漂移，並隨相機 pitch（`CrtScreen.ViewPitch`）小幅上下。反光強度隨畫面亮度上升——亮畫面會把玻璃照亮，暗畫面反光淡。
- **次光暈**：左下角，強度為主光暈 0.25 倍，反向漂移，讓玻璃有兩個光源。
- **污損**：兩層不同頻率的雜訊相乘，只在 bezel 邊緣 8% 與反光區可見，上限 0.06。目的是讓「玻璃」有實體表面，不是乾淨的濾鏡。

### A4 訊號失鎖（Sync Loss）

新增 `_SyncLoss` 0–1，表現 v-hold 跑掉的整機行為：

| 值 | 表現 |
| --- | --- |
| 0.0 | 正常 |
| 0.3 | 畫面垂直滾動 + 水平同步偏移 |
| 0.6 | 上下黑帶（v-hold 條）+ 色度分離加倍 |
| 1.0 | 幾乎全黑，只留一條亮帶 |

第一階段**只接出局與撲倒瞬間**。其餘（鬼靠近、心跳、低體力）屬於第二階段的玩法連動，欄位先預留。

### A5 電壓呼吸與交錯掃描

- **電壓呼吸** `_PowerBreath`：整體亮度 ±1.2%，兩個不同頻率（0.27 Hz、0.41 Hz）疊加，相位隨機。老舊電源的「畫面在呼吸」。
- **交錯掃描** `_Interlace`：奇偶行以 30 Hz 交替衰減 0–18%。**預設 0（關）**，因為掃描線 + 分割畫面 + 交錯三者疊加很容易暈；只在「螢幕特效：完整」且玩家明顯不會暈時才開。

## 5. 第一階段 B：HUD 裝置化

HUD 在 CRT 之上，所以要自己做出「長在裝置裡」的感覺。全部用 `TacticalUI` 既有的程序化貼圖與色票，不加字體資產。

### B1 機身外框（Device Chrome）

- 每半邊以 `SplitScreen.PixelRect` 內縮 14 px 畫一圈機身：外 2 px 暗線 + 內 1 px 亮線 + 四角 12 px 折角。
- 底部一排「按鍵條」：4 個 2 px 高的裝飾矩形，等距排列。是純裝飾，不做互動。
- 疊一層極淡掃描線（每 2 px 一行，alpha 0.035）在整個 HUD 之上——讓 HUD 也像長在螢幕裡。
- 貼圖快取：`TacticalUI` 新增一張 1×4 的 `Texture2D` 重複使用。**不可在 `OnGUI` 內 new**。

### B2 資訊角（REC / 時間碼 / 頻道 / 訊號）

| 位置 | 內容 |
| --- | --- |
| 左上 | `● REC`（紅點 1 Hz 閃爍）+ 時間碼 `00:03:41:12`（分:秒:幀） |
| 右上 | `CH-0X`（玩家編號）+ 訊號格 4 格 |
| 左下 | 型號標（原創字串，例如 `VT-1965`） |

- 時間碼來源：`GrayboxGame.Stats.Seconds`（真正的遊玩秒數，暫停不計）。
- **訊號格第一階段固定 4 格滿**。它接玩法是第二階段的事；現在只是裝置的一部分，不做假連動。

### B3 開機自我測試（POST）

換層起始 0.9 s，與 A1 的 WarmUp 對齊：

```
SYS OK
CAM 01
LINK ██████
```

三行依序出現（每行 0.2 s），停 0.2 s 後淡出，正常 HUD 淡入。只在換層與進場播，不在每幀。

### B4 數值滾動

HP 與體力數字改成 0.15 s 滾動（顯示值追實際值），像機械計數器；條狀圖仍即時。目前數字是瞬跳，滾動會讓「扣血」多一格重量。

### B5 暫停選單新增選項

`GrayboxHUD.DrawPauseOverlay` 既有 `減少畫面晃動 [V]` 旁邊新增一行：

```
螢幕特效：完整 / 簡化 [B]
```

- PlayerPrefs key `CrtFx`（照 `ReduceMotionPref` 的寫法）。
- **簡化** = 關交錯、關污損、關電壓呼吸，開機序列縮短到 0.15 s，HUD 只留外框與 REC（拿掉 POST 與訊號格）。

## 6. 訊號源與過場（選單、地圖預覽、開始遊戲）

「螢幕」這個概念只有在**任何時候畫面上的東西都經過同一台 CRT** 時才成立。目前不是：

| 階段 | 畫面上是什麼 | 現在有沒有 CRT | 問題 |
| --- | --- | --- | --- |
| `ModeSelect` | 沒有任何相機 → 黑底 + IMGUI 選單 | **沒有** | 選單像網頁，不像一台機器 |
| `MapPreview` | `MapView` 全螢幕俯視相機 | **沒有** | 切過去那一刻螢幕「破功」 |
| `Playing`、暫停、整理室、`Over` | 玩家相機 | 有 | — |
| 雙人出局後 | 觀戰相機 | 有 | — |

所以第一階段要把三種「訊號源」統一：

| 訊號源 | 相機 | CRT 強度 | 用在 |
| --- | --- | --- | --- |
| `Menu` | 新增 `MenuCamera`（純黑背景，`depth = -10`） | 完整 | `ModeSelect` |
| `Map` | 既有 `MapView` 全螢幕 | **降級版**（曲率 0.02、無掃描線、無污損、無交錯） | `MapPreview` |
| `Player` | 玩家／觀戰相機 | 完整 | 其餘全部 |

- `MenuCamera` 只在沒有其他相機時開啟。它的內容是純黑，用途不是畫面，是**讓 CRT 有東西可以渲染**。選單文字照舊用 IMGUI 疊在上面。
- 地圖用降級版有理由：操作員切到「地圖頻道」，那是另一路比較乾淨的訊號。掃描線與暗角不該讓俯視圖難讀。
- 三種訊號源各有一個 `CrtScreen`。切換時把電源與失鎖狀態交接給下一個，看起來才像**同一台機器換了輸入**，而不是三台不同的螢幕。

### 6.1 過場表

```
啟動
  Menu 暖機 0.45s ──► 選單（STANDBY）

選人數 ──► 地圖預覽
  Menu 失鎖 0.12s ──► 切 Map ──► 重新鎖定 0.18s

開始遊戲
  Map 收束 0.20s ──► 黑 0.10s ──► Player 暖機 0.45s ──► 自檢 0.9s ──► 正常 HUD

換層（整理室 ──► 下一層）
  Player 收束 0.32s ──► Player 暖機 0.45s ──► 自檢 0.9s

出局（單人全畫面／雙人該半邊）
  Player 收束 0.32s ──► 停在細亮線 + NO SIGNAL

回選單
  Player 收束 0.32s ──► Menu 暖機 0.45s
```

- 全部時間都放 `CrtTuning`，可調。
- 「螢幕特效：簡化」把所有時序乘 0.33（暖機 0.15 s、收束 0.10 s）。
- 過場期間**輸入照常**，不為了動畫鎖操作。暖機時畫面是逐步展開的，不是全黑等 0.45 秒。
- 開始遊戲的總過場 0.75 秒，其中前 0.30 秒是地圖收束與黑場；這一段正好讓玩家「從俯瞰切回眼睛」。

### 6.2 選單也要有裝置感

`MatchController` 自己畫選單（`MatchController.OnGUI`），不是 `GrayboxHUD`。所以：

- 把機身外框抽成 `TacticalUI.DrawDeviceFrame(Rect)`，`GrayboxHUD`（每半邊）與 `MatchController`（全螢幕）共用。
- 選單版本資訊角：左上 `● REC`、右上 `STANDBY`（取代頻道）、左下型號標，時間碼顯示 `--:--:--:--`。
- 標題維持 `HIDE - N - SEEK`，副標下方加一行 `// 終端待機 · 等待操作員 //`。

### 6.3 刻意不做

- 不做「BIOS 文字跑滿螢幕」的假開機。太花，也拖慢重玩節奏。
- 不做選單專屬的 shader。

## 7. 共用架構

三個圖層（shader、HUD、選單）需要看同一個真相，否則會出現「畫面熄了但 HUD 還亮著」。

```
Core（純 C#，照 CameraBob 的前例放這裡，EditMode 可測）
  ├─ CrtPowerCurve ── 純數學：時間 → { Beam, Collapse, Afterglow, LineY }
  └─ CrtScreen ────── 一台螢幕的完整狀態（純類別，非 MonoBehaviour）
        Phase / Frame / SyncLoss / ViewPitch / Simplified / Reduced
        WarmUp() / BeginCollapse() / SwitchIn() / Tick(dt) / Clear()

Runtime
  ├─ 三個擁有者
  │     MenuScreen    全畫面一個（ModeSelect）
  │     MapScreen     全畫面一個（MapPreview，降級版）
  │     PlayerScreen  每個 PlayerRig 一個；觀戰相機共用自己 rig 的那個
  │
  ├─ RetroIndustrialCameraEffect ── 每幀讀「自己掛的那台」→ 送 shader
  └─ GrayboxHUD / MatchController ── 讀同一台 → POST、REC、NO SIGNAL、HUD 淡入
```

- **個人事件只動一台**：出局只收束該玩家的 `PlayerScreen`，雙人時隊友那半邊不受影響。
- **樓層級事件廣播**：換層與開局通知所有 `PlayerScreen`；回選單切回 `MenuScreen`。
- `CrtScreen.Enabled`（static，預設 true）供 PlayMode 關閉，避免開機黑畫面讓既有畫面斷言不穩。
- `CrtScreen` 不碰規則，`PlayerRig.Screen` 只是外觀欄位（D-039）。

## 8. 參數表（起點值）

| Shader | 預設 | 範圍 | 說明 |
| --- | --- | --- | --- |
| `_PowerOn` | 1.0 | 0–1 | 電子束亮度包絡，0 = 全黑 |
| `_PowerLineY` | 0.5 | 0–1 | 收束線位置 |
| `_PowerCollapse` | 0.0 | 0–1 | 0 正常，1 壓成一條線 |
| `_Afterglow` | 0.0 | 0–1 | 關機殘光 |
| `_HousingGrain` | 0.35 | 0–1 | 外殼雜訊強度 |
| `_GlassThickness` | 0.022 | 0–0.06 | 內緣玻璃暗帶寬（UV 單位） |
| `_GlareDrift` | 1.0 | 0–1 | 反光漂移幅度 |
| `_SecondGlare` | 0.25 | 0–1 | 次光暈強度 |
| `_Grime` | 0.045 | 0–0.12 | 表面污損 |
| `_SyncLoss` | 0.0 | 0–1 | 失鎖程度 |
| `_PowerBreath` | 0.012 | 0–0.03 | 電壓呼吸幅度 |
| `_Interlace` | 0.0 | 0–0.18 | 交錯衰減（預設關） |

`CrtTuning`（Runtime 純欄位類別，照 `CameraBobTuning` 的寫法）收 C# 端時序：

| 欄位 | 預設 | 說明 |
| --- | --- | --- |
| `WarmUpSeconds` | 0.45 | 電子束展開 |
| `CollapseSeconds` | 0.32 | 收束熄滅 |
| `AfterglowSeconds` | 0.35 | 殘光 |
| `PostSeconds` | 0.9 | 開機自檢文字 |
| `NumberRollSeconds` | 0.15 | HUD 數值滾動 |
| `SwitchSeconds` | 0.18 | 訊號源重新鎖定（Menu → Map） |
| `StartBlackSeconds` | 0.10 | 開始遊戲時的黑場 |
| `SimplifiedScale` | 0.33 | 「簡化」模式對所有時序的乘數 |

地圖訊號源的降級值：`Curvature = 0.02`、`ScanlineDarkness = 0`、`PhosphorMask = 0`、`Grime = 0`、`Interlace = 0`、`Vignette = 0.2`。

## 9. 效能預算

- 新增通道**不增加 texture tap**：外殼、玻璃、污損、反光、失鎖全部是程序化與 UV 位移。
- HUD 掃描線是 1×4 貼圖，每半邊一次 quad；外框是十幾個 `GUI.DrawTexture`，與現有 `DrawGlassPanel` 同量級。
- 驗收時量一次：1080p 雙人分割、全部開啟，記到 `Logs/`；低於 60 fps 就先把交錯與污損預設關掉。

## 10. 無障礙

- `減少畫面晃動`（V）開啟時：交錯固定 0、電壓呼吸減半、失鎖的滾動幅度減半、開機序列縮到 0.15 s。
- 「螢幕特效：簡化」（B）另開一檔，給不暈但覺得太花的玩家。
- 兩個設定都存 PlayerPrefs，重開遊戲保留。

## 11. 驗收標準

1. 啟動、進場與換層看得到電子束展開；出局看得到收束熄滅與殘光。
2. 選單畫面也是這台螢幕：有機身外框、`● REC`、`STANDBY`，背景不是死黑而是暗下來的 CRT。
3. 選人數時看得到失鎖 → 地圖 → 重新鎖定的切換；地圖本身乾淨可讀（無掃描線、無污損）。
4. 邊框不是死黑：看得到厚玻璃內緣、四顆螺絲、右下銘牌。
5. 反光會緩慢漂移，亮畫面時更明顯。
6. HUD 有機身外框、REC 紅點、時間碼、頻道與訊號格。
7. 換層開頭有 `SYS OK / CAM 01 / LINK`，0.9 s 後正常 HUD 淡入。
8. 切到「螢幕特效：簡化」後，花俏效果消失、過場變快，只剩外框與 REC。
9. 雙人分割時兩半邊各自獨立：一人出局只熄他那半邊，隊友那半邊照常跑。
10. 過場期間操作不被鎖住（可移動、可按鍵）。
11. EditMode `CrtPowerCurveTests`、`CrtScreenTests` 綠；既有 EditMode / PlayMode 測試全綠。
12. 1080p 雙人分割全開 ≥ 60 fps。

## 12. 測試矩陣

| 層級 | 測試 | 內容 |
| --- | --- | --- |
| EditMode | `CrtPowerCurveTests` | 暖機端點 0→1、單調、overshoot 上限；collapse 端點 1→0；afterglow 非負且遞減 |
| EditMode | `CrtScreenTests` | 狀態機轉移（On→Collapse→Off）；換層廣播給所有 `PlayerScreen`；出局只動單一 rig；訊號源切換（Menu→Map→Player）；`Enabled=false` 時全部無效 |
| PlayMode | `CrtPowerPlayTests` | `OnPlayerDown` 後該 rig 進入 Collapse、另一 rig 不受影響；`SetReady` 後回到 On；`BackToMenu` 後 `MenuScreen` 暖機 |
| PlayMode | `CrtSignalSourcePlayTests` | `ModeSelect` 時 `MenuCamera` 開啟且帶效果；`MapPreview` 時地圖相機帶降級效果；`Playing` 時只剩玩家相機 |
| 視覺 | 新增 `CaptureScreenFx`（Editor） | 照 `CaptureOniInGame` 的寫法，輸出到臨時資料夾（不可寫進 `Assets/`），人工比對選單／地圖／遊戲三態 |

## 13. 施工順序（六個 commit）

1. **純邏輯**：Core `CrtPowerCurve` + Core `CrtScreen` + EditMode `CrtScreenTests`。不改變任何畫面。
2. **訊號源**：`MenuCamera`、地圖相機掛效果、訊號源切換與過場時序；`CrtScreen.Enabled` 接進 `PlayModeSetUp`。
3. **shader**：電源時序（A1）、外殼與玻璃厚度（A2）、動態反光與污損（A3）、失鎖（A4）、呼吸與交錯（A5）。
4. **HUD**：機身外框（B1）、資訊角（B2）、POST（B3）、數值滾動（B4）、暫停選項（B5）；外框同時給 `MatchController` 的選單用。
5. **選單與過場整合**：選單的 `STANDBY` 資訊角、`NO SIGNAL` 待機畫面、開始遊戲與換層的實際銜接。
6. **驗收**：截圖、參數調校、效能量測、`CaptureScreenFx` 工具。

每一步都可以停下來試玩：第 1 步沒有視覺變化，第 2 步看得到訊號源切換，第 3 步只看畫面，第 4 步只看 UI，第 5 步看流程。

## 14. 第二階段預留（暫緩）

以下兩項**不在本階段實作**，但第一階段要先把欄位留好，之後只換輸入來源、不動架構：

### 第二階段 · 玩法連動

- 訊號格與失鎖強度接「最近的鬼多遠」。
- 心跳時掃描線隨脈搏收縮（`PlayerHealth.IsCritical` 已有訊號）。
- 低體力時色彩流失、視野邊緣收窄。
- 被抓與拖行時訊號中斷（接 `PlayerGrab`）。

### 第二階段 · 鏡頭光學

- FOV 隨速度與恐懼推拉。
- 鏡頭呼吸、邊緣色差、動態焦點拉移。
- 閃光燈光暈（`TacticalFlashlight` 已有開關狀態）。

這兩項都會動到相機與規則接點，而且既有 PlayMode 有相機位置斷言，要單獨一輪處理。

## 15. 風險與取捨

| 風險 | 處理 |
| --- | --- |
| 暈眩（交錯 + 掃描線 + 分割畫面） | 交錯預設關；`減少畫面晃動` 一律壓低 |
| `MenuCamera` 多一台相機 | 只清成純黑、不畫任何物件（`cullingMask = 0`），成本近似一次 clear |
| 地圖加 CRT 後難讀 | 用降級版：無掃描線、無污損、低曲率、低暗角 |
| 過場太多造成不耐 | 全部時序集中 `CrtTuning`；「簡化」乘 0.33；出局與暫停不重播開機 |
| 選單與遊戲兩套 UI 走鐘 | 外框抽成 `TacticalUI.DrawDeviceFrame`，兩邊共用同一個函式 |
| IMGUI 每幀產生貼圖造成 GC | 所有程序化貼圖在 `TacticalUI` 快取，`OnGUI` 內不 new |
| 分割畫面 DPI 縮放寫死像素 | 一律用 `SplitScreen.PixelRect` 換算，不寫死 `Screen.width / 2` |
| 開機黑畫面讓既有測試不穩 | `CrtScreen.Enabled = false` 於 `PlayModeSetUp` |
| 邊框太亮搶戲 | 外殼亮度上限 0.03，只在暗場景辨識 |
| 開機動畫太長、干擾節奏 | 0.45 s；可被「簡化」縮到 0.15 s |
