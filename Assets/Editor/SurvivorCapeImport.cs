using System.IO;
using UnityEditor;
using UnityEngine;

namespace HideNSeek.EditorTools
{
    /// <summary>
    /// Configures the standalone <c>SurvivorCape.fbx</c> attachment, its albedo texture, and <c>Mat_SurvivorCape.mat</c>
    /// under <c>Assets/Resources/Characters</c> using the <c>HideNSeek/SurvivorBody</c> shader.
    /// </summary>
    public static class SurvivorCapeImport
    {
        public const string Folder = "Assets/Resources/Characters";
        public const string ResourceModelPath = "Characters/SurvivorCape";
        public const string ResourceMaterialPath = "Characters/Mat_SurvivorCape";
        public const string ModelPath = Folder + "/SurvivorCape.fbx";
        public const string TexturePath = Folder + "/SurvivorCape_albedo.png";
        public const string MaterialPath = Folder + "/Mat_SurvivorCape.mat";

        [MenuItem("Hide-N-Seek/Configure Survivor Cape")]
        public static void Configure()
        {
            AssetDatabase.Refresh();

            ModelImporter model = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
            if (model == null)
            {
                Debug.LogError("[SurvivorCapeImport] No cape model at " + ModelPath);
                return;
            }

            model.animationType = ModelImporterAnimationType.Generic;
            model.importAnimation = false;
            model.importCameras = false;
            model.importLights = false;
            model.materialImportMode = ModelImporterMaterialImportMode.None;
            model.globalScale = 1f;
            model.useFileScale = true;
            model.isReadable = true;
            model.SaveAndReimport();

            TextureImporter tex = AssetImporter.GetAtPath(TexturePath) as TextureImporter;
            if (tex != null)
            {
                tex.textureType = TextureImporterType.Default;
                tex.sRGBTexture = true;
                tex.maxTextureSize = 512;
                tex.SaveAndReimport();
            }

            Directory.CreateDirectory(Folder);
            Shader shader = Shader.Find("HideNSeek/SurvivorBody") ?? Shader.Find("Standard");
            Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, MaterialPath);
            }

            material.shader = shader;
            material.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath));
            material.SetColor("_Color", Color.white);
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Glossiness", 0.14f);
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssets();
            Debug.Log("[SurvivorCapeImport] Configured SurvivorCape.fbx and Mat_SurvivorCape.mat.");
        }
    }
}
