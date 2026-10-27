using System.IO;
using UnityEditor;
using UnityEngine;

namespace HideNSeek.EditorTools
{
    public static class CharacterPipeline
    {
        public const string CharacterModelPath = "Assets/Art/Characters/HeavyOni.fbx";
        public const string TexDir = "Assets/Art/Characters/Textures";
        public const string MatDir = "Assets/Materials/Characters";

        [MenuItem("Hide-N-Seek/Configure Heavy Oni Assets")]
        public static void ConfigureAll()
        {
            Directory.CreateDirectory(MatDir);
            AssetDatabase.Refresh();

            // 1. Configure Textures
            ConfigureTextures();

            // 2. Configure Model Importer for Humanoid Rig
            ConfigureModelImporter();

            // 3. Build PBR Material
            BuildMaterial();

            // 4. Verify Avatar
            VerifyAvatar();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[CharacterPipeline] Successfully configured Heavy Oni character assets.");
        }

        public static void VerifyAvatar()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterModelPath);
            if (prefab == null)
            {
                Debug.LogError("[CharacterPipeline] HeavyOni.fbx could not be loaded!");
                return;
            }
            Animator anim = prefab.GetComponent<Animator>();
            if (anim != null && anim.avatar != null)
            {
                Debug.Log($"[CharacterPipeline] Avatar loaded! isValid: {anim.avatar.isValid}, isHuman: {anim.avatar.isHuman}");
            }
            else
            {
                Debug.LogWarning("[CharacterPipeline] Animator or avatar was null on root.");
            }
        }

        private static void ConfigureTextures()
        {
            if (!Directory.Exists(TexDir)) return;
            string[] files = Directory.GetFiles(TexDir, "*.png");
            foreach (string file in files)
            {
                string assetPath = file.Replace("\\", "/");
                var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                if (importer == null) continue;

                bool dirty = false;
                if (assetPath.Contains("_Normal"))
                {
                    if (importer.textureType != TextureImporterType.NormalMap)
                    {
                        importer.textureType = TextureImporterType.NormalMap;
                        importer.convertToNormalmap = false;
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

        private static void ConfigureModelImporter()
        {
            var importer = AssetImporter.GetAtPath(CharacterModelPath) as ModelImporter;
            if (importer == null) return;

            bool dirty = false;
            if (importer.animationType != ModelImporterAnimationType.Human)
            {
                importer.animationType = ModelImporterAnimationType.Human;
                dirty = true;
            }

            if (!importer.materialImportMode.Equals(ModelImporterMaterialImportMode.None))
            {
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                dirty = true;
            }

            if (dirty)
            {
                importer.SaveAndReimport();
                Debug.Log("[CharacterPipeline] Configured HeavyOni.fbx as Humanoid Rig.");
            }
        }

        private static void BuildMaterial()
        {
            string matPath = $"{MatDir}/Mat_HeavyOni.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Standard"));
                AssetDatabase.CreateAsset(mat, matPath);
            }

            mat.shader = Shader.Find("Standard");

            Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/HeavyOni_Albedo.png");
            Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/HeavyOni_Normal.png");
            Texture2D metallic = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/HeavyOni_Metallic.png");
            Texture2D emission = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/HeavyOni_Emission.png");

            if (albedo != null) mat.SetTexture("_MainTex", albedo);
            if (normal != null)
            {
                mat.EnableKeyword("_NORMALMAP");
                mat.SetTexture("_BumpMap", normal);
                mat.SetFloat("_BumpScale", 0.75f);
            }
            if (metallic != null)
            {
                mat.EnableKeyword("_METALLICGLOSSMAP");
                mat.SetTexture("_MetallicGlossMap", metallic);
            }
            mat.SetFloat("_Metallic", 0.50f);
            mat.SetFloat("_Glossiness", 0.30f);

            if (emission != null)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetTexture("_EmissionMap", emission);
                mat.SetColor("_EmissionColor", Color.white * 1.8f);
            }

            EditorUtility.SetDirty(mat);
        }
    }
}
