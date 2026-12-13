using UnityEditor;
using UnityEngine;

namespace HideNSeek.EditorTools
{
    /// <summary>
    /// Enforces consistent PBR import settings (NormalMap, Linear Metallic/Smoothness, Cutout Alpha,
    /// Trilinear + Anisotropic filtering) for all textures under <c>Assets/Resources/Terrain/Textures/</c>.
    /// </summary>
    public sealed class TerrainTextureImportSettings : AssetPostprocessor
    {
        private const string TerrainTextureFolder = "Assets/Resources/Terrain/Textures/";

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(TerrainTextureFolder))
            {
                return;
            }

            var importer = (TextureImporter)assetImporter;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 8;
            importer.maxTextureSize = 1024;
            importer.mipmapEnabled = true;

            if (assetPath.EndsWith("_Normal.png"))
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.sRGBTexture = false;
            }
            else if (assetPath.EndsWith("_Metallic.png"))
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = false;
            }
            else
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = true;
                importer.alphaIsTransparency = assetPath.EndsWith("WireMesh_Albedo.png");
            }
        }
    }
}
