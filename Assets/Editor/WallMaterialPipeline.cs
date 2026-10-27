using System.IO;
using UnityEditor;
using UnityEngine;

namespace HideNSeek.EditorTools
{
    public static class WallMaterialPipeline
    {
        public const string BaseTexDir = "Assets/Textures/Walls/Base";
        public const string DecalTexDir = "Assets/Textures/Walls/Decals";
        public const string WallMatDir = "Assets/Materials/Walls";
        public const string DecalMatDir = "Assets/Materials/Decals";

        [MenuItem("Hide-N-Seek/Build Wall & Decal Materials")]
        public static void BuildAllMaterials()
        {
            EnsureFolders();
            AssetDatabase.Refresh();

            ConfigureTexturesInFolder(BaseTexDir, isDecalFolder: false);
            ConfigureTexturesInFolder(DecalTexDir, isDecalFolder: true);
            ConfigureTexturesInFolder("Assets/Art/Props/Textures", isDecalFolder: false);
            ConfigureTexturesInFolder("Assets/Art/Environment/Textures", isDecalFolder: false);
            AssetDatabase.Refresh();

            // 1. 建立基礎牆面材質 (Opaque Standard + Normal Map) - 平衡 BumpScale 避免過度光照噪點
            CreateWallMaterial("Wall_Concrete_A", metallic: 0.05f, smoothness: 0.18f, bumpScale: 0.65f, tiling: new Vector2(2f, 1.5f));
            CreateWallMaterial("Wall_Concrete_B", metallic: 0.05f, smoothness: 0.18f, bumpScale: 0.65f, tiling: new Vector2(2f, 1.5f));
            CreateWallMaterial("Wall_IronArmor_A", metallic: 0.45f, smoothness: 0.28f, bumpScale: 0.75f, tiling: new Vector2(2f, 1.5f));
            CreateWallMaterial("Wall_IronArmor_B", metallic: 0.45f, smoothness: 0.28f, bumpScale: 0.75f, tiling: new Vector2(2f, 1.5f));
            CreateWallMaterial("Wall_Perforated", metallic: 0.40f, smoothness: 0.25f, bumpScale: 0.70f, tiling: new Vector2(2f, 1.5f));

            // 2. 建立 4x4 房間貼片材質 (Fade Standard + Normal Map)
            Texture2D decalNormal = AssetDatabase.LoadAssetAtPath<Texture2D>($"{DecalTexDir}/Decal_Plate_Normal.png");
            for (int r = 0; r < 4; r++)
            {
                for (int c = 0; c < 4; c++)
                {
                    CreateDecalMaterial($"Decal_Sector_{r}_{c}", decalNormal);
                }
            }

            // 3. 建立 BunkerDoorFrame PBR 材質
            BuildBunkerDoorMaterial();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[WallMaterialPipeline] Successfully built all wall and decal materials.");
        }

        public static void BuildBunkerDoorMaterial()
        {
            string texDir = "Assets/Art/Props/Textures";
            string matDir = "Assets/Materials/Props";
            Directory.CreateDirectory(matDir);

            foreach (string texName in new[] { "BunkerDoor_Albedo.png", "BunkerDoor_Normal.png", "BunkerDoor_Metallic.png" })
            {
                var imp = AssetImporter.GetAtPath($"{texDir}/{texName}") as TextureImporter;
                if (imp != null)
                {
                    bool d = false;
                    if (texName.Contains("_Normal") && imp.textureType != TextureImporterType.NormalMap)
                    {
                        imp.textureType = TextureImporterType.NormalMap;
                        imp.convertToNormalmap = false;
                        d = true;
                    }
                    if (imp.anisoLevel < 16) { imp.anisoLevel = 16; d = true; }
                    if (imp.filterMode != FilterMode.Trilinear) { imp.filterMode = FilterMode.Trilinear; d = true; }
                    if (d) imp.SaveAndReimport();
                }
            }

            string matPath = $"{matDir}/Mat_BunkerDoorFrame.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Standard"));
                AssetDatabase.CreateAsset(mat, matPath);
            }

            string normalPath = $"{texDir}/BunkerDoor_Normal.png";
            Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>($"{texDir}/BunkerDoor_Albedo.png");
            Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
            Texture2D metallic = AssetDatabase.LoadAssetAtPath<Texture2D>($"{texDir}/BunkerDoor_Metallic.png");

            mat.shader = Shader.Find("Standard");
            if (albedo != null) mat.SetTexture("_MainTex", albedo);
            if (normal != null)
            {
                mat.EnableKeyword("_NORMALMAP");
                mat.SetTexture("_BumpMap", normal);
                mat.SetFloat("_BumpScale", 0.70f);
            }
            if (metallic != null)
            {
                mat.EnableKeyword("_METALLICGLOSSMAP");
                mat.SetTexture("_MetallicGlossMap", metallic);
            }
            mat.SetFloat("_Metallic", 0.45f);
            mat.SetFloat("_Glossiness", 0.28f);

            EditorUtility.SetDirty(mat);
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

                if (importer.anisoLevel < 16)
                {
                    importer.anisoLevel = 16;
                    dirty = true;
                }
                if (importer.filterMode != FilterMode.Trilinear)
                {
                    importer.filterMode = FilterMode.Trilinear;
                    dirty = true;
                }

                if (dirty)
                {
                    importer.SaveAndReimport();
                }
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
            mat.SetFloat("_Metallic", 0.35f);
            mat.SetFloat("_Glossiness", 0.25f);

            if (sharedNormal != null)
            {
                mat.EnableKeyword("_NORMALMAP");
                mat.SetTexture("_BumpMap", sharedNormal);
                mat.SetFloat("_BumpScale", 0.65f);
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
