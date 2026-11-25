# 故事系統最小版：第 1 盒（設計草案）

- 日期：2026-11-25（同儕審查後修訂 2026-11-26，修改記錄在文末）
- 狀態：**使用者同意**（2026-11-26，第 7 節四項照建議）。這份只是規格，還沒有實作計畫，也沒有動程式。
- 依據：[故事聖經](../../design/story-bible.md)（10.2 第 1 盒、11 碎片、15 呈現與製作）、[樣本碎片](../../design/2026-11-25-fragment-samples.md)、待辦 B-039。
- 目的：用最小的範圍讓故事在遊戲裡跑起來，試玩時看玩家**會不會讀**（並記錄下來，見 4.6），再決定往下寫多少。

## 1. 範圍

**做：**

1. 第一次選單人開始時，**第 1 盒寄到**，同時拿到沈以恆拆盒的筆記。
2. 另外 **2 份固定開頭碎片**，照順序在每層結束時發（通關或死亡都發）。
3. **第 3 層通關**時，在整理畫面**拆紙袋**：帶子標籤、一對校正報告、剪報（剪報的時刻照這一局填入）。
4. 拆紙袋之後才可能拿到的 **1 份頻道留言**（樣本 4）。
5. **檔案庫**：首頁與整理畫面都能打開；同一件事的版本並排。
6. **跨局、跨關掉遊戲都記得**（B-039 的最小版）。
7. 發放時只**閃一行標題**，不擋畫面、不擋重來（聖經 11.2）。
8. 單人第 1–3 層，`REC` 顯示**帶子上的時刻**，讓剪報對得上（見 4.3）。
9. **記錄玩家有沒有讀**：每份第一次打開的時間與打開次數。

**不做（之後另寫）：**

- 隨機碎片池、照死法抽、越級、重複時的記者筆記。
- 第 2–4 盒、結局、破關後的變化、最終魔王的臉數。
- 雙人模式的發放（雙人時不發；檔案庫照樣能看）。
- 墜落的沉降文件（墜落重來不發、也不算一層結束）。
- 手寫字體、分頁、圖片；介面用語改名、翻錄效果、測站編號牌、配音、標準型第 6 層出場、英文版。

## 2. 內容（這一版的全部文字）

| 編號 | 種類 | 什麼時候發 | 文字來源 |
|---|---|---|---|
| `box1` | 外盒 | 第一次選單人開始（4.2） | 聖經 10.2「收到」：報社、收件人「沈以恆」、沒有寄件人、郵戳模糊、3 卷、1965.4.12 |
| `fixed1` | 沈以恆拆盒的筆記 | 和 `box1` 一起 | 樣本 3；`{收到盒子那天的日期}` 用 `box1` 收到時記下的真實日期 |
| `fixed2` | 操作員錄音（文字） | 第 1 次一層結束 | 「17 號進入 [塗黑] 區，計時開始。」 |
| `fixed3` | 帶子的靜止畫面 | 第 2 次一層結束 | 文字佔位「[靜止畫面 · 第 1 卷 · 測點正對鏡頭]」（圖之後再做） |
| `env1.label` | 帶子標籤 | 第 3 層通關（第一次） | 「場次 0412／測點 17／第 3 卷」 |
| `env1.reportA`、`env1.reportB` | 校正報告（一對） | 同上 | 樣本 1 |
| `env1.clipping` | 剪報 | 同上 | 樣本 2，`{時刻}` 照 4.3 |
| `comment1` | 頻道留言 | 拆紙袋之後的下一次一層結束 | 樣本 4 |

**發放規則：**

- 筆記在盒子寄到時就寫好了，所以 `fixed1` 和 `box1` 一起發；這樣 `fixed2`、`fixed3` 在第 1、2 層結束時就發完，玩家在拆紙袋之前就看過測點的臉（聖經 8）。
- 「一層結束」＝單人通關一層，或單人死亡。墜落重來、按 R 重來、回首頁放棄（`Abandoned`）都不算。
- 跨局累計：第一局死在第 1 層拿到 `fixed2`，第二局第 1 層結束拿到 `fixed3`。
- **一層結束最多發一份**（紙袋算一份），優先順序：紙袋 ＞ 固定碎片 ＞ `comment1`。第 3 層通關時若固定碎片還沒發完，先拆紙袋，固定碎片之後照順序補發。
- 紙袋只拆一次。之後再通關第 3 層（下一局，或從整理畫面重玩），照一般的一層結束處理。
- 層號用 `Run.CurrentFloor`（整理畫面期間它還是剛通關的那一層，`RunState.SelectDraftCard` 才加一）。

## 3. 規則（Core，不碰引擎）

新增 `Assets/Scripts/Core/Story/`：

- **`StoryProgress`**：`[Serializable]` 的純資料類別，公開欄位用 `List<string>` 與基本型別（Core 不碰引擎；序列化交給 Runtime 的 `JsonUtility`，見 4.1）。欄位：收到的盒子、拆過的紙袋、拿到的碎片編號、已發的固定碎片數、`comment1` 是否已發、`box1` 收到的日期、剪報填入的時刻（拆紙袋那一局記下的，之後重看都一樣）、每份第一次打開的時間與打開次數（4.6）。
- **`StoryRules`**：輸入事件，回傳這次要發的東西，不做 IO。
  - `OnSinglePlayerStart(progress, today)` → 第一次就發 `box1` 與 `fixed1`，記下日期。
  - `OnFloorEnded(progress, floor, outcome, clippingSeconds)`，outcome 是通關或死亡 → 照第 2 節的規則。
- **`StoryCatalog`**：第 2 節所有文字（編號、標題、事件分組、版本、內文），寫在 C# 裡，讓字型測試掃得到（第 6 節）。
  - 塗黑在文字裡寫成一個標記（例如 `[[塗黑:4]]`，數字是寬度），由 Runtime 畫成黑色方塊（字型沒有 `█`，聖經第 3 節）。
- **`ReelClock`**：遊戲時間換成帶子上的時刻。
  - 每卷的起點：第 1 卷 09 時 00 分、第 2 卷 11 時 30 分、第 3 卷 13 時 58 分（樣本 1 的 14:02–14:07 落在第 3 卷裡），日期都是 1965-04-12。
  - `ReelTimecode(floor, seconds)`：第 1–3 層回傳帶子時刻，格式和現在一樣是 `13:58:31:15`（寬度不變，不放日期）；第 4 層以後這一版照舊從 0 計。
  - `ClippingTime(seconds)`：剪報的格式「下午 2 時 31 分」。

## 4. 接到遊戲上（Runtime）

### 4.1 存檔

- 新增 `StoryStore`：`Application.persistentDataPath` 下的一個 JSON 檔，用 `JsonUtility` 讀寫 `StoryProgress`。
- `PathOverride` 給測試用（照 `FloorMetricsLog`）；`PathOverride` 改變時重新讀檔。
- 寫檔先寫暫存檔再取代原檔（`FloorMetricsLog` 只追加，沒有覆寫的保護）；讀寫錯誤一律只警告；壞檔就當成沒有進度，並把壞檔改名保留。
- 有東西發出、或檔案庫打開一份時存一次。
- 不用 `PlayerPrefs`（測試會寫到真的設定，沒有保護）。
- Mac app 用 `-startFloor` 啟動（除錯用）時，故事系統不發任何東西、不寫檔，免得寫壞真的進度。

### 4.2 掛在哪裡

| 事件 | 接在 | 做什麼 |
|---|---|---|
| 第一次選單人開始 | `GrayboxGame.SelectPlayers(1)` | `OnSinglePlayerStart`；之後的地圖預覽閃「包裹已收到」 |
| 單人通關一層 | `GrayboxGame.TriggerFloorClear`（只在單人時） | `OnFloorEnded(通關)` |
| 單人死亡 | `GrayboxGame.OnPlayerDown` 的單人分支（設 `DefeatCause` 那裡） | `OnFloorEnded(死亡)` |
| 第一次微震預報、第一次移動 | `ReconfigDirector.OnPhaseChanged`（進入 Warning；Warning→Spreading） | 記到 `FloorStats` 的新欄位 `FirstWarningAt`、`FirstMoveAt`（`Stats.Seconds`；沒有時是 `NaN`，不用 0，因為測試裡 `TriggerNow` 會在第 0 秒觸發） |

- **不要**接在 `EndRound`（雙人失敗和沒有 `Run` 的勝利也走那裡）或 `FinishFloor`（它也記 `Abandoned` 與 `Fell`）。
- 防重入：既有的 `RoundOver` 檢查已經夠；墜落時會先設 `RoundOver`，墜落後不會再算一次死亡。
- `Stats` 會留到整理畫面結束（`PrepareFloorPreview` 才 `Reset`），拆紙袋時第 3 層記下的時刻還在。
- `FirstWarningAt`、`FirstMoveAt` **不加進** `FloorMetricsCsv`（加了會變成 v5 新檔）。

### 4.3 剪報的時刻與 REC

- 剪報的時刻：`FirstMoveAt`；沒有就 `FirstWarningAt`；再沒有就通關時的 `Stats.Seconds`（聖經 10.2）。用 `ReelClock.ClippingTime` 換算（第 3 卷從 13 時 58 分起）。
- `REC`：**新增** `ReelTimecode`，**不改** `CrtHudRules.Timecode`（失敗畫面的「用時」和 `CrtHudRulesTests` 都把它當一段時長）。單人的 HUD 角落與暫停畫面改用 `ReelTimecode`；失敗畫面的「用時」照舊。
- 已知且接受：墜落重來、從整理畫面重玩時 `Stats.Reset`，`REC` 會跳回這一卷的起點；第 4 層以後回到從 0 計。

### 4.4 畫面

- **閃一行**（不擋任何東西，幾秒後淡出）：
  - 整理畫面（單人）：標題區**新加一行**，放在副標下面（約 m+45s；標題區高 64s，放得下），**不取代**副標，免得第 1 層的腰帶訊息不見。例如「新紀錄 · 校正紀錄 K-7（2）· [A] 檔案庫」。
  - 失敗畫面：統計表和選項之間的空位（約 34s，一行 30s）。重來本來就是手動按鍵，不會延遲任何事。
  - 地圖預覽（`box1`）：同一種一行提示，「包裹已收到 · 首頁 [檔案庫]」。
- **拆紙袋**：只是發出三份文件並閃一行「第 1 盒 · 紙袋已拆」，不開視窗、不搶整理畫面的按鍵。
- **檔案庫**：
  - **兩個入口**：首頁選單在「離開」之前多一項「檔案庫」；整理畫面按 `A` 打開同一個檔案庫（唯讀疊層）。只放首頁的話，玩家得先死或放棄一局才讀得到紙袋，就測不出會不會讀。
  - 首頁：`MenuItemCount` 從 4 變 5，「離開」仍是 `default`（`TerminalMenuPlayTests` 用索引呼叫 `ActivateMenu(0)`、`ActivateMenu(2)`，不受影響）。
  - **按鍵攔截**：用一個共用旗標（例如 `MatchController.ArchiveOpen`）。打開時，`GrayboxGame.Update` 首頁分支的 `Esc`／`Q` 離開遊戲、`MatchController` 的 `1`、`2`、`D`、上下鍵、`Enter`，以及整理畫面的選卡、腰帶、`H`、前進鍵，全部先讓給檔案庫；`Esc` 只關檔案庫。
  - 版面：左邊是依事件分組的清單（上下鍵、滑鼠），右邊是內文；同一件事的兩個版本（報告 A／B）並排；未讀的有記號。沒有捲動也不分頁：每份內文都要放得進一頁（第 6 節有測試保證）。
  - 終端機風格，沿用 `TacticalUI`（`DrawGlassPanel`、`MakeStyle`、`Phosphor` 等）；外盒與筆記先用顏色或框區分。
  - 新的介面程式放在 `Assets/Scripts/Runtime` 這一層，不要放進子資料夾（字型掃描只掃這一層）。

### 4.5 雙人與其他模式

- 雙人時不發任何東西、不改進度；檔案庫照樣能看（首頁）。
- 跳過選單的測試啟動（`SkipMenu`）也會發，所以測試一律用 `PathOverride`。

### 4.6 記錄讀了沒

- `StoryProgress` 記每份**第一次打開的時間**（真實時間）與**打開次數**。
- 每次打開，往 `Player.log` 寫一行（例如 `STORYREAD env1.reportA first=… count=…`），試玩後可以讀。

## 5. 版面

- 首頁：1920×1080 時 `Scale` 是 2，現在 4 項的說明文字已經超出底板；加到 5 項要一起調整，並加一個版面測試（1280×720、1920×1080 都不超出）。
- 整理畫面：新的一行不加進 `IntermissionRects`，`TerminalIntermissionPlayTests` 不受影響；另加一個檢查，新的一行不和副標、格子重疊。
- 失敗畫面：一行放得下。

## 6. 測試

- **EditMode（Core）**：
  - `StoryRules` 的發放：`box1`＋`fixed1` 只發一次；固定碎片跨局累計；一層結束最多一份與優先順序；第 3 層第一次通關拆紙袋，之後不再拆；`comment1` 只在拆紙袋後；死亡也算一層結束。
  - `ReelClock`：每卷起點、`ReelTimecode` 格式與寬度、第 4 層以後照舊、`ClippingTime` 格式、`NaN` 的替代順序。
  - `StoryCatalog`：每份內文放得進一頁（行數上限）；塗黑標記的格式正確。
- **PlayMode**：
  - `PlayModeSetUp` 加 `StoryStore.PathOverride`（`OneTimeSetUp` 設、`OneTimeTearDown` 清）；檢查發放順序的測試在自己的 `SetUp` 刪掉這個檔（整個測試回合共用同一個暫存檔，進度會累積）。
  - 存檔：存讀來回、壞檔、暫存檔取代。
  - `GrayboxBootstrap.StartFloor = 3` 開在第 3 層，`ReconfigDirector.TriggerNow()` 讓移動提早發生，通關後檢查紙袋三份都在、剪報的時刻正確。
  - 單人死亡後失敗畫面出現那一行，`OverAcceptsInput` 的時間不變；墜落重來不發。
  - 首頁多一項「檔案庫」；檔案庫打開時 `Esc` 只關檔案庫、不離開遊戲；整理畫面 `A` 打開、`Esc` 關閉，前進鍵不會穿透。
  - 首頁版面測試（第 5 節）。
- **字型**：新增一個測試，把 `StoryCatalog` 的全部文字丟給 `TtfGlyphs.Missing`；新的固定字串（「檔案庫」「新紀錄」「包裹已收到」等）加進 `MenuLabels`／`DefeatLabels`。
- **跑哪些**：`SetUpFixture`、`OnPlayerDown`、`SelectPlayers` 是所有 PlayMode 測試共用的路徑，照「動到共用邏輯就跑全套」，實作完要跑一次 PlayMode 全套。

## 7. 使用者的決定（2026-11-26，四項都照建議）

1. **D-015 現在擴寫**：局外除了解鎖內容與卡片收藏，也保留敘事進度；寫明「只存敘事進度，不影響玩法」（不違反 D-016）。已擴寫（decisions.md D-015）。
2. **REC 顯示帶子時刻（A 案）**：照 4.3，新增 `ReelTimecode`、不改原本的 `Timecode`，只動單人第 1–3 層的 HUD 角落與暫停畫面。採用。
3. **`fixed3` 先用文字佔位**，圖之後再做。採用。
4. **`fixed1` 和 `box1` 一起發**（第 2 節）：這是為了讓臉在拆紙袋前出現而做的調整，和聖經 10.2 原本「第 1、2 層的固定開頭碎片」略有不同；已同意，聖經 10.2、11.2 已跟著改。

## 同儕審查與修改記錄（2026-11-26）

一位獨立審查者對照實際程式（`GrayboxGame`、`RunState`、`ReconfigDirector`、`MatchController`、`GrayboxHUD`、`CrtScreen`、`FloorMetricsLog`、相關測試）讀過初版；Claude 抽查了 `BeginPlay` 一開頭就關掉預覽、首頁 `Esc`／`Q` 在 `GrayboxGame.Update` 直接離開遊戲、回首頁過了第 1 層會開新局這三點，屬實。照意見改了：

- 檔案庫加上整理畫面的入口（按 `A`）：只放首頁，玩家要先死或放棄一局才讀得到紙袋。
- `box1` 改接 `SelectPlayers(1)`：接在 `BeginPlay` 時，地圖預覽已經關掉，提示看不到。
- 按鍵攔截改用共用旗標，涵蓋 `GrayboxGame.Update` 的 `Esc`／`Q` 與首頁、整理畫面的其他按鍵。
- 補上塗黑標記與繪製、`box1` 收到的日期欄位。
- 新增「記錄讀了沒」（4.6）：原本的目的沒有量測。
- REC：新增 `ReelTimecode`、不改 `Timecode`；寫明每卷起點、第 4 層以後照舊、重來時跳回起點。
- 發放規則補齊：一層結束最多一份、優先順序、紙袋只拆一次。
- 死亡改接 `OnPlayerDown` 的單人分支；不接 `EndRound`、`FinishFloor`。
- `FirstWarningAt`／`FirstMoveAt` 用 `NaN` 代表沒有，不加進 CSV。
- 存檔改用 Core 的 `[Serializable]` 類別＋ Runtime 的 `JsonUtility`；先寫暫存檔再取代；`PathOverride` 改變時重讀；測試自己刪檔；`-startFloor` 時不寫檔。
- 版面：首頁 5 項要調整並加測試；整理畫面新加一行而不取代副標。
- 砍掉：「17 號是否已用」（沒有地方讀它）、手寫字體、分頁。
- `fixed1` 改成和 `box1` 一起發（Claude 的接法，解決審查者提的「測點的臉要到拆紙袋後才出現」），列入第 7 節待使用者決定。
- 測試：實作完跑一次 PlayMode 全套（動到共用路徑）。
