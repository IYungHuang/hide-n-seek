# 角色「身體」與「外觀」分離：設計

日期：2026-10-24
狀態：待使用者核准
範圍：灰盒階段的重構，為之後的 3D 模型、骨架與動畫鋪路。**不改任何玩法。**

## 為什麼做

之後必定會加入遊戲美術與有骨架的 3D 角色，而且不一定是人形（可能很矮、很長、四隻腳、沒有手腳）。現在角色的「樣子」和「判定」綁在一起：

- 魔王的樣子是一個膠囊加一條眼睛橫桿，尺寸直接寫在 `GrayboxBootstrap` 裡。
- 判定用的尺寸散在各處：魔王眼睛高度 0.8、玩家頭高 1.5、玩家半徑 0.35、魔王半徑 0.45（門與防穿牆各寫一次）、抓人距離 1.4、攝影機高度 1.65、`CharacterController` 的高與半徑、玩家身體標記的大小。
- 沒有動畫的入口：魔王的狀態（巡邏、調查、追逐、埋伏、疲累）、速度與受傷都只在程式裡。

換模型時這些數字全部會錯，而且要改很多處。

## 目標

1. **身體規格集中成一份資料**（`BodySpec`）：半徑、高度、眼睛位置（含往前偏移）、被看見與被抓的目標高度、抓人距離、第一人稱攝影機高度。規則與判定一律讀這份資料，不再有散落的魔術數字。預設值等於現在的數字。
2. **外觀是可替換的子物件**，規則不認得它長什麼樣。外觀實作一個介面，每幀收到角色的「姿態」（狀態、移動速度、轉身、受傷、出局），自己決定怎麼動畫。
3. **灰盒外觀變成其中一個外觀實作**（膠囊加眼睛、玩家的有色標記），行為與現在完全一樣。之後的模型外觀（有 `Animator` 的 prefab）只要實作同一個介面。
4. **規則不依賴骨架或形狀**：視野、聽覺、抓人、過門、防穿牆都只看 `BodySpec`。

## 非目標

- 實際的美術、模型、`Animator`、IK、根位移（root motion）、換模型的工具。
- 第一人稱的手臂或武器模型。
- 任何玩法、數值、AI、輸入的改變。
- 把外觀 prefab 接進場景的流程（等有真實模型再做；現在只留接口）。

## 反目標（做到了也算失敗）

- 任何既有測試的行為改變，或測試數字被調整來遷就重構。
- 規則程式去讀外觀物件的位置、大小、碰撞體或骨架（`Renderer.bounds`、`Animator`、子物件名稱）。
- 外觀物件帶有會影響物理的碰撞體或剛體。
- 每幀配置記憶體（姿態用結構，不用 `new` 類別）。
- 外觀換掉後，視野扇形、呼吸聲、門的判定位置跟著跑掉。

## 約束

- `BodySpec` 與姿態型別放 `HideNSeek.Core`（純 C#，不引用 Unity），可單元測試。外觀介面與灰盒外觀放 `Runtime`。
- 灰盒外觀必須能被替換：移除或換成別的實作，規則與測試照常運作。
- 玩家的第一人稱：攝影機高度與「自己的身體標記」由 `BodySpec` 與外觀決定；單人時沒有身體標記，行為不變。
- 重構完成後 EditMode 與 PlayMode 全部通過，重新打包 Mac app 並告知。

## 設計

**身體規格（Core）：** `BodySpec`（`[Serializable]`，像 `StaminaTuning`）。欄位：`Radius`、`Height`、`EyeHeight`、`EyeForward`（眼睛往前的偏移，細長的怪物用）、`SightTargetHeight`（被別人看見、被光線檢查時瞄準的高度）、`CatchReach`（抓人距離，從中心算）、`CameraHeight`（第一人稱用）。預設：`BodySpec.Player`（半徑 0.35、高 1.8、攝影機高 1.65、視線目標 1.5）與 `BodySpec.Oni`（半徑 0.45、高 2.2、眼睛高 0.8、抓人距離 1.4）。數值全部取自現在的程式，不改。

**姿態（Core）：** `CharacterPose` 結構：`Mode`（`Idle / Walk / Run / Sprint / Patrol / Investigate / Chase / Ambush / Exhausted / Out / Escaped`）、`Speed01`（0 到 1 的移動速度比）、`TurnRate`（轉身快慢，度／秒）、`HurtPulse`（剛受傷的短暫旗標）。由 `PlayerController` 與 `OniController` 每幀組出來。

**外觀介面（Runtime）：** `ICharacterView { void Apply(in CharacterPose pose, float deltaTime); }`，由掛在角色底下的 `MonoBehaviour` 實作；控制器用 `GetComponentsInChildren<ICharacterView>` 找到它們（可以多個，例如身體加特效），沒有任何外觀也正常運作。

**灰盒外觀（Runtime）：** `GrayboxCharacterView`（取代 `GrayboxBootstrap` 裡現在手工拼的膠囊、眼睛、玩家標記）：依 `BodySpec` 與顏色建出膠囊與眼睛橫桿，沒有碰撞體。眼睛橫桿與魔王顏色也在這裡。

**消費方：** 控制器與判定改讀 `BodySpec`：`PlayerController`（`IDoorBody.Radius`、`CharacterController` 尺寸、攝影機高度）、`OniController`（`IDoorBody.Radius`、眼睛位置與視線目標、`ResolveScenery` 的膠囊、抓人距離）、`OniVisionFan`（眼睛位置）、`GrayboxBootstrap`（建立時套用規格）、`PlayerRig`（身體標記由外觀負責）。

## 留給建造者決定

- `BodySpec` 在 Unity 裡的存放方式（控制器上的 `[SerializeField]` 欄位，或獨立元件）。
- 姿態各欄位由控制器如何計算（例如 `Speed01` 取實際速度除以該狀態的最大速度）。
- 灰盒外觀如何處理「自己看不到自己的身體」（現有圖層做法可保留）。
- 測試如何證明「規則不依賴外觀」：例如拿掉外觀仍通過既有的魔王與門測試。

## 驗收

- 所有 EditMode 與 PlayMode 既有測試不改就通過；新增 `BodySpec` 預設值測試、姿態對應測試、「沒有外觀也能跑」測試、「換一個不同尺寸的 `BodySpec`，視野／抓人／過門／防穿牆都跟著用新尺寸」測試。
- 程式裡不再有散落的身體尺寸魔術數字（`0.35f`、`0.45f`、`1.65f`、`1.5f`、`0.8f`、`1.4f` 等只出現在 `BodySpec` 的預設值）。
- 試玩時看起來與玩起來和重構前相同。
