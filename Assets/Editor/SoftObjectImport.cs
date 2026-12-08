using System;
using System.IO;
using HideNSeek.Core;
using UnityEditor;
using UnityEngine;

namespace HideNSeek.EditorTools
{
    /// <summary>
    /// Configures standalone soft objects (<c>Whip.fbx</c>, <c>Tentacle.fbx</c>, <c>TatteredCloak.fbx</c>,
    /// <c>ArmourWaistcloth.fbx</c>) under <c>Assets/Resources/SoftObjects</c>.
    /// </summary>
    public static class SoftObjectImport
    {
        public const string Folder = "Assets/Resources/SoftObjects";
        public const string WhipResource = "SoftObjects/Whip";
        public const string WhipMatResource = "SoftObjects/Mat_Whip";
        public const string TentacleResource = "SoftObjects/Tentacle";
        public const string TentacleMatResource = "SoftObjects/Mat_Tentacle";
        public const string TatteredCloakResource = "SoftObjects/TatteredCloak";
        public const string TatteredCloakMatResource = "SoftObjects/Mat_TatteredCloak";
        public const string ArmourWaistclothResource = "SoftObjects/ArmourWaistcloth";
        public const string ArmourWaistclothMatResource = "SoftObjects/Mat_ArmourWaistcloth";
        public const string MetalChainResource = "SoftObjects/MetalChain";
        public const string MetalChainMatResource = "SoftObjects/Mat_MetalChain";

        [MenuItem("Hide-N-Seek/Configure Soft Objects")]
        public static void Configure()
        {
            AssetDatabase.Refresh();
            ConfigureOne("Whip", 0f, 0.28f);
            ConfigureOne("Tentacle", 0.05f, 0.55f);
            ConfigureOne("TatteredCloak", 0f, 0.10f);
            ConfigureOne("ArmourWaistcloth", 0.08f, 0.25f);
            ConfigureOne("MetalChain", 0.85f, 0.58f);
            GeneratePhysicsMaterials();
            AssetDatabase.SaveAssets();
            Debug.Log("[SoftObjectImport] Configured Whip, Tentacle, TatteredCloak, ArmourWaistcloth, MetalChain, and SoftPhysicsMaterials.");
        }

        [MenuItem("Hide-N-Seek/Generate Soft Physics Materials")]
        public static void GeneratePhysicsMaterials()
        {
            string matFolder = $"{Folder}/Materials";
            Directory.CreateDirectory(matFolder);

            foreach (SoftMaterialKind kind in Enum.GetValues(typeof(SoftMaterialKind)))
            {
                string assetPath = $"{matFolder}/Phys_{kind}.asset";
                SoftPhysicsMaterial asset = AssetDatabase.LoadAssetAtPath<SoftPhysicsMaterial>(assetPath);
                if (asset == null)
                {
                    asset = ScriptableObject.CreateInstance<SoftPhysicsMaterial>();
                    asset.CopyFrom(SoftMaterialCatalog.For(kind));
                    asset.CopyAcousticsFrom(SoftAcousticCatalog.For(kind));
                    AssetDatabase.CreateAsset(asset, assetPath);
                }
                else
                {
                    asset.CopyFrom(SoftMaterialCatalog.For(kind));
                    asset.CopyAcousticsFrom(SoftAcousticCatalog.For(kind));
                    EditorUtility.SetDirty(asset);
                }
            }
        }

        private static void ConfigureOne(string name, float metallic, float glossiness)
        {
            string modelPath = $"{Folder}/{name}.fbx";
            ModelImporter model = AssetImporter.GetAtPath(modelPath) as ModelImporter;
            if (model == null)
            {
                Debug.LogError("[SoftObjectImport] Missing FBX at " + modelPath);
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

            string texPath = $"{Folder}/{name}_albedo.png";
            TextureImporter tex = AssetImporter.GetAtPath(texPath) as TextureImporter;
            if (tex != null)
            {
                tex.textureType = TextureImporterType.Default;
                tex.sRGBTexture = true;
                tex.maxTextureSize = 512;
                tex.SaveAndReimport();
            }

            Directory.CreateDirectory(Folder);
            string matPath = $"{Folder}/Mat_{name}.mat";
            Shader shader = Shader.Find("Standard");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, matPath);
            }

            mat.shader = shader;
            mat.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
            mat.SetColor("_Color", Color.white);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Glossiness", glossiness);
            EditorUtility.SetDirty(mat);
        }
    }
}
