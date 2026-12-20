# 資產生成與 Token / 呼叫花費紀錄表（`N-TAP-E` / `Hide-n-Seek`）

> **建立日期**：2026-12-15  
> **記錄原則**：凡由 Agent 透過 `image-generator`（Nano Banana）生成之 3D 參考圖與無縫 PBR 建築材質貼圖，皆逐筆記錄**呼叫次數、失敗重試次數（HTTP 503 不計產出）、輸出解析度與預估 Token / 費用基準**。
>
> **估算基準**（依 Gemini Image / Nano Banana 標準計價參考）：
> - 單張 `1024×1024` 圖像輸出約對應 **1,290 output image tokens**（約 US\$0.039 / 張；若為 2K 輸出約 US\$0.06–0.08 / 張，實際帳單以 Google Cloud / Antigravity 配額為準）。
> - 每個 `image-generator` 子代理另有文字 Prompt 輸入＋回覆約 **600–900 text tokens**。

---

## 一、Batch 1｜F1–3 上層（C 宿舍餐廳 + D 淹水鍋爐 + 公廁／走廊）3D 參考圖

| # | 資產名稱 | 上傳目標（Google Drive `Hunyuan3D_Queue/inbox`） | 成功張數 | 503 失敗（未出圖） | 預估 Image Tokens | 預估費用（USD） | 狀態 |
|---|---|---|---:|---:|---:|---:|---|
| 1 | `PipeValveManifold_v1.png` | `1xYGMWUZXEFyJ3fyoWbN3npiinn-zvUb2` | 1 | 1 | ~1,290 | ~\$0.039 | 已裁切 1024² 上傳完成 |
| 2 | `IronBunkBed_v1.png` | `1Rtu9z-uPReHwpfTB5RMz3oC4t1YITVkC` | 1 | 0 | ~1,290 | ~\$0.039 | 已裁切 1024² 上傳完成 |
| 3 | `MessHallTableBench_v1.png` | `1Xn2qz4Wl47RoYCGCdbkQpJMrhDaAYoGJ` | 1 | 0 | ~1,290 | ~\$0.039 | 已裁切 1024² 上傳完成 |
| 4 | `InstitutionalSinkUnit_v1.png` | `1cs_ICjGi5cafFZ7UeF8SSQQrk5nQo67H` | 1 | 0 | ~1,290 | ~\$0.039 | 已裁切 1024² 上傳完成 |
| 5 | `ConcreteDebrisPile_v1.png` | `1KvSKNwrsbbO13NUqOX16-039K9yaaue8` | 1 | 2 | ~1,290 | ~\$0.039 | 已裁切 1024² 上傳完成 |
| **小計** | **Batch 1（5 件 3D 參考圖）** | **`Hunyuan3D_Queue/inbox`** | **5 張** | **3 次 503** | **~6,450 img tokens** (+ ~4,500 text tokens) | **~\$0.20** | **已全數就緒待 Colab 跑** |

---

## 二、6 組全新 2K 無縫 PBR 建築材質（Albedo 由 AI 生成；Normal / Metallic 由本地 Python 腳本零費用烘焙）

| # | 材質名稱（`Assets/Resources/Terrain/Textures/`） | 用途 | 成功張數 | 預估 Image Tokens | 預估費用（USD） | 狀態 |
|---|---|---|---:|---:|---:|---|
| 1 | `PeelingOlivePlaster` | 1965 斑駁橄欖灰漆剝落混凝土牆 | 1 | ~1,290 | ~\$0.039 | 已烘焙無縫 Albedo/Normal/Metallic |
| 2 | `AcousticCeilingTile` | 1965 水漬礦纖吸音降板天花板 | 1 | ~1,290 | ~\$0.039 | 已烘焙無縫 Albedo/Normal/Metallic |
| 3 | `TerrazzoInstitutionalFloor` | 1965 暗色磨石子機構地磚 | 1 | ~1,290 | ~\$0.039 | 已烘焙無縫 Albedo/Normal/Metallic |
| 4 | `StainedGlazedTile` | 1965 泛黃發霉釉面方磚牆 | 1 | ~1,290 | ~\$0.039 | 已烘焙無縫 Albedo/Normal/Metallic |
| 5 | `WeatheredCathedralStone` | 潮濕風化暗色哥德石塊砌牆 | 1 | ~1,290 | ~\$0.039 | 已烘焙無縫 Albedo/Normal/Metallic |
| 6 | `RustedDiamondPlate` | 重度鏽蝕花紋防滑鋼板（門檻／貓道） | 1 | ~1,290 | ~\$0.039 | 已烘焙無縫 Albedo/Normal/Metallic |
| **小計** | **6 組無縫 PBR 材質** | **共 18 張貼圖（Albedo/Normal/Metallic）** | **6 張** | **~7,740 img tokens** (+ ~5,400 text tokens) | **~\$0.23** | **全數烘焙入專案完成** |

---

## 三、Batch 2｜F4–8 中層（A 磁帶檔案監聽 + B 停屍間與標本冷藏 + 深層防爆門）3D 參考圖

| # | 資產名稱 | 本地暫存路徑（`scratch/colab_batch2_ready/`） | 成功張數 | 503 失敗（未出圖） | 預估 Image Tokens | 預估費用（USD） | 狀態 |
|---|---|---|---:|---:|---:|---:|---|
| 6 | `ReelToReelMainframe_v1.png` | 已裁切 1024² PNG | 1 | 0 | ~1,290 | ~\$0.039 | 暫存本地（待 Batch 1 Colab 完再上傳 Drive） |
| 7 | `SteelArchiveRack_v1.png` | 已裁切 1024² PNG | 1 | 0 | ~1,290 | ~\$0.039 | 暫存本地（待 Batch 1 Colab 完再上傳 Drive） |
| 8 | `AutopsyExamTable_v1.png` | 已裁切 1024² PNG | 1 | 0 | ~1,290 | ~\$0.039 | 暫存本地（待 Batch 1 Colab 完再上傳 Drive） |
| 9 | `BioSpecimenTank_v1.png` | 已裁切 1024² PNG | 1 | 0 | ~1,290 | ~\$0.039 | 暫存本地（待 Batch 1 Colab 完再上傳 Drive） |
| 10 | `WheelBulkheadDoor_v1.png` | 已裁切 1024² PNG | 1 | 1 | ~1,290 | ~\$0.039 | 暫存本地（待 Batch 1 Colab 完再上傳 Drive） |
| **小計** | **Batch 2（5 件 3D 參考圖）** | **尚未上傳 Drive** | **5 張** | **1 次 503** | **~6,450 img tokens** (+ ~4,500 text tokens) | **~\$0.20** | **全數本地就緒** |

---

## 四、開機片頭致敬關鍵幀（Proposal B：1965 冷戰監視器鏡頭眼）

| # | 資產名稱 | 檔案位置 | 成功張數 | 預估 Image Tokens | 預估費用（USD） | 狀態 |
|---|---|---|---:|---:|---:|---|
| 1 | `n_tape_studio_intro_splash` | 正臉特寫初版（已由 #2 取代） | 1 | ~1,290 | ~\$0.039 | 初版留存 |
| 2 | `cold_war_boot_splash_final` | `Assets/Resources/UI/IntroSplash_NTAPE.jpg`（側寫純黑留白定案） | 1 | ~1,290 | ~\$0.039 | **已實裝為靜態開機片頭** |

---

## 五、Batch 3｜M2 P0 設施原生主力魔王（`FacilityOni`）四視角 3D 參考圖（`Hunyuan3D-2mv`）

| # | 資產名稱 | 上傳目標（Google Drive `Hunyuan3D_Queue/inbox_mv`） | 成功張數 | 503 失敗（未出圖） | 預估 Image Tokens | 預估費用（USD） | 狀態 |
|---|---|---|---:|---:|---:|---:|---|
| 1 | `LeadSuitDriller_v1` (`front/back/left/right`) | `inbox_mv/LeadSuitDriller_v1/` | 4 | 1 | ~5,160 | ~\$0.156 | **已匯入 Unity 實裝** |
| 2 | `ContainmentStalker_v1` (`front/back/left/right`) | `inbox_mv/ContainmentStalker_v1/` | 4 | 0 | ~5,160 | ~\$0.156 | **已匯入 Unity 實裝** |
| 3 | `FemaleSurvivor_v1` (`front` 初版＋純淨四視角定案) | `inbox_mv/FemaleSurvivor_v1/` | 5 | 0 | ~6,450 | ~\$0.195 | **四視角 1024² 已上傳待 Colab** |
| **小計** | **Batch 3（P0 魔王四視角＋P1 女倖存者四視角）** | **`Hunyuan3D_Queue/inbox_mv`** | **13 張** | **1 次 503** | **~16,770 img tokens** (+ ~10,400 text tokens) | **~\$0.51** | **全數就緒** |

---

## 六、累計總花費摘要（截至 2026-12-20）

- **累計成功生成圖片**：**31 張**（Batch 1 5 張 ＋ PBR 建築材質 6 張 ＋ Batch 2 5 張 ＋ 提案 B 片頭 2 張 ＋ M2 P0 魔王四視角 8 張 ＋ P1 女倖存者初版＋純淨四視角 5 張；本地 Python 烘焙 Normal/Metallic 零費用）
- **預估累計 Image Tokens**：約 **39,990 tokens**
- **預估累計 Text Tokens（子代理 Prompt）**：約 **26,600 tokens**
- **預估累計費用**：約 **US\$1.22**（約新台幣 **39 元**）
