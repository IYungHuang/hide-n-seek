using System.IO;
using UnityEditor;
using UnityEngine;

namespace HideNSeek.EditorTools
{
    /// <summary>
    /// Sets up the held item models in <c>Assets/Resources/Items</c> (written by <c>tools/blender/import_item.py</c>): each model carries no material of its own and
    /// gets one Standard material from its albedo, normal and metal + gloss maps. Rerun it after adding an item.
    /// </summary>
    public static class ItemModelImport
    {
        private const string Folder = "Assets/Resources/Items";

        [MenuItem("Hide-N-Seek/Set Up Item Models")]
        public static void Build()
        {
            AssetDatabase.Refresh();
            foreach (string path in Directory.GetFiles(Folder, "*.fbx"))
            {
                string name = Path.GetFileNameWithoutExtension(path);
                ModelImporter model = (ModelImporter)AssetImporter.GetAtPath(path);
                model.materialImportMode = ModelImporterMaterialImportMode.None;
                model.importAnimation = false;
                model.importCameras = false;
                model.importLights = false;
                model.globalScale = 1f;
                model.useFileScale = true;
                model.SaveAndReimport();

                Map(name + "_normal", true, false);
                Map(name + "_metalgloss", false, false);
                Map(name + "_albedo", false, true);
                string materialPath = $"{Folder}/{name}.mat";
                Material material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
                if (material == null)
                {
                    material = new Material(Shader.Find("Standard"));
                    AssetDatabase.CreateAsset(material, materialPath);
                }

                material.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Folder}/{name}_albedo.png"));
                material.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Folder}/{name}_normal.png"));
                material.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Folder}/{name}_metalgloss.png"));
                material.SetFloat("_GlossMapScale", 1f);
                material.EnableKeyword("_NORMALMAP");
                material.EnableKeyword("_METALLICGLOSSMAP");
                EditorUtility.SetDirty(material);
            }

            // The medical pen is the same pen in red, the red card the same card (their albedos are made from the other's).
            Variant("Injector", "InjectorMedical", "Injector_medical_albedo");
            Variant("Card", "CardRed", "Card_red_albedo");
            AssetDatabase.SaveAssets();
        }

        private static void Variant(string source, string name, string albedo)
        {
            if (!File.Exists($"{Folder}/{albedo}.png"))
            {
                return;
            }

            Map(albedo, false, true);
            Material original = AssetDatabase.LoadAssetAtPath<Material>($"{Folder}/{source}.mat");
            string path = $"{Folder}/{name}.mat";
            Material variant = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (variant == null)
            {
                variant = new Material(original);
                AssetDatabase.CreateAsset(variant, path);
            }

            variant.CopyPropertiesFromMaterial(original);
            variant.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Folder}/{albedo}.png"));
            EditorUtility.SetDirty(variant);
        }

        private static void Map(string name, bool normal, bool colour)
        {
            string path = $"{Folder}/{name}.png";
            TextureImporter texture = (TextureImporter)AssetImporter.GetAtPath(path);
            texture.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            texture.sRGBTexture = colour;
            texture.maxTextureSize = 1024;
            texture.SaveAndReimport();
        }
    }
}
