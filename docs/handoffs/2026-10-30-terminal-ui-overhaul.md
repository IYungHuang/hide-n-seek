# Handoff：介面終端機化改造（單人）

- 日期：2026-10-30
- 分支：`feat/screen-immersion`（worktree：`/Users/appgongyong/hide-n-seek-screen-immersion`，不要回主目錄操作）
- 狀態：設計與計畫已完成並 commit，**尚未開始實作**。使用者今晚執行。

## 先讀這三份

1. 設計稿：`docs/superpowers/specs/2026-10-30-terminal-ui-overhaul-design.md`
2. 實作計畫（10 個 Task，照順序做）：`docs/superpowers/plans/2026-10-30-terminal-ui-overhaul.md`
3. 前置工作（已完成）：`docs/design/2026-10-30-screen-immersion-phase1.md` 與 `docs/design/backlog.md` 的 B-024

## 目前進度

- 螢幕沉浸感第一階段已完成並打包：CRT 電源時序、機身外框、REC／時間碼／訊號格、開機自檢、`NO SIGNAL`、`[B]` 簡化。
- 單人出局後現在會等收束與殘光走完再自動重置（`0874d62`）；計畫 Task 7 會把它改成停在結算畫面。
- 工作樹乾淨，分支領先 main 約 15 個 commit，**沒有 push**。

## 使用者已決定（不要重議）

- 範圍只有**單人**。雙人專屬介面（整理室左右分半、玩家 2 手把導覽、手把叫出狀態讀數）與「卡片改成每人各一份」都留給另開的雙人分支。雙人模式必須仍能玩。
- 風格「監控終端機」；遊戲中 HUD 選 **C 攝影機 OSD**（四角資訊、中央淨空）。
- 按住 **Tab** 浮出狀態讀數：面板最多佔該玩家半邊的 50%、貼左、半透明、不暫停；按下與放開各有機械聲。
- 暫停：終端機待機畫面（深綠＋淡 `PAUSED`＋右下操作員資料），不要方格底紋。
- 整理室：一個畫面總結；傷勢人形圖只做顯示對照（資料沒有部位）。
- 字型：點陣，選定 **Cubic 11**（OFL 1.1）。
- 單人死亡改**停在結算畫面**（使用者已同意），不再自動重開。
- 每個 Task 一個 commit，**不 push**（使用者已同意）。

## 我（上一位 Claude）自己定的，使用者尚未明確同意

見設計稿 §7：技能模組區最近 6 張＋`+N`；`HR` 由壓力／體力／瀕危推算；不放假的 `BATT`；操作員顯示 P1／P2；失敗結算評級顯示 `--`；地圖預覽只換字型與外框；常駐小標記 `INJ ▲`。試玩時請使用者看這幾項。

## 執行方式（使用者的決定）

- **一位 Sonnet 子代理人**從 Task 1 做到 Task 10；卡住就回報（BLOCKED），不自己猜設計。
- **主 Claude 當顧問與審查者**：回答子代理人的問題；只有使用者能決定的設計取捨才轉問使用者。**Task 5（HUD）與 Task 7（單人死亡流程）做完後先看 diff 再放行下一個**；全部完成後做一次整體審查。
- 全程繁體中文回覆與回報（使用者偏好，子代理人的英文回報也要轉成繁中）。
- 設計選擇要先提出再決定（使用者偏好）。

## 容易踩的地方

- **Unity 指令**（路徑與測試）：見 `CLAUDE.md` 的 Commands；PlayMode 很慢，用 `-testFilter` 跑單項，最後才跑整套。
- 跑 `GrayboxSceneBuilder.Build` 會讓 `Assets/Scenes/Graybox.unity` 出現無意義的 8 行差異，**不要 commit，`git checkout` 還原**。
- 不要用裸 `git stash`（stash 與主目錄共用）；要暫存請用 `git stash push -u -m "<唯一標籤>"`。
- 已知非本計畫造成的測試狀況：`GrabNoisePlayTests.AStruggleIsNotHeardFromFarAway` 會因迷宮隨機種子而 Inconclusive，不算失敗。`GrabJoltPlayTests.AGrabJoltsTheView` 的門檻已放寬為 3°。
- 字型下載檔視為不信任資料：放獨立空資料夾，只複製 `.ttf` 與 `OFL.txt` 進專案；`.ttf` 的 LFS 規則要與第一個字型檔同一個 commit。
- 現有 UI 字串有 emoji，字型沒有，會變方框；計畫 Task 2 會換成代號。
- 改完遊戲邏輯後要**重新打包 Mac app**（`GrayboxMacBuilder.Build`）並告訴使用者；使用者在 `Builds/macOS/Hide-n-Seek.app` 試玩（這個 worktree 裡）。
- `PlayerCameraBob.ReduceMotion`（`[V]`）與 `CrtScreen.SimplifiedFx`（`[B]`）都要壓低新動畫。
- 視覺比對工具：Unity 選單 `Hide-N-Seek > Capture Screen FX (Play Mode)`，輸出到 `Logs/ScreenFx/`。

## 殘留的暫時物

- 視覺 brainstorm 伺服器（埠 51424）可能還在跑；工作目錄的 `.superpowers/` 已加進本機 `.git/info/exclude`，不會被 commit。需要時可用 `bash <superpowers>/skills/brainstorming/scripts/stop-server.sh` 停掉，不影響實作。
- 專案記憶：`/Users/appgongyong/.claude/projects/-Users-appgongyong-hide-n-seek/memory/MEMORY.md`（繁體中文、重打包、計畫執行流程）。

## 給子代理人的起手提示（可直接貼）

```
你是 Sonnet 子代理人，在 /Users/appgongyong/hide-n-seek-screen-immersion（git worktree，分支 feat/screen-immersion）工作，不要 cd 到其他目錄。
先讀：docs/handoffs/2026-10-30-terminal-ui-overhaul.md、設計稿與實作計畫（路徑見該 handoff）。
照 docs/superpowers/plans/2026-10-30-terminal-ui-overhaul.md 的 Task 1→10 順序，用 TDD 執行；每個 Task 結束 commit（不 push）。
遇到計畫沒寫到、需要設計判斷的地方，停下來回報 BLOCKED 並說明選項，不要自己決定。
Task 5 與 Task 7 完成後先停下來等顧問審查。
全程用繁體中文回報。
```
