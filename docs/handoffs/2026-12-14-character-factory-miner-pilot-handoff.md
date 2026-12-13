# Handoff：跨專案角色與動作工廠 & `gaunt_miner_v1` 實戰進度與動作流暢度改善建議

- **日期**：2026-12-14
- **分支**：`hide-n-seek-fork-20261213-0141-3c62f6a0`（已推送至 `origin` 並準備合併至 `main`）
- **Commit 範圍**：`89056cf` ～ `4f0f474`（含本 handoff）

---

## 1. 本分支已完成進度總覽

### 1.1 跨專案角色與動作工廠架構（Phase 1–3）
1. **設計規格與核心契約**：
   - 完成《跨專案角色與動作工廠設計規格書 v1.0》，定義 `canonical_humanoid_v1`（15 根核心骨 + 雙手 5 指 + Twist/Helper 骨）、`RigSpec`、`BoneMap` 與 `ROM` 評測規範。
   - 位置：`tools/character_factory/core/`
2. **Pipeline A（角色從 0 到 Unity，Station A1–A5）**：
   - `A1` 輸入閘門、`A2` 多視角分割編排、`A3` 有機四邊形重拓撲 / 多視角貼圖烘焙 / numpy PBR 後製、`A4` 骨架綁定與防塌陷權重引擎、`A5` 12 姿態 ROM 壓力測試閘門。
   - Unity 匯入端接通（`HeavyOni_v2` Shadow Canary 與 `GauntMiner_v1` Avatar/Prefab）。
   - 位置：`tools/character_factory/pipeline_a/`
3. **Pipeline B（動作一條龍，Station B1–B4 + BVH 穿模閘門）**：
   - `B1` 參考圖品質閘門、`B2` 多視角融合、`B3` canonical 動作解算、`B4` 動捕慣性/接地潤飾。
   - 新增全時間軸三角網格重疊稽核工具 [audit_clipping.py](../../tools/character_factory/pipeline_b/audit_clipping.py)，使用 `mathutils.bvhtree.BVHTree` 逐幀檢查武器/安全帽/前臂與軀幹/頭部/腿部的三角面重疊（硬性通過門檻 `overlap_frames == 0`）。
   - 將「延遲刀（慢刀）」節奏曲線與 Moving Hold 實戰規範沉澱至 [.agents/skills/character-anim-pipeline/references/combat_delayed_attack_guide.md](../../.agents/skills/character-anim-pipeline/references/combat_delayed_attack_guide.md)。

### 1.2 `gaunt_miner_v1` 端到端實戰成果
1. **Station A4 2-Pass 手臂貼合與武器尾端掛載（[assemble_miner_pilot.py](../../tools/character_factory/pipeline_a/assemble_miner_pilot.py)）**：
   - 修正 Meshy 原生 `-76°` 低垂手臂與 `-42°` A-Pose 骨架錯位（~30 cm 偏移）；Pass 1 先將網格 conform 至 `-42°`，Pass 2 再建立 `canonical_humanoid_v1` 骨架並綁定權重（`Hand_L`: 266 verts / `0.0122 m`、`Hand_R`: 198 verts / `0.0162 m`、`zero_weight_verts: 0`）。
   - 將 `Att_miner_sledgehammer` 以柄尾握持區（`0.04..0.10 * span`）正確裝載至 `Hand_R` 掌心。
2. **三組動作與驗證指標**：
   - **單手佝僂拖錘走路**（[author_miner_drag.py](../../tools/character_factory/pipeline_b/author_miner_drag.py)，60 幀）：修正 180° 倒反步態與骨盆上下起伏、加入骨盆／胸腔反向扭轉與對側擺臂 → BVH 稽核 **`0 / 60` 重疊（passed）**。
   - **雙手舉錘一般敲擊**（[author_miner_slam.py](../../tools/character_factory/pipeline_b/author_miner_slam.py)，58 幀）：尾端握持 + 動態左手滑移護手（`0.30 m -> 0.12 m`）+ 貼地敲擊（`-0.005 m`）+ 沉重撬起 → BVH 稽核 **`0 / 58` 重疊（passed）**。
   - **雙手舉錘延遲刀／慢刀**（[author_miner_slam.py](../../tools/character_factory/pipeline_b/author_miner_slam.py)，82 幀）：4 階段變速（極速起手 → 墊步 Moving Hold 微幅呼吸/下沉回彈/肌群微顫 → 二次蓄力動力鏈 → 爆發下揮）→ BVH 稽核 **`0 / 82` 重疊（passed）**。
   - 單元測試：`python3 -m pytest tools/character_factory/tests` → **`93 passed, 17 skipped`**。

### 1.3 本地產出路徑（依 `AGENTS.md` 不進 git / `Assets/`）
- `.blend` 與 `.fbx`：`/Users/appgongyong/Downloads/3d準備/gaunt_miner_v1/dist/`
- 四視角 MP4 預覽影片：`/Users/appgongyong/Downloads/hide-n-seek-videos/02_動作Demo/`
  - `gaunt_miner_v1_hunched_drag_4angles.mp4`
  - `gaunt_miner_v1_slam_normal_4angles.mp4`
  - `gaunt_miner_v1_slam_delayed_4angles.mp4`

---

## 2. 目前痛點：動作仍顯僵硬的原因與改善建議

雖然三組動作已達成 **0 穿模** 與 **關鍵姿勢／握柄幾何對齊**，但實際播放時仍可明顯感受到「機械感／僵硬感」。根本原因與建議解法如下（依投資報酬率由高到低排序）：

### 建議 A（最高 ROI）：改用「真實影片／3D 動捕驅動」取代純關鍵幀數學插值
- **問題根因**：目前 `author_miner_drag.py` 與 `author_miner_slam.py` 是人工定義少數關鍵姿勢（`4～10` 個 keyframe dict），再由 Python 逐幀進行 2-Bone IK 計算。人類真實發力時全身 15+ 關節之間有極細微的重心轉移與肌肉張力，純靠手寫座標難以模擬自然韻律。
- **建議作法**：
  - 將現有 Pipeline B 接上單目影片 3D 姿態估計（如 **WHAM / GVHMR / HybrIK**），直接輸入真人實拍或參考 Boss 慢刀影片（例如使用者提供的 YouTube 慢刀參考片），擷取骨盆位移與全身關節旋轉序列。
  - 保留本分支已建好的「基礎設施」作為**後處理管線**：
    1. `Hand_R` 尾端握柄約束 + `Hand_L` 滑移 IK（確保不脫手）；
    2. `B4` 接地鎖定與防滑步；
    3. `audit_clipping.py` 全時間軸 BVH 零穿模閘門（若動捕在該角色體型上擦邊穿模，只需做局部推離）。

### 建議 B：打破「全身同幀起停」—— 導入動力鏈相位差（Overlapping Action & Follow-Through）
- **問題根因**：在目前的 `_eval_timeline` 中，骨盆、脊椎、頭部與雙手共用同一組 `t_raw` 時間軸，導致所有部位「同時啟動、同時煞車」，看起來像機器人。
- **建議作法**（若繼續使用程式生成動畫）：
  1. **錯開各層級時間偏移（Phase Offset）**：
     - 下揮啟動時：`Pelvis` 領先 `0 幀` → `Spine_01..03` 滯後 `+2..+3 幀` → `Clavicle / UpperArm` 滯後 `+4 幀` → `Hand / Sledgehammer` 滯後 `+6 幀`（產生鞭打抽擊感）。
  2. **停止過衝回彈（Overshoot & Settle）**：
     - 在舉到高點（Col 2）或敲擊（Col 4）後，手腕與頭部多加 `3～5 幀` 的微幅慣性過衝與阻尼回彈，而非直接停死在目標角度。

### 建議 C：改用「球面圓弧軌跡 + 稀疏關鍵幀 + Graph Editor Bezier」而非逐幀硬烤 IK
- **問題根因**：
  1. 手掌目標點 `(hr_dx, hr_dy, hr_dz)` 目前在笛卡兒空間（XYZ）線性插值，兩點之間走的是**直線捷徑**而非以肩關節為圓心的**圓弧（Arc）**，揮舞重武器時會覺得手肘在「抽直」。
  2. 腳本在 `for f in range(n_frames)` 每一幀都插入 `keyframe_insert`，這會鎖死 Blender Graph Editor 的切線，失去原本 Bezier 曲線自然的加速度圓滑度。
- **建議作法**：
  - 以肩／胸中心建立球面座標 `(radius, azimuth, elevation)` 插值揮擊圓弧，再轉回世界座標求 IK。
  - 減少直接逐幀烘焙，或將烘焙後的曲線送入 `B4` 二階彈簧阻尼濾波器（Spring-Damper Post-Filter）平滑高頻折點，並特別強化關鍵幀前後的切線斜率對比。

### 建議 D：補足次級關節微動態（腳踝滾動、膝蓋緩衝、鎖骨呼吸）
- **目前缺少的細節**：
  - **步行／墊步時**：腳掌從離地到落地目前僅用簡單 `sin` 抬升，缺少「腳跟先觸地 → 腳踝吸收衝擊 → 腳掌滾動 → 腳尖蹬地推離」的重量感，且支撐腳膝蓋在著地後 `2～3 幀` 沒有微彎緩衝（Knee Cushion）。
  - **鎖骨與肩胛**：目前 `Clavicle_L/R` 僅被動跟隨 IK `clavicle_weight=0.35`，在蓄力拖行與舉錘瞬間缺乏主動聳肩／沉肩來表現 10 公斤級大錘的重量。

---

## 3. 後續接續與驗證指令

1. **驗證角色工廠測試套件**：
   ```bash
   python3 -m pytest tools/character_factory/tests
   ```
2. **驗證三組動作全時間軸 0 穿模**：
   ```bash
   /Applications/Blender.app/Contents/MacOS/Blender -b --python tools/character_factory/pipeline_b/audit_clipping.py -- \
     --fail-on-overlap \
     --blends \
       "/Users/appgongyong/Downloads/3d準備/gaunt_miner_v1/dist/gaunt_miner_v1_hunched_drag.blend" \
       "/Users/appgongyong/Downloads/3d準備/gaunt_miner_v1/dist/gaunt_miner_v1_slam_normal.blend" \
       "/Users/appgongyong/Downloads/3d準備/gaunt_miner_v1/dist/gaunt_miner_v1_slam_delayed.blend"
   ```
3. **工作樹備忘**：
   - `hide-n-seek-fork-20261213-0141-3c62f6a0` 工作樹中仍有先前並行開發遺留的未暫存 `Assets/Scripts/...` 與 `Assets/Tests/...`（室內結構相關檔案）；該批改動在 `main` 已有對應進度，請勿直接 `git add -A` 覆蓋。
