using System.IO;
using CharacterFactory.Unity.Editor;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace HideNSeek.EditorTools
{
    /// <summary>
    /// Creates or updates <c>Assets/Resources/Characters/EcologyCharacterCatalog.asset</c>
    /// referencing the 5 rigged 4K character prefabs + 2 P0 FacilityOni prefabs under <c>Assets/Art/Characters/</c>.
    /// </summary>
    public static class EcologyCharacterCatalogBuilder
    {
        private const string ResourcesDir = "Assets/Resources/Characters";
        private const string AssetPath = ResourcesDir + "/EcologyCharacterCatalog.asset";

        private const string HeavyOniControllerPath = "Assets/Art/Characters/Animations/HeavyOni_Animator.controller";
        private const string StalkerOniControllerPath = "Assets/Art/Characters/Animations/StalkerOni_Animator.controller";
        private const string SurvivorControllerPath = "Assets/Art/Characters/Survivor/Survivor.controller";

        [MenuItem("HideNSeek/Configure FemaleSurvivor_v1 And Rebuild Catalog")]
        public static void ConfigureFemaleSurvivorAndRebuildCatalog()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            ConfigureP0OniPrefab(
                "FemaleSurvivor_v1",
                SurvivorControllerPath,
                metallic: 0.04f,
                smoothness: 0.28f);
            BuildCatalog();
        }

        [MenuItem("HideNSeek/Configure P0 Onis And Rebuild Catalog")]
        public static void ConfigureP0OnisAndRebuildCatalog()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            ConfigureP0OniPrefab(
                "LeadSuitDriller_v1",
                HeavyOniControllerPath,
                metallic: 0.42f,
                smoothness: 0.44f);

            ConfigureP0OniPrefab(
                "ContainmentStalker_v1",
                StalkerOniControllerPath,
                metallic: 0.05f,
                smoothness: 0.36f);

            BuildCatalog();
        }

        private static void ConfigureP0OniPrefab(string characterId, string controllerPath, float metallic, float smoothness)
        {
            string charDir = $"Assets/Art/Characters/{characterId}";
            string fbxPath = $"{charDir}/{characterId}.fbx";
            if (!File.Exists(fbxPath))
            {
                throw new FileNotFoundException($"P0 Oni FBX not found: {fbxPath}");
            }

            CharacterFactoryImporter.Result importResult = CharacterFactoryImporter.Configure(fbxPath);
            Debug.Log($"[EcologyCharacterCatalogBuilder] Configure {characterId}: {importResult}");
            if (!importResult.ok)
            {
                throw new System.Exception($"CharacterFactoryImporter failed for {fbxPath}: {importResult}");
            }

            // Build or update Standard PBR material from extracted Albedo texture
            string matPath = $"{charDir}/Mat_{characterId}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Standard"));
                AssetDatabase.CreateAsset(mat, matPath);
            }

            Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>($"{charDir}/Textures/{characterId}_Albedo.jpg");
            if (albedo == null)
            {
                albedo = AssetDatabase.LoadAssetAtPath<Texture2D>($"{charDir}/Textures/{characterId}_Albedo.png");
            }
            if (albedo != null)
            {
                mat.SetTexture("_MainTex", albedo);
            }
            mat.SetColor("_Color", Color.white);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Glossiness", smoothness);
            EditorUtility.SetDirty(mat);

            GameObject fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            RuntimeAnimatorController controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(controllerPath);
            if (fbxAsset == null)
            {
                throw new System.Exception($"Failed to load FBX asset: {fbxPath}");
            }

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(fbxAsset);
            try
            {
                instance.name = characterId;
                Animator anim = instance.GetComponent<Animator>();
                if (anim == null)
                {
                    anim = instance.AddComponent<Animator>();
                }
                anim.applyRootMotion = false;
                if (controller != null)
                {
                    anim.runtimeAnimatorController = controller;
                }

                foreach (Renderer r in instance.GetComponentsInChildren<Renderer>(true))
                {
                    Material[] mats = new Material[r.sharedMaterials.Length];
                    for (int i = 0; i < mats.Length; i++)
                    {
                        mats[i] = mat;
                    }
                    r.sharedMaterials = mats;
                }

                string prefabPath = $"{charDir}/{characterId}.prefab";
                PrefabUtility.SaveAsPrefabAsset(instance, prefabPath);
                Debug.Log($"[EcologyCharacterCatalogBuilder] Saved P0 Oni prefab -> {prefabPath} (avatarValid={anim.avatar != null && anim.avatar.isValid && anim.avatar.isHuman}, controller={controller != null})");
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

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
            catalog.LeadSuitDriller_v1 = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Art/Characters/LeadSuitDriller_v1/LeadSuitDriller_v1.prefab");
            catalog.ContainmentStalker_v1 = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Art/Characters/ContainmentStalker_v1/ContainmentStalker_v1.prefab");
            catalog.FemaleSurvivor_v1 = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Art/Characters/FemaleSurvivor_v1/FemaleSurvivor_v1.prefab");

            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            EcologyCharacterCatalog.ClearCache();

            Debug.Log(
                $"[EcologyCharacterCatalogBuilder] Built EcologyCharacterCatalog at {AssetPath} " +
                $"(all5={catalog.HasAllFivePrefabs}, p0Onis={catalog.HasP0Onis}, " +
                $"driller={catalog.LeadSuitDriller_v1 != null}, stalker={catalog.ContainmentStalker_v1 != null})");
        }
    }
}
