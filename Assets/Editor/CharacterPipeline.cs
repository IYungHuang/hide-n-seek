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
        /// <summary>Name of the mirrored side step clip (the left step, Humanoid mirror of <c>HeavyOni_SideStep</c>).</summary>
        public const string SideStepLeftClip = HideNSeek.Core.OniLocomotion.SideStepLeftClip;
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

        /// <summary>Rebuilds only the Stalker's animator controller (direct locomotion blend, crawl, attack, door push).</summary>
        [MenuItem("Hide-N-Seek/Rebuild Stalker Animator")]
        public static void RebuildStalkerAnimator()
        {
            BuildStalkerAnimatorController();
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

                if (Path.GetFileName(assetPath).StartsWith("HeavyOni_") || Path.GetFileNameWithoutExtension(assetPath) == CrackKickClip)
                {
                    string clipFile = Path.GetFileNameWithoutExtension(assetPath);
                    bool changedRest = System.Array.IndexOf(NeutralRestClips, clipFile) >= 0
                        ? UseNeutralRestPose(importer)
                        : UseShownPoseRest(importer);
                    dirty |= changedRest;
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
                        if (assetPath.EndsWith(CrackBashClip + ".fbx") || assetPath.EndsWith(CrackKickClip + ".fbx"))
                        {
                            // Only the cut that loops once per blow; in place, like every loop (the travel is not baked).
                            bool kick = assetPath.EndsWith(CrackKickClip + ".fbx");
                            clip.firstFrame = kick ? CrackKickFirstFrame : CrackBashFirstFrame;
                            clip.lastFrame = kick ? CrackKickLastFrame : CrackBashLastFrame;
                            // The kick loops: its ends are 10 cm and about 20 degrees a bone apart, and "loop pose" smooths that. The punch's
                            // ends are not (a lunge ends 47 cm lower than it starts, about 100 degrees a bone on average): looped, it snapped
                            // every blow, and loop pose rewrote the arm swing. It plays once, 0.2 s longer than the blow interval, and the state
                            // cross-fades into itself over those last 0.2 s (AddCrackBashState), so each blow starts 1.2 s after the last.
                            clip.loopTime = kick;
                            clip.loopPose = kick;
                            clip.lockRootPositionXZ = false;
                            // The blow goes the way the clip was authored (+Z): the default "body orientation" turns the whole clip by the cut's
                            // average heading, and a punch that twists the trunk then lands off the line to the wall.
                            clip.keepOriginalOrientation = true;
                        }
                        if (assetPath.EndsWith(DragTellClip + ".fbx"))
                        {
                            // Only the part from both hands out to the low haul; it plays once and holds, in place (the physics moves the body).
                            clip.firstFrame = DragTellFirstFrame;
                            clip.lastFrame = DragTellLastFrame;
                            clip.loopTime = false;
                            clip.loopPose = false;
                            clip.lockRootPositionXZ = false;
                        }
                    }
                    if (assetPath.EndsWith("HeavyOni_SideStep.fbx"))
                    {
                        // The authored side step goes to the character's right (head turned toward travel); the left step is the
                        // same take through Humanoid's mirror, so the head turns toward travel on both sides.
                        ModelImporterClipAnimation[] left = importer.defaultClipAnimations;
                        var all = new System.Collections.Generic.List<ModelImporterClipAnimation>(clips);
                        foreach (var clip in left)
                        {
                            clip.name = SideStepLeftClip;
                            clip.mirror = true;
                            clip.loopTime = true;
                            clip.loopPose = true;
                            clip.lockRootRotation = true;
                            clip.lockRootHeightY = true;
                            clip.lockRootPositionXZ = false;
                            clip.keepOriginalPositionXZ = false;
                            all.Add(clip);
                        }

                        clips = all.ToArray();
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

        /// <summary>
        /// The heavy oni clips whose avatar takes the neutral rest (<see cref="UseNeutralRestPose"/>); every other one keeps the rest its
        /// file's shown pose gives (<see cref="UseShownPoseRest"/>, what Unity builds by itself). The side step needs it (its head turn is
        /// the file's first frame). For the others the neutral rest follows their sources more closely (head against chest: Idle 21 to 2,
        /// Walk 29 to 6, Run 48 to 30 degrees) but changes the leg poses so that thighs and shins end inside walls and door posts in
        /// <c>OniMeshClearancePlayTests</c> (6 of 16 fail), so it waits for the user's decision (D-062).
        /// </summary>
        public static readonly string[] NeutralRestClips = { HideNSeek.Core.OniLocomotion.SideStepRightClip, PushDoorClip, PushDoorOneHandClip, "HeavyOni_GrabHold", "HeavyOni_GrabLegs", "Stalker_GrabHold", "Stalker_GrabLegs", CrackBashClip, CrackKickClip };

        /// <summary>
        /// Name of the relaxed door push pose (the user's pick, 2026-11-02): one static pose authored in Blender (upright torso with a
        /// 4 degree spine lean, both hands about 0.48 m ahead of and 0.12 m below the shoulders on the 1.8 m Mixamo skeleton). Its first
        /// frame is not a neutral rest, so it takes the neutral rest like the side step.
        /// </summary>
        public const string PushDoorClip = "HeavyOni_PushDoor";

        /// <summary>
        /// The bash on a cracked wall (the user's pick, 2026-11-08, "依照建議"): the heavy onis (Standard and Breaker) punch with Mixamo "Zombie
        /// Punching" and the Stalker kicks with "Zombie Kicking", both the user's downloads (skin-less, 30 fps). Each plays as a loop of
        /// <see cref="HideNSeek.Core.CrackRules.KickSeconds"/> (36 frames = 1.2 s): the kick frames 7-43 of the file as Blender numbers them,
        /// the punch frames 13-55 (1.4 s, cross-fading into its next blow over the last 0.2 s; the first frame is 1, Unity's are one less). The blow lands at the moment the fist or toe is
        /// furthest ahead (<see cref="HideNSeek.Core.OniArchetypeDefinition.CrackBashContactSeconds"/>, measured on the clip). Both take the
        /// neutral rest like the newer clips (<see cref="NeutralRestClips"/>).
        /// </summary>
        public const string CrackBashClip = "HeavyOni_CrackBash";
        public const string CrackKickClip = "Stalker_CrackKick";
        public const int CrackBashFirstFrame = 12;
        public const int CrackBashLastFrame = 48 + 6;

        /// <summary>The punch's cross-fade into its next blow (<see cref="CrackBashLastFrame"/> runs this much past the 1.2 s interval).</summary>
        public const float CrackBashSelfBlendSeconds = 0.2f;
        public const int CrackKickFirstFrame = 6;
        public const int CrackKickLastFrame = 42;

        /// <summary>
        /// The Stalker's bend before it drags someone (Mixamo "Grab And Slam", the user's download and pick, 2026-11-05): frames 47-85 of the file,
        /// both hands out to the low two-footed haul, 1.27 s played in 1 s, the drag tell's length (<see cref="DragTellSpeed"/>).
        /// </summary>
        public const string DragTellClip = "Stalker_DragTell";
        public const int DragTellFirstFrame = 47;
        public const int DragTellLastFrame = 85;
        public const float DragTellSpeed = 1.27f;

        /// <summary>
        /// The heavy oni's one-handed barge (the user's pick, 2026-11-03: "單手推門然後用身體闖過去"; no such clip on Mixamo, so authored in
        /// Blender on the survivor's rig, <c>~/Downloads/3d準備/oni/PushDoor_OneHand_draft.blend</c>): right hand about 0.45 m ahead of
        /// and 0.2 m below its shoulder, palm up on the leaf, trunk leaning 24 degrees and twisted 30 so the right shoulder leads, left
        /// arm bent at the side. The Stalker keeps the relaxed two-handed <see cref="PushDoorClip"/>.
        /// </summary>
        public const string PushDoorOneHandClip = "HeavyOni_PushDoorOneHand";

        /// <summary>
        /// Gives a clip's avatar the rest its file's shown pose gives, the way Unity builds it from a skin-less file: the rotations of the avatar a
        /// fresh Humanoid import of a copy of the file alone makes (read and removed again; they are not the nodes' static transforms nor
        /// the first frame), the hips left alone. Makes the result independent
        /// of what an earlier run stored. Returns whether anything changed.
        /// </summary>
        public static bool UseShownPoseRest(ModelImporter importer)
        {
            if (importer.humanDescription.skeleton == null || importer.humanDescription.skeleton.Length == 0)
            {
                importer.SaveAndReimport();
            }

            const string temp = "Assets/TmpShownPose";
            AssetDatabase.DeleteAsset(temp);
            AssetDatabase.CreateFolder("Assets", "TmpShownPose");
            string copy = temp + "/Shown.fbx";
            File.Copy(importer.assetPath, copy, true);
            AssetDatabase.ImportAsset(copy);
            var fresh = (ModelImporter)AssetImporter.GetAtPath(copy);
            fresh.animationType = ModelImporterAnimationType.Human;
            fresh.SaveAndReimport();
            fresh = (ModelImporter)AssetImporter.GetAtPath(copy);
            var shown = new System.Collections.Generic.Dictionary<string, Quaternion>();
            foreach (SkeletonBone bone in fresh.humanDescription.skeleton)
            {
                shown[bone.name] = bone.rotation;
            }

            AssetDatabase.DeleteAsset(temp);

            HumanDescription description = importer.humanDescription;
            SkeletonBone[] skeleton = description.skeleton;
            bool changed = false;
            for (int i = 0; i < skeleton.Length; i++)
            {
                if (skeleton[i].name != "mixamorig:Hips" && shown.TryGetValue(skeleton[i].name, out Quaternion rotation)
                    && Quaternion.Angle(skeleton[i].rotation, rotation) > 0.01f)
                {
                    skeleton[i].rotation = rotation;
                    changed = true;
                }
            }

            if (changed)
            {
                description.skeleton = skeleton;
                importer.humanDescription = description;
            }

            return changed;
        }

        /// <summary>
        /// A skin-less clip file has no bind pose, so Unity builds the clip's avatar from whatever pose the file shows (its first
        /// frame) and retargets every joint against that: the side step's head, turned about 70 degrees in its first frame, became
        /// the avatar's "rest" and showed at 3 degrees in the game. The survivor met the same thing (<c>SurvivorImport.UseModelRestPose</c>).
        /// The oni clips are Mixamo's skeleton (<c>mixamorig:</c> names, a Mixamo T-pose rest) and the survivor is a Mixamo character, so
        /// every bone of each heavy oni clip's avatar except the hips gets the rotation the survivor model has for the same bone: one
        /// neutral rest for all clips instead of each file's first frame. (The oni's own model is a different rig with other bone axes,
        /// so its local rotations cannot be copied.) Returns whether anything changed.
        /// </summary>
        public static bool UseNeutralRestPose(ModelImporter importer)
        {
            if (importer.humanDescription.skeleton == null || importer.humanDescription.skeleton.Length == 0)
            {
                importer.SaveAndReimport();
            }

            Avatar neutral = null;
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(SurvivorImport.ModelPath))
            {
                neutral ??= asset as Avatar;
            }

            if (neutral == null)
            {
                Debug.LogError("[CharacterPipeline] The survivor model has no avatar to take the neutral rest pose from.");
                return false;
            }

            var rest = new System.Collections.Generic.Dictionary<string, Quaternion>();
            foreach (SkeletonBone bone in neutral.humanDescription.skeleton)
            {
                rest[bone.name] = bone.rotation;
            }

            HumanDescription description = importer.humanDescription;
            SkeletonBone[] skeleton = description.skeleton;
            bool changed = false;
            var moved = new System.Text.StringBuilder();
            for (int i = 0; i < skeleton.Length; i++)
            {
                // The hips keep the clip's own: their rest is taken against each file's root node.
                if (skeleton[i].name == "mixamorig:Hips" || !rest.TryGetValue(skeleton[i].name, out Quaternion rotation))
                {
                    continue;
                }

                float turned = Quaternion.Angle(skeleton[i].rotation, rotation);
                if (turned > 0.01f)
                {
                    if (turned > 5f)
                    {
                        moved.Append($" {skeleton[i].name.Replace("mixamorig:", "")} {turned:F0}");
                    }

                    skeleton[i].rotation = rotation;
                    changed = true;
                }
            }

            if (changed)
            {
                description.skeleton = skeleton;
                importer.humanDescription = description;
                Debug.Log($"[CharacterPipeline] {importer.assetPath}: rest bones turned more than 5 degrees:{moved}");
            }

            return changed;
        }

        private static void BuildAnimatorController()
        {
            string controllerPath = $"{AnimDir}/HeavyOni_Animator.controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            }

            // The old 1D blend read a speed parameter; the locomotion blend now reads one weight per clip.
            AnimatorControllerParameter[] oldParameters = controller.parameters;
            for (int i = oldParameters.Length - 1; i >= 0; i--)
            {
                if (oldParameters[i].name == "Speed" || oldParameters[i].name == "VelRight" || oldParameters[i].name == "VelForward")
                {
                    controller.RemoveParameter(i);
                }
            }

            EnsureParameter(controller, "Attack", AnimatorControllerParameterType.Trigger);
            EnsureParameter(controller, "Alert", AnimatorControllerParameterType.Trigger);
            EnsureParameter(controller, "Roar", AnimatorControllerParameterType.Trigger);
            EnsureParameter(controller, "RoarUpper", AnimatorControllerParameterType.Trigger);
            EnsureFloatParameter(controller, "LocoRate", 1f);

            string sideStepFbxPath = $"{AnimDir}/HeavyOni_SideStep.fbx";
            string attackFbxPath = $"{AnimDir}/HeavyOni_Attack.fbx";
            string roarFbxPath = $"{AnimDir}/HeavyOni_Roar.fbx";

            AnimationClip attackClip = LoadFirstClip(attackFbxPath);
            AnimationClip roarClip = LoadFirstClip(roarFbxPath);

            if (controller.layers.Length > 0)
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
                // A direct blend: every clip has a weight parameter that the view computes in code from the body's velocity
                // (OniLocomotion.Mix: forward gait cos^2 theta, side step sin^2 theta, amplitude = speed over the gait's measured
                // natural speed), so no blend-space geometry decides anything. The weights add up to 1, no normalising.
                blendTree.blendType = BlendTreeType.Direct;
                blendTree.useAutomaticThresholds = false;

                foreach (HideNSeek.Core.OniLocomotion.ClipVelocity point in HideNSeek.Core.OniLocomotion.Clips)
                {
                    bool sideStep = point.Clip == HideNSeek.Core.OniLocomotion.SideStepRightClip || point.Clip == SideStepLeftClip;
                    AnimationClip clip = sideStep ? LoadClipNamed(sideStepFbxPath, point.Clip) : LoadFirstClip($"{AnimDir}/{point.Clip}.fbx");
                    if (clip == null)
                    {
                        Debug.LogError($"[CharacterPipeline] Locomotion clip {point.Clip} is missing (run Reimport Oni Clips).");
                        continue;
                    }

                    EnsureFloatParameter(controller, point.Parameter, point.Clip == HideNSeek.Core.OniLocomotion.IdleClip ? 1f : 0f);
                    blendTree.AddChild(clip);
                    ChildMotion[] children = blendTree.children;
                    children[children.Length - 1].directBlendParameter = point.Parameter;
                    children[children.Length - 1].timeScale = 1f;
                    blendTree.children = children;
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

                AddCrackBashState(controller, rootStateMachine, locomotionState, LoadFirstClip($"{AnimDir}/{CrackBashClip}.fbx"), CrackBashSelfBlendSeconds);
                BuildUpperBodyRoar(controller, roarClip);
                BuildUpperBodyPush(controller, LoadFirstClip($"{AnimDir}/{PushDoorOneHandClip}.fbx"));
                BuildGrabLayer(controller, "HeavyOni");
                EnableBaseIKPass(controller);
                EditorUtility.SetDirty(controller);
                Debug.Log("[CharacterPipeline] Configured the direct Locomotion blend (idle, walk, run, side steps), Attack, and Roar states.");
            }
        }

        /// <summary>
        /// The base state <c>CrackBash</c>: the loop of one blow on a cracked wall, in while the bool <c>CrackBash</c> is set (the view sets it
        /// from <c>OniController.BashingCrack</c>, rule state only) and back to the locomotion when it is cleared. Any State, so a roar or an attack
        /// that ends goes back into the bash while the oni is still at the wall. It plays at its own speed 1: its length is the blow interval and
        /// the blow lands at the clip's contact moment. A clip that does not loop (the punch) cross-fades into itself over
        /// <paramref name="selfBlendSeconds"/>, starting <see cref="HideNSeek.Core.CrackRules.KickSeconds"/> after its own start.
        /// </summary>
        private static void AddCrackBashState(AnimatorController controller, AnimatorStateMachine stateMachine, AnimatorState locomotionState, AnimationClip clip,
            float selfBlendSeconds = 0f)
        {
            if (clip == null)
            {
                Debug.LogError("[CharacterPipeline] The crack bash clip is missing (run Reimport Oni Clips).");
                return;
            }

            EnsureParameter(controller, "CrackBash", AnimatorControllerParameterType.Bool);
            AnimatorState bash = stateMachine.AddState("CrackBash");
            bash.motion = clip;
            var into = stateMachine.AddAnyStateTransition(bash);
            into.AddCondition(AnimatorConditionMode.If, 0, "CrackBash");
            into.duration = 0.15f;
            into.canTransitionToSelf = false;
            var back = bash.AddTransition(locomotionState);
            back.AddCondition(AnimatorConditionMode.IfNot, 0, "CrackBash");
            back.duration = 0.2f;
            if (selfBlendSeconds > 0f)
            {
                var again = bash.AddTransition(bash);
                again.hasExitTime = true;
                again.exitTime = HideNSeek.Core.CrackRules.KickSeconds / clip.length;
                again.hasFixedDuration = true;
                again.duration = selfBlendSeconds;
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

        /// <summary>Name of the heavy oni's door-push layer (index 2, above the roar's so it can be faded out while the roar plays).</summary>
        public const string PushLayer = "PushDoor";

        /// <summary>
        /// The relaxed push pose on the spine, chest, arms and fingers only (the mask has no head, so the head look keeps its neck
        /// and head, and no legs or root). The layer plays the one static pose all the time; <c>HeavyOniCharacterView</c> sets its weight
        /// (up while the hands are on a door, down after).
        /// </summary>
        private static void BuildUpperBodyPush(AnimatorController controller, AnimationClip pushClip)
        {
            if (pushClip == null || controller.layers.Length < 1)
            {
                Debug.LogError("[CharacterPipeline] The door push clip is missing (run Reimport Oni Clips).");
                return;
            }

            string maskPath = $"{AnimDir}/HeavyOni_PushUpper.mask";
            AvatarMask mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(maskPath);
            if (mask == null)
            {
                mask = new AvatarMask();
                AssetDatabase.CreateAsset(mask, maskPath);
            }

            for (AvatarMaskBodyPart part = 0; part < AvatarMaskBodyPart.LastBodyPart; part++)
            {
                bool upper = part == AvatarMaskBodyPart.Body
                             || part == AvatarMaskBodyPart.LeftArm || part == AvatarMaskBodyPart.RightArm
                             || part == AvatarMaskBodyPart.LeftFingers || part == AvatarMaskBodyPart.RightFingers;
                mask.SetHumanoidBodyPartActive(part, upper);
            }

            EditorUtility.SetDirty(mask);

            controller.AddLayer(PushLayer);
            AnimatorControllerLayer[] layers = controller.layers;
            AnimatorControllerLayer layer = layers[layers.Length - 1];
            layer.avatarMask = mask;
            layer.blendingMode = AnimatorLayerBlendingMode.Override;
            layer.defaultWeight = 0f;
            AnimatorState push = layer.stateMachine.AddState("Push");
            push.motion = pushClip;
            push.writeDefaultValues = false;
            layer.stateMachine.defaultState = push;
            controller.layers = layers;
        }

        /// <summary>
        /// The arms while the oni holds someone (the user's approval of the drafts, 2026-11-05): both hands at the shoulders, or reaching up for
        /// the legs of someone on a block (float <c>GrabLegs</c>). Authored per kind in Blender on the survivor's rig, moved over by joint directions.
        /// </summary>
        private static void BuildGrabLayer(AnimatorController controller, string prefix)
        {
            AnimationClip hold = LoadFirstClip($"{AnimDir}/{prefix}_GrabHold.fbx");
            AnimationClip legs = LoadFirstClip($"{AnimDir}/{prefix}_GrabLegs.fbx");
            if (hold == null || legs == null)
            {
                Debug.LogError("[CharacterPipeline] The grab clips are missing (run Reimport Oni Clips).");
                return;
            }

            EnsureFloatParameter(controller, HideNSeek.OniGrabPose.LegsParameter, 0f);
            controller.AddLayer(HideNSeek.OniGrabPose.LayerName);
            AnimatorControllerLayer[] layers = controller.layers;
            AnimatorControllerLayer layer = layers[layers.Length - 1];
            // Arms and fingers only: the trunk stays the walk's (the clip's neutral trunk turned the shoulders about 30 degrees).
            string maskPath = $"{AnimDir}/Oni_GrabUpper.mask";
            AvatarMask mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(maskPath);
            if (mask == null)
            {
                mask = new AvatarMask();
                AssetDatabase.CreateAsset(mask, maskPath);
            }

            for (AvatarMaskBodyPart part = 0; part < AvatarMaskBodyPart.LastBodyPart; part++)
            {
                mask.SetHumanoidBodyPartActive(part, part == AvatarMaskBodyPart.LeftArm || part == AvatarMaskBodyPart.RightArm
                    || part == AvatarMaskBodyPart.LeftFingers || part == AvatarMaskBodyPart.RightFingers);
            }

            EditorUtility.SetDirty(mask);
            layer.avatarMask = mask;
            layer.blendingMode = AnimatorLayerBlendingMode.Override;
            layer.defaultWeight = 0f;
            var tree = new BlendTree { name = "Grab", blendType = BlendTreeType.Simple1D, blendParameter = HideNSeek.OniGrabPose.LegsParameter, useAutomaticThresholds = false, hideFlags = HideFlags.HideInHierarchy };
            AssetDatabase.AddObjectToAsset(tree, controller);
            tree.AddChild(hold, 0f);
            tree.AddChild(legs, 1f);
            AnimatorState state = layer.stateMachine.AddState("Grab");
            state.motion = tree;
            state.writeDefaultValues = false;
            layer.stateMachine.defaultState = state;
            controller.layers = layers;
        }

        /// <summary>The base layer runs the IK pass, where <c>OniFootPlacement</c> puts the feet on the ground under them.</summary>
        private static void EnableBaseIKPass(AnimatorController controller)
        {
            AnimatorControllerLayer[] layers = controller.layers;
            layers[0].iKPass = true;
            controller.layers = layers;
        }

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

        private static AnimationClip LoadClipNamed(string fbxPath, string clipName)
        {
            foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(fbxPath))
            {
                if (obj is AnimationClip clip && clip.name == clipName)
                {
                    return clip;
                }
            }
            return null;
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

        /// <summary>
        /// The Stalker's controller: a direct locomotion blend like the heavy oni's (one weight per clip from Core
        /// <c>OniLocomotion.Mix</c> with <c>OniLocomotion.Stalker</c>'s speeds), its own idle, walk and run, and the heavy oni's side
        /// steps and backward walk and run (the user's pick, 2026-11-03: the Stalker uses the same side step and push); a crawl and an
        /// attack state; and the door push layer with the heavy oni's push pose.
        /// </summary>
        private static void BuildStalkerAnimatorController()
        {
            string controllerPath = $"{AnimDir}/StalkerOni_Animator.controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            }

            AnimatorControllerParameter[] oldParameters = controller.parameters;
            for (int i = oldParameters.Length - 1; i >= 0; i--)
            {
                if (oldParameters[i].name == "Speed")
                {
                    controller.RemoveParameter(i);
                }
            }

            AnimatorControllerLayer[] oldLayers = controller.layers;
            for (int i = oldLayers.Length - 1; i >= 1; i--)
            {
                controller.RemoveLayer(i);
            }

            EnsureParameter(controller, "IsCrawling", AnimatorControllerParameterType.Bool);
            EnsureParameter(controller, "Attack", AnimatorControllerParameterType.Trigger);
            EnsureFloatParameter(controller, "LocoRate", 1f);

            string crawlFbxPath = $"{AnimDir}/Stalker/Stalker_Crawl_Left.fbx";
            string attackFbxPath = $"{AnimDir}/HeavyOni_Attack.fbx";
            string sideStepFbxPath = $"{AnimDir}/HeavyOni_SideStep.fbx";
            AnimationClip crawlClip = LoadFirstClip(crawlFbxPath);
            AnimationClip attackClip = LoadFirstClip(attackFbxPath);

            var clips = new (string Parameter, AnimationClip Clip)[]
            {
                (HideNSeek.Core.OniLocomotion.WeightIdle, LoadFirstClip($"{AnimDir}/Stalker/{HideNSeek.Core.OniLocomotion.StalkerIdleClip}.fbx")),
                (HideNSeek.Core.OniLocomotion.WeightWalk, LoadFirstClip($"{AnimDir}/Stalker/{HideNSeek.Core.OniLocomotion.StalkerWalkClip}.fbx")),
                (HideNSeek.Core.OniLocomotion.WeightRun, LoadFirstClip($"{AnimDir}/Stalker/{HideNSeek.Core.OniLocomotion.StalkerRunClip}.fbx")),
                (HideNSeek.Core.OniLocomotion.WeightSideRight, LoadClipNamed(sideStepFbxPath, HideNSeek.Core.OniLocomotion.SideStepRightClip)),
                (HideNSeek.Core.OniLocomotion.WeightSideLeft, LoadClipNamed(sideStepFbxPath, SideStepLeftClip)),
                (HideNSeek.Core.OniLocomotion.WeightWalkBack, LoadFirstClip($"{AnimDir}/{HideNSeek.Core.OniLocomotion.WalkBackClip}.fbx")),
                (HideNSeek.Core.OniLocomotion.WeightRunBack, LoadFirstClip($"{AnimDir}/{HideNSeek.Core.OniLocomotion.RunBackClip}.fbx")),
            };

            var rootStateMachine = controller.layers[0].stateMachine;
            var existingStates = rootStateMachine.states;
            for (int i = existingStates.Length - 1; i >= 0; i--)
            {
                rootStateMachine.RemoveState(existingStates[i].state);
            }

            AnimatorState locomotionState = controller.CreateBlendTreeInController("Locomotion", out BlendTree blendTree);
            blendTree.blendType = BlendTreeType.Direct;
            blendTree.useAutomaticThresholds = false;
            foreach (var (parameter, clip) in clips)
            {
                if (clip == null)
                {
                    Debug.LogError($"[CharacterPipeline] Stalker locomotion clip for {parameter} is missing (run Reimport Oni Clips).");
                    continue;
                }

                EnsureFloatParameter(controller, parameter, parameter == HideNSeek.Core.OniLocomotion.WeightIdle ? 1f : 0f);
                blendTree.AddChild(clip);
                ChildMotion[] children = blendTree.children;
                children[children.Length - 1].directBlendParameter = parameter;
                children[children.Length - 1].timeScale = 1f;
                blendTree.children = children;
            }

            rootStateMachine.defaultState = locomotionState;
            locomotionState.speedParameterActive = true;
            locomotionState.speedParameter = "LocoRate";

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

            AnimationClip tellClip = LoadFirstClip($"{AnimDir}/{DragTellClip}.fbx");
            if (tellClip != null)
            {
                EnsureParameter(controller, "DragTell", AnimatorControllerParameterType.Bool);
                AnimatorState tell = rootStateMachine.AddState("DragTell");
                tell.motion = tellClip;
                tell.speed = DragTellSpeed;
                var toTell = rootStateMachine.AddAnyStateTransition(tell);
                toTell.AddCondition(AnimatorConditionMode.If, 0, "DragTell");
                toTell.duration = 0.12f;
                toTell.canTransitionToSelf = false;
                var fromTell = tell.AddTransition(locomotionState);
                fromTell.AddCondition(AnimatorConditionMode.IfNot, 0, "DragTell");
                fromTell.duration = 0.2f;
            }

            AddCrackBashState(controller, rootStateMachine, locomotionState, LoadFirstClip($"{AnimDir}/{CrackKickClip}.fbx"));
            BuildUpperBodyPush(controller, LoadFirstClip($"{AnimDir}/{PushDoorClip}.fbx"));
            BuildGrabLayer(controller, "Stalker");
            EnableBaseIKPass(controller);
            EditorUtility.SetDirty(controller);
            Debug.Log("[CharacterPipeline] Configured the Stalker's direct Locomotion blend (idle, walk, run, side steps, backward walk and run), Crawl, Attack and the door push layer.");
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
