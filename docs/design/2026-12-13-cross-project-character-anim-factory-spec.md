# 跨專案角色與動作工廠設計規格書（Cross-Project Character & Animation Factory Spec）

- **日期**：2026-12-13
- **版本**：v1.0（經 Senior Game Architect 與 Senior Technical Artist / Pipeline & Rigging Engineer 跨角色審查並交叉收斂）
- **狀態**：已定案（2026-12-13 使用者核准 §9 全部 3 項決議，進入 Phase 1 `/swarm` 三線並行實作）
- **工廠核心落點**：`tools/character_factory/`（零引擎耦合，設計為隨時可透過 `git subtree` / 獨立 repo 抽離跨專案復用）
- **適用遊戲類型**：第一人稱遊戲（FPS，如 `hide-n-seek` 與下一款 FPS 專案）＋ 第三人稱過肩動作／射擊遊戲（TPS，如《戰爭機器》風格重甲掩體射擊）
- **目標引擎**：Unity（首發完整支援：Built-in RP / URP / HDRP）＋ Unreal Engine 5 / Godot（中立資產與薄層 Adapter 預留）

---

## 1. 背景與現況實測健檢（為何需要重建工廠）

在擬定本規格前，團隊於本機 `Blender 5.2.3 LTS`（macOS Apple Silicon，支援 Cycles Metal GPU）實測掃描現有角色資產與程式碼庫，發現 5 個造成「品質不佳、關節塌陷、連動異常、無法跨專案」的實質根因：

| 角色 | 網格結構 | 面數（全三角面） | 骨骼數 | 單頂點最大權重 (`max_inf`) | 靜止臂角 | Twist 骨 | 實測發現的真實缺陷 |
|---|---|---:|---:|---:|---:|:---:|---|
| `Survivor.fbx` | 3 網格（Body/Head/Arms） | `16,000` | 65 | **7** | `-53.2°` | 無 | `max_inf=7` 進 Unity（預設上限 4）被靜默裁切重正規化；無 Twist 骨 |
| `HeavyOni.fbx` | **1 融合水密網格** | **`238,512`** | **19（無手指）** | 4 | `-33.8°` | 無 | AI 原模直出未重拓撲；**10 個零權重頂點**；肩甲採 50/50 蒙皮易壓扁；`Chest` 未正確映射 Unity Humanoid；與 `rig_manifest.json` 骨名不符 |
| `StalkerOni.fbx` | **1 融合網格** | **`203,102`** | 65 | **7** | `-45.2°` | 無 | AI 原模直出未重拓撲；`max_inf=7` 進 Unity 權重失真；無 Twist 骨 |

其他現況基礎設施痛點：
1. **貼圖管線缺漏且壞掉**：`tools/process_meshy_textures.py` 依賴本機未安裝的 `cv2`；只做通道搬運，未驗算 Normal `+Y/-Y`、未去光（Delighting）、未依材質分區重映射 Roughness，且 `rig_meshy_oni.py` 將 Unity `MetallicGlossMap` 直接接進 Blender `Metallic` 而未拆 Alpha 還原 Roughness。
2. **無綁皮 Clip 的 Rest Pose 技術債**：`CharacterPipeline.cs` 與 `SurvivorImport.cs` 寫了近 200 行 hack 對抗 skin-less Mixamo FBX 被 Unity 用 Frame 0 當 Rest Pose 的問題。
3. **本機硬體紅利尚未善用**：實測本機 Apple Silicon `Blender 5.2.3 LTS -b` 啟用 **Cycles Metal GPU**，Selected-to-Active 1K Normal 僅 `0.94s`、1K AO (16 spp) 僅 `0.79s`（推算 2K 全套 PBR 烘焙約 `6–12s`），可在數十秒內完成過去需數分鐘的烘焙作業。

---

## 2. 系統總架構與引擎無關邊界

### 2.1 雙產線一條龍架構

兩條產線共用同一套 **Canonical Humanoid v1 標準骨架契約**，確保「產線 A 產出的任何角色，可直接套用產線 B 產出的任何動作」：

```mermaid
flowchart LR
    subgraph InputA["產線 A 輸入（角色造廠）"]
        A0a["4 向正交 A-Pose 素體圖"]
        A0b["獨立物件／裝備平面圖"]
        A0c["character_spec.yaml"]
    end

    subgraph PipeA["Pipeline A：角色造廠（tools/character_factory/）"]
        A1["A1 圖審與分件閘門\n(對齊/對稱/去遮擋)"]
        A2["A2 分件 3D 生成\n(素體多圖 / 配件分生)"]
        A3["A3 重拓撲＋UV＋Metal 烘焙\n＋純 NumPy PBR 精修"]
        A4["A4 Canonical Rig 綁定\n(Twist/Pauldron/Top-4 歸一化)"]
        A5["A5 12-Pose ROM 壓力質檢\n(塌陷/滲漏/拉伸/熱圖)"]
    end

    subgraph Dist["中立版本化交付包（dist/<char>/vN/）"]
        D1["Model.fbx + Model.glb"]
        D2["Neutral PBR Maps\n(Albedo/Normal+Y/M/R/AO)"]
        D3["manifest_v2.json"]
    end

    subgraph InputB["產線 B 輸入（動作造廠）"]
        B0a["連續多向動作圖 (1-3s)"]
        B0b["實拍動作影片 (>3s)"]
    end

    subgraph PipeB["Pipeline B：動作造廠"]
        B1["B1 2D 姿態抽取 (RTMPose/ONNX)\n＋ 3 道 AI 壞圖幾何攔截"]
        B2["B2 主平面權威融合\n→ pose_targets.json"]
        B2v["單目 3D 動捕\n(QuickMagic/Rokoko)"]
        B3["B3 anim_pipeline_lib.py\n(IK/鎖骨/握拳/鎖腳/曲線)"]
        B4["B4 3 層動作質檢閘門\n＋ Reviewer 審核"]
    end

    subgraph Adapters["薄層引擎 Adapter"]
        U["Unity Adapter\n(Built-in/URP/HDRP 打包\n+ PostAnimatorRigDriver)"]
        UE["Unreal / Godot Adapter\n(未來：ORM/Normal-Y/IKRig)"]
    end

    A0a & A0b & A0c --> A1 --> A2 --> A3 --> A4 --> A5 --> Dist
    B0a --> B1 --> B2 --> B3 --> B4 --> Dist
    B0b --> B2v --> B3
    Dist --> U
    Dist --> UE
```

### 2.2 目錄結構（零專案耦合，可隨時抽成獨立 Repo）

```text
tools/character_factory/              # 100% 引擎無關（嚴禁引用 HideNSeek / Unity / Unreal）
├── pyproject.toml                    # 獨立套件定義，未來可直接抽出成為獨立 git repo
├── schemas/
│   ├── character_spec.schema.json    # Pipeline A 輸入規格驗證
│   ├── manifest_v2.schema.json       # 工廠交付包契約（Schema v2）
│   └── motion_brief.schema.json      # Pipeline B 動作輸入規格驗證
├── specs/
│   └── canonical_humanoid_v1.json    # Canonical 骨骼樹、局部軸向、Socket 表、Mixamo/Unity/UE5 對照
├── core/                             # 純 Python（無 bpy 依賴，可單獨跑 pytest <2s）
│   ├── manifest.py                   # Manifest v2 讀寫與 Schema 驗證
│   ├── input_gate.py                 # 4-View 對齊／對稱檢查、規格檢查
│   ├── bone_map.py                   # Canonical <-> Mixamo <-> Unity Humanoid <-> UE5 Mannequin 轉換
│   ├── texture_polish.py             # 純 numpy + scipy + PIL：Y-Flip 偵測、Delighting、分段 Roughness
│   └── rom_metrics.py                # 純數學指標函式（塌陷比、滲漏位移、邊拉伸、Swing-Twist 驗算）
├── pipeline_a/                       # 角色工廠（Blender 5.2 Headless Operators）
│   ├── retopo_bake.py                # Track A3-Armor (QuadriFlow) / Track A3-Organic (Base Shrinkwrap) + Metal Bake
│   ├── rig_builder.py                # 建置 Canonical A-Pose Rig + Parallel Twist + Helper_Pauldron + Sockets
│   ├── weight_engine.py              # 比例化裝甲剛體分割 / Template Data Transfer / 嚴格 Top-4 零空點歸一化
│   └── rom_stress_gate.py            # 12-Pose ROM 壓力測試 + 熱圖 Contact Sheet 輸出
├── pipeline_b/                       # 動作工廠（整合既有 tools/blender/anim_pipeline_lib.py）
│   ├── extract_motion_sheet.py       # 獨立 CLI：onnxruntime + RTMPose (Halpe-26) + 3 道壞圖幾何偵測
│   ├── triangulate_fuse.py           # 主平面權威融合 → pose_targets.json
│   ├── solve_from_targets.py         # 串接 anim_pipeline_lib.py（IK/鎖骨/彈道/鎖腳/3 層質檢）
│   └── mocap_polish.py               # 長動作影片單目動捕後處理（鎖腳、頓點保留、手指補完）
├── exporters/
│   ├── export_fbx.py                 # 主交付檔：FBX 7.4 Binary (Y-Up, -Z Forward, 1m, add_leaf_bones=False)
│   └── export_glb.py                 # 檢驗與跨引擎中介檔：glTF 2.0 (.glb)
├── adapters/                         # 唯一允許出現引擎專屬邏輯之處
│   ├── unity/
│   │   ├── pack_textures.py          # Neutral PBR → Built-in/URP MetallicGlossMap 或 HDRP MaskMap
│   │   └── runtime_package/          # 獨立 C# 套件（命名空間 CharacterFactory.Unity，零 HideNSeek 依賴）
│   │       ├── Editor/CharacterFactoryImporter.cs    # 讀 manifest_v2.json 自動設 T-Pose HumanDescription / LOD / 材質
│   │       └── Runtime/PostAnimatorRigDriver.cs      # Swing-Twist 驅動 (UpperArm/ForeArmTwist + Helper_Pauldron/Helmet)
│   └── unreal/                       # 未來預留：ORM 打包、Normal G 翻轉、UE5 IKRig 映射
└── tests/                            # 雙層回歸測試（Tier 1 pytest + Tier 2 headless Blender unittest）

# 專案端薄接線（僅存在於 hide-n-seek，不進工廠核心）
Assets/Editor/HideNSeekCharacterAdapter.cs
```

### 2.3 中介產物與 Neutral PBR 契約

1. **雙軌模型輸出**：
   - **主交付檔（`.fbx`）**：供 Unity（`ModelImporter` Humanoid / AvatarMask / Clip 切幀）與 Unreal 正式匯入；角色母檔永遠以專案外 `.blend`（如 `~/Downloads/3d準備/`）作為 Single Source of Truth（SSOT），避免 FBX 反覆重匯入導致末端骨長度失真。
   - **檢驗與中立檔（`.glb`）**：供 CI 幾何驗算、無 Blender 預覽與未來 Godot / WebGPU 使用。
2. **Neutral PBR 貼圖標準（Core 絕不做引擎專屬打包）**：
   - `Albedo.png`（sRGB，已完成 Delighting 並鉗位於物理合法範圍）
   - `Normal.png`（Linear，**嚴格 OpenGL `+Y` 綠通道**）
   - `Metallic.png`（Linear，8-bit 灰階）
   - `Roughness.png`（Linear，8-bit 灰階，**永遠存 Roughness，絕不存 Smoothness**）
   - `AO.png`（Linear，8-bit 灰階，真實幾何距離烘焙）
   - `Emission.png`（sRGB，選用）
   - `Mask_Rigidity.png`（Linear，選用：標記剛性裝甲 vs. 軟布料）
3. **引擎通道打包（由 Adapter 負責）**：
   - Unity Built-in Standard / URP Lit：`MetallicGlossMap`（RGB = Metallic, A = `1 - Roughness`）＋ 獨立 `Normal`（OpenGL `+Y`）＋ `AO` ＋ `Emission`。
   - Unity HDRP：`MaskMap`（R = Metallic, G = AO, B = Detail, A = `1 - Roughness`）。
   - Unreal Engine：`ORM`（R = AO, G = Roughness, B = Metallic）＋ Normal G 通道翻轉為 DirectX `-Y`。
4. **Manifest Schema v2**：取代 v1 `rig_manifest.json`，移除專案路徑與 C# 方法硬編碼（改由各專案 `project_binding.json` 綁定），改記錄 `canonical_pose`、`rig_archetype`、`finger_tier`、`bone_map`、`twist_drivers`、`helper_drivers`、`sockets`、`attachments`、`mesh_partitions`、`measured_envelope`、`rom_gate_report`（含 SHA256 與量化數據）。

---

## 3. Canonical Rig 契約（同時相容 FPS ＋ TPS《戰爭機器》＋ Unity / UE5）

### 3.1 角色骨架三級分類（避免硬套萬能骨架）

| Archetype Tier | 適用角色 | 工廠自動化範圍 |
|---|---|---|
| **Tier 1: `humanoid_core`** | 所有 FPS/TPS 人形、士兵、重甲單位（`Survivor`、`HeavyOni`、`StalkerOni`、未來《戰爭機器》主角/敵軍） | 全流程自動化（A1–A5 ＋ B1–B4 ＋ 跨角色動作共用） |
| **Tier 2: `humanoid_appendages`** | 人形主體 ＋ 外掛活動/軟體附肢（如多觸手 Boss、機械臂背架） | 主體走 Tier 1 全流程；附肢獨立掛載於 `Socket_BackFan` / 對應 Socket，走 `SoftAttachmentRig` / 獨立控制器 |
| **Tier 3: `generic_creature`** | 純非人形怪物（四足獸、蜘蛛等） | 複用 A3（重拓撲＋烘焙＋PBR）與 A5 通用變形檢查，繞過 Humanoid 與人形 2D 姿勢先驗 |

### 3.2 Canonical Humanoid v1 骨骼樹與軸向規範（架構師 × 工程師收斂定案）

- **標準綁定姿勢（Authoring Bind Pose）**：**A-Pose（雙臂下垂 `-42°`，容許區間 `-40° ~ -45°`）**；雙腿與肩同寬、腳內側間距 `≥ 15cm`；肘向後、膝向前預載 `3°–5°` 微彎（防止 2-Bone IK 極向量翻轉）。
- **命名慣例**：採用 **無前綴＋`_L` / `_R` 後綴**（原生相容 Blender 對稱鏡像工具，並透過 `bone_map.py` 1:1 映射 Unity Humanoid、UE5 Mannequin 與 Mixamo `mixamorig:`）。
- **統一骨軸（Bone Roll）**：`+Y` 沿骨頭方向（head → tail）、`+X` 為主屈伸鉸鏈軸（肘／膝／手指）、`+Z` 為前向／掌心法向。

```text
Root                              # (0,0,0) 地面原點
└── Pelvis                        # Unity: Hips        | UE5: pelvis
    ├── Spine_01                  # Unity: Spine       | UE5: spine_01（上下半身分界起點）
    │   └── Spine_02              # Unity: Chest       | UE5: spine_02
    │       └── Spine_03          # Unity: UpperChest  | UE5: spine_03（胸甲剛性區）
    │           ├── Neck_01       # Unity: Neck        | UE5: neck_01
    │           │   └── Head      # Unity: Head        | UE5: head
    │           │       ├── Helper_Helmet       # 選用：裝甲領環頭盔限位追蹤（如 40% Head 轉角）
    │           │       │   └── Socket_Helmet
    │           │       └── Socket_EyeAnchor    # FPS 相機基準點
    │           ├── Socket_Back                 # 背罐／背包／主武器背掛
    │           ├── Socket_Cape                 # 披風／軟布掛點
    │           ├── Clavicle_L    # Unity: LeftShoulder | UE5: clavicle_l
    │           │   ├── Helper_Pauldron_L       # 半剛性護肩骨（僅跟隨 45% Swing、0% Twist、仰角上限 35°）
    │           │   │   └── Socket_Pauldron_L
    │           │   └── UpperArm_L              # Unity: LeftUpperArm | UE5: upperarm_l
    │           │       ├── UpperArmTwist_L     # ★ 並聯葉骨：反扭 -55% 抵消三角肌糖果紙塌陷
    │           │       └── LowerArm_L          # Unity: LeftLowerArm | UE5: lowerarm_l
    │           │           ├── ForeArmTwist_L  # ★ 並聯葉骨：跟隨手腕 +60% 軸向旋轉
    │           │           └── Hand_L          # Unity: LeftHand     | UE5: hand_l
    │           │               ├── Socket_Weapon_L
    │           │               └── [Finger Tier: none | mitten_2bone | full_15bone]
    │           └── Clavicle_R ...（對稱）
    ├── Thigh_L                   # Unity: LeftUpperLeg | UE5: thigh_l
    │   ├── [Optional: ThighTwist_L]
    │   └── Calf_L                # Unity: LeftLowerLeg | UE5: calf_l
    │       └── Foot_L            # Unity: LeftFoot     | UE5: foot_l
    │           └── Toe_L         # Unity: LeftToes     | UE5: ball_l
    └── Thigh_R ...（對稱）
```

> **關鍵防崩塌規則（必守）**：
> 1. **Twist 骨必須為「並聯葉節點（Parallel Child）」**：絕不串接在 `UpperArm → LowerArm` 之間，避免破壞 Unity Humanoid Muscle Retargeting、UE5 2-Bone IK 與既有 `anim_pipeline_lib.py` 解算。
> 2. **三類配件明確分流**：
>    - **Class 1（Rigid Socket）**：步槍、背罐、彈匣袋 → 100% 剛性掛載至 `Socket_*`（統一 `+Z` 前方、`+Y` 上方、`+X` 右方）。
>    - **Class 2（Semi-Rigid Helper）**：重肩甲、護膝、領環頭盔 → 100% 剛性綁定至 `Helper_*`，由 `PostAnimatorRigDriver` 限位驅動（**廢棄 50/50 蒙皮造成鋼板被壓扁的舊做法**）。
>    - **Class 3（Soft-Body Profile）**：披風、腰布、鐵鍊、觸手 → 掛載至 `Socket_Cape` / `Socket_Waistcloth` / `Socket_BackFan`，交由既有 `SoftAttachmentRig` 解算。

### 3.3 FPS ＋《戰爭機器》型 TPS 共存契約

1. **上下半身分離與 Aim Offset**：
   - `LowerBody`：`Root`、`Pelvis`、雙腿（走路、衝刺、Roadie Run 前傾奔跑、掩體滑行）。
   - `UpperBody`：從 **`Spine_01` 就納入 Mask**（嚴禁只遮 `UpperArm` 造成肩膀脫節），由 `Spine_01 (20%) + Spine_02 (30%) + Spine_03 (35%) + Head (15%)` 以 **Additive Layer** 分擔 TPS 360° 瞄準與 ±70° 俯仰，左手透過武器 `Grip_L` Socket 做 2-Bone IK 鎖護木。
2. **FPS 網格三分割（當 `fps_compatible: true`）**：工廠自動輸出共用骨架與材質的 `Mesh_Body`、`Mesh_Head`、`Mesh_Arms`，直接對接 `PlayerBodyView.cs` 的本機隱藏頭與獨立手臂 Layer；TPS 模式可選擇合併或保留做局部裝甲破壞。
3. **Unity A-Pose → T-Pose 程式化校正**：`CharacterFactoryImporter.cs` 透過程式建構 `HumanDescription`，顯式將 `-42°` A-Pose 寫入正確 T-Pose 校正姿勢，並讓動作檔 `CopyFromOtherAvatar` 指向 Canonical Avatar，從源頭消滅既有 `UseNeutralRestPose` hack。

---

## 4. Pipeline A 詳細技術規格（A1 → A5 角色造廠）

### 4.1 Station A1：輸入契約與自動化圖審閘門（Phase 2 啟用）
- **4 向正交素體圖（`Front 0° / Right 90° / Back 180° / Left 270°`）**：
  - 強制 `-42°` A-Pose、手指分開、雙腳內距 `≥ 15cm`、中性無陰影灰底、共用水平頭頂／腳底基準線。
  - **嚴格去裝備**：禁止畫入大肩甲、背罐、披風、腰包、武器（僅保留貼身基礎服裝與解剖線條）。
  - **側視軀幹補盲**：側視角須避免手臂完全遮死胸背輪廓（建議附一張隱藏前臂的側視輪廓線或 `45°` 輔助角）。
  - `input_gate.py` 自動門檻：四視角頭頂／肩／胯／膝／腳底 Y 高度誤差 `≤ 2%`；對稱角色正背左右 IoU `≥ 0.90`。
- **獨立配件平面圖**：每件裝備獨立三視圖，標明尺寸（cm）、配件類別（`Rigid` / `SemiRigid_Helper` / `SoftBody`）、目標 Socket 與旋轉 Pivot 原點。

### 4.2 Station A2：分件 3D 生成（Phase 2 啟用）
- 素體：使用 BlenderMCP `generate_3d` 多視角輸入（`hyper3d` 最多 5 張圖 / `hunyuan3d` / `meshy` `pose_mode="a-pose"`）。
- 配件：剛體／半剛性裝備逐件獨立生成水密網格；軟體配件優先以參數化腳本（既有 `survivor_cape.py` / `oni_cloth_attachments.py` / `soft_objects.py`）生成。

### 4.3 Station A3：雙軌重拓撲、UV、Cycles Metal 烘焙與 PBR 精修（Phase 1 核心）

#### 雙軌重拓撲策略（不拿一把錘子硬敲兩種網格）
| 軌道 | 適用對象 | 具體流程 | 失敗回退保護 |
|---|---|---|---|
| **Track A3-Armor**（Phase 1 `HeavyOni` 主力） | 既有一體化水密 AI 重甲網格 | `bmesh` 去重/清浮塵（保留 `>0.3%` 面積有效元件）→ 僅當 `non_manifold > 0` 或 `boundary > 0` 時才補洞／細粒度 `voxel_remesh(<= 0.002*H)` → **`quadriflow_remesh(target_faces=14000, use_mesh_symmetry=False)`**（約 `24k–32k tris`，較 `238k` 減重 **88%**）→ 輕量 `Shrinkwrap(NEAREST_SURFACEPOINT)` 貼回盔甲稜角 | 若頂點異常、產生非流形或 Hausdorff 誤差 `> 1.5% H`，自動換 `seed` 重試，最終才降級分區 Decimate |
| **Track A3-Organic**（Phase 2 新分件素體主力） | A1/A2 產出的乾淨 A-Pose 素體 | **標準四邊面人形基底模（Base Mesh）Shrinkwrap 包裹**，保證肩／腋／肘／胯／膝天生擁有 ≥3 圈完美變形環線與標準 UV；配件分別硬表面減面後掛載 | 特殊誇張比例改走 Track A3-Armor |

#### Headless UV ＋ Cycles Metal GPU 烘焙（實測 2K 全套約 6–12 秒）
1. **UV**：`smart_project(66°, margin=0.008)` + `pack_islands`，驗收覆蓋率 `>= 0.58`、零出界。
2. **Cage 防穿刺**：由 Low-poly 複製施加 `Displace(0.012*H) + Smooth` 產生平滑 `cage_object`，烘焙設 `use_cage=True, max_ray_distance=0.03*H, margin=16, margin_type='ADJACENT_FACES'`（防止重鬼背罐背面射線穿刺胸甲）。
3. **色彩管理鐵律**：烘焙前強制 `view_transform='Standard'`, `look='None'`, `gamma=1.0`, `exposure=0.0`（防止 Blender 5 預設 `AgX` 汙染資料圖）；並直接由 `img.pixels.foreach_get()` 讀出 `float32 numpy` 陣列交給 `PIL` 存檔。
4. **輸出四組烘焙圖（2048×2048）**：
   - `Normal`（Tangent Space, OpenGL `+Y`）＋ 一張純幾何 `N_geo` 供 Y-Flip 驗算；
   - `AO`（透過 High 材質 `ShaderNodeAmbientOcclusion(samples=16, distance=0.20*H, only_local=True)` → `Emission` → `EMIT` 烘，避開 Blender 5 移除 `world.light_settings` 的問題）；
   - `Curvature`（`NewGeometry.Pointiness` 經 `MapRange(0.42..0.58 -> 0..1)` → `EMIT` 烘）；
   - `Source Transfer`（原 Albedo/Metallic/Roughness 走 `EMIT` `1 spp` 轉移至新 UV）。

#### 純 `numpy` + `scipy` + `PIL` 貼圖精修（零 `cv2` 依賴）
1. **Normal Y-Flip 自動校正**：比對 `N_geo` 與帶細節法線 `N_src` 在高梯度遮罩的綠通道相關性；若反向相關勝出 `> 0.02`，自動執行 `G = 1 - G` 並重歸一化為單位向量。
2. **雙階段 Albedo Delighting**：
   - 線性空間 AO 縫隙保守補光（係數 `0.45`）＋ Retinex 低頻光照場均衡（`scipy.ndimage.gaussian_filter`, 係數 `0.40`，僅調亮度保留色度）；
   - 物理 PBR 鉗位：非金屬線性 `[0.03, 0.80]`、金屬 `[0.15, 0.95]`。
3. **分材質 Roughness 重映射**（消除塑膠油光）：
   - 裸金屬（`M > 0.6`）：`R ∈ [0.22, 0.48]`，疊加 Curvature 凸邊降糙 `-0.08`、凹縫增糙 `+0.12`；
   - 鏽蝕／漆面裝甲（`0.15 ≤ M ≤ 0.6`）：`R ∈ [0.55, 0.85]`；
   - 布料／橡膠／皮膚（`M < 0.15`）：`R ∈ [0.78, 0.96]`。

### 4.4 Station A4：防塌陷綁骨、權重引擎與 Runtime 驅動（Phase 1 核心）

1. **權重雙模式**：
   - **Track A3-Organic**：由同體型標準權重模板直接 `Data Transfer` 轉移（關節權重最乾淨）。
   - **Track A3-Armor（`HeavyOni`）**：`ARMATURE_AUTO` 取得布料底層 → 依 `Metallic` 與**相對關節比例座標**（存於 `character_spec.yaml`，取代舊版絕對公尺硬編碼）＋ **拓撲連通性隔離**，將背罐／胸甲／腹甲／頭盔／肩甲鎖定為 Dirichlet 剛體邊界（杜絕大腿拉背罐、手臂拉胸甲）→ 接縫 2–3 環 `seam_band` 執行 40–60 次 Laplacian 平滑。
2. **嚴格 Top-4 零空點歸一化（根治 10 個零權重頂點 Bug）**：
   - 純 `numpy` 實作：每頂點取 Top-4 → 濾除 `< 0.015` 但**保證至少保留最大 1 骨** → 若原始全 0 則自動指派最近 Deform 骨段 `1.0` → 強制歸一化並斷言 `max(|sum(w)-1|) < 1e-5` 且 `max_inf <= 4`。
3. **`PostAnimatorRigDriver.cs`（Unity 零依賴 Runtime，約 60 行）**：
   - 執行順序 `[DefaultExecutionOrder(160)]`（晚於 `Animator` / `PlayerBodyView` / `OniHeadLook`，早於 `SpringBoneGroup`）。
   - **Twist 骨（Swing-Twist 四元數分解，零萬向節鎖死、含 180° 奇異點保護）**：
     - `ForeArmTwist_L/R`：取 `Hand` 相對靜止姿之軸向扭轉 $\theta_{\text{wrist}}$，套用 **`+0.60 × θ`**。
     - `UpperArmTwist_L/R`：取 `UpperArm` 軸向扭轉 $\theta_{\text{upper}}$，套用**反向抵消 `-0.55 × θ`**（徹底消除三角肌糖果紙絞死）。
   - **半剛性輔助骨**：
     - `Helper_Pauldron_L/R`：僅提取 `UpperArm` 的 Swing 分量（0% Axial Twist），跟隨 `45%` 並將仰角（Elevation）上限鉗位於 `35°`，確保舉手 `160°` 時肩甲自然外掀不穿頭盔。
     - `Helper_Helmet`：以 `40%` 權重限位追蹤 `Head` 相對 `Spine_03` 旋轉（取代硬編碼頂點混合）。
   - **1:1 驗證一致性**：Blender A5 腳本內實作完全等價的 Python Swing-Twist 與 Pauldron 驅動函式，確保 Blender 質檢看到的變形與 Unity 運行時完全一致。

### 4.5 Station A5：自動化 12-Pose ROM 壓力測試閘門（Phase 1 核心）

於 Blender 獨立測試 Action Frame `1..12` 自動擺出涵蓋 FPS ＋《戰爭機器》TPS 極限工況的 12 組姿勢：
- `P01 Rest_APose`、`P02 ArmsDown_Relaxed (-78°)`、`P03 Overhead_Reach_160 (+鎖骨 22°)`、`P04 CrossChest_RifleAim`、`P05 Elbow_MaxFlex_140`、`P06 Forearm_Twist_90`、`P07 UpperArm_Twist_80`、`P08 Spine_Twist_50`、`P09 Spine_Flex_Arch (+45°/-25°)`、`P10 Deep_Squat_Cover (膝 125°)`、`P11 Sprint_HighLunge (髖 +85°/-30°)`、`P12 Head_Look_Extreme (Yaw 55°/Pitch -30°)`。

#### 五項硬性 PASS / FAIL 門檻（全自動化輸出 JSON 報表＋熱圖）

| 指標 | 量化定義 | FAIL 門檻（任一觸發即攔截） |
|---|---|---|
| **1. 關節體積塌陷** | 關節 ±`0.12 L` 帶內頂點徑向距離中位數比 $\rho_{\text{rad}}$ 與面積比 $\rho_{\text{area}}$ | $\rho_{\text{rad}} < 0.62$ 或 $\rho_{\text{area}} < 0.55$ 或 $> 1.65$ |
| **2. 非相鄰權重滲漏** | 隔離擺姿（如僅動手臂測胸甲/背罐、僅動雙腿測背罐、僅動頭測肩布），在靜止骨局部空間測位移 $\Delta d$ ＋ 靜態跳距 `>2` 層權重審查 | `p99(Δd) > 5mm` 或 `max(Δd) > 15mm`；或跳距 `>2` 層骨權重 `> 0.01` |
| **3. 極端拉伸／剛體變形／翻面** | 邊長比 $s_e = l^{\text{posed}}/l_0$ 分「布料」與「剛體裝甲」統計；關節帶法線夾角點積 | **布料**：`p99.9 > 2.2` / `max > 3.0` / `min < 0.25`<br>**剛體裝甲**：`p99 > 1.08` 或 `p01 < 0.92`<br>**翻面**：關節帶 `> 0.5%` 面法線反轉 |
| **4. 骨架與權重衛生** | 全頂點＋矩陣遍歷 | 任一頂點 `inf > 4`、`inf == 0`、`|sum(w)-1| > 1e-3`、引用非 Deform 骨、Transform 非 `(1,1,1)/(0,0,0)` |
| **5. 36 格熱圖 Contact Sheet** | `BLENDER_WORKBENCH` 渲染 `12 Poses × 3 Views`，將拉伸 `>1.8` 或滲漏 `>5mm` 頂點著紅色熱圖（耗時 ~`6s`） | 沿用 `audit_rendered_image` 檢查空白／裁切邊界 |

---

## 5. Pipeline B 詳細技術規格（多向參考圖／影片 → 通用動作）

考量 `2026-12-07-multiview-anim-handoff.md` 已實證 AI 多向圖會出現「正視偷轉側面、跨格翻轉左右手」的幾何欺騙，Pipeline B **否決天真純三角化**，改採 **分流＋三道壞圖攔截＋主平面權威融合**：

1. **短動作／招牌招式（1–3 秒，連續多向參考圖）**：
   - **B1 外部獨立 CLI（不汙染 Blender Python 3.13）**：使用 `onnxruntime` + **`RTMPose-l (Halpe-26)`**（支援 Apple Silicon CPU/CoreML，含腳跟／腳尖關鍵點，15 格全推完 `< 1.5s`，零 `cv2` 依賴）。
   - **三道幾何壞圖攔截**：
     1. `ROW1_PROFILE_LEAK`（正視偷轉側視）：正面肩寬比 `< 0.08` 或 Row-1/Row-2 肢體向量餘弦相似度 `> 0.85` → 自動將該欄 Row-1 權重歸零，改以 Row-2 矢狀面為主權威＋邊界格與生物力學肩髖扭轉補完。
     2. `VIEW_MISMATCH`（同格不同動作）：Row-1 與 Row-2 關節垂直高度中位數差 `> 8% H` → 標記衝突。
     3. `FACING_FLIP`（側面 180° 突然轉向）：臉／腳朝向符號集體反號 → 自動拒收。
   - **B2 輸出中立 `pose_targets.json`**（含每格 `view_diagnostics` 與腳掌接觸模式 `flat / ball / pointed`）。
   - **B3 零重寫接入既有 `anim_pipeline_lib.py`**：透過薄適配層呼叫既有 `set_pose_bone_world`、`sample_ballistic_arc`、`compute_anatomical_pole`、`aim_bone_chain_two_bone(..., clavicle_bone=...)`、`orient_hand_from_forearm`、`pose_hand_fist`、`bake_grounded_leg_contacts`、`fix_quaternion_continuity`。
   - **B4 既有 3 層自動化品質閘門 ＋ Reviewer 審核** → 匯出為 Canonical 通用動作。
2. **長段流暢動作（> 3 秒連擊／移動／過場）**：明確分流至真實影片單目 3D 動捕（QuickMagic / Rokoko）→ `mocap_polish.py`（鎖腳、頓點保留、手指補完）→ 同樣過 B4 品質閘門。

---

## 6. Phase 1 試點：`HeavyOni_v2` 零破壞驗證與 TPS 級驗收計畫

### 6.1 Shadow Canary 安全遷移策略（絕不直接破壞現有遊戲）
1. **隔離產出**：Phase 1 先輸出至 `Assets/Art/Characters/HeavyOni_v2/`（獨立 FBX 與 Prefab），現有 `HeavyOni.fbx`、`HeavyOni.prefab` 與 14 支動作檔原封不動。
2. **相容 `hide-n-seek` 既有遊戲契約（3 個明確對齊點）**：
   - **`finger_tier: none`（Phase 1 試點）**：保持與現行 `HeavyOni` 相同的手部包絡，避免 `BodyMeasure.ArmChain()` 因多算 `Middle_01` 造成 `BodySpec.ArmsFront` 偏移超過 `±0.02m` 炸掉 `BodyMeasureTests`；新 TPS/FPS 角色則預設 `full_15bone`。
   - **單一 `SkinnedMeshRenderer` + 預先升級 `BodyMeasure.cs`**：Phase 1 的 `HeavyOni_v2` 透過 `Helper_Pauldron` / `Helper_Helmet` / `Spine_03` 維持單一 `SkinnedMeshRenderer`（現有 `BodyMeasure` 立即可讀），同時為 Phase 2 分件角色補齊 `BodyMeasure.cs` 掃描 `counts_toward_collision_envelope` Socket `MeshRenderer` 的支援。
   - **14 支既有重鬼動作全數回歸**：以自動化 PlayMode 驗證將全部既有 `HeavyOni_*.fbx` 套上 `HeavyOni_v2.prefab`，確認零歪斜、零肩甲穿頭盔、零背罐跟腿拉伸，且所有既有 EditMode/PlayMode 測試全綠後，才切換主 Prefab。

### 6.2 Phase 1 `HeavyOni_v2` 量化驗收表（證明達 TPS 級品質）

| 項目 | 現行 `HeavyOni` | Phase 1 `HeavyOni_v2` 必須達標 |
|---|---|---|
| 面數與拓撲 | 238,512 tris 亂三角面 | **LOD0 `24k–32k tris`（QuadriFlow 四邊面）**，減重 ≥ 85% |
| 權重品質 | 10 個零權重頂點、無 Twist、50/50 肩甲壓扁 | `0` 零權重、`max_inf ≤ 4`、具並聯 `UpperArmTwist` + `ForeArmTwist` + 半剛性 `Helper_Pauldron` |
| 貼圖品質 | 無 Delighting／未驗 Y-Flip／塑膠感／依賴壞掉的 `cv2` | 2K Cycles Metal 烘焙（Normal OpenGL `+Y` / AO / Curvature）＋ 純 `numpy/PIL` Delighting 與分區 Roughness |
| 12-Pose ROM Gate | 無 | **12/12 姿勢全數 PASS**（含舉手 160°、雙手舉槍瞄準、前臂 90° 扭轉、深蹲 125°、極限回頭）＋ 36 格熱圖目檢通過 |
| Unity 驗證 | `Chest` 未正確映射 | `Avatar.isValid && Avatar.isHuman` 全軀幹零警告映射；14 支既有動作 ＋ 1 支 Mixamo TPS 射擊／持槍動作無錯位 |

---

## 7. Blender 5.2 避坑鐵律與自動化測試策略

1. **Blender 5.2.3 實測避坑（寫入工廠守則）**：
   - Slotted Actions：一律複用 `anim_pipeline_lib.bind_action_compat()` 與 `channelbags` 遍歷，禁止舊式 `action.fcurves`。
   - 渲染引擎：質檢一律 `BLENDER_WORKBENCH`（`BLENDER_EEVEE_NEXT` 在 5.2 已移除）；烘焙一律 `CYCLES` + `METAL` GPU。
   - 色彩管理：烘焙與資料圖讀取一律 `Standard` 或 `float32 foreach_get`，嚴禁 `AgX` 汙染法線／AO／Roughness。
2. **雙層自動化測試（每次修改工廠必跑）**：
   - **Tier 1（純 Python `pytest`，`< 2s`）**：驗證 Manifest v2 Schema、BoneMap 雙向轉換、Normal Y-Flip 合成偵測、Delighting 鉗位、Swing-Twist 數學與 180° 奇異點、以及 Pipeline B 三類壞圖攔截。
   - **Tier 2（Headless Blender `unittest`，`~30s`）**：合成網格 A3 烘焙煙霧測試 ＋ `HeavyOni_v2` A5 12-Pose 正向 PASS 測試 ＋ **4 項負向注入必 FAIL 測試**（拔掉 Twist 骨塌陷、背罐注入 15% 大腿權重、`max_inf=5`、零權重頂點）。

---

## 8. 分期施工路線圖

| 階段 | 範圍 | 里程碑交付物 | 是否適合用 `/swarm` 並行 |
|---|---|---|---|
| **Phase 1（MVP — 立刻開工）** | `tools/character_factory/` 骨架 ＋ **A3（重拓撲/Metal 烘焙/PBR 精修）＋ A4（Canonical Rig/Twist/Pauldron/Top-4 權重）＋ A5（12-Pose ROM Gate）＋ Unity Adapter** | `HeavyOni_v2` Shadow Canary 通過全部量化門檻與 Unity 14 支動作回歸＋前後對比影片／截圖 | **適合**：可拆 `core+A3`、`A4+UnityDriver`、`A5+Tests` 三線並行 |
| **Phase 2（角色一條龍）** | **A1（4 向圖＋配件圖審閘門）＋ A2（多視角分件 `generate_3d` 串接）＋ Track A3-Organic（標準人形基底模 Shrinkwrap）** | 用一組全新「4 向 A-Pose 素體圖 ＋ 物件平面圖」一鍵跑完產出 Unity 可動角色 | 中度適合 |
| **Phase 3（動作一條龍）** | **B1（`onnxruntime` + `RTMPose` + 三道壞圖攔截）＋ B2（主平面融合 → `pose_targets.json`）＋ B3（無縫接既有 `anim_pipeline_lib.py`）** | 用 `2026-12-07` 多向動作圖一鍵產出通過 3 層質檢的通用動作，並同時套用到 `Survivor` 與 `HeavyOni_v2` | 獨立管線，單線或雙線即可 |

---

## 9. 審閱確認事項（拍板後立即開工 Phase 1）

1. **Canonical Humanoid v1 命名採用 `_L/_R` 後綴**（`Pelvis / Spine_01..03 / Clavicle_L / UpperArm_L / UpperArmTwist_L / Helper_Pauldron_L`），並由 `bone_map.py` 自動映射 Unity Humanoid / UE5 / Mixamo——是否同意？
2. **Phase 1 `HeavyOni_v2` 採 Shadow Canary 並行策略 ＋ `finger_tier: none`**（確保不破壞現有 `BodyMeasureTests` 與遊戲內抓取距離，且用 `HeavyOni_v2` 做出前後品質對比後再決定是否正式切換取代 `HeavyOni.prefab`）——是否同意？
3. **Phase 1 實作方式**：你希望由我在這個分岔逐步單線實作並驗證，還是想啟動 `/swarm` 平行開工（例如同時推進 A3 拓撲貼圖、A4 骨架與 `PostAnimatorRigDriver.cs`、A5 12-Pose ROM Gate）？
