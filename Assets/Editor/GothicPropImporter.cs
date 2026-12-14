using System.IO;
using UnityEditor;
using UnityEngine;

namespace HideNSeek.EditorTools
{
    /// <summary>
    /// Configures static Built-in Standard PBR props under <c>Assets/Art/Props/</c>:
    /// sets Normal/MetallicGlossMap importer flags, builds Standard materials, remaps FBX material slots,
    /// and saves ready-to-use Prefabs.
    /// </summary>
    public static class GothicPropImporter
    {
        public static void ConfigureGothicProps()
        {
            ConfigureProp("GothicCenser_v1");
            ConfigureProp("GothicChalice_v1");
            ConfigureProp("BrokenChurchPew_v1");
            ConfigureProp("ChapelAltarTable_v1");
            ConfigureProp("MedicalCart_v1");
            ConfigureProp("RustyHospitalBed_v1");
            BuildHeroPropCatalog();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        public static void BuildHeroPropCatalog()
        {
            const string resDir = "Assets/Resources/Props";
            const string assetPath = resDir + "/HeroPropCatalog.asset";
            if (!Directory.Exists(resDir))
            {
                Directory.CreateDirectory(resDir);
            }

            HeroPropCatalog catalog = AssetDatabase.LoadAssetAtPath<HeroPropCatalog>(assetPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<HeroPropCatalog>();
                AssetDatabase.CreateAsset(catalog, assetPath);
            }

            catalog.GothicCenser = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Props/GothicCenser_v1.prefab");
            catalog.GothicChalice = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Props/GothicChalice_v1.prefab");
            catalog.BrokenChurchPew = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Props/BrokenChurchPew_v1.prefab");
            catalog.ChapelAltarTable = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Props/ChapelAltarTable_v1.prefab");
            catalog.MedicalCart = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Props/MedicalCart_v1.prefab");
            catalog.RustyHospitalBed = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Props/RustyHospitalBed_v1.prefab");
            EditorUtility.SetDirty(catalog);
            Debug.Log($"[GothicPropImporter] Built HeroPropCatalog at {assetPath} (all6={(catalog.GothicCenser && catalog.GothicChalice && catalog.BrokenChurchPew && catalog.ChapelAltarTable && catalog.MedicalCart && catalog.RustyHospitalBed)})");
        }

        public static void ConfigureProp(string propName)
        {
            const string propsDir = "Assets/Art/Props";
            string fbxPath = $"{propsDir}/{propName}.fbx";
            string albPath = $"{propsDir}/Textures/{propName}_Albedo.png";
            string nrmPath = $"{propsDir}/Textures/{propName}_Normal.png";
            string mgPath = $"{propsDir}/Textures/{propName}_MetallicGlossMap.png";
            string matPath = $"{propsDir}/Mat_{propName}.mat";
            string prefabPath = $"{propsDir}/{propName}.prefab";

            if (!File.Exists(fbxPath))
                throw new FileNotFoundException($"Prop FBX not found: {fbxPath}");

            ConfigureTexture(albPath, isNormal: false, isSrgb: true, hasAlphaSmoothness: false);
            ConfigureTexture(nrmPath, isNormal: true, isSrgb: false, hasAlphaSmoothness: false);
            ConfigureTexture(mgPath, isNormal: false, isSrgb: false, hasAlphaSmoothness: true);

            Shader standard = Shader.Find("Standard");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(standard) { name = $"Mat_{propName}" };
                AssetDatabase.CreateAsset(mat, matPath);
            }
            mat.shader = standard;

            Texture2D alb = AssetDatabase.LoadAssetAtPath<Texture2D>(albPath);
            Texture2D nrm = AssetDatabase.LoadAssetAtPath<Texture2D>(nrmPath);
            Texture2D mg = AssetDatabase.LoadAssetAtPath<Texture2D>(mgPath);

            if (alb != null) mat.SetTexture("_MainTex", alb);
            if (nrm != null)
            {
                mat.SetTexture("_BumpMap", nrm);
                mat.SetFloat("_BumpScale", 1.0f);
                mat.EnableKeyword("_NORMALMAP");
            }
            if (mg != null)
            {
                mat.SetTexture("_MetallicGlossMap", mg);
                mat.SetFloat("_SmoothnessTextureChannel", 0f);
                mat.SetFloat("_GlossMapScale", 1.0f);
                mat.EnableKeyword("_METALLICGLOSSMAP");
            }
            EditorUtility.SetDirty(mat);

            var mi = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (mi != null)
            {
                mi.animationType = ModelImporterAnimationType.None;
                mi.importAnimation = false;
                mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                mi.SaveAndReimport();

                int remapped = 0;
                foreach (Object sub in AssetDatabase.LoadAllAssetsAtPath(fbxPath))
                {
                    if (sub is Material embedded && embedded != mat)
                    {
                        mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), embedded.name), mat);
                        remapped++;
                    }
                }
                if (remapped > 0) mi.SaveAndReimport();
            }

            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            GameObject inst = PrefabUtility.InstantiatePrefab(model) as GameObject;
            try
            {
                PrefabUtility.SaveAsPrefabAsset(inst, prefabPath);
            }
            finally
            {
                if (inst != null) Object.DestroyImmediate(inst);
            }

            GameObject savedPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            var mr = savedPrefab != null ? savedPrefab.GetComponentInChildren<MeshRenderer>() : null;
            var mf = savedPrefab != null ? savedPrefab.GetComponentInChildren<MeshFilter>() : null;
            int tris = mf != null && mf.sharedMesh != null ? mf.sharedMesh.triangles.Length / 3 : 0;
            string matAssigned = mr != null && mr.sharedMaterial != null ? mr.sharedMaterial.name : "NONE";
            Debug.Log($"[GothicPropImporter] Verify {propName}: tris={tris} material={matAssigned} prefab={prefabPath}");
        }

        private static void ConfigureTexture(string path, bool isNormal, bool isSrgb, bool hasAlphaSmoothness)
        {
            if (!File.Exists(path)) return;
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) return;
            bool dirty = false;
            if (isNormal)
            {
                if (ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; dirty = true; }
                if (ti.convertToNormalmap) { ti.convertToNormalmap = false; dirty = true; }
            }
            else
            {
                if (ti.textureType != TextureImporterType.Default) { ti.textureType = TextureImporterType.Default; dirty = true; }
                if (ti.sRGBTexture != isSrgb) { ti.sRGBTexture = isSrgb; dirty = true; }
                if (hasAlphaSmoothness && ti.alphaSource != TextureImporterAlphaSource.FromInput)
                {
                    ti.alphaSource = TextureImporterAlphaSource.FromInput;
                    dirty = true;
                }
            }
            if (!ti.mipmapEnabled) { ti.mipmapEnabled = true; dirty = true; }
            if (dirty) ti.SaveAndReimport();
        }
    }
}
