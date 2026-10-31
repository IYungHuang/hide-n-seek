using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HideNSeek.EditorTools
{
    public static class GrayboxSceneBuilder
    {
        private const string SceneFolder = "Assets/Scenes";
        private const string ScenePath = SceneFolder + "/Graybox.unity";
        private const string CoolingTowerPath = "Assets/Art/Props/CoolingTower.fbx";
        private const string GasCylinderPath = "Assets/Art/Props/GasCylinderArray.fbx";
        private const string RoboticArmPath = "Assets/Art/Props/RoboticArm.fbx";
        private const string FloorTexturePath = "Assets/Art/Environment/Textures/Floor_Hex.png";
        private const string FloorSafeTexturePath = "Assets/Art/Environment/Textures/Floor_Safe_Hex.png";
        private const string FloorHazardTilePath = "Assets/Art/Environment/Floor_Hazard_Tile.fbx";
        private const string FloorSafeTilePath = "Assets/Art/Environment/Floor_Safe_Tile.fbx";
        private const string HazardSpikePath = "Assets/Art/Props/HazardSpike.fbx";
        private const string BunkerDoorFramePath = "Assets/Art/Props/BunkerDoorFrame.fbx";
        private const string BunkerDoorFrameMaterialPath = "Assets/Materials/Props/Mat_BunkerDoorFrame.mat";
        private const string BreachedWallOpeningPath = "Assets/Art/Props/BreachedWallOpening.fbx";
        private const string HeavyOniPrefabPath = "Assets/Art/Characters/HeavyOni.prefab";
        private const string StalkerOniPrefabPath = "Assets/Art/Characters/StalkerOni.prefab";

        [MenuItem("Hide-N-Seek/Build Graybox Scene")]
        public static void Build()
        {
            WallMaterialPipeline.BuildAllMaterials();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject bootstrap = new GameObject("GrayboxBootstrap");
            GrayboxBootstrap graybox = bootstrap.AddComponent<GrayboxBootstrap>();

            graybox.WallMaterials = new[]
            {
                AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Walls/Mat_Wall_Concrete_A.mat"),
                AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Walls/Mat_Wall_Concrete_B.mat"),
                AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Walls/Mat_Wall_IronArmor_A.mat"),
                AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Walls/Mat_Wall_IronArmor_B.mat"),
                AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Walls/Mat_Wall_Perforated.mat")
            };

            graybox.SectorDecalMaterials = new Material[16];
            for (int r = 0; r < 4; r++)
            {
                for (int c = 0; c < 4; c++)
                {
                    graybox.SectorDecalMaterials[r * 4 + c] =
                        AssetDatabase.LoadAssetAtPath<Material>($"Assets/Materials/Decals/Mat_Decal_Sector_{r}_{c}.mat");
                }
            }

            graybox.CoolingTowerModel = AssetDatabase.LoadAssetAtPath<GameObject>(CoolingTowerPath);
            if (graybox.CoolingTowerModel == null)
            {
                Debug.LogWarning("No cooling tower model at " + CoolingTowerPath + "; the spawn room stays empty.");
            }

            graybox.GasCylinderArrayModel = AssetDatabase.LoadAssetAtPath<GameObject>(GasCylinderPath);
            if (graybox.GasCylinderArrayModel == null)
            {
                Debug.LogWarning("No gas cylinder array model at " + GasCylinderPath + "; gas cylinder props will stay graybox cubes.");
            }

            SurvivorImport.ConfigureAll();
            graybox.PlayerBodyModel = AssetDatabase.LoadAssetAtPath<GameObject>(SurvivorImport.ModelPath);
            graybox.PlayerBodyController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(SurvivorImport.ControllerPath);
            graybox.PlayerBodyMaterialP1 = AssetDatabase.LoadAssetAtPath<Material>(SurvivorImport.MaterialP1Path);
            graybox.PlayerBodyMaterialP2 = AssetDatabase.LoadAssetAtPath<Material>(SurvivorImport.MaterialP2Path);
            if (graybox.PlayerBodyModel == null || graybox.PlayerBodyController == null)
            {
                Debug.LogWarning("No survivor model or controller at " + SurvivorImport.Folder + "; players keep the capsule look.");
            }

            graybox.RoboticArmModel = AssetDatabase.LoadAssetAtPath<GameObject>(RoboticArmPath);
            if (graybox.RoboticArmModel == null)
            {
                Debug.LogWarning("No robotic arm model at " + RoboticArmPath + "; robotic arm props will stay graybox cubes.");
            }

            graybox.FloorTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(FloorTexturePath);
            if (graybox.FloorTexture == null)
            {
                Debug.LogWarning("No floor texture at " + FloorTexturePath + "; floor stays untextured.");
            }

            graybox.FloorSafeTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(FloorSafeTexturePath);
            if (graybox.FloorSafeTexture == null)
            {
                Debug.LogWarning("No safe floor texture at " + FloorSafeTexturePath + "; safe floor stays untextured.");
            }

            graybox.FloorHazardTileModel = AssetDatabase.LoadAssetAtPath<GameObject>(FloorHazardTilePath);
            if (graybox.FloorHazardTileModel == null)
            {
                Debug.LogWarning("No hazard floor tile model at " + FloorHazardTilePath + "; floor uses procedural mesh fallback.");
            }

            graybox.FloorSafeTileModel = AssetDatabase.LoadAssetAtPath<GameObject>(FloorSafeTilePath);
            if (graybox.FloorSafeTileModel == null)
            {
                Debug.LogWarning("No safe floor tile model at " + FloorSafeTilePath + "; floor uses procedural mesh fallback.");
            }

            graybox.HazardSpikeModel = AssetDatabase.LoadAssetAtPath<GameObject>(HazardSpikePath);
            if (graybox.HazardSpikeModel == null)
            {
                Debug.LogWarning("No hazard spike model at " + HazardSpikePath + "; hazard spikes stay graybox cubes.");
            }

            graybox.BunkerDoorFrameModel = AssetDatabase.LoadAssetAtPath<GameObject>(BunkerDoorFramePath);
            if (graybox.BunkerDoorFrameModel == null)
            {
                Debug.LogWarning("No bunker door frame model at " + BunkerDoorFramePath + "; door frames will stay graybox cubes.");
            }

            graybox.BunkerDoorFrameMaterial = AssetDatabase.LoadAssetAtPath<Material>(BunkerDoorFrameMaterialPath);
            if (graybox.BunkerDoorFrameMaterial == null)
            {
                Debug.LogWarning("No bunker door frame material at " + BunkerDoorFrameMaterialPath);
            }

            graybox.BreachedWallOpeningModel = AssetDatabase.LoadAssetAtPath<GameObject>(BreachedWallOpeningPath);
            if (graybox.BreachedWallOpeningModel == null)
            {
                Debug.LogWarning("No breached wall opening model at " + BreachedWallOpeningPath);
            }

            graybox.HeavyOniPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(HeavyOniPrefabPath);
            if (graybox.HeavyOniPrefab == null)
            {
                Debug.LogWarning("No Heavy Oni prefab at " + HeavyOniPrefabPath + "; Oni will use graybox capsule fallback.");
            }

            graybox.StalkerOniPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(StalkerOniPrefabPath);
            if (graybox.StalkerOniPrefab == null)
            {
                Debug.LogWarning("No Stalker Oni prefab at " + StalkerOniPrefabPath + "; Stalker Oni will fallback.");
            }

            if (!AssetDatabase.IsValidFolder(SceneFolder))
            {
                AssetDatabase.CreateFolder("Assets", "Scenes");
            }

            bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
            if (!saved)
            {
                Debug.LogError("Failed to save graybox scene to " + ScenePath);
                return;
            }

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ScenePath, true)
            };

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("Built " + ScenePath + " and added it to build settings.");

            if (Application.isBatchMode)
            {
                EditorApplication.Exit(0);
            }
        }
    }
}
