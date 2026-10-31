# 手持道具 3D 模型：生成提示詞

- 日期：2026-10-30
- 用途：使用者用 Meshy 等工具生成；Claude 匯入 Blender，以 Survivor 骨架逐一擺出右手握姿，截圖確認後才進遊戲。
- 對應：`PickupType`（`Assets/Scripts/Core/Items/TacticalItem.cs`）、握法分類見 `2026-10-29-first-person-body-design.md` §6.6。

## 共同要求（每個提示詞都加上）

> single object only, no hands, no stand or base, no text, no logos, no brand marks, worn industrial survival style, realistic PBR texture, scratched and slightly dirty, clean silhouette, centered, lying along one straight axis

- 外觀原創、無商標（D-008）。
- 生成後我會減面到每個約 2,000–6,000 面、統一成公尺單位、量好真實大小。
- 多向圖：前、側、上三個方向即可。

## 清單

| # | 遊戲名稱 | PickupType | 握法 | 真實大小 | 提示詞 |
|---|---|---|---|---|---|
| 1 | 老舊強光手電筒 | TacticalFlashlight | 反握（頭旁） | 長 24 cm，燈頭直徑 5 cm，筒身直徑 3 cm | old heavy aluminium tactical flashlight, 24 cm long, wide 5 cm lens head, 3 cm knurled grip tube, rubber tail switch button, chipped dark grey paint showing bare metal, slightly dented |
| 2 | 急救針劑 | MedicalInjector | 拳握、針朝下 | 長 15 cm，直徑 2.2 cm | medical auto-injector pen, 15 cm long, 2.2 cm diameter, white and green plastic body, orange safety cap on one end, clear window showing liquid, grip ridges in the middle |
| 3 | 腎上腺素 | AdrenalineShot | 拳握、針朝下 | 長 13 cm，直徑 2.5 cm | emergency adrenaline auto-injector, 13 cm long, 2.5 cm diameter, chunky yellow and black hazard striped body, red trigger cap, rubber ribbed grip |
| 4 | 金屬噪聲罐 | DecoyBeacon | 整手包握 | 直徑 6.5 cm，高 11 cm | dented tin can noisemaker, 6.5 cm diameter, 11 cm tall, rusty steel, screw-on lid with a small wind-up key, loose bolts rattling inside visible through a punched hole, taped with grey duct tape |
| 5 | 滅火煙霧彈 | SmokeGrenade | 整手包握 | 直徑 6 cm，高 13 cm | cylindrical smoke canister, 6 cm diameter, 13 cm tall, olive green metal, vent holes on top, pull ring and safety lever on the side, stenciled colour band without letters |
| 6 | 高壓保險絲 | FuseCell | 整手包握 | 直徑 4 cm，長 12 cm | large industrial high-voltage cartridge fuse, 12 cm long, 4 cm diameter, cream ceramic body, copper end caps with flat blade terminals, scorch marks |
| 7 | 開鎖工具包 | LockpickKit | 正握 | 手柄長 10 cm | folding lockpick tool, 10 cm black metal handle with several thin picks and a tension wrench fanned out of one end, like a pocket knife, worn grip tape |
| 8 | 戰術門阻器 | DoorJammer | 正握 | 長 14 cm，高 5 cm | steel and rubber door wedge jammer, 14 cm long, 5 cm tall, rubber wedge base with a folding steel brace arm and a T handle on top |
| 9 | 手動齒輪曲柄 | ManualCrank | 正握 | 長 30 cm | L-shaped hand crank tool, 30 cm steel shaft with a square socket on one end, a rotating wooden grip handle on the short arm, rusty and oily |
| 10 | 藍色／紅色門禁卡 | BlueKeycard／RedKeycard | 拇指食指捏 | 8.6 × 5.4 × 0.08 cm | **不用生成**：卡片太薄，生成工具容易做壞；我在 Blender 直接做一張，兩種顏色換貼圖 |

## 握姿參考（圖片與參考模型）

用途：給 Claude 擺骨架握姿時對照手指位置。參考模型只用來看，不進遊戲（沒有骨架，生成的手常有手指黏在一起或多一根，挑最正常的）。

### 模板

把下表的「握姿描述」填進 `{GRIP}`。

**參考圖（每個道具兩張）**

- 第一人稱：`first-person view from the eyes, a realistic right human hand wearing a tan fingerless work glove, {GRIP}, hand at the lower right of the frame, forearm entering from the bottom right edge, elbow out of frame, dim industrial corridor background, neutral lighting, photo reference, no text`
- 側面特寫：`close-up side view of a realistic right human hand wearing a tan fingerless work glove, {GRIP}, plain grey background, studio lighting, every finger clearly visible, anatomy reference photo, no text`

**參考 3D 模型（每個道具一個）**

`a realistic right human hand cut off at the wrist, wearing a tan fingerless work glove, {GRIP}, the item and the hand as one object, natural adult hand size, five fingers with correct anatomy, no arm, no stand, no text, no logos`

### 握姿分類（6 類，每類生成一組參考就好）

同一類的道具手勢幾乎一樣，只差道具粗細；每類只要生成一組（兩張圖 + 一個參考模型），用括號裡的「代表道具」來生成，其他道具由 Claude 依大小微調手指。

| 類 | 握姿 | 包含的道具 | 代表道具 | {GRIP} |
|---|---|---|---|---|
| A | 反握舉在頭旁 | 老舊強光手電筒 | 手電筒 | holding an old 24 cm aluminium flashlight in a reverse ice-pick grip, fist raised beside the right cheek, the lens head sticking out of the pinky side pointing forward, thumb wrapped over the index finger, tail switch under the thumb |
| B | 拳握、針頭朝下 | 急救針劑、腎上腺素 | 急救針劑 | holding a 15 cm medical auto-injector pen in a tight fist, needle end pointing down out of the pinky side, thumb resting on the top cap, ready to stab into the thigh |
| C | 側握直立圓罐（準備丟） | 金屬噪聲罐、滅火煙霧彈 | 煙霧彈 | gripping a 13 cm tall, 6 cm wide olive green smoke canister upright from the side, all four fingers wrapped around the body holding the safety lever down, thumb on the opposite side near the pull ring, ready to throw |
| D | 拳握橫向棒狀把手 | 戰術門阻器（T 把手）、手動齒輪曲柄（鋼桿）、高壓保險絲 | 曲柄 | holding a 3 cm thick steel bar horizontally in a firm power grip, the bar lying across the palm, all four fingers wrapped around it, thumb closing over the index finger, bar ends sticking out on both sides of the fist |
| E | 筆刀握、食指伸直 | 開鎖工具包 | 開鎖工具 | holding a 10 cm folding lockpick handle like a pen-knife, index finger extended along the top, thin picks pointing forward |
| F | 拇指食指捏卡 | 藍色門禁卡、紅色門禁卡 | 門禁卡 | pinching a thin plastic ID keycard between the thumb and the side of the index finger, the other fingers loosely curled, card held upright ready to swipe |
| G | 被抓時雙手推開（無道具，雙手） | 被魔王抓住時 | — | first-person view, both bare hands wearing tan fingerless work gloves pushing hard against a large creature's chest right in front, arms almost straight coming up from the bottom left and bottom right corners, palms flat forward, fingers spread, elbows slightly bent and below the hands, struggling |

## 之後的流程

1. 使用者生成 1–9，放到 `~/Downloads/` 的資料夾後告訴 Claude。
2. Claude 匯入 Blender，量好大小，讓右手真正包住每個道具擺姿勢，每個姿勢先傳截圖給使用者確認。
3. 確認後才匯出到 `Assets/Art/Items/`（Git LFS），取代遊戲裡的灰盒與程式算的手指彎曲。
