# 《Hide-n-Seek》牆面 3D 法線材質與導航貼片 (Decal) 自動化實作計畫

> **給本地 AI Agent 的執行指南 (Agent Execution Spec)**
> 本文件定義了將 2D 牆面貼圖轉化為具備 3D 光影凹凸感之 Unity PBR 材質，並在 4×4 六邊形蜂巢迷宮中自動掛載「5mm 偏移空間導航貼片（Quad Decal）」的完整端到端實作步驟。請嚴格依照以下 5 個階段依序執行，所有步驟皆支援無頭命令列（Headless CLI）自動化完成，無需人工介入 Unity Inspector。

---

## 0. 環境與專案約束檢查

* **Unity 版本**：`6000.3.10f1`
* **渲染管線**：Built-in Render Pipeline（必須使用內建 `Standard` Shader，確保 macOS Player Build 不會掉材質）。
* **核心目標**：
  1. 將 5 張基底牆面圖透過 Python 自動生成 **法線貼圖（Normal Map）** 與 **透明房間編號貼片（Sector Decals）**。
  2. 透過 Unity Editor 腳本自動設定 `TextureImporter` 並建立 `Standard` 材質球（啟用 `_NORMALMAP` 與透明混合模式）。
  3. 擴充 `HideNSeek.EditorTools.GrayboxSceneBuilder`，依牆面類型套用材質，並在牆面外側偏移 `0.005m`（5毫米）處自動生成無碰撞體的 `Quad` 貼片，消除 Z-Fighting 並提供迷宮方向識別。

---

## Stage 1：整理原始貼圖資產

請先將已生成的 5 張原始牆面貼圖放入專案目錄 `Assets/Textures/Walls/Base/`（若目錄不存在請建立），並統一重新命名如下，以便腳本批次處理：

| 原始檔案特徵 | 目標路徑與標準命名 | 迷宮用途分類 |
| :--- | :--- | :--- |
| 工業斑駁混凝土 A (`...105629.jpg`) | `Assets/Textures/Walls/Base/Wall_Concrete_A_Albedo.jpg` | 內部一般隔間牆 (`InteriorWall` 變體 A) |
| 工業斑駁混凝土 B (`...105711.jpg`) | `Assets/Textures/Walls/Base/Wall_Concrete_B_Albedo.jpg` | 內部一般隔間牆 (`InteriorWall` 變體 B) |
| 重型鉚釘鋼板 A (`...105757.jpg`) | `Assets/Textures/Walls/Base/Wall_IronArmor_A_Albedo.jpg` | 迷宮最外圍封閉牆 (`PerimeterWall` 變體 A) |
| 重型鉚釘鋼板 B (`...105803.jpg`) | `Assets/Textures/Walls/Base/Wall_IronArmor_B_Albedo.jpg` | 迷宮最外圍封閉牆 (`PerimeterWall` 變體 B) |
| 聲學吸音孔板 (`...105939.jpg`) | `Assets/Textures/Walls/Base/Wall_Perforated_Albedo.jpg` | 特殊聲學/機械設備房間牆面 (`MechanicalWall`) |

*註：請確認 `.gitattributes` 已將 `*.png` 與 `*.jpg` 納入 Git LFS 追蹤。*

---

## Stage 2：Python 貼圖加工與貼片生成管線

請建立 `tools/process_wall_textures.py`。此腳本負責：
1. 讀取 `Assets/Textures/Walls/Base/*_Albedo.jpg`，使用 Sobel 梯度演算法生成對應的 `*_Normal.png`。
2. 以鐵板為基底，自動生成 4×4 蜂巢迷宮所需的 **16 張房間座標編號貼片**（`SEC-01` 至 `SEC-16`）儲存於 `Assets/Textures/Walls/Decals/`。

### 檔案：`tools/process_wall_textures.py`

~~~python
#!/usr/bin/env python3
import os
import glob
import cv2
import numpy as np

BASE_DIR = "Assets/Textures/Walls/Base"
DECAL_DIR = "Assets/Textures/Walls/Decals"

def ensure_dirs():
    os.makedirs(BASE_DIR, exist_ok=True)
    os.makedirs(DECAL_DIR, exist_ok=True)

def generate_normal_map(image_path: str, output_path: str, strength: float = 12.0):
    """從 2D Albedo 貼圖計算 Sobel 梯度並輸出 Unity 標準 Normal Map"""
    img = cv2.imread(image_path)
    if img is None:
        raise FileNotFoundError(f"Cannot read image: {image_path}")

    gray = cv2.cvtColor(img, cv2.COLOR_BGR2GRAY)
    gray = cv2.GaussianBlur(gray, (5, 5), 0)

    grad_x = cv2.Sobel(gray, cv2.CV_32F, 1, 0, ksize=3)
    grad_y = cv2.Sobel(gray, cv2.CV_32F, 0, 1, ksize=3)

    dx = grad_x * (strength / 255.0)
    dy = grad_y * (strength / 255.0)
    dz = np.ones_like(gray, dtype=np.float32)

    norm = np.sqrt(dx**2 + dy**2 + dz**2)
    nx = dx / norm
    ny = dy / norm
    nz = dz / norm

    # 映射至 Unity 標準 RGB 法線空間 (Y 軸反轉配合 OpenGL/Unity 慣例)
    r = np.clip((nx + 1.0) * 127.5, 0, 255).astype(np.uint8)
    g = np.clip(((-ny) + 1.0) * 127.5, 0, 255).astype(np.uint8)
    b = np.clip((nz + 1.0) * 127.5, 0, 255).astype(np.uint8)

    normal_map = cv2.merge([b, g, r])
    cv2.imwrite(output_path, normal_map)
    print(f"[NormalGen] Created: {output_path}")

def generate_sector_decal(plate_img: np.ndarray, label_text: str, sub_text: str, output_path: str):
    """合成具邊緣磨損 Alpha 遮罩、黃黑警示條與噴漆編號的貼片"""
    h, w = 512, 512
    base = cv2.resize(plate_img, (w, h), interpolation=cv2.INTER_AREA)
    decal = cv2.cvtColor(base, cv2.COLOR_BGR2BGRA)

    # 1. 建立圓角矩形軟邊 Alpha 遮罩
    mask = np.zeros((h, w), dtype=np.uint8)
    margin = 24
    cv2.rectangle(mask, (margin, margin), (w - margin, h - margin), 255, thickness=-1)
    mask = cv2.GaussianBlur(mask, (21, 21), 0)

    # 2. 繪製底部黃黑斜紋警示帶
    stripe_h = 72
    stripe_y1 = h - margin - stripe_h
    stripe_y2 = h - margin
    cv2.rectangle(decal, (margin, stripe_y1), (w - margin, stripe_y2), (20, 20, 20, 255), thickness=-1)

    stripe_overlay = decal.copy()
    step = 48
    for x in range(-stripe_h, w + stripe_h, step):
        pts = np.array([
            [x, stripe_y1],
            [x + step // 2, stripe_y1],
            [x + step // 2 - stripe_h, stripe_y2],
            [x - stripe_h, stripe_y2]
        ], dtype=np.int32)
        cv2.fillPoly(stripe_overlay, [pts], (0, 195, 245, 255))

    roi_orig = decal[stripe_y1:stripe_y2, margin:w-margin]
    roi_over = stripe_overlay[stripe_y1:stripe_y2, margin:w-margin]
    cv2.addWeighted(roi_over, 0.75, roi_orig, 0.25, 0, roi_orig)

    # 3. 繪製外框工業邊線
    cv2.rectangle(decal, (margin + 8, margin + 8), (w - margin - 8, h - margin - 8), (70, 75, 80, 255), thickness=4)

    # 4. 繪製主編號噴漆文字 (如 SEC-01)
    font = cv2.FONT_HERSHEY_DUPLEX
    (tw, th), _ = cv2.getTextSize(label_text, font, 2.2, 6)
    tx = (w - tw) // 2
    ty = (h // 2) - 10
    cv2.putText(decal, label_text, (tx + 3, ty + 3), font, 2.2, (10, 10, 10, 255), 8, cv2.LINE_AA)
    cv2.putText(decal, label_text, (tx, ty), font, 2.2, (225, 230, 230, 255), 6, cv2.LINE_AA)

    # 5. 繪製副標題 (如 HEX [0, 0] // 8S LIMIT)
    (sw, sh), _ = cv2.getTextSize(sub_text, font, 0.75, 2)
    sx = (w - sw) // 2
    sy = ty + 55
    cv2.putText(decal, sub_text, (sx, sy), font, 0.75, (80, 180, 250, 255), 2, cv2.LINE_AA)

    # 套用 Alpha 通道
    decal[:, :, 3] = mask
    cv2.imwrite(output_path, decal)

def main():
    ensure_dirs()
    albedo_files = sorted(glob.glob(os.path.join(BASE_DIR, "*_Albedo.*")))
    if not albedo_files:
        print(f"[Warning] No *_Albedo.* files found in {BASE_DIR}")
        return

    # 1. 為所有基礎牆面生成 Normal Map
    for path in albedo_files:
        prefix = os.path.basename(path).split("_Albedo")[0]
        normal_out = os.path.join(BASE_DIR, f"{prefix}_Normal.png")
        strength = 15.0 if "IronArmor" in prefix or "Perforated" in prefix else 10.0
        generate_normal_map(path, normal_out, strength=strength)

    # 2. 選取鐵板作為 Decal 基底，生成 4x4 房間貼片與共用法線貼圖
    armor_candidates = [p for p in albedo_files if "IronArmor" in p]
    plate_source = armor_candidates[0] if armor_candidates else albedo_files[0]
    plate_img = cv2.imread(plate_source)

    decal_normal_out = os.path.join(DECAL_DIR, "Decal_Plate_Normal.png")
    generate_normal_map(plate_source, decal_normal_out, strength=14.0)

    idx = 1
    for r in range(4):
        for c in range(4):
            label = f"SEC-{idx:02d}"
            sub = f"HEX [{r},{c}] // 8S LIMIT"
            out_file = os.path.join(DECAL_DIR, f"Decal_Sector_{r}_{c}_Albedo.png")
            generate_sector_decal(plate_img, label, sub, out_file)
            idx += 1

    print("[Success] All wall normal maps and 16 sector decals generated.")

if __name__ == "__main__":
    main()
~~~

---

## Stage 3：Unity Editor 貼圖設定與材質自動建置腳本

請建立 `Assets/Editor/WallMaterialPipeline.cs`。此腳本負責：
1. 將所有 `*_Normal.png` 的 `TextureImporterType` 設為 `NormalMap`。
2. 將所有 `Decal_*_Albedo.png` 的 `alphaIsTransparency` 設為 `true`。
3. 自動建立或更新 `Assets/Materials/Walls/` 與 `Assets/Materials/Decals/` 下的 `Standard` 材質球，掛載 `_MainTex` 與 `_BumpMap`（法線貼圖），並開啟 `_NORMALMAP` Keyword。

### 檔案：`Assets/Editor/WallMaterialPipeline.cs`

~~~csharp
using System.IO;
using UnityEditor;
using UnityEngine;

namespace HideNSeek.EditorTools
{
    public static class WallMaterialPipeline
    {
        private const string BaseTexDir = "Assets/Textures/Walls/Base";
        private const string DecalTexDir = "Assets/Textures/Walls/Decals";
        private const string WallMatDir = "Assets/Materials/Walls";
        private const string DecalMatDir = "Assets/Materials/Decals";

        [MenuItem("Hide-N-Seek/Build Wall & Decal Materials")]
        public static void BuildAllMaterials()
        {
            EnsureFolders();
            AssetDatabase.Refresh();

            ConfigureTexturesInFolder(BaseTexDir, isDecalFolder: false);
            ConfigureTexturesInFolder(DecalTexDir, isDecalFolder: true);
            AssetDatabase.Refresh();

            // 1. 建立基礎牆面材質 (Opaque Standard + Normal Map)
            CreateWallMaterial("Wall_Concrete_A", metallic: 0.1f, smoothness: 0.25f, bumpScale: 1.1f, tiling: new Vector2(2f, 1.5f));
            CreateWallMaterial("Wall_Concrete_B", metallic: 0.1f, smoothness: 0.25f, bumpScale: 1.1f, tiling: new Vector2(2f, 1.5f));
            CreateWallMaterial("Wall_IronArmor_A", metallic: 0.65f, smoothness: 0.4f, bumpScale: 1.3f, tiling: new Vector2(1.5f, 1.5f));
            CreateWallMaterial("Wall_IronArmor_B", metallic: 0.65f, smoothness: 0.4f, bumpScale: 1.3f, tiling: new Vector2(1.5f, 1.5f));
            CreateWallMaterial("Wall_Perforated", metallic: 0.55f, smoothness: 0.35f, bumpScale: 1.4f, tiling: new Vector2(2f, 1.5f));

            // 2. 建立 4x4 房間貼片材質 (Fade Standard + Normal Map)
            Texture2D decalNormal = AssetDatabase.LoadAssetAtPath<Texture2D>($"{DecalTexDir}/Decal_Plate_Normal.png");
            for (int r = 0; r < 4; r++)
            {
                for (int c = 0; c < 4; c++)
                {
                    CreateDecalMaterial($"Decal_Sector_{r}_{c}", decalNormal);
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[WallMaterialPipeline] Successfully built all wall and decal materials.");
        }

        private static void EnsureFolders()
        {
            Directory.CreateDirectory(WallMatDir);
            Directory.CreateDirectory(DecalMatDir);
        }

        private static void ConfigureTexturesInFolder(string folder, bool isDecalFolder)
        {
            if (!Directory.Exists(folder)) return;
            string[] files = Directory.GetFiles(folder, "*.*");
            foreach (string file in files)
            {
                if (file.EndsWith(".meta")) continue;
                string assetPath = file.Replace("\\", "/");
                var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                if (importer == null) continue;

                bool dirty = false;
                if (assetPath.Contains("_Normal."))
                {
                    if (importer.textureType != TextureImporterType.NormalMap)
                    {
                        importer.textureType = TextureImporterType.NormalMap;
                        importer.convertToNormalmap = false;
                        dirty = true;
                    }
                }
                else if (isDecalFolder && assetPath.Contains("_Albedo."))
                {
                    if (!importer.alphaIsTransparency || importer.wrapMode != TextureWrapMode.Clamp)
                    {
                        importer.alphaIsTransparency = true;
                        importer.wrapMode = TextureWrapMode.Clamp;
                        dirty = true;
                    }
                }
                else if (!isDecalFolder && assetPath.Contains("_Albedo."))
                {
                    if (importer.wrapMode != TextureWrapMode.Repeat)
                    {
                        importer.wrapMode = TextureWrapMode.Repeat;
                        dirty = true;
                    }
                }

                if (dirty) importer.SaveAndReimport();
            }
        }

        private static void CreateWallMaterial(string prefix, float metallic, float smoothness, float bumpScale, Vector2 tiling)
        {
            Texture2D albedo = LoadTextureWithAnyExt(BaseTexDir, $"{prefix}_Albedo");
            Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>($"{BaseTexDir}/{prefix}_Normal.png");
            if (albedo == null) return;

            string matPath = $"{WallMatDir}/Mat_{prefix}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Standard"));
                AssetDatabase.CreateAsset(mat, matPath);
            }

            mat.shader = Shader.Find("Standard");
            mat.SetTexture("_MainTex", albedo);
            mat.mainTextureScale = tiling;
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Glossiness", smoothness);

            if (normal != null)
            {
                mat.EnableKeyword("_NORMALMAP");
                mat.SetTexture("_BumpMap", normal);
                mat.SetFloat("_BumpScale", bumpScale);
            }

            EditorUtility.SetDirty(mat);
        }

        private static void CreateDecalMaterial(string prefix, Texture2D sharedNormal)
        {
            Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>($"{DecalTexDir}/{prefix}_Albedo.png");
            if (albedo == null) return;

            string matPath = $"{DecalMatDir}/Mat_{prefix}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Standard"));
                AssetDatabase.CreateAsset(mat, matPath);
            }

            // 設定 Standard Shader 為 Fade 透明模式 (_Mode = 2)
            mat.shader = Shader.Find("Standard");
            mat.SetFloat("_Mode", 2f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.EnableKeyword("_ALPHABLEND_ON");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.renderQueue = 3000;

            mat.SetTexture("_MainTex", albedo);
            mat.SetFloat("_Metallic", 0.6f);
            mat.SetFloat("_Glossiness", 0.35f);

            if (sharedNormal != null)
            {
                mat.EnableKeyword("_NORMALMAP");
                mat.SetTexture("_BumpMap", sharedNormal);
                mat.SetFloat("_BumpScale", 1.2f);
            }

            EditorUtility.SetDirty(mat);
        }

        private static Texture2D LoadTextureWithAnyExt(string folder, string baseName)
        {
            string[] guids = AssetDatabase.FindAssets(baseName, new[] { folder });
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                if (tex != null) return tex;
            }
            return null;
        }
    }
}
~~~

---

## Stage 4：整合至 `GrayboxSceneBuilder`（牆面貼圖與 5mm 貼片掛載）

請建立 `Assets/Editor/WallVisualApplier.cs`，並在 `GrayboxSceneBuilder.Build()` 中呼叫它。

### 實作關鍵防錯重點：
1. **5mm 法線偏移 (`0.005f`)**：貼片的位置必須沿著指向房間內部的法線向量 `inwardNormal` 偏移 `0.005f`，徹底杜絕與底層牆面發生 Z-Fighting 閃爍。
2. **Unity `Quad` 正面朝向問題**：Unity 內建 `PrimitiveType.Quad` 的可見正面朝向 **`-Z`（即 `-transform.forward`）**。因此，若要讓貼片面向房間內部（`inwardNormal`），其旋轉必須設為 `Quaternion.LookRotation(-inwardNormal, Vector3.up)`。
3. **移除貼片碰撞體（Collider）**：建立 `Quad` 後必須立即呼叫 `Object.DestroyImmediate(decalQuad.GetComponent<Collider>())`，確保貼片純作視覺渲染，絕不干擾雙向擺盪門的物理旋轉或角色移動。

### 檔案：`Assets/Editor/WallVisualApplier.cs`

~~~csharp
using UnityEditor;
using UnityEngine;

namespace HideNSeek.EditorTools
{
    public static class WallVisualApplier
    {
        private const float DecalSurfaceOffset = 0.005f; // 5 毫米防閃爍偏移
        private const float DecalEyeHeight = 1.65f;      // 貼片距離地面高度 (符合第一人稱平視高度)
        private static readonly Vector3 DecalScale = new Vector3(1.1f, 1.1f, 1.0f);

        public static void ApplyWallMaterialAndDecal(
            GameObject wallObject,
            bool isPerimeter,
            int roomRow,
            int roomCol,
            Vector3 inwardNormal,
            bool spawnDecal = true)
        {
            if (wallObject == null) return;

            // 1. 套用牆面基礎材質
            var renderer = wallObject.GetComponentInChildren<Renderer>();
            if (renderer != null)
            {
                string matName = SelectWallMaterialName(isPerimeter, roomRow, roomCol);
                Material wallMat = AssetDatabase.LoadAssetAtPath<Material>($"Assets/Materials/Walls/{matName}.mat");
                if (wallMat != null)
                {
                    renderer.sharedMaterial = wallMat;
                }
            }

            if (!spawnDecal) return;

            // 2. 載入對應房間座標 (roomRow, roomCol) 的貼片材質
            int clampedR = Mathf.Clamp(roomRow, 0, 3);
            int clampedC = Mathf.Clamp(roomCol, 0, 3);
            string decalMatPath = $"Assets/Materials/Decals/Mat_Decal_Sector_{clampedR}_{clampedC}.mat";
            Material decalMat = AssetDatabase.LoadAssetAtPath<Material>(decalMatPath);
            if (decalMat == null) return;

            // 3. 建立無碰撞體的 5mm 偏移 Quad 貼片
            GameObject decalQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            decalQuad.name = $"Decal_Sector_{clampedR}_{clampedC}";
            decalQuad.transform.SetParent(wallObject.transform, worldPositionStays: true);

            Collider col = decalQuad.GetComponent<Collider>();
            if (col != null)
            {
                Object.DestroyImmediate(col);
            }

            Vector3 wallPos = wallObject.transform.position;
            Vector3 normalizedInward = inwardNormal.normalized;

            float halfThickness = GetWallHalfThickness(wallObject);
            Vector3 decalPos = new Vector3(wallPos.x, DecalEyeHeight, wallPos.z)
                               + normalizedInward * (halfThickness + DecalSurfaceOffset);

            decalQuad.transform.position = decalPos;
            decalQuad.transform.rotation = Quaternion.LookRotation(-normalizedInward, Vector3.up);
            decalQuad.transform.localScale = DecalScale;

            var quadRenderer = decalQuad.GetComponent<Renderer>();
            quadRenderer.sharedMaterial = decalMat;
            quadRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static string SelectWallMaterialName(bool isPerimeter, int r, int c)
        {
            if (isPerimeter)
            {
                return ((r + c) % 2 == 0) ? "Mat_Wall_IronArmor_A" : "Mat_Wall_IronArmor_B";
            }
            if ((r * 4 + c) % 5 == 0)
            {
                return "Mat_Wall_Perforated";
            }
            return ((r + c) % 2 == 0) ? "Mat_Wall_Concrete_A" : "Mat_Wall_Concrete_B";
        }

        private static float GetWallHalfThickness(GameObject wallObj)
        {
            var box = wallObj.GetComponent<BoxCollider>();
            if (box != null)
            {
                Vector3 worldSize = Vector3.Scale(box.size, wallObj.transform.lossyScale);
                float minAxis = Mathf.Min(worldSize.x, worldSize.z);
                return minAxis * 0.5f;
            }
            return 0.15f;
        }
    }
}
~~~

> **整合指引**：在 `GrayboxSceneBuilder.Build()` 開頭先呼叫一次 `WallMaterialPipeline.BuildAllMaterials()`，接著在生成每個六邊形房間的實心牆面時呼叫 `WallVisualApplier.ApplyWallMaterialAndDecal(...)`。

---

## Stage 5：無頭命令列自動化執行與驗收 (CLI Verification)

完成上述檔案編寫後，請依序在專案根目錄執行以下指令進行自動化驗證：

### 1. 執行 Python 貼圖與法線生成腳本
~~~bash
python3 tools/process_wall_textures.py
~~~
* **驗收標準**：確認 `Assets/Textures/Walls/Base/` 下產生 5 張 `*_Normal.png`，且 `Assets/Textures/Walls/Decals/` 下產生 `Decal_Plate_Normal.png` 與 16 張 `Decal_Sector_*_Albedo.png`。

### 2. 執行 Unity Batchmode 自動建置材質與灰盒場景
~~~bash
/Applications/Unity/Hub/Editor/6000.3.10f1/Unity.app/Contents/MacOS/Unity \
  -batchmode -nographics -quit \
  -projectPath "$(pwd)" \
  -executeMethod HideNSeek.EditorTools.GrayboxSceneBuilder.Build \
  -logFile /tmp/hide-n-seek-build.log
~~~
* **驗收標準**：檢查 `/tmp/hide-n-seek-build.log` 無任何 `CompilerError` 或 `NullReferenceException`，並確認 `Assets/Materials/Walls/` 與 `Assets/Materials/Decals/` 下的 `.mat` 檔案皆已生成。

### 3. 驗證 macOS Player Build 相容性（選配）
~~~bash
/Applications/Unity/Hub/Editor/6000.3.10f1/Unity.app/Contents/MacOS/Unity \
  -batchmode -nographics -quit \
  -projectPath "$(pwd)" \
  -buildTarget StandaloneOSX \
  -executeMethod HideNSeek.EditorTools.GrayboxMacBuilder.Build \
  -logFile /tmp/hide-n-seek-mac-build.log
~~~
* **驗收標準**：確認 `Builds/macOS/Hide-n-Seek.app` 封裝成功，且法線貼圖與透明貼片在獨立執行檔中正常顯示。