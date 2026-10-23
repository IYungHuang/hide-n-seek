# Hide-n-Seek

第一人稱多人迷宮追逐遊戲，暫定名稱 `hide-n-seek`。

玩家在由六邊形蜂巢房間組成的迷宮中移動，透過 2–5 個出口不斷做出路線選擇，在時間壓力、房間陷阱與魔王巡邏之間猜測對方的下一步。

## 目前狀態

Unity 灰盒已可執行，使用 Unity `6000.3.10f1`、Built-in Render Pipeline 與舊 Input Manager。

目前灰盒包含：

- 4×4 六邊形蜂巢房間，每房最多 6 個相鄰房間，以窄門（1.8 公尺）連接：雙向擺盪門，擋視線不擋聲音，推開會發出聲音並讓推門者短暫減速；門另一側有東西時門會被卡住
- 第一人稱移動、滑鼠視角；三檔移動：Ctrl 走路（安靜）、預設跑步、Shift 衝刺（大聲）；Space 跳躍
- 體力：跑步、衝刺、跳躍消耗體力，走路與靜止回復；被地板刺刺傷會留下傷勢，降低回復與移動速度
- 預設 2 隻魔王，各自主動巡邏、記住最後接觸位置、搜索附近房間，並被刺聲或大聲移動吸引
- 魔王失去視線後會依最後位置與移動方向繼續追，不會一換房就立刻放棄
- 每房 5 秒停留壓力；超過 5 秒地板刺升起並每 1.5 秒造成 1 點傷害
- 3 點生命值與受傷短暫無敵
- 魔王會依聲音、視線、最後已知位置與相鄰房間動靜追蹤玩家
- 程序生成灰盒音效：腳步、跳躍、落地、受傷、魔王警戒、勝敗
- 綠色逃脫點與回合重置
- 即時 HUD：HP、房間座標、停留時間、魔王數量、危險警告

### 開啟灰盒

1. 用 Unity Hub 開啟這個 repo 根目錄。
2. 開啟 `Assets/Scenes/Graybox.unity`。
3. 按 Play。

操作：`WASD` 跑步、按住 `Ctrl` 走路（安靜）、`Shift` 加向前衝刺（耗體力、大聲）、滑鼠視角、`Space` 跳躍、靠近並面向門按住 `E` 窺看門縫（只能走路）、`M` 靜音／取消靜音、`R` 重置回合。跳躍只能在地面發動，不能連跳，也不會免疫地板刺傷害；落地會放大腳步聲。按 `Esc` 會暫停並解鎖滑鼠，暫停畫面可用滑鼠點 `Resume` 或 `Quit`；也可按 `Q` 直接離開、按 `Esc` 繼續。若編輯器內游標解鎖，點擊 Game 視窗可重新鎖定。

### 重建灰盒場景

Unity 選單：`Hide-N-Seek > Build Graybox Scene`。

或使用命令列：

```bash
/Applications/Unity/Hub/Editor/6000.3.10f1/Unity.app/Contents/MacOS/Unity \
  -batchmode -nographics -quit \
  -projectPath "$(pwd)" \
  -executeMethod HideNSeek.EditorTools.GrayboxSceneBuilder.Build \
  -logFile /tmp/hide-n-seek-build.log
```

### 打包 macOS App

Unity 選單：`Hide-N-Seek > Build macOS App`。

或使用命令列：

```bash
/Applications/Unity/Hub/Editor/6000.3.10f1/Unity.app/Contents/MacOS/Unity \
  -batchmode -nographics \
  -projectPath "$(pwd)" \
  -buildTarget StandaloneOSX \
  -executeMethod HideNSeek.EditorTools.GrayboxMacBuilder.Build \
  -logFile /tmp/hide-n-seek-mac-build.log
```

輸出：

- `Builds/macOS/Hide-n-Seek.app`
- `Builds/Hide-n-Seek-macOS.zip`（若手動建立壓縮檔）

`Builds/` 已被 `.gitignore` 忽略，不會進版控。Build script 會自動把內建 `Standard` shader 加入 Always Included Shaders，避免 player build 時材質 shader 被 strip。

### 尚未實作

- 多人連線與 server-authoritative 判定
- 其他門種（重門、上鎖的門）
- 能力卡／藥水
- 魔王由玩家操作或混合模式
- 房間效果型卡片（`P-001`，暫緩）

## AI skills

`.opencode/skills/` 放了這個專案的 Unity 工作流程，以及從 GitHub 精選、可直接載入的公開 Unity skills：

- [Unity-Technologies/skills](https://github.com/Unity-Technologies/skills)：官方 Unity workflow skills（Unity Companion License）
- [gamedev-skills/awesome-gamedev-agent-skills](https://github.com/gamedev-skills/awesome-gamedev-agent-skills)：Unity 6.3 C#、物理、build、ScriptableObject、NavMesh（Apache-2.0）

完整清單、來源 commit 與授權檔案見 [`.opencode/skills/README.md`](.opencode/skills/README.md)。`unity-mcp-orchestrator` 另外安裝在 OpenCode 全域 skills 路徑。

## 設計文件

- [2026-10-23 初始設計討論](docs/design/2026-10-23-initial-design-discussion.md)
- [決策紀錄](docs/design/decisions.md)
- [Backlog](docs/design/backlog.md)

## 核心關鍵字

- 第一人稱
- 2–5 人多人
- 六邊形蜂巢迷宮
- 每房最多停留 5 秒
- 房間陷阱與生命值
- 能力卡／藥水
- 魔王路線猜測博弈
- 短回合、可重複遊玩

## 重要方向

- 迷宮的難點不是「算出最短路徑」，而是「猜魔王下一步會走哪條路」。
- 房間壓力逼玩家移動；能力卡可以買時間，但必須付出暴露、聲音、位置或後續風險。
- 第一版能力卡以**個人效果**為主；房間效果先記錄，不急著實作。
- 參考經典節目關卡的追逐感，但名稱、角色、美術與規則細節全部原創，不直接複製 IP。
