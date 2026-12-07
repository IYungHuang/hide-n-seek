# N-TAP-E 主線換盒過場短片（`V-01`～`V-04`）製作手冊與完整提示詞

本文件記錄 **`V-01`～`V-04`**（`v2` 定案版）從關鍵幀生成、影片生成到後製劣化的**完整可重現流程與逐字提示詞**，方便日後若 API 配額不足時直接手動分段執行。

---

## 一、四階段標準工作流程（Keyframe-First + Deterministic Post-FX）

1. **階段 1｜關鍵幀鎖定（`gemini-nano-banana-2.1`，`16:9`、`2K`）**
   - 先用靜態關鍵幀鎖定空間構圖、機位、道具年代感與主角背影（**永不露正臉**），肉眼檢查無破字、無穿幫後才進影片生成。
   - **空間一致性法則（Master-Anchor Re-Angle）**：
     - 沈以恆書房統一配置：**左後＝黑色 VCR＋CRT 電視、右前＝老式米白電腦 CRT＋鍵鼠、最右角＝腳架攝影機**。所有書房畫面（`V-01`、`V-04`）皆錨定 `frag06_v2_keyframe.png`／`opening_v5_cam1_keyframe.png`。
     - 公寓門廳（`V-02`、`V-03`）皆以 `v02_v2_keyframe.png` 為 `CAM-05` 主錨點。
   ```sh
   gemini-api image "<KEYFRAME_PROMPT>" \
     -m gemini-nano-banana-2.1 \
     -i "<ANCHOR_IMAGE.png>" \
     --aspect-ratio 16:9 --image-size 2K \
     --out "<keyframe.png>"
   ```

2. **階段 2｜影片生成（`gemini-omni-1.2-flash`，`720p`、`--async`）**
   - 以定案關鍵幀為首幀（`-i`），使用 `--async` 送出任務取得 `VID_ID`，再用 `--resume` 下載成品。
   - 所有提示詞一律加上：`No dialogue. No voiceover. No music.`，並明確指定 2–3 種遠方外界環境音（雨聲、濕地車流起伏、遠方警笛／喇叭、模糊街頭聲響）。
   ```sh
   VID_ID=$(gemini-api video "<MOTION_PROMPT>" \
     -m gemini-omni-1.2-flash \
     -i "<keyframe.png>" \
     --aspect-ratio 16:9 --resolution 720p --async)
   gemini-api video --resume "$VID_ID" --out "<raw.mp4>"
   ```

3. **階段 3｜確定性監視器劣化、時間碼與環境混音（Python `PIL` + `numpy` + `ffmpeg`）**
   - **時間碼 OSD**：不在 AI 生成時硬寫時間碼，統一由後製腳本（`process_v01_v04_v2.py`）以 `Monaco.ttf` 繪製精準跳秒的 `CAM-01` / `CAM-02` / `CAM-05` OSD。
   - **統一 N-TAP-E 劣化管線**：
     - 降採樣柔化：`scale=854:480:flags=bilinear,scale=1280:720:flags=bilinear`
     - 低照度高 ISO 動態顆粒：`noise=alls=12:allf=t+u`
     - 微色度偏移：`rgbashift=rh=2:bh=-2`
     - 低飽和冷暗調：`eq=saturation=0.52:contrast=1.05`
   - **混音原則（務必保留原始外界環境音）**：保留 `gemini-omni` 原始影片的窗外雨聲、車流、遠方喇叭／警笛與關門聲（經 `highpass=f=110,lowpass=f=3200` 頻帶壓縮），再以 `amix=inputs=2:duration=first:normalize=0` 疊加低電平 60Hz 監視器底噪與緩慢起伏的遠方濕地車流底噪。
   - 最終輸出規格：`1280×720`、`24fps`、H.264（`-crf 24 -maxrate 8M -bufsize 16M`）、AAC `128k`。

4. **階段 4｜整合進 Unity（定案後執行）**
   - 將核可的 MP4 放入 `Assets/StreamingAssets/Videos/`（已由 `.gitattributes` 設定 Git LFS `*.mp4`），於 [StoryVideoCatalog.cs](../../Assets/Scripts/Core/Story/StoryVideoCatalog.cs) 建立對應並重建 macOS app。

---

## 二、各支短片逐字提示詞與參數

### `V-01`｜第 1 盒拆紙袋：舊型手機靜音拍下矛盾報告（第 3 層通關）
- **空間錨點**：`-i frag06_v2_keyframe.png`（統一書房配置：`CAM-02` 書架針孔＋右前方關機老電腦 CRT）
- **關鍵幀提示詞（`v01_v2_keyframe.png`）**：
  > Hidden pinhole surveillance camera (CAM-02) peering between dark book spines on the right wooden bookshelf, strictly preserving the unified study room layout from the reference image: rainy blinds window on the left, black VCR with powered-off CRT TV stacked at back-left, powered-off dark beige CRT computer monitor with keyboard and mouse on the right, idle tripod camcorder at far right, battered Box 1 on far left desk, thick black VHS tapes, and dark olive-grey jacketed man seen strictly from behind (back of head and shoulders only, ZERO face visible). Spread on the desk in front of him are two faded 1965 printed tabular forms side by side (clean abstract grey grid lines, NO gibberish text, NO Chinese text) and a yellowed newspaper clipping. His right hand holds a plain, compact, dark older-style smartphone vertically in ONE hand aimed downward over the two forms (NOT a wide modern flagship phone), its dim screen casting a faint glow on the paper. Low-light surveillance aesthetic, NO timestamp text overlay.
- **影片動態提示詞（`v01_v2_raw.mp4`）**：
  > Strictly locked-off bookshelf pinhole camera, zero camera movement. Seen strictly from behind (zero face), the man holds the compact dark phone steadily in one hand over the two side-by-side 1965 forms; around 2.5 seconds the phone screen gives a brief silent white flash as he takes the photo (NO loud camera shutter click), he pauses a moment looking down at the forms, then lowers the phone as its screen goes dark. Rain falls outside the blinds on the left. No dialogue. No voiceover. No music. Low-fi hidden surveillance mic recording quiet apartment 60Hz hum, steady rain on window glass, distant passing wet-road cars fading in and out, and one faint far-off European two-tone siren in the distance.
- **後製與音效**：裁切 `7.5s`，左上角疊加 `CAM-02 02:18:10..17`；**無手機快門聲**（僅靠螢幕微閃示意拍照），保留原始雨夜車流與遠方警笛聲並混入 60Hz 監視器底噪。

---

### `V-02`｜第 2 盒寄達：公寓大廳舊信箱下方（第 4 層開始）
- **空間錨點**：無（建立公寓門廳主錨點 `CAM-05`）
- **關鍵幀提示詞（`v02_v2_keyframe.png`）**：
  > High-angle locked-off lobby surveillance camera (CAM-05) inside a grim, dimly lit Eastern European apartment building entrance vestibule at night. Peeling damp plaster walls, flickering cold overhead stairwell bulb, dark frosted-glass entrance door leading to a wet night street in background. Mounted on the left wall is a row of rusted dark-green/grey metal apartment mailboxes; resting firmly on the dusty concrete floor and low wooden parcel ledge directly beneath the mailboxes (NOT floating or jammed inside a thin mail slot) sits a battered, faded brown cardboard parcel box sealed with yellowed tape and rough messy black-marker scrawled lines and a hand-drawn 2 (NO Chinese text, NO readable sender address, NO bright colors). Low-light CCTV grain, cold desaturated shadows, NO timestamp text overlay.
- **影片動態提示詞（`v02_v2_raw.mp4`）**：
  > Strictly locked-off high-angle lobby CCTV camera, zero camera movement. Inside the empty dim vestibule, the cold overhead bulb flickers softly twice; faint shadows from passing headlights outside sweep briefly across the frosted-glass door; the battered 2 parcel box sits untouched on the floor beneath the mailboxes. No dialogue. No voiceover. No music. Low-fi hallway CCTV mic recording 60Hz fluorescent hum, muffled night rain and wet-road traffic outside the street door, a faint distant car horn, and a heavy stairwell door thudding shut far upstairs.
- **後製與音效**：裁切 `7.5s`，左上角疊加 `CAM-05 21:42:05..12`，保留門外濕地車流、遠方喇叭與遠處關門悶響，混入 60Hz 日光燈底噪。

---

### `V-03`｜第 3 盒寄達：空白包裹、門外退離背影（第 7 層開始）
- **空間錨點**：`-i v02_v2_keyframe.png`（嚴格鎖定與 `V-02` 同一公寓門廳與 `CAM-05` 機位）
- **關鍵幀提示詞（`v03_v2_keyframe.png`）**：
  > Exact same grim apartment lobby vestibule, rusted metal mailbox bank, peeling plaster walls, and CAM-05 high-angle camera position as the reference image, later at night and slightly dimmer. Resting firmly on the concrete floor directly beneath the mailboxes is a weathered brown cardboard parcel box with a completely blank top and side surfaces (NO stamps, NO postmark, NO marker numbers, NO markings at all, just plain worn cardboard and yellowed tape). In the background, the heavy frosted-glass entrance door is pushed halfway open OUTWARD toward the dark wet street, with only the dark retreating back and shoulder silhouette of someone slipping OUT into the night street (strictly facing away, leaving the building, zero face visible). NO timestamp text overlay.
- **影片動態提示詞（`v03_v2_raw.mp4`）**：
  > Strictly locked-off high-angle lobby CCTV camera, zero camera movement. Right at the start, the dark retreating silhouette in the background finishes stepping OUT through the open entrance door into the dark wet street and disappears out of sight; the heavy frosted-glass entrance door slowly swings shut on its spring closer and latches firmly; the weathered blank cardboard parcel box remains untouched on the floor beneath the mailboxes. No dialogue. No voiceover. No music. Low-fi hallway CCTV mic recording receding footsteps outside on wet pavement, the heavy entrance door swinging closed and latching shut, distant muffled night traffic, and a faint distant street shout or horn fading away.
- **後製與音效**：裁切 `7.5s`，左上角疊加 `CAM-05 23:51:18..25`，保留門外濕地腳步聲、大門回彈上鎖聲與遠處街頭車流／叫喊，混入 60Hz 底噪。

---

### `V-04`｜第 4 盒寄達：陳舊卻工整的紙箱直放書桌、無人空房（第 10 層開始）
- **空間錨點**：`-i opening_v5_cam1_keyframe.png -i frag06_v2_keyframe.png`（統一書房配置：`CAM-01` 高角＋關機電腦 CRT）
- **關鍵幀提示詞（`v04_v2_keyframe.png`）**：
  > High-corner CAM-01 study room surveillance view combining the exact unified room from the reference images: rainy blinds window on left, dark wooden desk, black VCR with powered-off CRT TV stacked at back-center, powered-off dark beige CRT computer monitor with keyboard and mouse on the right desk return beside the idle tripod camcorder, and right wooden bookshelf. The room is completely EMPTY (no person anywhere, wooden chair pushed slightly back and empty). Sitting on the left-center of the wooden desk beside the VCR and CRT is a weathered, faded, slightly creased old brown cardboard parcel box (same aged matte cardboard tone as the room, NOT brand new or glossy) sealed with eerily neat, symmetrical yellowed tape and an unusually neat black-marker 4 on its side. Dim cold streetlight through rainy blinds, tiny standby LED on VCR, eerie stillness. NO Chinese text, NO timestamp text overlay.
- **影片動態提示詞（`v04_v2_raw.mp4`）**：
  > Strictly locked-off high-corner study room CCTV camera, zero camera movement. The study room is completely empty and still; rain falls against the dark blinds on the left as distant passing car headlights cast a slow faint glow across the blinds and empty chair; the weathered yet eerily neat 4 cardboard box sits untouched beside the VCR/CRT and powered-off PC monitor. No dialogue. No voiceover. No music. Low-fi surveillance mic recording 60Hz standby hum, rain on glass, distant wet-road traffic swelling and fading, and a faint distant European siren.
- **後製與音效**：裁切 `7.5s`，左上角疊加 `CAM-01 03:07:40..47`，保留窗外雨聲、車流起伏與遠方警笛，混入 60Hz 待機底噪。
