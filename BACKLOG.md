# Hide-N-Seek 專案 Backlog

## 軟體物理與擬音音效（Soft-Body & Foley）

- [ ] **軟體物理擬音精修：替換為真實採樣音庫（Sample Pool）＋ 連續摩擦 Loop 音軌**
  - **現況**：已完成物理觸發骨架（[SoftAcousticModel.cs](Assets/Scripts/Core/Character/SoftAcousticModel.cs)、[SoftBodyAudio.cs](Assets/Scripts/Runtime/SoftBodyAudio.cs)）與 [SoftPhysicsMaterial.cs](Assets/Scripts/Runtime/SoftPhysicsMaterial.cs) 聲學參數，目前暫以程式合成波形（Procedural DSP）作為原型佔位音。
  - **架構升級方向**：
    1. **多變體隨機池（Round-Robin Sample Pool）**：在 `SoftPhysicsMaterial` 新增 `AudioClip[] CustomClips`（留空時保留程式合成 fallback），每種材質配置 **3～5 顆真實錄音 `.ogg/.wav`**，觸發時隨機抽樣（避開上一顆）並加上 `±6%～10%` 音高微調與速度映射音量，消除機械重複感。
    2. **區分瞬態撞擊（One-Shot）與持續摩擦（Loop）**：鐵鍊落地撞擊／鞭擊用 One-Shot 變體池；鐵鍊拖地與強風吹拂布料改為 Loop 連續音軌，直接把音量平滑綁定到 `TipSpeed`。
  - **真實音效素材的三個高 CP 值來源**：
    1. **免費商用擬音庫**：Freesound（篩選 CC0 授權）、Sonniss GDC 年度免費音效包（建議關鍵字：`iron chain clank`、`chain drag concrete`、`whip crack`、`cloth whoosh`、`leather rub`）。
    2. **AI 音效生成工具**：ElevenLabs Sound Effects / Stable Audio 等，以乾聲 studio foley prompt（例如 `"heavy rusty iron chain dropping on concrete, dry studio foley"`）生成多組變體，再用 `ffmpeg` 裁切頭尾與音量正規化。
    3. **現場手錄（DIY Foley）**：布料甩動、皮帶摩擦、金屬鐵鍊碰地在安靜房間用手機錄 10 秒切出 4～5 段變體，往往比合成音更自然。

- [ ] **獨立軟體物件角色掛載排程**
  - 目前 6 個獨立軟體物件（`SurvivorCape`、`TatteredCloak`、`ArmourWaistcloth`、`Whip`、`Tentacle`、`MetalChain`）與 `SoftAttachmentRig` 皆維持無自動綁定狀態，待後續決定各角色（`Survivor`、`HeavyOni`、`StalkerOni`）的掛載部位與組合後再套用。

- [ ] **多觸手新魔王實戰原型預備（獨立 Profile 資產＋抓取／拉扯玩法契約）**
  - 延續已完成的 [SoftTentacleClusterController.cs](Assets/Scripts/Runtime/SoftTentacleClusterController.cs) 與螺旋勾捲（`TargetWrapRadius`），建立可重用的獨立 `SoftAttachmentProfile` 範本，並在 `HideNSeek.Core` 補上「觸手攔截／減速／拉扯」純邏輯契約與單元測試（維持不改動現有 `HeavyOni` / `StalkerOni` Prefab）。

## 角色動作與品質審校（Character Animation）

- [ ] **Oni 角色動作多視角審校與精修（`HeavyOni` / `StalkerOni`）**
  - 比照 `Survivor` 8 向 BlendTree 的審校標準，針對 `HeavyOni` 與 `StalkerOni` 的走路、跑步、側移、後退、轉向、咆哮與攻擊進行多視角影片檢視，修補滑步、關節翻折或動作銜接硬切問題。

## 地形與三方互動（Terrain × Survivor+Items × Boss）

- [ ] **既有地形互動體驗檢討與重整（`LowPassage` 矮通道＋可推／拖／搬剛體物件）**
  - **使用者回饋**：目前的 `LowPassage` 矮通道（鑽洞博弈）與可推／拖／搬剛體物件（小木箱、氣瓶、氣瓶組、機械臂）實戰體驗不佳，可能涉及「20 秒地刺壓力下的時間緊迫感」與「操作性／手感門檻」，待討論診斷並重新設計或簡化。

- [ ] **地形擴充方向草案（強化「地形 vs. 倖存者＋道具 vs. 魔王」三角交互）**
  - 候選切入維度（待後續討論定案）：
    1. **地面材質與聲學／機動差異**：積水／地下水滲漏區、油漬／濕滑冷卻液、碎玻璃／鐵屑地帶。
    2. **垂直高低差與單向落差**：半層檢修高台、下凹豎井溝槽、脆弱格柵地板，放大重裝／潛行／多觸手魔王的體型差異。
    3. **光影與能見度分區**：斷電死角、閃爍應急燈、蒸汽霧室、牆面長影子預警（銜接 B-022）。
    4. **房內可觸發工業機關**：高壓蒸氣閥／冷卻管、懸吊重物／配電箱，以及狹窄走廊 vs. 開闊豎井房與觸手軟體碰撞的戰術地形連動。
