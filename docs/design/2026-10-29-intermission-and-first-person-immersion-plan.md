# 戰術迷宮：過關戰備整理室與第一人稱沉浸系統規劃暨交接文檔

本文件為後續開發 Agent 執行**「過關戰備整理室（Intermission Hub）」**與**「第一人稱沉浸系統（呼吸、步態晃動、手部與互動動作）」**的詳細架構、實作規範、檔案清單與驗收合約。

---

## 目錄
1. [架構總覽與設計目標](#一架構總覽與設計目標)
2. [Work Package 1：過關戰備整理室 (Intermission Hub)](#二work-package-1過關戰備整理室-intermission-hub)
3. [Work Package 2：第一人稱程序化鏡頭動態 (Procedural Camera Bob & Breathing)](#三work-package-2第一人稱程序化鏡頭動態-procedural-camera-bob--breathing)
4. [Work Package 3：第一人稱手部模型與互動狀態機 (Viewmodel & Arms Interaction)](#四work-package-3第一人稱手部模型與互動狀態機-viewmodel--arms-interaction)
5. [實作排程與依賴關係 (Roadmap & Dependencies)](#五實作排程與依賴關係-roadmap--dependencies)
6. [驗收標準與測試矩陣 (Acceptance Criteria & Tests)](#六驗收標準與測試矩陣-acceptance-criteria--tests)
7. [給接手 Agent 的注意事項 (Agent Guidelines)](#七給接手-agent-的注意事項-agent-guidelines)

---

## 一、架構總覽與設計目標

### 1.1 核心痛點解決
- **現狀問題 A（過關節奏割裂）**：目前玩家成功解鎖逃脫門後，直接彈出 3 選 1 卡牌，選完立即強行推進下一層預覽。缺乏生存恐怖遊戲至關重要的「逃脫後的喘息安全感」、「戰利品盤點」與「進入下一層前的策略整備空間」。
- **現狀問題 B（第一人稱沉浸缺失）**：玩家目前為剛性膠囊攝影機，移動時缺乏人體關節的步態顛簸、體力消耗後的呼吸起伏，且視野中沒有雙手，無法直觀看到手持手電筒、開鎖髮夾、門禁卡與推門/搖曲柄的動作反饋。

### 1.2 系統狀態轉移圖

```mermaid
stateDiagram-v2
    [*] --> ModeSelect
    ModeSelect --> MapPreview
    MapPreview --> Playing: 出發準備完成
    Playing --> Down: HP 歸零 (被抓/地刺)
    Down --> [*]: 重新開始
    Playing --> IntermissionHub: 出口開鎖逃脫成功
    
    state IntermissionHub {
        [*] --> Debriefing: 戰績與物資盤點
        Debriefing --> TacticalLoadout: 4格背包順序整理 / 鑰匙袋
        TacticalLoadout --> PerkSelection: 裝載戰術模組 / Synergy檢視
        PerkSelection --> ReadyToAdvance: 傷口包紮確認 / 啟動電梯
    }
    
    IntermissionHub --> MapPreview: 進入下一層 (Floor N+1)
```

---

## 二、Work Package 1：過關戰備整理室 (Intermission Hub)

### 2.1 狀態流程變更 (`MatchFlow.cs` & `GrayboxGame.cs`)
在 [`Assets/Scripts/Core/Progression/MatchFlow.cs`](file:///Users/appgongyong/hide-n-seek/Assets/Scripts/Core/Progression/MatchFlow.cs) 新增狀態：
```csharp
public enum MatchStage
{
    ModeSelect = 0,
    MapPreview = 1,
    Playing = 2,
    Intermission = 3, // 新增：過關戰備整理室
    Over = 4
}
```
- **進入時機**：玩家逃脫（`ExitGate` 逃離動畫結束）時觸發。
- **離開時機**：玩家點擊「確認出發（Ready）」後，遞增 `Run.CurrentFloor`，產生下一層迷宮並進入 `MapPreview`。

### 2.2 整理室四大功能模組
在 [`Assets/Scripts/Runtime/GrayboxHUD.cs`](file:///Users/appgongyong/hide-n-seek/Assets/Scripts/Runtime/GrayboxHUD.cs) 實作 `DrawIntermissionScreen()`：

1. **生還戰報面板 (Debriefing Report)**：
   - 統計指標：逃脫耗時、遭鬼追逐次數、觸發地刺次數、搜集道具總數。
   - 戰術評級：計算 S / A / B 評級，給予成就感回饋。
2. **戰術背包整頓 (Tactical Loadout)**：
   - 第 1 層通關後正式解鎖「4 格戰術武裝帶」。
   - **快捷槽位拖曳/點擊重排**：允許玩家交換快捷鍵 `[1]`, `[2]`, `[3]`, `[4]` 上的道具（例如：將萬用開鎖工具換至 1 號槽，以利逃脫時秒切）。
   - **任務鑰匙袋 (Key Pouch)**：專區列出已持有的通關關鍵物品（藍色/紅色門禁卡、手搖曲柄、保險絲、髮夾存量）。
3. **被動模組裝載台 (Perk Station)**：
   - 原有的 3 選 1 卡牌選單嵌入於右側。
   - **裝載預覽**：點擊卡牌時即時展示加成與現有模組的聯動（Synergy），例如「地刺安全時間 +3s」與「防爆門免保險絲」。
4. **醫療與狀態確認 (Medical Recovery)**：
   - 檢視生命值與傷勢（`PlayerStamina.InjuryCount`）。若有醫療卡或急救包，可在此手動包紮，清除傷勢帶來的體力上限懲罰。
5. **啟動電梯（Ready & Advance）**：
   - 按下「出發準備就緒 [Space]」，播放重工業氣閥與齒輪音效，前進至下一層。

---

## 三、Work Package 2：第一人稱程序化鏡頭動態 (Procedural Camera Bob & Breathing)

本功能為純程序化實作，**不需要外部模型資產即可立即產生極致的第一人稱沉浸感**。

### 3.1 獨立元件設計：`PlayerCameraBob.cs`
- 掛載於 `PlayerRig` 底下，直接作用於 `Camera.transform` 的本機座標與旋轉。

### 3.2 數學曲線與物理參數

```mermaid
flowchart TD
    Gait[當前移動步態與狀態] -->|速度與體力| Controller[PlayerController]
    Controller -->|實際平面速度| BobEngine[PlayerCameraBob 曲線計算]
    
    BobEngine --> Idle["靜止：正弦波呼吸起伏 (Freq: 0.25Hz ~ 0.8Hz)"]
    BobEngine --> Walk["行走：李薩如 8 字形曲線 (Figure-8 Lissajous)"]
    BobEngine --> Sprint["衝刺：強烈雙向震盪 + 著地微頓挫 (Footstep Impact)"]
    BobEngine --> Slide["滑剷：視角急降 (Y: 0.55m) + 俯仰微震 + 起身回彈"]
    BobEngine --> Lean["轉向慣性：滑鼠快速旋轉時的阻尼延遲與平移側傾 (Roll 1.5°)"]
    
    Idle --> FinalBlend[平滑阻尼疊加]
    Walk --> FinalBlend
    Sprint --> FinalBlend
    Slide --> FinalBlend
    Lean --> FinalBlend
    FinalBlend --> Output["輸出至 Cam.transform (LocalPos & LocalRot)"]
```

#### 具體運動曲線方程式：
1. **靜止呼吸 (Breathing Idle)**：
   $$\Delta y = A_{\text{idle}} \cdot \sin(2\pi f_{\text{breath}} t)$$
   - 平常狀態：$f = 0.25\,\text{Hz}, A = 0.012\,\text{m}$。
   - 體力耗盡或心率高時：$f = 0.75\,\text{Hz}, A = 0.025\,\text{m}$，伴隨輕微 Roll 晃動。
2. **行走與跑步步態 (Lissajous Figure-8 Headbob)**：
   $$\Delta x = A_x \cdot \cos(2\pi f_{\text{stride}} t)$$
   $$\Delta y = A_y \cdot \sin(4\pi f_{\text{stride}} t)$$
   - 行走：$f_{\text{stride}} \approx 1.8\,\text{Hz}, A_x = 0.02\,\text{m}, A_y = 0.015\,\text{m}$。
   - 衝刺：$f_{\text{stride}} \approx 2.8\,\text{Hz}, A_x = 0.045\,\text{m}, A_y = 0.035\,\text{m}$，腳步觸地點加入向下的微型衝量衰減。
3. **視角旋轉與平移側傾 (Inertia Sway & Tilt)**：
   - 當按住 A/D 橫向移動時，相機自動產生向移動方向的輕微側傾：$\text{Roll} = \text{clamp}(-v_x \cdot 0.8^\circ, -2.5^\circ, 2.5^\circ)$。
   - 滑鼠水平快速甩動時，視角帶有 0.05 秒彈簧延遲阻尼，模擬頸椎帶動頭部的物理慣性。

---

## 四、Work Package 3：第一人稱手部模型與互動狀態機 (Viewmodel & Arms Interaction)

### 4.1 手部模型架構（Viewmodel Pipeline）
- **獨立 Viewmodel 相機/圖層**：
  - 避免第一人稱手臂與手持道具穿模卡入牆面、門板或障礙物中。
  - 主相機負責渲染場景世界，Viewmodel 相機以專用圖層（如 `FirstPersonArms`）疊加渲染手部，並設定更緊湊的近平面（Near Clip = 0.01m）。
- **道具掛載點（Sockets）**：
  - `Socket_RightHand`：掛載戰術手電筒（金屬工業質感）、門禁卡、手搖曲柄。
  - `Socket_LeftHand`：開鎖時的扭力扳手、推門時的左掌。

### 4.2 動作狀態機（Arms Animator States）

| 狀態名稱 | 觸發條件 | 視覺表現描述 |
| :--- | :--- | :--- |
| **`Arms_Idle`** | 站立/靜止 | 雙手持物自然微屈於胸前，隨呼吸微幅沉浮 |
| **`Arms_Walk`** | 行走狀態 | 雙手前後有節奏微幅交替擺動 |
| **`Arms_Sprint`** | 衝刺狀態 | 手臂幅度加劇前後快速擺動，或戰術壓低前衝 |
| **`Arms_Slide`** | 進入滑行 | 左手向前撐地、右手持裝備緊貼身側平衡 |
| **`Arms_PushDoor`** | 觸碰推門 | 雙手自然前伸按住門板推開，隨門扇開啟後自然收回 |
| **`Arms_Crank`** | 操作捲門曲柄 | 雙手握持曲柄作順時針圓周搖動，帶有齒輪咬合頓挫感 |
| **`Arms_Lockpick`** | 逃脫門開鎖 | 視角微拉近，左手固定扭力扳手、右手持髮夾微動探針，解鎖成功瞬間手部彈開 |
| **`Arms_DamageFlinch`**| 受到傷害/驚嚇 | 雙手迅速向上抽搐護胸擋面，伴隨畫面微震 |

---

## 五、實作排程與依賴關係 (Roadmap & Dependencies)

```mermaid
flowchart LR
    subgraph Phase1["階段一：戰備整理室 (明天優先執行)"]
        P1_1["1.1 擴充 MatchFlow.Intermission 狀態"] --> P1_2["1.2 PlayerInventory 槽位交換 API"]
        P1_2 --> P1_3["1.3 GrayboxHUD 繪製 Intermission Hub 介面"]
        P1_3 --> P1_4["1.4 整合 PerkDraft 與傷勢包紮"]
    end
    
    subgraph Phase2["階段二：程序化相機動態 (接續實作)"]
        P2_1["2.1 建立 PlayerCameraBob 元件"] --> P2_2["2.2 串接走/跑/蹲/滑與呼吸參數"]
        P2_2 --> P2_3["2.3 實現轉向慣性阻尼與 A/D 傾角"]
    end
    
    subgraph Phase3["階段三：第一人稱手部與互動 (資產導入)"]
        P3_1["3.1 導入 Viewmodel 手臂模型與 Socket"] --> P3_2["3.2 建立 Animator 走跑滑狀態機"]
        P3_2 --> P3_3["3.3 綁定推門/曲柄/開鎖觸發事件"]
    end

    Phase1 --> Phase2
    Phase2 --> Phase3
```

---

## 六、驗收標準與測試矩陣 (Acceptance Criteria & Tests)

接手 Agent 實作完成後，必須滿足以下條件：

### 6.1 功能性驗收
1. **戰備整理室**：
   - [ ] 通關第 1 層後，不再直接跳轉地圖預覽，而是平滑進入【戰備整理室】。
   - [ ] 介面上清晰呈現生還指標統計（時間、追逐次數、地刺次數）。
   - [ ] 支援滑鼠點選/按鍵調整 4 格背包順序，且下一層出生時手上道具與設定順序一致。
   - [ ] 鑰匙袋完整顯示藍卡、紅卡、手搖曲柄與引信狀態。
   - [ ] 點選 Perk 後再點擊「出發準備就緒」，方才載入並進入下一層。
2. **第一人稱鏡頭動態**：
   - [ ] 靜止時有平順自然的呼吸起伏，體力用罄時呼吸明顯加速加深。
   - [ ] 行走時有李薩如 8 字形步態晃動，跑步時震盪頻率加快且帶衝擊頓挫。
   - [ ] 滑剷時鏡頭迅速貼地並微前俯，結束起身時平順過渡。
   - [ ] 快速轉向時無卡頓，轉角阻尼與 A/D 傾角舒適不暈眩。

### 6.2 自動化測試合約
1. **EditMode 測試**：
   - `MatchFlowTests.cs`：驗證 `Intermission` 狀態切換與流程循環。
   - `PlayerInventoryTests.cs`：測試背包快捷槽位互換（SwapSlots）邏輯。
2. **PlayMode 測試**：
   - `CameraBobTests.cs`：驗證靜止、行走、衝刺時相機 `localPosition` 偏移值符合預期範圍且無 NaN/無跳變。
   - `IntermissionFlowTests.cs`：驗證過關後進入整理室並成功推進至第 2 層。
3. **回歸測試指標**：
   - 現有 269 項 EditMode 與 225 項 PlayMode 測試維持 **100% 通過**。

---

## 七、給接手 Agent 的注意事項 (Agent Guidelines)

1. **Unity 架構規範**：
   - **禁止手動編輯 `Assets/Scenes/Graybox.unity`**！若有場景變更需求，修改 `GrayboxBootstrap.cs` 或 `GrayboxSceneBuilder.cs`，透過命令列執行 `GrayboxSceneBuilder.Build` 重建。
   - 任何改動後必須重新執行 `GrayboxMacBuilder.Build` 產出最新 `Builds/macOS/Hide-n-Seek.app`。
2. **效能與零記憶體配置 (Zero GC Alloc)**：
   - `PlayerCameraBob` 每幀於 `LateUpdate` 計算，避免在迴圈內宣告 `new Vector3` 或 LINQ，所有正弦波與阻尼計算使用純數值運算。
3. **分螢幕雙人模式相容**：
   - 鏡頭晃動與 UI 介面必須相容單人視窗與雙人分螢幕（`SplitScreen` 各佔半屏）的渲染規範。
4. **回報格式**：
   - 所有溝通與回覆一律採用**繁體中文 (Traditional Chinese)**。
