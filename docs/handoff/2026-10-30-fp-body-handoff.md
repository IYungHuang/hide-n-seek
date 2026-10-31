# 交接：第一人稱全身與手臂姿勢（2026-10-30 晚上用）

## 狀態一句話

`fp-body-plan-1` 分支，**全部未 commit**（約 60+ 檔）。全身模型、獨立手部鏡頭、8 個 Blender 手臂姿勢已進遊戲，Mac 版已重建（含 8 個姿勢）。下一步：補回子代理拿掉的三項效果（見「待辦 1」）。

## 使用者規則（務必遵守）

- 所有對使用者的文字（含工具呼叫間的一行說明、wrap_up 每個欄位）一律**繁體中文**。
- 寫程式交給 **Sonnet 子代理**（`model: sonnet`）；新任務開新的子代理、簡短說明，省 token。卡住時以 `BLOCKED:` 回報。
- 子代理說「修好了」要**親自驗證**：比對新舊截圖像素（曾有一輪只差約 1,000 像素卻回報已修好），看截圖再傳給使用者（SendUserFile，中文檔名，複製到 scratchpad）。
- **手臂/手部姿勢一律在 Blender 用真骨架擺、截圖給使用者確認**，不要用程式數字推算（使用者否決過三輪程式 IK）。
- 設計選擇先問使用者；**不可擅自拿掉使用者指定的效果**。
- commit/push 只在使用者要求時做；改了玩法就重建 Mac 版並告知。

## 2026-10-31 更新：待辦 1 已完成

- Blender 新增 `pose_push_far`、`pose_push_pulled`、`pose_aim_start`、`pose_aim_release`（`sv_pose_lib2` 有 `load`、`push_variant2`、`left_from_aim`、`protract`、`make_action`），ArmPoses.fbx 共 12 個 take。推遠與甩出有轉動鎖骨（Shoulder）往前。
- 遊戲：推開依進度 push→push_far、沒進展時混向 push_pulled（0.3 秒）；瞄準 aim_start→aim 依蓄力，放開 0.2 秒為 aim_release；蓄滿時右手出畫（使用者選「照真實，出畫」）。
- 上半身：兩段計算，第一段姿勢配靜止軀幹、記下手在鏡頭座標的位置，第二段軀幹改回動畫（扣掉片段平均前傾、只留晃動，`TorsoMeanRate` 1.5），雙骨 IK 把手拉回 70%（`HandPinWeight`）。
- `GrabPlayTests.TheHeldItemDropsOnlyOnAKnockdown` 偶發失敗原因：起身後撿到地圖本身的手電筒；斷言改成只檢查開鎖工具沒被撿回。

## 待辦 1（已完成，見上）

子代理把三個使用者指定的效果拿掉了，要補回來：

1. **被抓推開隨掙脫進度變化**：在 Blender 多擺兩個姿勢 `push_far`（手臂伸直推遠）、`push_pulled`（被扯回、手肘彎）。遊戲依 `GrabStruggle.Progress` 在 push ↔ push_far 間混合，`ProgressRate <= 0` 時混向 push_pulled（原規則 `GrabPushRules.Reach = 0.05 + 0.15 × Progress`，仍在 Core，目前 runtime 沒用到）。
2. **瞄準丟擲蓄力**：多擺 `aim_start`（罐子剛舉到肩旁）、`aim_release`（放開瞬間往前甩）。依 `ThrowAim.HeldSeconds`（0.2 s 點按～1.2 s 滿）從 aim_start 混到現有 aim，放開時 0.2 s 切 aim_release。
3. **上半身不要鎖直**：目前姿勢啟用時把 hips/spine 固定在靜止姿勢。改成上半身照常跟動畫，手用低權重 IK 釘在姿勢算出的相機座標位置（姿勢負責手肘方向與手指）。

流程：先在 Blender 擺新姿勢 → 第一人稱 + 側面截圖給使用者確認 → 匯出 → 派 Sonnet 子代理接進遊戲 → 比對截圖 → 全部測試、Mac 版。

## 待辦 2（等使用者）

- 使用者正在生成道具 3D 模型（9 個）與握姿參考（A–G 共 7 類，每類兩張圖＋一個參考模型）。提示詞：`docs/design/2026-10-30-held-item-model-prompts.md`。到了之後：匯入 Blender，照參考修手指握姿、換掉灰盒，門禁卡由 Claude 自己做。
- 第二階段動作（注射、開鎖、刷卡）在那之後。

## 其他未解

- 全部 PlayMode 最後一次：377 個，2 個失敗（子代理沒說是哪兩個，單獨重跑通過）。commit 前要重跑並查清是哪兩個、是否新問題。
- 隊友與觀戰看不到對方手上的道具（灰盒在自己的手部圖層 19+index）。
- 靠近鏡頭的手和袖子會過曝（光影待辦 B-022）。
- 使用者曾指定的前臂從右邊斜進來（紅線）已被姿勢取代，使用者確認新姿勢的手臂位置正確。

## Blender（`~/Downloads/3d準備/FP_Body.blend`，Blender MCP）

- 物件：`Survivor_Rig`（Mixamo 骨架，角色面向 −Y，右手在 −X）、`Body`（前臂以外）、`Body_Arms`（手肘以下兩臂，4,312 面）、`Body_Head`（自己看時隱藏）。舊的 `Body_OBJ_Unrigged`、`Body_Source_Backup` 隱藏不用。
- 擺姿勢工具：文字區塊 `sv_pose_lib`（`exec(bpy.data.texts['sv_pose_lib'].as_string())`），函式 `arm(side, wrist, elbow_want)`（IK 到手腕、自動找 pole 角度讓手肘靠近指定點）、`orient(side, y, z)`（手骨 y=手腕→指節，z=掌心法線，拇指在 +x）、`curl(side, {finger:(a,b,c)})`（繞局部 X 正值＝彎向掌心）、`thumb_to(side, target)`（暴力搜尋拇指指尖貼到目標點）、`fist_center`、`prop`、`hide_props`、`rest_left`、`save(name)`（存成 `pose_<name>` 文字區塊）。
- IK 物件：`SV_IK_R/L`、`SV_Pole_R/L`；前臂上的 IK constraint 目前 **mute**（匯出時要 mute）。
- 相機 `FP_ViewCam`：位置 (0, −0.14, 1.66)，旋轉 (90°, 0, 180°)，垂直 FOV 60°（＝遊戲手部鏡頭）。暫代道具 `SV_Torch/Can/Syringe/Bar/Pick/Card`。
- 已存姿勢：`pose_{flashlight,push,syringe,canister,bar,penknife,card,aim}`；動作 `ArmPose_*`。匯出用 NLA track（每個 ArmPose 動作一條）＋ `bake_anim_use_nla_strips=True`，只選 `Survivor_Rig`，輸出 `Assets/Art/Characters/Survivor/Animations/ArmPoses.fbx`（不要用 use_all_actions，會帶入其他 Clip_*）。單手姿勢的左臂是原始 A-pose，不能套用。
- 匯出 Survivor.fbx 參數：`use_selection, object_types={'ARMATURE','MESH'}, add_leaf_bones=False, bake_anim=False, path_mode='COPY', embed_textures=False, apply_scale_options='FBX_SCALE_ALL', mesh_smooth_type='FACE'`；匯出後刪掉多出的 `Survivor.fbm` 資料夾。

## Unity 端現況（細節見 CLAUDE.md 的 D-056 條目）

- `PlayerBodyView`：全身、頭部隱藏（自己）、`Body_Arms` 有手部模式時移到圖層 19+index（`GrayboxLayers.SelfHands`），隊友看 `Body_ArmsOthers`（21+index）。
- `ViewmodelCamera`：兩次疊圖，拋物線用主鏡頭 FOV（圖層 15+index），手部鏡頭 `HandFov=60`、`HandCameraBack=0`。
- 姿勢：`ArmPoses.fbx` 以 Generic 匯入，`SurvivorImport` 烘成 `Assets/Resources/ArmPoseSet.asset`（`ArmPoseSet.cs`），`PlayerBodyView.LateUpdate` 直接寫骨頭旋轉（Humanoid 圖層試過，肩膀偏 0.1 m 放棄）。姿勢啟用時頭骨釘在鏡頭下 0.10、後 0.17，身體最多抬 0.15（`PoseMaxLift`），脊椎依視線俯仰分攤（±60°）。
- 道具對應（`ItemGrips`）：針劑/腎上腺素→syringe；噪聲罐/煙霧彈→canister；保險絲/門阻器/曲柄→bar；開鎖→penknife；門禁卡→card；手電筒→flashlight。
- 截圖：`[Explicit] BodyScreenshotTests`（不可 `-nographics`，環境變數 `HIDENSEEK_SHOTS`），`ArmPoseShots` 產生姿勢清單。
- 最近截圖：scratchpad `shots/final6/`、對照圖 `cmp/`（scratchpad＝`/private/tmp/claude-501/-Users-appgongyong-hide-n-seek/a30ea54e-7e68-49f8-845a-bedbd628ea58/scratchpad`，可能被清掉）。

## 相關文件

- 設計：`docs/design/2026-10-29-first-person-body-design.md`（§6.6 握法為使用者決定）
- 計畫：`docs/superpowers/plans/2026-10-29-fp-body-plan-1-arms-throw.md`、`2026-10-30-fp-body-plan-2-full-body.md`
- 道具提示詞：`docs/design/2026-10-30-held-item-model-prompts.md`
