using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace HideNSeek.EditorTools
{
    public static class CharacterPipeline
    {
        public const string CharacterModelPath = "Assets/Art/Characters/HeavyOni.fbx";
        public const string StalkerModelPath = "Assets/Art/Characters/StalkerOni.fbx";
        public const string TexDir = "Assets/Art/Characters/Textures";
        public const string MatDir = "Assets/Materials/Characters";
        public const string AnimDir = "Assets/Art/Characters/Animations";
        public const string PrefabPath = "Assets/Art/Characters/HeavyOni.prefab";
        public const string StalkerPrefabPath = "Assets/Art/Characters/StalkerOni.prefab";

        /// <summary>Re-applies the import settings of every oni clip (humanoid, loops, root locks).</summary>
        [MenuItem("Hide-N-Seek/Reimport Oni Clips")]
        public static void ReimportOniClips()
        {
            ConfigureAnimations();
            AssetDatabase.SaveAssets();
        }

        /// <summary>Rebuilds only the heavy oni's animator controller (locomotion, attack, the whole-body and the upper-body roar).</summary>
        [MenuItem("Hide-N-Seek/Rebuild Heavy Oni Animator")]
        public static void RebuildHeavyAnimator()
        {
            BuildAnimatorController();
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Hide-N-Seek/Configure Heavy Oni Assets")]
        public static void ConfigureAll()
        {
            Directory.CreateDirectory(MatDir);
            Directory.CreateDirectory(AnimDir);
            AssetDatabase.Refresh();

            // 1. Configure Textures
            ConfigureTextures();

            // 2. Configure Model Importer for Humanoid Rig (Heavy Oni & Stalker Oni)
            ConfigureModelImporter();
            ConfigureStalkerModelImporter();

            // 3. Build PBR Material
            BuildMaterial();
            BuildStalkerMaterial();

            // 4. Configure Animations (Humanoid, Looping)
            ConfigureAnimations();

            // 5. Build Animator Controllers
            BuildAnimatorController();
            BuildStalkerAnimatorController();

            // 6. Build Prefabs
            BuildCharacterPrefab();
            BuildStalkerCharacterPrefab();

            // 7. Verify Avatars
            VerifyAvatar();
            VerifyStalkerAvatar();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[CharacterPipeline] Successfully configured Heavy Oni & Stalker Oni character assets.");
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

            if (Mathf.Abs(importer.globalScale - 1.0f) > 0.001f)
            {
                importer.globalScale = 1.0f;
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
                // Without this the material keeps "emissive is black" and Unity strips _EMISSION whenever it re-saves the
                // material in batch mode, so the glow silently goes off.
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                mat.SetTexture("_EmissionMap", emission);
                mat.SetColor("_EmissionColor", Color.white * 1.8f);
            }

            EditorUtility.SetDirty(mat);
        }

        private static void ConfigureAnimations()
        {
            if (!Directory.Exists(AnimDir)) return;
            string[] fbxFiles = Directory.GetFiles(AnimDir, "*.fbx", SearchOption.AllDirectories);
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
                    bool isLooping = !assetPath.Contains("Attack") && !assetPath.Contains("Alert") && !assetPath.Contains("Die") && !assetPath.Contains("Roar") && !assetPath.Contains("RunToStop");
                    foreach (var clip in clips)
                    {
                        clip.name = Path.GetFileNameWithoutExtension(assetPath);
                        clip.loopTime = isLooping;
                        clip.loopPose = isLooping;
                        // The clips play in place (the views apply no root motion; the physics moves the body). A loop's
                        // travel is not baked into the pose: baked, the walk swung the hips 0.33 m and a foot 0.86 m to the
                        // side of the body's axis (travel times the stride's hip yaw), out of the capsule and into walls.
                        // One-shot clips keep it baked, as for the survivor (SurvivorImport).
                        clip.lockRootRotation = true;
                        clip.lockRootHeightY = true;
                        clip.lockRootPositionXZ = !isLooping;
                        clip.keepOriginalPositionXZ = false;
                    }
                    importer.clipAnimations = clips;
                    dirty = true;
                }

                if (dirty)
                {
                    importer.SaveAndReimport();
                    Debug.Log($"[CharacterPipeline] Configured {assetPath} as Humanoid animation.");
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

            EnsureParameter(controller, "Speed", AnimatorControllerParameterType.Float);
            EnsureParameter(controller, "Attack", AnimatorControllerParameterType.Trigger);
            EnsureParameter(controller, "Alert", AnimatorControllerParameterType.Trigger);
            EnsureParameter(controller, "Roar", AnimatorControllerParameterType.Trigger);
            EnsureParameter(controller, "RoarUpper", AnimatorControllerParameterType.Trigger);
            EnsureFloatParameter(controller, "LocoRate", 1f);

            string idleFbxPath = $"{AnimDir}/HeavyOni_Idle.fbx";
            string walkFbxPath = $"{AnimDir}/HeavyOni_Walk.fbx";
            string runFbxPath = $"{AnimDir}/HeavyOni_Run.fbx";
            string attackFbxPath = $"{AnimDir}/HeavyOni_Attack.fbx";
            string roarFbxPath = $"{AnimDir}/HeavyOni_Roar.fbx";

            AnimationClip idleClip = LoadFirstClip(idleFbxPath);
            AnimationClip walkClip = LoadFirstClip(walkFbxPath);
            AnimationClip runClip = LoadFirstClip(runFbxPath);
            AnimationClip attackClip = LoadFirstClip(attackFbxPath);
            AnimationClip roarClip = LoadFirstClip(roarFbxPath);

            if (controller.layers.Length > 0 && idleClip != null && walkClip != null)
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

                // 0.0 = Idle, 0.45 = Mutant Walk, 1.0 = Mutant Run
                blendTree.AddChild(idleClip, 0.0f);
                blendTree.AddChild(walkClip, 0.45f);
                if (runClip != null)
                {
                    blendTree.AddChild(runClip, 1.0f);
                }

                rootStateMachine.defaultState = locomotionState;
                // The stride cadence follows the body's speed through this multiplier, on the locomotion state only, so a
                // roar or an attack keeps its own tempo (a whole-animator speed sped the roar up at a run).
                locomotionState.speedParameterActive = true;
                locomotionState.speedParameter = "LocoRate";

                if (attackClip != null)
                {
                    AnimatorState attackState = rootStateMachine.AddState("Attack");
                    attackState.motion = attackClip;

                    var anyTrans = rootStateMachine.AddAnyStateTransition(attackState);
                    anyTrans.AddCondition(AnimatorConditionMode.If, 0, "Attack");
                    anyTrans.duration = 0.12f;

                    var exitTrans = attackState.AddTransition(locomotionState);
                    exitTrans.hasExitTime = true;
                    exitTrans.exitTime = 0.88f;
                    exitTrans.duration = 0.18f;
                }

                if (roarClip != null)
                {
                    AnimatorState roarState = rootStateMachine.AddState("Roar");
                    roarState.motion = roarClip;

                    var anyTrans = rootStateMachine.AddAnyStateTransition(roarState);
                    anyTrans.AddCondition(AnimatorConditionMode.If, 0, "Roar");
                    anyTrans.duration = 0.15f;

                    var exitTrans = roarState.AddTransition(locomotionState);
                    exitTrans.hasExitTime = true;
                    exitTrans.exitTime = 0.85f;
                    exitTrans.duration = 0.20f;
                }

                BuildUpperBodyRoar(controller, roarClip);
                EditorUtility.SetDirty(controller);
                Debug.Log("[CharacterPipeline] Configured 3-clip Locomotion BlendTree, Attack, and Roar states.");
            }
        }

        /// <summary>
        /// The roar is authored standing with planted feet; played whole on a moving body the feet slide. A second layer
        /// (weight set by <c>HeavyOniCharacterView</c>) plays it on the spine, chest, head and arms only (mask without root,
        /// legs and foot IK), so a walking or running oni roars while its legs keep the stride.
        /// </summary>
        private static void BuildUpperBodyRoar(AnimatorController controller, AnimationClip roarClip)
        {
            AnimatorControllerLayer[] layers = controller.layers;
            for (int i = layers.Length - 1; i >= 1; i--)
            {
                controller.RemoveLayer(i);
            }

            if (roarClip == null)
            {
                return;
            }

            string maskPath = $"{AnimDir}/HeavyOni_UpperBody.mask";
            AvatarMask mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(maskPath);
            if (mask == null)
            {
                mask = new AvatarMask();
                AssetDatabase.CreateAsset(mask, maskPath);
            }

            for (AvatarMaskBodyPart part = 0; part < AvatarMaskBodyPart.LastBodyPart; part++)
            {
                bool upper = part == AvatarMaskBodyPart.Body || part == AvatarMaskBodyPart.Head
                             || part == AvatarMaskBodyPart.LeftArm || part == AvatarMaskBodyPart.RightArm
                             || part == AvatarMaskBodyPart.LeftFingers || part == AvatarMaskBodyPart.RightFingers;
                mask.SetHumanoidBodyPartActive(part, upper);
            }

            EditorUtility.SetDirty(mask);

            controller.AddLayer(UpperBodyLayer);
            layers = controller.layers;
            AnimatorControllerLayer layer = layers[1];
            layer.avatarMask = mask;
            layer.blendingMode = AnimatorLayerBlendingMode.Override;
            layer.defaultWeight = 0f;
            AnimatorStateMachine machine = layer.stateMachine;
            AnimatorState empty = machine.AddState("Empty");
            empty.writeDefaultValues = false;
            machine.defaultState = empty;
            AnimatorState roar = machine.AddState("Roar");
            roar.motion = roarClip;
            roar.writeDefaultValues = false;
            AnimatorStateTransition into = machine.AddAnyStateTransition(roar);
            into.AddCondition(AnimatorConditionMode.If, 0, "RoarUpper");
            into.duration = 0.15f;
            AnimatorStateTransition back = roar.AddTransition(empty);
            back.hasExitTime = true;
            back.exitTime = 0.85f;
            back.duration = 0.20f;
            controller.layers = layers;
        }

        /// <summary>Name of the heavy oni's upper-body layer (index 1).</summary>
        public const string UpperBodyLayer = "UpperBody";

        private static void EnsureFloatParameter(AnimatorController controller, string paramName, float value)
        {
            foreach (var p in controller.parameters)
            {
                if (p.name == paramName) return;
            }

            controller.AddParameter(new AnimatorControllerParameter { name = paramName, type = AnimatorControllerParameterType.Float, defaultFloat = value });
        }

        private static void EnsureParameter(AnimatorController controller, string paramName, AnimatorControllerParameterType type)
        {
            foreach (var p in controller.parameters)
            {
                if (p.name == paramName) return;
            }
            controller.AddParameter(paramName, type);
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

        public static void VerifyStalkerAvatar()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(StalkerModelPath);
            if (prefab == null)
            {
                Debug.LogError("[CharacterPipeline] StalkerOni.fbx could not be loaded!");
                return;
            }
            Animator anim = prefab.GetComponent<Animator>();
            if (anim != null && anim.avatar != null)
            {
                Debug.Log($"[CharacterPipeline] Stalker Avatar loaded! isValid: {anim.avatar.isValid}, isHuman: {anim.avatar.isHuman}");
            }
            else
            {
                Debug.LogWarning("[CharacterPipeline] Stalker Animator or avatar was null on root.");
            }
        }

        private static void ConfigureStalkerModelImporter()
        {
            var importer = AssetImporter.GetAtPath(StalkerModelPath) as ModelImporter;
            if (importer == null) return;

            bool dirty = false;
            if (importer.animationType != ModelImporterAnimationType.Human)
            {
                importer.animationType = ModelImporterAnimationType.Human;
                dirty = true;
            }

            if (Mathf.Abs(importer.globalScale - 1.0f) > 0.001f)
            {
                importer.globalScale = 1.0f;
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
                Debug.Log("[CharacterPipeline] Configured StalkerOni.fbx as Humanoid Rig.");
            }
        }

        private static void BuildStalkerMaterial()
        {
            string matPath = $"{MatDir}/Mat_StalkerOni.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Standard"));
                AssetDatabase.CreateAsset(mat, matPath);
            }

            mat.shader = Shader.Find("Standard");

            Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/StalkerOni_Albedo.png");
            Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/StalkerOni_Normal.png");
            Texture2D metallic = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/StalkerOni_Metallic.png");
            Texture2D emission = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/StalkerOni_Emission.png");

            if (albedo != null) mat.SetTexture("_MainTex", albedo);
            if (normal != null)
            {
                mat.EnableKeyword("_NORMALMAP");
                mat.SetTexture("_BumpMap", normal);
                mat.SetFloat("_BumpScale", 0.85f);
            }
            if (metallic != null)
            {
                mat.EnableKeyword("_METALLICGLOSSMAP");
                mat.SetTexture("_MetallicGlossMap", metallic);
            }
            mat.SetFloat("_Metallic", 0.35f);
            mat.SetFloat("_Glossiness", 0.40f);

            if (emission != null)
            {
                mat.EnableKeyword("_EMISSION");
                // Without this the material keeps "emissive is black" and Unity strips _EMISSION whenever it re-saves the
                // material in batch mode, so the glow silently goes off.
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                mat.SetTexture("_EmissionMap", emission);
                mat.SetColor("_EmissionColor", new Color(0.2f, 1.4f, 0.9f) * 1.5f);
            }

            EditorUtility.SetDirty(mat);
        }

        private static void BuildStalkerAnimatorController()
        {
            string controllerPath = $"{AnimDir}/StalkerOni_Animator.controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            }

            EnsureParameter(controller, "Speed", AnimatorControllerParameterType.Float);
            EnsureParameter(controller, "IsCrawling", AnimatorControllerParameterType.Bool);
            EnsureParameter(controller, "Attack", AnimatorControllerParameterType.Trigger);

            string idleFbxPath = $"{AnimDir}/Stalker/Stalker_Idle.fbx";
            string walkFbxPath = $"{AnimDir}/Stalker/Stalker_Walk.fbx";
            string runFbxPath = $"{AnimDir}/Stalker/Stalker_Run.fbx";
            string crawlFbxPath = $"{AnimDir}/Stalker/Stalker_Crawl_Left.fbx";
            string attackFbxPath = $"{AnimDir}/HeavyOni_Attack.fbx";

            // Fallback if Stalker subfolder clips not yet imported
            if (!File.Exists(idleFbxPath)) idleFbxPath = $"{AnimDir}/HeavyOni_Idle.fbx";
            if (!File.Exists(walkFbxPath)) walkFbxPath = $"{AnimDir}/HeavyOni_Walk.fbx";
            if (!File.Exists(runFbxPath)) runFbxPath = $"{AnimDir}/HeavyOni_Run.fbx";

            AnimationClip idleClip = LoadFirstClip(idleFbxPath);
            AnimationClip walkClip = LoadFirstClip(walkFbxPath);
            AnimationClip runClip = LoadFirstClip(runFbxPath);
            AnimationClip crawlClip = LoadFirstClip(crawlFbxPath);
            AnimationClip attackClip = LoadFirstClip(attackFbxPath);

            if (controller.layers.Length > 0 && idleClip != null && walkClip != null)
            {
                var rootStateMachine = controller.layers[0].stateMachine;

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

                // 0.0 = Idle, 0.40 = Stalker Walk, 1.0 = Stalker Sprint
                blendTree.AddChild(idleClip, 0.0f);
                blendTree.AddChild(walkClip, 0.40f);
                if (runClip != null)
                {
                    blendTree.AddChild(runClip, 1.0f);
                }

                rootStateMachine.defaultState = locomotionState;

                if (crawlClip != null)
                {
                    AnimatorState crawlState = rootStateMachine.AddState("Crawl");
                    crawlState.motion = crawlClip;

                    var toCrawl = locomotionState.AddTransition(crawlState);
                    toCrawl.AddCondition(AnimatorConditionMode.If, 0, "IsCrawling");
                    toCrawl.duration = 0.15f;

                    var fromCrawl = crawlState.AddTransition(locomotionState);
                    fromCrawl.AddCondition(AnimatorConditionMode.IfNot, 0, "IsCrawling");
                    fromCrawl.duration = 0.18f;
                }

                if (attackClip != null)
                {
                    AnimatorState attackState = rootStateMachine.AddState("Attack");
                    attackState.motion = attackClip;

                    var anyTrans = rootStateMachine.AddAnyStateTransition(attackState);
                    anyTrans.AddCondition(AnimatorConditionMode.If, 0, "Attack");
                    anyTrans.duration = 0.10f;

                    var exitTrans = attackState.AddTransition(locomotionState);
                    exitTrans.hasExitTime = true;
                    exitTrans.exitTime = 0.85f;
                    exitTrans.duration = 0.15f;
                }

                EditorUtility.SetDirty(controller);
                Debug.Log("[CharacterPipeline] Configured StalkerOni Locomotion, Crawl, and Attack states with dedicated Action Adventure Pack animations.");
            }
        }

        private static void BuildStalkerCharacterPrefab()
        {
            GameObject modelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(StalkerModelPath);
            Material mat = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/Mat_StalkerOni.mat");
            RuntimeAnimatorController animCtrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>($"{AnimDir}/StalkerOni_Animator.controller");

            if (modelPrefab == null) return;

            GameObject instance = Object.Instantiate(modelPrefab);
            instance.name = "StalkerOni";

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

            PrefabUtility.SaveAsPrefabAsset(instance, StalkerPrefabPath);
            Object.DestroyImmediate(instance);
            Debug.Log($"[CharacterPipeline] Created Stalker Oni character prefab at: {StalkerPrefabPath}");
        }
    }
}
