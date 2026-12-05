# Animation Brief: survivor_wall_shimmy (貼牆橫移)

- Status: 已完成全線串接與驗證（`WallShimmy.fbx`、`WallHugRules`、`PlayerWallHug`、`SurvivorHeadLook`、`Survivor.controller` 均已接線；EditMode 7/7、PlayMode 5/5 通過）。
- Character: `survivor` (Mixamo `mixamorig:*` 骨架)
- Approach: **方案 A,程序式生成**(不依賴 Mixamo;原創,符合 D-008)
- Clip: `Survivor_WallShimmy_R`,30 fps,30 幀循環(`loop`)
- Left version: 向右版鏡像產生 `Survivor_WallShimmy_L`
- Pose: 背貼牆。身體側轉約 90°,背和肩靠牆,雙臂內收貼身,交叉步橫移。
- Head/Face: **頭臉朝向不烘進動作**,由鏡頭(look)驅動。動作中頭部骨骼保持中立,
  Unity 端用 look-at / 頭部旋轉疊加,角度上限需在 Unity 端設定。
- Root motion: 不帶(位移由 Unity 的 `BodyMotion` 控制),腳步滑動需用腳速對照驗證。
- Validation: 4 視角(front / side / three_quarter / fpv),VLM 4 項評分,最多 3 輪停損。
- Export: `rig_manifest.json` 預設 Unity FBX 設定。新檔不覆蓋 `ArmPoses.fbx`,
  另存獨立 FBX。放在 `Assets/` 外審核後再匯入。
- Open items:
  1. 明天確認 BlenderMCP 連線(`get_addon_status`)。
  2. 確認 Unity 端有無頭部 look-at 機制,沒有的話另列需求。
