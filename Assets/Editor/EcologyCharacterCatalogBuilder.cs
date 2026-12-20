using System.IO;
using UnityEditor;
using UnityEngine;

namespace HideNSeek.EditorTools
{
    /// <summary>
    /// Creates or updates <c>Assets/Resources/Characters/EcologyCharacterCatalog.asset</c>
    /// referencing the 5 rigged 4K character prefabs under <c>Assets/Art/Characters/</c>.
    /// </summary>
    public static class EcologyCharacterCatalogBuilder
    {
        private const string ResourcesDir = "Assets/Resources/Characters";
        private const string AssetPath = ResourcesDir + "/EcologyCharacterCatalog.asset";

        [MenuItem("HideNSeek/Build Ecology Character Catalog")]
        public static void BuildCatalog()
        {
            if (!Directory.Exists(ResourcesDir))
            {
                Directory.CreateDirectory(ResourcesDir);
            }

            EcologyCharacterCatalog catalog = AssetDatabase.LoadAssetAtPath<EcologyCharacterCatalog>(AssetPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<EcologyCharacterCatalog>();
                AssetDatabase.CreateAsset(catalog, AssetPath);
            }

            catalog.MaleSurvivorBase_v1 = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Art/Characters/MaleSurvivorBase_v1/MaleSurvivorBase_v1.prefab");
            catalog.TallNun_v1 = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Art/Characters/TallNun_v1/TallNun_v1.prefab");
            catalog.DarkPriest_v1 = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Art/Characters/DarkPriest_v1/DarkPriest_v1.prefab");
            catalog.HeavyMalePatient_v1 = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Art/Characters/HeavyMalePatient_v1/HeavyMalePatient_v1.prefab");
            catalog.HeavyFemalePatient_v1 = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Art/Characters/HeavyFemalePatient_v1/HeavyFemalePatient_v1.prefab");

            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            EcologyCharacterCatalog.ClearCache();

            Debug.Log(
                $"[EcologyCharacterCatalogBuilder] Built EcologyCharacterCatalog at {AssetPath} " +
                $"(all5={catalog.HasAllFivePrefabs}, " +
                $"survivor={catalog.MaleSurvivorBase_v1 != null}, " +
                $"nun={catalog.TallNun_v1 != null}, " +
                $"priest={catalog.DarkPriest_v1 != null}, " +
                $"malePatient={catalog.HeavyMalePatient_v1 != null}, " +
                $"femalePatient={catalog.HeavyFemalePatient_v1 != null})");
        }
    }
}
