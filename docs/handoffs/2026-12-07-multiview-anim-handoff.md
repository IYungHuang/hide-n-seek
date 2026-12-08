# Handoff：連續動作多向圖 → Blender 細膩動作生成實驗

- 日期：2026-12-07
- 分支：`main`
- 參考圖目錄：`docs/handoffs/2026-12-07-multiview-anim/`（位於 `Assets/` 之外，Unity 不會匯入；6 張 `.jpg` 皆走 Git LFS，共約 810 KB）
- 目標：在本機（Mac + Blender 5.2+）實測 **「AI 連續動作多向正交分解圖 → Blender Python 兩骨 IK／世界空間關鍵幀解算＋曲線精修 → 同視角 3×5 矩陣並排自審與 `.mp4` 連續預覽」** 的可行性與細膩度上限，並建立可重用的參考圖轉動作管線。

---

## 1. 背景與核心結論（雲端討論定案）

1. **為什麼不靠「讓 LLM 大量看舞蹈圖／片背誦」**：
   - LLM 沒有跨對話權重記憶，且單靠視覺無法憑空手寫 60+ 根骨頭每秒 30 幀的精準四元數曲線（重心轉移、地面反作用力與微延遲差一點就會像機器人或滑步）。
2. **兩條真正能做出細膩動作的路線**：
   - **短動作／招牌關鍵姿（1–3 秒，4–10 個 Key Poses）**：**連續動作多向正交分解圖（本實驗）** → 在 Blender 用兩骨 IK（`tools/blender/anim_pipeline_lib.py`）精準鎖定各關鍵幀 3D 骨架、鎖腳防滑（Foot Locking）、加上加減速曲線與手腕／末端跟隨延遲（Follow-through），再渲染同角度分解圖逐格自審修正。
   - **長段細膩連舞（5–30 秒）**：**真實影片 → 雲端單目 3D 動捕（首推 [QuickMagic](https://www.quickmagic.ai/)，次推 [Rokoko Vision](https://www.rokoko.com/)，兩者皆免本機 CUDA 且有免費額度與 Mixamo FBX 匯出）** → 進本機 Blender 做鎖腳、保留頓點濾波、程序化手指補完與穿模檢查；必要時再搭配多向圖精修關鍵定格姿（Mocap + Keyframe Polish）。

---

## 2. 六張多向圖逐張評析與選用建議

測試動作：**披風英雄「深蹲蓄力 → 蹬地起跳 → 騰空拉拳 → 空中右重拳擊出 → 寬步落地收勢」（`0.00s → 0.75s`，3 列視角 × 5 欄關鍵幀）**。

### 首選主藍圖（明天本機直接用這張）
- **`docs/handoffs/2026-12-07-multiview-anim/grok_image_1796668598857.jpg`**
  ![首選主藍圖 grok_image_1796668598857](2026-12-07-multiview-anim/grok_image_1796668598857.jpg)
  - **入選原因**：
    1. **出拳手（右手）解剖與發力鏈唯一完全連貫**：`F3 (0.35s)` 真正畫出「右拳拉到右耳後方極限蓄力、左臂在前平衡、胸腔向右後扭開（肩髖反向扭轉）」→ `F4 (0.48s)` 右拳與右肩全力向前貫出、左手往後拉平衡 → `F5 (0.75s)` 寬步落地維持右拳延伸餘勢。
    2. **地面基準線與騰空拋物線最標準**：`F1` 雙腳貼線 → `F2` 腳尖剛離線 60° 爆發 → `F3` 最高點 → `F4` 前衝延伸 → `F5` 雙腳穩踏回地面線。
    3. **四肢關節零遮擋**：深色貼身服輪廓清楚，披風全程在身後飄動，沒有蓋住肩、肘、髖、膝。

### 次選輔助參考（補背部與橫向步幅）
- **`docs/handoffs/2026-12-07-multiview-anim/grok_image_1796668589210.jpg`**（第 3 列背面斜視角五格朝向一致，適合輔助對照骨盆與雙腿左右開合角）
- **`docs/handoffs/2026-12-07-multiview-anim/grok_image_1796668614364.jpg`**（`F1` 蹲姿與 `F5` 落地的正／側／背對齊乾淨，可輔助起始與收尾站姿）
- **`docs/handoffs/2026-12-07-multiview-anim/grok_image_1796668582966.jpg`**（備用：剪影乾淨，但 `F1` 正視右手張開、側視雙手握拳，且 `F3` 舉在前面的是左手）

### 應避開不用的兩張（附原因，避免本機對位踩坑）
- **`grok_image_1796668602230.jpg`**：第 2 列（側面）在 `F1–F3` 朝右跳，到 `F4–F5` 突然 180° 翻轉變成朝左打，左右手與前後腳會錯亂。
- **`grok_image_1796668611279.jpg`**：`F1` 上（左手前伸）、中（右手直指前方）、下（雙手收腰）三個視角完全是不同動作。

---

## 3. AI 多向圖的幾何盲點與 Blender 解算策略

### 發現的 AI 視角盲點
- 在全部 6 張圖的第 1 列（標示 `Front Orthographic 0°`）中：
  - `F1` 與 `F5` 確實是**正面朝向鏡頭（0°）**；
  - 但中間騰空的 `F2、F3、F4`，因為「往右飛身揮拳」在側面剪影最具張力，AI 自動把第 1 列也**偷轉成了跟第 2 列幾乎相同的右側視／斜側視**，並未畫出「拳頭正對鏡頭打過來」的正視縮短透視。

### Blender 實作解算策略（為什麼照樣能精準做出來）
1. **矢狀面（側面 Y-Z 平面）以 `8598857` 的第 2 列為唯一權威**：
   - 跳躍高度拋物線、骨盆前後位移、軀幹前傾角、大腿與小腿屈伸角、出拳延伸量（佔此動作 85% 資訊）直接從第 2 列量取。
2. **冠狀面／水平面（左右步幅 X 與肩髖扭轉 Yaw/Roll）由 `F1`、`F5` 正背面＋人體力學補齊**：
   - `F1`、`F5` 的雙腳左右開合寬度（約 1.4–1.6 倍肩寬）直接取自第 1 列正視與 `8589210` 第 3 列背視；
   - `F3` 蓄力時設定骨盆微朝前、胸椎／肩膀向右後旋轉（Yaw 約 `-35° ~ -45°`），右肘外展抬高；
   - `F4` 擊出時胸椎／右肩猛烈向前送出（Yaw 約 `+30° ~ +40°`），左肩與左肘向後拉平衡，形成鮮明的肩髖反向扭轉（Counter-rotation）。
3. **披風不靠手 K 關鍵幀**：
   - 身體骨架只對位人形關節；若測試角色帶披風，交給 Blender Cloth Simulation 或披風骨骼阻尼跟隨（Spring/Damped Track），自然會呈現圖中 `F2` 下垂拖曳 → `F3` 揚起 → `F4` 水平向後翻飛 → `F5` 上翻落下的物理慣性。

---

## 4. 五個關鍵幀（0.00s → 0.75s，30 fps 共 23–25 幀）解算規格表

以 30 fps（Frame 0 至 Frame 23，或留尾韻至 Frame 30）為基準：

| 欄位 | 時間 / 幀號 (30fps) | 階段 | 骨盆 (Hips) 與雙腳 | 軀幹與肩髖扭轉 | 右臂（主拳）與左臂（平衡） | 曲線節奏（細膩度關鍵） |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| **F1** | `0.00s` (`Frame 0`) | **深蹲蓄力** | 重心壓低（約站高 `68%`），雙腳寬步釘死地面（Foot Lock），膝蓋深彎 | 軀幹前傾約 `25°`，右肩略往後收 | 雙手握拳；右拳拉至右腰側後方蓄力，左拳在左胸前護衛平衡 | 起手短暫蓄壓（Ease-in 極短，準備爆發） |
| **F2** | `0.18s` (`Frame 5`) | **蹬地起跳** | 身體沿約 `55°–60°` 斜向上衝出；後腳（右腳或左支撐腳）踝關節完全蹬直、腳尖剛離地，另一膝往前上提 | 軀幹隨起跳方向斜向前上方延展 | 右拳開始沿體側往上提拉，左拳在胸前微收 | **急加速爆發（Steep slope）** |
| **F3** | `0.35s` (`Frame 10–11`) | **騰空最高點拉拳** | 骨盆達拋物線最高點（離地約 `0.55–0.70m`）；前腿屈膝上提、後腿向後延伸拉出流線弧度 | **胸腔向右後方大幅扭開（Yaw `-40°`）**，與朝前的骨盆形成滿弓張力 | **右拳拉至右耳側後方極限**（肘部抬高向後指）；左拳往前上方維持平衡 | 最高點微滯空蓄滿張力（1–2 幀緩頂峰，準備瞬間出拳） |
| **F4** | `0.48s` (`Frame 14–15`) | **空中重拳擊出** | 骨盆往前推進並開始微降；後腿完全向後蹬直與軀幹、右臂連成一條斜直線（Line of Action），前腿屈膝收於腹下 | **胸腔與右肩猛烈向前反轉送出（Yaw `+35°`）**，上身前傾約 `45°` | **右臂完全伸直向前貫出重拳**（拳高約與肩下巴齊）；左臂往左後方拉開反作用力平衡 | **3–4 幀內極速甩出**，並在 `Frame 15–16` 加 **1–2 幀微頓點（Hit-stop 延伸感）** |
| **F5** | `0.75s` (`Frame 22–23`，可緩衝至 `Frame 28`) | **落地緩衝收勢** | 前腳先觸地、雙腳寬步弓箭步踏回地面基準線（重新 Foot Lock），骨盆隨落地慣性下沉約 `8–10cm` 再回穩 | 胸腔維持右肩在前的出拳朝向，隨落地微下沉 | 右拳維持向前延伸餘勢（手腕與手臂在落地瞬間有 2 幀微震緩衝），左拳收於左腰後 | 觸地急煞＋骨盆下沉阻尼回彈（Overshoot & Settle，消除死板急停） |

---

## 5. 本機（Mac + Blender）實驗步驟

1. **拉取最新 `main` 與 LFS 圖片**：
   ```bash
   git pull --ff-only origin main
   git lfs pull
   ```
   確認 `docs/handoffs/2026-12-07-multiview-anim/grok_image_1796668598857.jpg` 為約 130 KB 的真實圖片而非 130 bytes 文字指標。
2. **建立獨立實驗腳本（不污染 `Assets/`）**：
   - 複用 `tools/blender/anim_pipeline_lib.py`（`inspect_scene_rig`、`bind_action_compat`、`aim_bone_chain_two_bone`、`set_pose_bone_world`、`capture_validation_views`）。
   - 測試目標骨架可直接借用 `~/Downloads/3d準備/` 裡的 `Survivor`（或任何標準 Mixamo 人形 `.blend` / `.fbx`），所有實驗輸出（`.blend`、對照圖 `.png`、預覽 `.mp4`）統一存放在 `/tmp/multiview_punch_test/` 或 `~/Downloads/3d準備/multiview_test/`，**不要放進 `Assets/`**。
3. **執行「擺姿 → 同視角 3×5 正交渲染 → 並排比對修正」迴圈**：
   - 在 Blender 用正交相機（Orthographic Camera）渲染出與 `grok_image_1796668598857.jpg` 相同排版的 `Front / Right-Side / Back-3/4` × `F1..F5` 合成檢視圖；
   - 與原圖並排檢查關節自然度（無手肘／膝蓋反折）、身體流線（Line of Action）與雙腳貼地高度，微調 1–2 輪；
   - 最後渲染一段 `30 fps` 側面＋斜角雙視窗 `.mp4` 動畫短片（含落地微沉 Overshoot 與出拳頓點），檢視真實動態細膩度。

---

## 6. 附錄：改良版多向圖生圖提示詞（修正正視圖偷轉側面問題）

之後若要再生成其他招式的多向圖，可在 Row 1 加上 **粗體那句強制正面縮短透視描述**，減少 AI 把中間幀偷轉成側面的機率：

```text
Technical 3D animation keyframe reference sheet, strict orthographic projection, zero perspective distortion, clean neutral light-gray studio background, thin shared horizontal ground baseline across each row.

Layout: A strict 3-row by 5-column grid matrix (15 figures total) showing a caped superhero performing a "leaping forward heavy right punch" sequence from left to right.
- Row 1 (Top row): Strict Front Orthographic View (0°) of frames 1 to 5 — IMPORTANT: in EVERY column F1 to F5, the character travels and punches straight toward the camera viewer (chest and face toward viewer, punching fist foreshortened straight at camera, never turned sideways).
- Row 2 (Middle row): Strict Right-Side Profile Orthographic View (90°, moving left to right) of frames 1 to 5, vertically aligned with Row 1.
- Row 3 (Bottom row): Strict Top-Down Overhead Orthographic View (looking straight down at head and shoulders) of frames 1 to 5, vertically aligned with Row 1 and Row 2 to show shoulder-hip counter-rotation.

Character design for clear rig tracking: Athletic superhero in a sleek form-fitting dark tactical bodysuit with subtle anatomical muscle and joint seam lines (shoulders, elbows, wrists, hips, knees, ankles clearly visible), wearing a crimson shoulder cape flowing behind without obscuring any limbs or joints. Consistent character scale across all 15 poses.

Columns left to right:
- F1 0.00s: Deep anticipation squat on ground line, right fist pulled back at hip, left arm forward.
- F2 0.18s: Explosive takeoff at 60 degrees, toes just leaving ground line, cape dragging down.
- F3 0.35s: Mid-air apex wind-up well above ground line, strong torso counter-rotation, right fist cocked by right ear, left knee raised.
- F4 0.48s: Airborne full-extension right cross punch, right shoulder driven forward, left arm pulled back, straight line of action.
- F5 0.75s: Wide low heroic landing stance back on ground line, knees bent absorbing impact, right fist holding follow-through.

Clean cel-shaded technical illustration, crisp dark outlines, no motion blur, no VFX, no overlapping figures.
```

---

## 7. 給本機桌面代理人的起手提示（明天可直接複製貼上）

```text
請先執行 `git pull --ff-only origin main && git lfs pull`，然後閱讀 `docs/handoffs/2026-12-07-multiview-anim-handoff.md`、`.agents/skills/character-anim-pipeline/SKILL.md`（或 lookup `character-anim-pipeline` skill）與 `tools/blender/anim_pipeline_lib.py`。

我們要做一個不污染 `Assets/` 的本機 Blender 動作生成實驗（產物全放 `/tmp/multiview_punch_test/`）：
以 `docs/handoffs/2026-12-07-multiview-anim/grok_image_1796668598857.jpg` 為主藍圖（搭配 `grok_image_1796668589210.jpg` 背視角參考），載入本機現有的 Mixamo 人形角色（例如 `~/Downloads/3d準備/` 下的 Survivor），照 handoff 第 4 節的 5 個關鍵幀規格（0.00s → 0.18s → 0.35s → 0.48s → 0.75s，含出拳極速甩出、1-2 幀延伸頓點與落地骨盆下沉緩衝回穩），用 headless Blender Python 解算全身動作，渲染出同排版的 3×5 多視角對照圖自審修正（最多 3 輪），最後輸出一支 30fps 的多視角 `.mp4` 預覽影片給我看效果。全程用繁體中文回報。
```
