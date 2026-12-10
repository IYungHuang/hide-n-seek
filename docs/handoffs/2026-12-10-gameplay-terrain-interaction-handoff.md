# Handoff：增進遊戲性與地形互動重整討論課題

- 日期：2026-12-10
- 分支：`main`
- 基線 Commit：`ea80514`
- 目標：在新對話中接續進行遊戲性提升設計，優先診斷並重整既有地形互動（`LowPassage` 矮通道＋可推／拖／搬剛體物件），定案「地形 × 倖存者＋道具 × 魔王」三角交互的下一階段擴充方向，並排定軟體物理配件、多觸手新魔王與動作／手感項目的施工順序。

---

## 1. 目前專案基線（`ea80514` on `main`）

以下工作均已合併進 `origin/main` 並同步至主工作區：

1. **敘事與系統功能**
   - 11 支 N-TAP-E 敘事影片全部整合進 `Assets/StreamingAssets/Videos/`。
   - **B-029 Plan 4**：第 6 層起配置圖掃描器（`PickupType.LayoutScanner`）已實作並通過測試，待實機試玩。
   - **B-032**：12 層成長曲線 Core 規則與壓測已實作（`FloorState`、`FloorCurveTests`），待實機幀率與手感壓測。
   - 11 項既有 PlayMode 測試修復完成。
2. **動畫品質與軟體物理模組（獨立無侵入）**
   - Blender 3 層動畫品質閘門、無狀態 IK／鎖骨解算、跨動作 Profile 與黃金測試。
   - 6 組獨立軟體物件（`SurvivorCape`、`TatteredCloak`、`ArmourWaistcloth`、`Whip`、`Tentacle`、`MetalChain`）、`SoftAttachmentRig`、試穿展示間（Try-On Studio）、多觸手叢集與螺旋勾捲（`SoftTentacleClusterController`）、迷宮牆壁／圓柱／深淵氣流碰撞橋接、`SoftWindZone` 與程式化擬音原型。
3. **待整併文件提醒**
   - 目前根目錄新增了 `BACKLOG.md`，與既有 `docs/design/backlog.md` 並列。建議在本輪遊戲性討論定案後，將 `BACKLOG.md` 整併進 `docs/design/backlog.md` 作為單一來源（Single Source of Truth）。

---

## 2. 核心課題一：既有地形互動檢討與重整

### 2.1 現況盤點與程式參數
根據實機回饋，`LowPassage` 矮通道（鑽洞博弈）與可推／拖／搬剛體物件目前在實戰中體驗不佳。現行相關實作與數值如下：

- **`LowPassage` 矮通道**（`Assets/Scripts/Core/Map/PropBox.cs`、`PropPlanner.cs`、`PropCatalog.cs`）
  - 尺寸：長 `2.4m`、內寬 `1.2m`、頂部下緣高 `1.2m`、總高 `1.5m`（`Anchored = true`，質量 `1500 kg`）。
  - 玩法定位：玩家需蹲伏／低姿鑽過，用來卡住大型魔王或繞背。
- **可推／拖／搬剛體物件**（`PropCatalog.cs`、`Assets/Scripts/Runtime/Physics/PropGrip.cs`、`GripSpring.cs`）
  - `SmallCrate`（小木箱）：`15 kg`、`HalfX = 0.25m`、`HalfZ = 0.20m`、`Height = 0.40m`（`Anchored = false`）
  - `SingleCylinder`（單氣瓶）：`70 kg`、半徑 `0.115m`、高 `1.45m`（`Anchored = false`）
  - `GasCylinder`（氣瓶組）：`200 kg`、`HalfX = 0.55m`、`HalfZ = 0.44m`、`Height = 1.90m`（`Anchored = false`）
  - `RoboticArm`（機械臂）：`600 kg`（目前已鎖定 `Anchored = true`）
- **核心節奏壓力**
  - 房間地刺約每 **20 秒** 構成強迫移動壓力，玩家基礎行走速度約 `1.4 m/s`（`SurvivorLocomotion.WalkSpeed`）。

### 2.2 待確認診斷問題（新對話開場先釐清）
1. **`LowPassage` 矮通道不好用的主因？**
   - A. **入口對準與進出卡頓**：`2.4m` 長、`1.2m` 內寬太窄，地刺壓力下容易卡邊或忘記先蹲伏而撞頭。
   - B. **戰術收益不足**：鑽過去後魔王很快從另一側繞過，沒有拉開足夠距離或安全緩衝。
   - C. **視覺／定位辨識度低**：混亂逃生時不易第一時間認出哪裡有矮通道。
2. **可推／拖／搬剛體物件不好用的主因？**
   - A. **時間成本不划算**：在 20 秒地刺逼迫下，停下來抓／推／搬幾乎沒有足夠戰術回報。
   - B. **手感與物理太黏／太重**：`PropGrip` 抓取推拉時容易卡牆、翻倒或轉向不順。
   - C. **用途不夠明確**：不確定搬運能帶來什麼決定性收益（擋門、卡位、墊高或阻斷追擊）。
3. **重整取捨方向（二選一或混合）**
   - **路線 A（簡化並強化爽感）**：例如矮通道改為靠近／衝刺時「自動低姿滑穿」並提供明確視野盲區或繞背緩衝；可搬物件改為單鍵輕便投擲／卡門栓／觸發翻倒障礙，大幅降低操作摩擦。
   - **路線 B（汰除低收益互動）**：將冗餘的剛體搬運移除或降為純環境掩體／碎片，把開發與玩家注意力集中到高收益的新地形三角交互。

---

## 3. 核心課題二：地形擴充方向（「地形 × 倖存者＋道具 × 魔王」三角交互）

延續 `BACKLOG.md` 所列四個候選切入維度，建議在確立重整路線後挑選 1～2 個高辨識度垂直切片先做設計與 Core 契約：

1. **地面材質與聲學／機動差異**
   - 積水／地下水滲漏區（踩踏產生明顯水聲暴露位置，或配合電擊／感測）、油漬／濕滑冷卻液（影響滑行距離與魔王急轉煞車）、碎玻璃／鐵屑地帶（聲音陷阱，迫使慢走或繞路）。
2. **垂直高低差與單向落差**
   - 半層檢修高台、下凹豎井溝槽、脆弱格柵地板；放大重裝魔王（`HeavyOni`）、潛行魔王（`StalkerOni`）與未來多觸手魔王的體型與路徑差異。
3. **光影與能見度分區**
   - 斷電死角、閃爍應急燈、蒸汽霧室、牆面長影子預警（可銜接 B-022）。
4. **房內可觸發工業機關**
   - 高壓蒸氣閥／冷卻管（短暫遮蔽視線或阻擋通道）、懸吊重物／配電箱，以及狹窄走廊 vs. 開闊豎井房與觸手軟體碰撞的戰術地形連動。

### 設計護欄（避免重蹈高摩擦覆轍）
- **20 秒地刺相容性**：任何新地形互動都必須能在 **1～2 秒內直覺觸發與判讀**，不能要求玩家長時間站樁操作。
- **三方連動原則**：盡量讓同一地形要素同時影響「倖存者機動／風險」、「道具用途」與「魔王行為／限制」，而非單純裝飾。

---

## 4. 關聯待辦與後續排程參考（`BACKLOG.md` + `docs/design/backlog.md`）

地形核心玩法討論收斂後，可依序對接以下已備妥模組或高優先項目：

1. **軟體物理配件正式掛載與多觸手新魔王**
   - 決定 6 組獨立軟體物件（`SurvivorCape`、`TatteredCloak`、`ArmourWaistcloth`、`Whip`、`Tentacle`、`MetalChain`）在 `Survivor` / `HeavyOni` / `StalkerOni` 的正式掛載部位與組合。
   - 延續 `SoftTentacleClusterController` 與螺旋勾捲（`TargetWrapRadius`），建立獨立 `SoftAttachmentProfile` 資產並在 `HideNSeek.Core` 補上多觸手新魔王（B-033 候選）的「攔截／減速／拉扯」純邏輯契約與單元測試。
2. **擬音真實採樣化（Sample Pool ＋ 連續摩擦 Loop）**
   - 將 `SoftPhysicsMaterial` / `SoftBodyAudio` 目前的程式合成原型音，替換為 `AudioClip[] CustomClips` 變體池（One-Shot）＋ 依 `TipSpeed` 驅動的連續摩擦 Loop。
3. **動作與操作手感項目**
   - `HeavyOni` / `StalkerOni` 多視角動作審校與精修（比照 `Survivor` 8 向 BlendTree 標準）。
   - **B-034**：手握物品的姿勢重做。
   - **B-035**：被 Breaker 壓制後的起身動作統一。
   - **B-037**：手電筒照射的物理性處理（從手上照出而非鏡頭聚光燈）。

---

## 5. 建議新對話開場步驟

1. 先回答 **第 2.2 節** 的 3 個診斷問題，定調 `LowPassage` 與可推／拖／搬物件是要「簡化強化」還是「汰除重構」。
2. 從 **第 3 節** 挑出 **1～2 個** 最想優先實驗的地形三角交互維度，拆出最小可玩驗證（Core 規則契約 + 單房實測場）。
3. 確認定案後，將結論寫入 `docs/design/decisions.md`、整併 `BACKLOG.md` 與 `docs/design/backlog.md`，再進入實作。
