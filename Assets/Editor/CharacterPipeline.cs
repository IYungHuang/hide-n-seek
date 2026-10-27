using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace HideNSeek.EditorTools
{
    public static class CharacterPipeline
    {
        public const string CharacterModelPath = "Assets/Art/Characters/HeavyOni.fbx";
        public const string TexDir = "Assets/Art/Characters/Textures";
        public const string MatDir = "Assets/Materials/Characters";
        public const string AnimDir = "Assets/Art/Characters/Animations";
        public const string PrefabPath = "Assets/Art/Characters/HeavyOni.prefab";

        [MenuItem("Hide-N-Seek/Configure Heavy Oni Assets")]
        public static void ConfigureAll()
        {
            Directory.CreateDirectory(MatDir);
            Directory.CreateDirectory(AnimDir);
            AssetDatabase.Refresh();

            // 1. Configure Textures
            ConfigureTextures();

            // 2. Configure Model Importer for Humanoid Rig
            ConfigureModelImporter();

            // 3. Build PBR Material
            BuildMaterial();

            // 4. Configure Animations (Humanoid, Looping)
            ConfigureAnimations();

            // 5. Build Animator Controller
            BuildAnimatorController();

            // 6. Build Prefab
            BuildCharacterPrefab();

            // 7. Verify Avatar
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

        private static void ConfigureAnimations()
        {
            if (!Directory.Exists(AnimDir)) return;
            string[] fbxFiles = Directory.GetFiles(AnimDir, "*.fbx");
            foreach (string file in fbxFiles)
            {
                string assetPath = file.Replace("\\", "/");
                var importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
                if (importer == null) continue;

                bool dirty = false;
                if (importer.animationType != ModelImporterAnimationType.Human)
                {
                    importer.animationType = ModelImporterAnimationType.Human;
                    dirty = true;
                }

                ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
                if (clips != null && clips.Length > 0)
                {
                    foreach (var clip in clips)
                    {
                        clip.name = Path.GetFileNameWithoutExtension(assetPath);
                        clip.loopTime = true;
                        clip.loopPose = true;
                        clip.lockRootRotation = true;
                        clip.lockRootHeightY = true;
                        clip.lockRootPositionXZ = true;
                    }
                    importer.clipAnimations = clips;
                    dirty = true;
                }

                if (dirty)
                {
                    importer.SaveAndReimport();
                    Debug.Log($"[CharacterPipeline] Configured {assetPath} as looping Humanoid animation.");
                }
            }
        }

        private static void BuildAnimatorController()
        {
            string controllerPath = $"{AnimDir}/HeavyOni_Animator.controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            }

            // Ensure "Speed" float parameter exists
            bool hasSpeedParam = false;
            foreach (var p in controller.parameters)
            {
                if (p.name == "Speed") { hasSpeedParam = true; break; }
            }
            if (!hasSpeedParam)
            {
                controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            }

            string walkFbxPath = $"{AnimDir}/HeavyOni_Walk.fbx";
            string runFbxPath = $"{AnimDir}/HeavyOni_Run.fbx";
            AnimationClip walkClip = LoadFirstClip(walkFbxPath);
            AnimationClip runClip = LoadFirstClip(runFbxPath);

            if (controller.layers.Length > 0 && walkClip != null)
            {
                var rootStateMachine = controller.layers[0].stateMachine;

                // Remove existing states to cleanly rebuild Locomotion blend tree
                var existingStates = rootStateMachine.states;
                for (int i = existingStates.Length - 1; i >= 0; i--)
                {
                    rootStateMachine.RemoveState(existingStates[i].state);
                }

                BlendTree blendTree;
                AnimatorState locomotionState = controller.CreateBlendTreeInController("Locomotion", out blendTree);
                blendTree.blendType = BlendTreeType.Simple1D;
                blendTree.blendParameter = "Speed";
                blendTree.useAutomaticThresholds = false;

                blendTree.AddChild(walkClip, 0.0f);
                if (runClip != null)
                {
                    blendTree.AddChild(runClip, 1.0f);
                }

                rootStateMachine.defaultState = locomotionState;
                EditorUtility.SetDirty(controller);
                Debug.Log("[CharacterPipeline] Configured 1D BlendTree Locomotion with Mutant Walk and Run animations.");
            }
        }

        private static AnimationClip LoadFirstClip(string fbxPath)
        {
            if (!File.Exists(fbxPath)) return null;
            foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(fbxPath))
            {
                if (obj is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                {
                    return clip;
                }
            }
            return null;
        }

        private static void BuildCharacterPrefab()
        {
            GameObject modelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterModelPath);
            Material mat = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/Mat_HeavyOni.mat");
            RuntimeAnimatorController animCtrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>($"{AnimDir}/HeavyOni_Animator.controller");

            if (modelPrefab == null) return;

            GameObject instance = Object.Instantiate(modelPrefab);
            instance.name = "HeavyOni";

            // Assign Material
            if (mat != null)
            {
                foreach (var renderer in instance.GetComponentsInChildren<Renderer>())
                {
                    renderer.sharedMaterial = mat;
                }
            }

            // Assign Animator Controller
            Animator anim = instance.GetComponent<Animator>();
            if (anim != null && animCtrl != null)
            {
                anim.runtimeAnimatorController = animCtrl;
            }

            PrefabUtility.SaveAsPrefabAsset(instance, PrefabPath);
            Object.DestroyImmediate(instance);
            Debug.Log($"[CharacterPipeline] Created Heavy Oni character prefab at: {PrefabPath}");
        }
    }
}
