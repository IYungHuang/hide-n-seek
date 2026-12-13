# Handoff：Hunyuan3D 多視角產線、`RaincoatAlien_v1` 實戰進度與動作動捕（Mocap / MCP）接續計畫

- **日期**：2026-12-14
- **分支**：`main`
- **銜接前份文件**：[2026-12-14-character-factory-miner-pilot-handoff.md](./2026-12-14-character-factory-miner-pilot-handoff.md)

---

## 1. 今日已完成進度

### 1.1 設施道具與 `tools/prop_forge` 管線
1. **Unity `Assets/Resources/Terrain/` 新增與升級（PlayMode `24/24` 通過）**：
   - 程式化 + 正交 PBR 圖集：`WallBreakerSwitch.fbx`、`SeismographConsole.fbx`、`ExplosionProofLamp.fbx`、`SteelCabinet.fbx`
   - 修正 [render_export.py](../../tools/prop_forge/prop_forge/blender_core/render_export.py) `bake_space_transform=False`，解決多層 Empty 樞軸（如置物櫃門片、地震儀滾筒）二次旋轉錯位問題。
   - Hunyuan3D-2.1 生成並正規化平滑收錄：`RustedToolbox.fbx`、`EmergencyPAHorn.fbx`、`CRTMonitor.fbx`（對應 `TerrainArtCatalog.cs` 已掛載）。
2. **Colab 單圖道具筆記本（低記憶體三段式）**：
   - [3D.ipynb](https://colab.research.google.com/drive/1IRHBaSU-8mdvfnNrDE49ZxJcKdh6zD5L)（Drive ID: `1IRHBaSU-8mdvfnNrDE49ZxJcKdh6zD5L`）
   - 採用 `torch.load(mmap=True)`、`low_cpu_mem_usage=True` 與 `rembg → 幾何 → 貼圖` 分段釋放（`gc + cuda.empty_cache + malloc_trim`），解決 T4 12.7 GB 系統 RAM OOM 當機。

### 1.2 多視角角色／異形產線（Colab `Hunyuan3D-2mv` → `tools/character_factory`）
1. **Colab 多視角純幾何筆記本**：
   - [3D_MultiView.ipynb](https://colab.research.google.com/drive/1URsrKD4F_tsjwztjAvU8T2QX0Pvqx9OA)（Drive ID: `1URsrKD4F_tsjwztjAvU8T2QX0Pvqx9OA`）
   - 專跑 `tencent/Hunyuan3D-2mv`（`hunyuan3d-dit-v2-mv`），無須編譯 `custom_rasterizer` / `mesh_inpaint_processor.so`，免費 T4 即可運行。
2. **本機 CLI 接通**：
   - `prop-forge drive-generate-mv`（[cli.py](../../tools/prop_forge/prop_forge/cli.py)、[drive_queue.py](../../tools/prop_forge/prop_forge/drive_queue.py)）自動上傳 `front/left/back/right` 至 `inbox_mv/<name>/` 並輪詢 `outbox/<name>.glb`。
3. **Google Drive 佇列資料夾 ID（帳號 `bioideastw@gmail.com`）**：
   - `Hunyuan3D_Queue`: `17E_QkIcYe9Nzs__i7WZUuB59NLkQWboo`
   - `inbox`: `1mLg5xFaecOtpD2wlp2h6Iru88V7Hecgp`
   - `inbox_mv`: `1AoronmcTskhJemKJr75qb1pFEBYuuYIt`
   - `outbox`: `19OYCL9ZCG-lQNfscatXfDHFTvFqVZImK`
   - `done`: `1MvNdLhpZhzlNSehg4GoWzvv4uq3C3U1G`
   - `done_mv`: `1h_mLcj5qIgVajTCBGp0uDnnxgdIUjCfE`
4. **`RaincoatAlien_v1` 實戰試跑（輸出於 `~/Downloads/3d準備/raincoat_alien_v1/`，未進 Unity）**：
   - Station A3（`multiview_project_bake.py`）：100,000 面、`0` 非流形邊、四視角投影覆蓋率 `89.42%`。
   - Station A4（`build_a4_dist.py`）：`rig_passed: true`、`stored_zero_weight_vertices: 0`、`canonical_humanoid_v1` 骨架完成。
   - 測試動作：已升級為 2-Bone 解析腳部 IK + 四段式腳跟到腳尖滾動（`RaincoatAlien_v1_hunched_walk.fbx`），另發現手臂擺盪 `sin(ph)` 與 2-Bone IK 步態（`u=0` 腳跟著地、`cos` 相位）未對齊而產生**同手同腳**問題，更印證了明日應直接改接真人動捕／GVHMR。

---

## 2. 明日接續：免費動捕 / MCP 接入評估與優先順序

### 2.1 優先採用方案（依商用安全性與導入成本排序）

| 優先級 | 方案 / 專案 | 費用與授權 | 與 `hide-n-seek` 整合方式 | 解決痛點 |
|---|---|---|---|---|
| **P1（最穩最快）** | **免費商用動捕庫 + Unity Humanoid / Retarget**<br>• **Rokoko Free Assets**（263 組 FBX/BVH）<br>• **MoCap Online Free Sampler**<br>• **CMU MoCap Database**<br>• 可選裝 **HaD0Yun/unity-mcp-mixamo**（BSD-3） | 免費、可用於商業遊戲（Unity MCP 需自備 Adobe Mixamo `access_token`） | 放進 `~/Downloads/3d準備/mocap_lib/`，寫一層 `character_factory` Retarget 腳本對應到 `canonical_humanoid_v1`（或進 Unity 設 Humanoid 直接套用） | 立刻取得真人級自然走路、待機、潛行、轉身，零僵硬且無反機器人風險 |
| **P2（特殊動作／慢刀／異形步態）** | **squall01337/mixamo-llm-mocap**（**GVHMR + SMPL-X**） | 完全免費開源 | 照搬目前 Colab Drive 佇列模式，新建 **`Motion_GVHMR.ipynb`**（`inbox_vid/` → `outbox/*.fbx`），輸出直接過 `character_factory` `B4` 接地鎖定 + `audit_clipping.py` 0 穿模檢查 | 任何實拍、電影或 AI 生成短片（3～5 秒）都能直接抽出不滑步的 3D 骨架動畫 |
| **備選** | **Uthana MCP (`mcp.uthana.com`)** | Freemium（新帳號送 \$5 額度） | 雲端 Remote MCP 做 Text-to-Motion / Motion Stitching 匯出 FBX | 適合快速補少量過場或動作拼接 |

### 2.2 暫不採用／避坑清單
- **跳過 `V1xel/mixamo-mcp`**：透過 Playwright 自動操作 Adobe 網頁，容易觸發登入驗證與反機器人阻擋（違反穩健性原則）。
- **跳過 `kevindowling/blender_animation_mcp`**：其骨骼軸向偵測、IK 與 Contact Sheet 自審功能與現有 `tools/character_factory/` + `BlenderMCP` 重疊，多掛一層易衝突。
- **跳過 Bandai Namco Research Motion Dataset**：標明**非商用授權**，正式商業遊戲專案不採納以免版權風險。

---

## 3. 明日開工建議步驟

1. **先確認實測路線（二選一或並進）**：
   - **路線 1（快驗證）**：從 Rokoko Free / Mixamo 下載 2～3 組「緩慢潛行／駝背走路」FBX 放進 `~/Downloads/3d準備/mocap_lib/`，撰寫 `canonical_humanoid_v1` Retarget 腳本直接套用到 `RaincoatAlien_v1_A4.blend`，拍四視角 MP4 對比「真人動捕 vs. 程式 IK」。
   - **路線 2（影片轉動捕佇列）**：在 Google Drive 建立 `Motion_GVHMR.ipynb`（跑 GVHMR），搭配 `prop-forge` 影片上傳輪詢，實測丟一段參考走路影片自動產出 `RaincoatAlien_v1` 動畫。
2. **環境提醒**：
   - 本地 `main` 分支若累積多筆 commit，開工前可用 `git log --oneline origin/main..HEAD` 檢查並在合適時機 `git push origin main`。
   - 每次結束 Colab 測試務必「中斷連線並刪除執行階段」，避免消耗 GPU 計算單元。
