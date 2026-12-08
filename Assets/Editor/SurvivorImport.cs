using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace HideNSeek.EditorTools
{
    /// <summary>
    /// Sets up the player's full-body model: the Mixamo skeleton as a Humanoid, the eight clips sharing its avatar and playing
    /// in place (the real movement stays with the physics), and the Animator controller the body view drives.
    /// </summary>
    public static class SurvivorImport
    {
        public const string Folder = "Assets/Art/Characters/Survivor";
        public const string ModelPath = Folder + "/Survivor.fbx";
        public const string ControllerPath = Folder + "/Survivor.controller";
        public const string UpperBodyMaskPath = Folder + "/SurvivorUpperBody.mask";
        public const string TextureFolder = Folder + "/Textures";
        public const string MaterialFolder = "Assets/Materials/Characters";
        public const string MaterialP1Path = MaterialFolder + "/Mat_Survivor_P1.mat";
        public const string MaterialP2Path = MaterialFolder + "/Mat_Survivor_P2.mat";

        public static readonly string[] LoopClips = { "Falling", "FallingIdle", "Idle", "Walking", "Running", "FastRun", "StrafeRight", "CrouchedWalking", "CrouchIdle", "InjuredStumbleIdle", "InjuredWalk", "InjuredIdle", "PullHeavy", "PushHeavy", "HeldStruggle", "DraggedForward", "DraggedBack", "WallShimmy", "Lockpick", "LadderClimb", "LowCrawl", "CrawlFast", "CrawlBack" };
        public static readonly string[] OneShotClips = { "RunningSlide", "StumbleBackwards", "Dying", "GettingUp", "GettingUp2", HideNSeek.Core.LiftRules.Clip, HideNSeek.Core.ClimbRules.Clip, "HeldYank", "HeldCollapse", "DragStumbleForward", "DragStumbleBack", HideNSeek.Core.CrackRules.KickClip, HideNSeek.Core.CrackRules.GelClip, "Jump", "RunningJump", "Throw", "JamDoor", "LadderClimbTop", "CrouchToStand" };

        /// <summary>One-shot clips played in place (their travel left to the physics).</summary>
        public static readonly string[] InPlaceOneShots = { HideNSeek.Core.FlingRules.FallClip, HideNSeek.Core.FlingRules.RiseClip, HideNSeek.Core.LiftRules.Clip, HideNSeek.Core.ClimbRules.Clip, "HeldYank", "HeldCollapse", "DragStumbleForward", "DragStumbleBack", "Jump", "RunningJump", "Throw", "JamDoor", "LadderClimbTop", "CrouchToStand" };

        /// <summary>Walking speeds (m/s) the locomotion blend tree puts each clip at; the crouch tree uses 0 and the first.</summary>
        public static readonly float[] LocomotionSpeeds = { 0f, 1.4f, 3.5f, 6f };

        public static string ClipPath(string name) => Folder + "/Animations/" + name + ".fbx";

        /// <summary>The authored arm poses: one static take each in <c>ArmPoses.fbx</c> (named ArmPose_&lt;pose&gt;), baked into the ArmPoseSet asset.</summary>
        public const string ArmPosesPath = Folder + "/Animations/ArmPoses.fbx";

        /// <summary>
        /// The three gel takes (tools/blender/gel_arm_poses.py) live in a file of their own: the project's ArmPoses.fbx was exported from a Blender session whose file
        /// is no longer the one on disk (rebuilding it from FP_Body_pry.blend moves the pry_heave right arm 3.5 degrees), and nothing but the gel is to change.
        /// </summary>
        public const string GelPosesPath = Folder + "/Animations/GelPoses.fbx";

        public static readonly string[] PoseFiles = { ArmPosesPath, GelPosesPath };
        public static readonly string[] PoseNames = { "flashlight", "push", "syringe", "canister", "bar", "penknife", "card", "aim", "push_far", "push_pulled", "aim_start", "aim_release",
        "sprint_0", "sprint_1", "sprint_2", "sprint_3", "sprint_4", "sprint_5", "sprint_6", "sprint_7", "carry", "lean", "climb_grab", "climb_press", "peek", "inject_raise", "inject_stab", "kick_guard", "pry_insert", "pry_heave", "gel_press", "gel_pinch", "gel_pull" };
        public const string PoseSetPath = "Assets/Resources/" + ArmPoseSet.ResourceName + ".asset";

        [MenuItem("Hide-N-Seek/Configure Survivor Assets")]
        public static void ConfigureAll()
        {
            ConfigureModel();
            foreach (string name in LoopClips)
            {
                ConfigureClip(name, true);
            }

            foreach (string name in OneShotClips)
            {
                ConfigureClip(name, false);
            }

            ConfigureArmPoses();
            BuildMaterials();
            BuildController();
            if (File.Exists(SurvivorCapeImport.ModelPath))
            {
                SurvivorCapeImport.Configure();
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[SurvivorImport] Survivor model, clips, materials and controller are set up.");
        }

        private static void ConfigureModel()
        {
            ModelImporter importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
            if (importer == null)
            {
                Debug.LogError("[SurvivorImport] No model at " + ModelPath);
                return;
            }

            bool dirty = false;
            if (importer.animationType != ModelImporterAnimationType.Human)
            {
                importer.animationType = ModelImporterAnimationType.Human;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                dirty = true;
            }

            if (importer.materialImportMode != ModelImporterMaterialImportMode.None)
            {
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                dirty = true;
            }

            if (importer.importAnimation)
            {
                importer.importAnimation = false;
                dirty = true;
            }

            if (dirty)
            {
                importer.SaveAndReimport();
            }
        }

        private static void ConfigureClip(string name, bool loop)
        {
            string path = ClipPath(name);
            ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null)
            {
                Debug.LogError("[SurvivorImport] No clip at " + path);
                return;
            }

            // The model sits under an extra armature node the Mixamo clips do not have, so Unity cannot copy the model's
            // avatar. Every clip gets its own humanoid avatar instead; humanoid retargeting makes them interchangeable.
            bool dirty = false;
            if (importer.animationType != ModelImporterAnimationType.Human
                || importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel)
            {
                importer.animationType = ModelImporterAnimationType.Human;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                dirty = true;
            }

            if (dirty)
            {
                importer.SaveAndReimport();
                importer = AssetImporter.GetAtPath(path) as ModelImporter;
            }

            if (UseModelRestPose(importer, name == HideNSeek.Core.CrackRules.KickClip || name == HideNSeek.Core.CrackRules.GelClip))
            {
                importer.SaveAndReimport();
                importer = AssetImporter.GetAtPath(path) as ModelImporter;
            }

            ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
            if (clips == null || clips.Length == 0)
            {
                Debug.LogError("[SurvivorImport] " + path + " has no animation take.");
                return;
            }

            // One take per file; it is the only clip, named after the file.
            ModelImporterClipAnimation clip = clips[0];
            clip.name = name;
            if (name == "Jump" && clip.lastFrame >= 44f)
            {
                clip.firstFrame = 10f;
                clip.lastFrame = 44f;
            }
            else if (name == "Throw" && clip.lastFrame >= 48f)
            {
                clip.firstFrame = 25f;
                clip.lastFrame = 48f;
            }
            else if (name == "CrouchToStand" && clip.lastFrame >= 68f)
            {
                clip.firstFrame = 20f;
                clip.lastFrame = 68f;
            }
            clip.loopTime = loop;
            clip.loopPose = loop;
            // The clip plays in place (the Animator applies no root motion) and the physics decides where the body really goes.
            // A loop's travel is not baked into the pose: baked, the body swings sideways against its root by the clip's
            // forward travel times the stride's hip yaw (about 0.8 m a stride in the sprint), and the planted feet skate.
            // The one-shot clips (slide, stumble) keep it baked: the slide carries the head over a metre ahead of its root.
            clip.lockRootRotation = true;
            // The climb's rise is the body's (the physics lifts the capsule): left in the pose, the model would go up twice.
            clip.lockRootHeightY = name != HideNSeek.Core.ClimbRules.Clip;
            // The thrown body's fall and rise do not carry their travel either: the throw and the floor move the body (the physics), and
            // baked, the fall laid the body a metre ahead of its capsule, with the eyes following the head out there.
            clip.lockRootPositionXZ = !loop && System.Array.IndexOf(InPlaceOneShots, name) < 0;
            clip.keepOriginalOrientation = true;
            clip.keepOriginalPositionY = true;
            clip.keepOriginalPositionXZ = false;
            clip.heightOffset = 0f;
            if (name == "StrafeRight")
            {
                var mirrorClip = new ModelImporterClipAnimation
                {
                    name = "StrafeLeft",
                    takeName = clip.takeName,
                    firstFrame = clip.firstFrame,
                    lastFrame = clip.lastFrame,
                    loopTime = true,
                    loopPose = true,
                    mirror = true,
                    lockRootRotation = true,
                    lockRootHeightY = true,
                    lockRootPositionXZ = false,
                    keepOriginalOrientation = true,
                    keepOriginalPositionY = true,
                    keepOriginalPositionXZ = false,
                    heightOffset = 0f
                };
                importer.clipAnimations = new[] { clip, mirrorClip };
            }
            else
            {
                importer.clipAnimations = new[] { clip };
            }
            importer.SaveAndReimport();
        }

        /// <summary>
        /// A skin-less clip file has no bind pose, so Unity builds the clip's avatar from whatever pose the file shows, and
        /// retargeting reads every joint against that. The sprint and run files show the left foot over 100 degrees off the
        /// model's own rest (the in-game left foot came out twisted about 60 and rolled about 90 degrees). Give each clip's
        /// avatar the model's rest rotations for every bone below the hips, so all clips retarget against the same body.
        /// A clip authored on the survivor's own rig in Blender (<paramref name="authoredOnTheRig"/>, tools/blender/survivor_kick.py) has the same
        /// root node as the model, so its hips take the model's rest too (rotation and place); the exporter writes the pose of the clip's first
        /// frame in the hips node, which would otherwise be the rest the whole clip is read against (every joint of the kick 7 degrees off).
        /// Returns whether anything changed.
        /// </summary>
        private static bool UseModelRestPose(ModelImporter importer, bool authoredOnTheRig = false)
        {
            Avatar model = null;
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(ModelPath))
            {
                model ??= asset as Avatar;
            }

            if (model == null)
            {
                Debug.LogError("[SurvivorImport] The model has no avatar to take the rest pose from.");
                return false;
            }

            var rest = new System.Collections.Generic.Dictionary<string, Quaternion>();
            var restPosition = new System.Collections.Generic.Dictionary<string, Vector3>();
            foreach (SkeletonBone bone in model.humanDescription.skeleton)
            {
                rest[bone.name] = bone.rotation;
                restPosition[bone.name] = bone.position;
            }

            HumanDescription description = importer.humanDescription;
            SkeletonBone[] skeleton = description.skeleton;
            bool changed = false;
            for (int i = 0; i < skeleton.Length; i++)
            {
                // The hips keep the clip's own: their rest is taken against each file's root node, which differs from the model's.
                if ((skeleton[i].name == "mixamorig:Hips" && !authoredOnTheRig) || !rest.TryGetValue(skeleton[i].name, out Quaternion rotation))
                {
                    continue;
                }

                if (skeleton[i].name == "mixamorig:Hips" && Vector3.Distance(skeleton[i].position, restPosition[skeleton[i].name]) > 0.0001f)
                {
                    skeleton[i].position = restPosition[skeleton[i].name];
                    changed = true;
                }

                if (Quaternion.Angle(skeleton[i].rotation, rotation) > 0.01f)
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
        /// ArmPoses.fbx is read as plain Generic clips (the model is the same rig, so bone rotations apply as they are) and
        /// baked into one <see cref="ArmPoseSet"/> asset the body view loads. Humanoid retargeting is not used: it moved the shoulders.
        /// </summary>
        private static void ConfigureArmPoses()
        {
            foreach (string file in PoseFiles)
            {
                if (!ConfigurePoseFile(file))
                {
                    return;
                }
            }

            BakeArmPoses();
        }

        private static bool ConfigurePoseFile(string path)
        {
            ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null)
            {
                Debug.LogError("[SurvivorImport] No arm poses at " + path);
                return false;
            }

            if (importer.animationType != ModelImporterAnimationType.Generic)
            {
                importer.animationType = ModelImporterAnimationType.Generic;
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                importer.SaveAndReimport();
            }

            // The fbx lists its takes in the importer; a take added in Blender has to be added here too.
            var clips = new System.Collections.Generic.List<ModelImporterClipAnimation>(importer.clipAnimations);
            bool added = false;
            foreach (ModelImporterClipAnimation fresh in importer.defaultClipAnimations)
            {
                if (fresh.takeName.StartsWith("ArmPose_") && !clips.Exists(c => c.takeName == fresh.takeName))
                {
                    fresh.name = fresh.takeName;
                    fresh.loopTime = false;
                    clips.Add(fresh);
                    added = true;
                }
            }

            if (added)
            {
                importer.clipAnimations = clips.ToArray();
                importer.SaveAndReimport();
            }

            return true;
        }

        private static void BakeArmPoses()
        {
            Directory.CreateDirectory("Assets/Resources");
            ArmPoseSet set = AssetDatabase.LoadAssetAtPath<ArmPoseSet>(PoseSetPath);
            if (set == null)
            {
                set = ScriptableObject.CreateInstance<ArmPoseSet>();
                AssetDatabase.CreateAsset(set, PoseSetPath);
            }

            GameObject rest = AssetDatabase.LoadAssetAtPath<GameObject>(ArmPosesPath);
            var poses = new System.Collections.Generic.List<ArmPoseSet.Pose>();
            foreach (string name in PoseNames)
            {
                AnimationClip clip = LoadPose(name);
                if (clip == null)
                {
                    continue;
                }

                var rotations = new System.Collections.Generic.Dictionary<string, float[]>();
                foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(clip))
                {
                    if (binding.type != typeof(Transform) || !binding.propertyName.StartsWith("m_LocalRotation."))
                    {
                        continue;
                    }

                    string bone = binding.path.Substring(binding.path.LastIndexOf('/') + 1);
                    if (!rotations.TryGetValue(bone, out float[] q))
                    {
                        q = new float[4];
                        rotations[bone] = q;
                    }

                    int axis = "xyzw".IndexOf(binding.propertyName[binding.propertyName.Length - 1]);
                    q[axis] = AnimationUtility.GetEditorCurve(clip, binding).Evaluate(0f);
                }

                // A bone the take does not key (the shoulders, the spine) stays at the rig's rest: the pose has to say so, or the
                // idle clip's slouch would carry the arms back from where they were authored.
                var bones = new System.Collections.Generic.List<ArmPoseSet.BoneRotation>();
                foreach (Transform bone in rest.GetComponentsInChildren<Transform>(true))
                {
                    if (!(bone.name.Contains("Shoulder") || bone.name.Contains("Arm") || bone.name.Contains("Hand") || bone.name.Contains("Spine") || bone.name.EndsWith("Hips")))
                    {
                        continue;
                    }

                    Quaternion rotation = bone.localRotation;
                    if (rotations.TryGetValue(bone.name, out float[] q))
                    {
                        rotation = new Quaternion(q[0], q[1], q[2], q[3]);
                    }

                    bones.Add(new ArmPoseSet.BoneRotation { Bone = bone.name, Rotation = Quaternion.Normalize(rotation) });
                }

                poses.Add(new ArmPoseSet.Pose { Name = name, Bones = bones.ToArray() });
            }

            set.Poses = poses.ToArray();
            EditorUtility.SetDirty(set);
            Debug.Log("[SurvivorImport] Baked " + poses.Count + " arm poses.");
        }

        private static AnimationClip LoadPose(string pose)
        {
            foreach (string file in PoseFiles)
            {
                foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(file))
                {
                    AnimationClip clip = asset as AnimationClip;
                    if (clip != null && clip.name == "ArmPose_" + pose)
                    {
                        return clip;
                    }
                }
            }

            Debug.LogError("[SurvivorImport] No arm pose take ArmPose_" + pose);
            return null;
        }

        private static void BuildMaterials()
        {
            Directory.CreateDirectory(MaterialFolder);
            BuildMaterial(MaterialP1Path, TextureFolder + "/Survivor_P1.png");
            BuildMaterial(MaterialP2Path, TextureFolder + "/Survivor_P2.png");
        }

        private static void BuildMaterial(string materialPath, string texturePath)
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null)
            {
                material = new Material(Shader.Find("HideNSeek/SurvivorBody") ?? Shader.Find("Standard"));
                AssetDatabase.CreateAsset(material, materialPath);
            }

            material.shader = Shader.Find("HideNSeek/SurvivorBody") ?? Shader.Find("Standard");
            material.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath));
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Glossiness", 0.12f);
            EditorUtility.SetDirty(material);
        }

        private static AnimationClip LoadClip(string name)
        {
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(ClipPath(name)))
            {
                AnimationClip clip = asset as AnimationClip;
                if (clip != null && !clip.name.StartsWith("__preview__"))
                {
                    return clip;
                }
            }

            Debug.LogError("[SurvivorImport] No clip " + name);
            return null;
        }

        private static void AddFloatParameter(AnimatorController controller, string name, float defaultValue)
        {
            controller.AddParameter(new AnimatorControllerParameter
            {
                name = name,
                type = AnimatorControllerParameterType.Float,
                defaultFloat = defaultValue
            });
        }

        private static AnimationClip LoadSharedClip(string assetPath)
        {
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(assetPath))
            {
                if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                {
                    return clip;
                }
            }

            Debug.LogError("[SurvivorImport] No shared clip at " + assetPath);
            return null;
        }

        private static AnimationClip LoadSharedClipNamed(string assetPath, string clipName)
        {
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(assetPath))
            {
                if (asset is AnimationClip clip && clip.name == clipName)
                {
                    return clip;
                }
            }

            Debug.LogError($"[SurvivorImport] No shared clip '{clipName}' at {assetPath}");
            return null;
        }

        /// <summary>Rebuilds the Animator controller from scratch, so it always matches what the body view sets.</summary>
        public static void BuildController()
        {
            // Rebuilt in place, so the asset keeps its guid and the scene's reference to it.
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath)
                                            ?? AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            for (int i = controller.parameters.Length - 1; i >= 0; i--)
            {
                controller.RemoveParameter(i);
            }

            AnimatorStateMachine old = controller.layers[0].stateMachine;
            foreach (ChildAnimatorState child in old.states)
            {
                old.RemoveState(child.state);
            }

            foreach (AnimatorStateTransition transition in old.anyStateTransitions)
            {
                old.RemoveAnyStateTransition(transition);
            }

            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            AddFloatParameter(controller, HideNSeek.Core.SurvivorLocomotion.WeightIdle, 1f);
            AddFloatParameter(controller, HideNSeek.Core.SurvivorLocomotion.WeightWalk, 0f);
            AddFloatParameter(controller, HideNSeek.Core.SurvivorLocomotion.WeightRun, 0f);
            AddFloatParameter(controller, HideNSeek.Core.SurvivorLocomotion.WeightFastRun, 0f);
            AddFloatParameter(controller, HideNSeek.Core.SurvivorLocomotion.WeightWalkBack, 0f);
            AddFloatParameter(controller, HideNSeek.Core.SurvivorLocomotion.WeightRunBack, 0f);
            AddFloatParameter(controller, HideNSeek.Core.SurvivorLocomotion.WeightSideRight, 0f);
            AddFloatParameter(controller, HideNSeek.Core.SurvivorLocomotion.WeightSideLeft, 0f);
            AddFloatParameter(controller, HideNSeek.Core.SurvivorLocomotion.LocoRateParam, 1f);
            controller.AddParameter("Crouched", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Sliding", AnimatorControllerParameterType.Bool);
            controller.AddParameter("KnockedDown", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Held", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Flung", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Plunging", AnimatorControllerParameterType.Bool);
            controller.AddParameter("PlungeBegan", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Rising", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Unsteady", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Dragging", AnimatorControllerParameterType.Bool);
            controller.AddParameter("DragRate", AnimatorControllerParameterType.Float);
            controller.AddParameter("Pushing", AnimatorControllerParameterType.Bool);
            controller.AddParameter("PushRate", AnimatorControllerParameterType.Float);
            controller.AddParameter("PickUp", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Grabbed", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("DraggedForward", AnimatorControllerParameterType.Bool);
            controller.AddParameter("DraggedBack", AnimatorControllerParameterType.Bool);
            controller.AddParameter("DraggedRate", AnimatorControllerParameterType.Float);
            controller.AddParameter("Kicking", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Gelling", AnimatorControllerParameterType.Bool);
            controller.AddParameter("WallHug", AnimatorControllerParameterType.Bool);
            controller.AddParameter("HugMoving", AnimatorControllerParameterType.Bool);
            controller.AddParameter("HugMirror", AnimatorControllerParameterType.Bool);
            controller.AddParameter(new AnimatorControllerParameter { name = "HugRate", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
            controller.AddParameter("Jump", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("RunningJump", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Airborne", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Throw", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("JamDoor", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Lockpicking", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Crawling", AnimatorControllerParameterType.Bool);
            controller.AddParameter("CrawlFast", AnimatorControllerParameterType.Bool);
            controller.AddParameter("CrawlBack", AnimatorControllerParameterType.Bool);
            controller.AddParameter(new AnimatorControllerParameter { name = "CrawlRate", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
            controller.AddParameter("LadderClimbing", AnimatorControllerParameterType.Bool);
            controller.AddParameter(new AnimatorControllerParameter { name = "LadderRate", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
            controller.AddParameter("LadderTopOut", AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine machine = controller.layers[0].stateMachine;

            BlendTree locomotionTree;
            AnimatorState locomotion = controller.CreateBlendTreeInController("Locomotion", out locomotionTree);
            locomotion.speedParameterActive = true;
            locomotion.speedParameter = HideNSeek.Core.SurvivorLocomotion.LocoRateParam;
            locomotionTree.blendType = BlendTreeType.Direct;
            locomotionTree.useAutomaticThresholds = false;
            (string param, AnimationClip clip)[] directClips =
            {
                (HideNSeek.Core.SurvivorLocomotion.WeightIdle, LoadClip("Idle")),
                (HideNSeek.Core.SurvivorLocomotion.WeightWalk, LoadClip("Walking")),
                (HideNSeek.Core.SurvivorLocomotion.WeightRun, LoadClip("Running")),
                (HideNSeek.Core.SurvivorLocomotion.WeightFastRun, LoadClip("FastRun")),
                (HideNSeek.Core.SurvivorLocomotion.WeightWalkBack, LoadSharedClip("Assets/Art/Characters/Animations/HeavyOni_WalkBack.fbx")),
                (HideNSeek.Core.SurvivorLocomotion.WeightRunBack, LoadSharedClip("Assets/Art/Characters/Animations/HeavyOni_RunBack.fbx")),
                (HideNSeek.Core.SurvivorLocomotion.WeightSideRight, LoadSharedClipNamed(ClipPath("StrafeRight"), "StrafeRight")),
                (HideNSeek.Core.SurvivorLocomotion.WeightSideLeft, LoadSharedClipNamed(ClipPath("StrafeRight"), "StrafeLeft"))
            };
            var children = new ChildMotion[directClips.Length];
            for (int i = 0; i < directClips.Length; i++)
            {
                children[i] = new ChildMotion
                {
                    motion = directClips[i].clip,
                    timeScale = 1f,
                    directBlendParameter = directClips[i].param
                };
            }
            locomotionTree.children = children;

            BlendTree crouchTree;
            AnimatorState crouch = controller.CreateBlendTreeInController("Crouch", out crouchTree);
            crouchTree.blendType = BlendTreeType.Simple1D;
            crouchTree.blendParameter = "Speed";
            crouchTree.useAutomaticThresholds = false;
            crouchTree.AddChild(LoadClip("CrouchIdle"), 0f);
            crouchTree.AddChild(LoadClip("CrouchedWalking"), 1.4f);

            AnimatorState slide = machine.AddState("Slide");
            slide.motion = LoadClip("RunningSlide");
            AnimatorState stumble = machine.AddState("Stumble");
            stumble.motion = LoadClip("StumbleBackwards");
            machine.defaultState = locomotion;
            AnimatorStateTransition toCrouch = locomotion.AddTransition(crouch);
            toCrouch.hasExitTime = false;
            toCrouch.duration = 0.15f;
            toCrouch.AddCondition(AnimatorConditionMode.If, 0, "Crouched");
            AnimatorStateTransition toStand = crouch.AddTransition(locomotion);
            toStand.hasExitTime = false;
            toStand.duration = 0.2f;
            toStand.AddCondition(AnimatorConditionMode.IfNot, 0, "Crouched");

            AnimatorStateTransition intoSlide = machine.AddAnyStateTransition(slide);
            intoSlide.hasExitTime = false;
            intoSlide.duration = 0.1f;
            intoSlide.canTransitionToSelf = false;
            intoSlide.AddCondition(AnimatorConditionMode.If, 0, "Sliding");

            AnimatorStateTransition slideToCrouch = slide.AddTransition(crouch);
            slideToCrouch.hasExitTime = false;
            slideToCrouch.duration = 0.2f;
            slideToCrouch.AddCondition(AnimatorConditionMode.IfNot, 0, "Sliding");
            slideToCrouch.AddCondition(AnimatorConditionMode.If, 0, "Crouched");
            AnimatorStateTransition slideToStand = slide.AddTransition(locomotion);
            slideToStand.hasExitTime = false;
            slideToStand.duration = 0.2f;
            slideToStand.AddCondition(AnimatorConditionMode.IfNot, 0, "Sliding");

            AnimatorStateTransition intoStumble = machine.AddAnyStateTransition(stumble);
            intoStumble.hasExitTime = false;
            intoStumble.duration = 0.1f;
            intoStumble.canTransitionToSelf = false;
            intoStumble.AddCondition(AnimatorConditionMode.If, 0, "KnockedDown");
            // The knockdown lasts about 1.2 s of the 3.3 s clip: the stumble and the fall, then back on the feet.
            AnimatorStateTransition getUp = stumble.AddTransition(locomotion);
            getUp.hasExitTime = true;
            getUp.exitTime = 0.4f;
            getUp.duration = 0.25f;

            // Over the abyss (the user's clips, 2026-11-08): "Falling Idle" is the step into nothing, upright and leaning back with an arm thrown up; then it tips into "Falling", face down with the arms going.
            AnimatorState plungeStart = machine.AddState("PlungeStart");
            plungeStart.motion = LoadClip("FallingIdle");
            AnimatorState plunge = machine.AddState("Plunge");
            plunge.motion = LoadClip("Falling");
            AnimatorStateTransition intoPlunge = machine.AddAnyStateTransition(plungeStart);
            intoPlunge.hasExitTime = false;
            intoPlunge.duration = 0.15f;
            // A trigger, not the bool: an Any State transition on the bool also fired from "Plunge" and threw the body back into "PlungeStart".
            intoPlunge.AddCondition(AnimatorConditionMode.If, 0, "PlungeBegan");
            AnimatorStateTransition plungeTips = plungeStart.AddTransition(plunge);
            plungeTips.hasExitTime = true;
            plungeTips.exitTime = 1.2f;
            plungeTips.duration = 0.6f;
            foreach (AnimatorState from in new[] { plungeStart, plunge })
            {
                AnimatorStateTransition back = from.AddTransition(locomotion);
                back.hasExitTime = false;
                back.duration = 0.2f;
                back.AddCondition(AnimatorConditionMode.IfNot, 0, "Plunging");
            }

            // Thrown (D-067): the fall (face first, it then holds the last frame lying), the rise from lying face down, and the
            // unsteady stand and walk after it. The fall and rise play faster than authored (FlingRules.FallPlayback / RisePlayback);
            // the rules' timing is the same clips' marks at that pace, so the look and the busy time agree.
            AnimatorState fall = machine.AddState("Fall");
            fall.motion = LoadClip(HideNSeek.Core.FlingRules.FallClip);
            fall.speed = HideNSeek.Core.FlingRules.FallPlayback;
            AnimatorState rise = machine.AddState("Rise");
            AnimationClip riseClip = LoadClip(HideNSeek.Core.FlingRules.RiseClip);
            rise.motion = riseClip;
            rise.speed = HideNSeek.Core.FlingRules.RisePlayback;
            BlendTree unsteadyTree;
            AnimatorState unsteady = controller.CreateBlendTreeInController("Unsteady", out unsteadyTree);
            unsteadyTree.blendType = BlendTreeType.Simple1D;
            unsteadyTree.blendParameter = "Speed";
            unsteadyTree.useAutomaticThresholds = false;
            unsteadyTree.AddChild(LoadClip("InjuredStumbleIdle"), 0f);
            unsteadyTree.AddChild(LoadClip("InjuredWalk"), 1.36f);

            AnimatorStateTransition intoFall = machine.AddAnyStateTransition(fall);
            intoFall.hasExitTime = false;
            intoFall.duration = 0.08f;
            intoFall.canTransitionToSelf = false;
            intoFall.AddCondition(AnimatorConditionMode.If, 0, "Flung");
            AnimatorStateTransition fallToRise = fall.AddTransition(rise);
            fallToRise.hasExitTime = false;
            fallToRise.duration = 0.2f;
            fallToRise.AddCondition(AnimatorConditionMode.If, 0, "Rising");
            AnimatorStateTransition riseToUnsteady = rise.AddTransition(unsteady);
            riseToUnsteady.hasExitTime = true;
            riseToUnsteady.exitTime = riseClip != null ? HideNSeek.Core.FlingRules.RiseStandSeconds / riseClip.length : 0.66f;
            riseToUnsteady.duration = 0.3f;
            AnimatorStateTransition unsteadyToLocomotion = unsteady.AddTransition(locomotion);
            unsteadyToLocomotion.hasExitTime = false;
            unsteadyToLocomotion.duration = 0.4f;
            unsteadyToLocomotion.AddCondition(AnimatorConditionMode.IfNot, 0, "Unsteady");

            // Dragging a prop (the user's reference clip "Pull Heavy Object", 2026-11-03): bent over, walking back; its rate follows
            // how fast the body really goes back (PlayerBodyView, DragRate = speed / the clip's own speed).
            AnimatorState drag = machine.AddState("Drag");
            AnimationClip pullClip = LoadClip("PullHeavy");
            drag.motion = pullClip;
            drag.speedParameterActive = true;
            drag.speedParameter = "DragRate";
            if (pullClip != null)
            {
                Debug.Log($"[SurvivorImport] PullHeavy: {pullClip.length:F3} s, average speed {pullClip.averageSpeed} (m/s, root)");
            }

            AnimatorStateTransition toDrag = locomotion.AddTransition(drag);
            toDrag.hasExitTime = false;
            toDrag.duration = 0.25f;
            toDrag.AddCondition(AnimatorConditionMode.If, 0, "Dragging");
            AnimatorStateTransition fromDrag = drag.AddTransition(locomotion);
            fromDrag.hasExitTime = false;
            fromDrag.duration = 0.25f;
            fromDrag.AddCondition(AnimatorConditionMode.IfNot, 0, "Dragging");

            // Pushing a prop with the hands (Mixamo "Push", the user's download of 2026-11-02): leaning in, short steps, in place; its
            // rate follows how fast the body really goes forward (PlayerBodyView, PushRate = speed / the clip's own speed).
            AnimatorState push = machine.AddState("Push");
            AnimationClip pushClip = LoadClip("PushHeavy");
            push.motion = pushClip;
            push.speedParameterActive = true;
            push.speedParameter = "PushRate";
            AnimatorStateTransition toPush = locomotion.AddTransition(push);
            toPush.hasExitTime = false;
            toPush.duration = 0.25f;
            toPush.AddCondition(AnimatorConditionMode.If, 0, "Pushing");
            // Into the push with both feet down (PlayerBodyView.PushBothFeetDown): its first frame has a foot high in the swing.
            toPush.offset = HideNSeek.PlayerBodyView.PushBothFeetDown[0];
            AnimatorStateTransition fromPush = push.AddTransition(locomotion);
            fromPush.hasExitTime = false;
            fromPush.duration = 0.25f;
            fromPush.AddCondition(AnimatorConditionMode.IfNot, 0, "Pushing");

            // Back to the wall (the user's pick, 2026-12-05; WallShimmy is authored going right, the left-going shuffle is its mirror): standing
            // still against the wall holds the clip's planted first frame, shuffling plays it at a rate that follows the body's real speed
            // (PlayerBodyView, HugRate = speed / the clip's own speed). Both start at the clip's first frame, so the two states cross-fade in place.
            AnimationClip hugClip = LoadClip("WallShimmy");
            AnimatorState hugIdle = machine.AddState("WallHugIdle");
            hugIdle.motion = hugClip;
            hugIdle.speed = 0f;
            hugIdle.mirrorParameterActive = true;
            hugIdle.mirrorParameter = "HugMirror";
            AnimatorState hugMove = machine.AddState("WallHug");
            hugMove.motion = hugClip;
            hugMove.speedParameterActive = true;
            hugMove.speedParameter = "HugRate";
            hugMove.mirrorParameterActive = true;
            hugMove.mirrorParameter = "HugMirror";
            AnimatorStateTransition toHug = locomotion.AddTransition(hugIdle);
            toHug.hasExitTime = false;
            toHug.duration = 0.25f;
            toHug.AddCondition(AnimatorConditionMode.If, 0, "WallHug");
            AnimatorStateTransition hugGo = hugIdle.AddTransition(hugMove);
            hugGo.hasExitTime = false;
            hugGo.duration = 0.15f;
            hugGo.AddCondition(AnimatorConditionMode.If, 0, "HugMoving");
            AnimatorStateTransition hugStop = hugMove.AddTransition(hugIdle);
            hugStop.hasExitTime = false;
            hugStop.duration = 0.15f;
            hugStop.AddCondition(AnimatorConditionMode.IfNot, 0, "HugMoving");
            AnimatorStateTransition idleOut = hugIdle.AddTransition(locomotion);
            idleOut.hasExitTime = false;
            idleOut.duration = 0.25f;
            idleOut.AddCondition(AnimatorConditionMode.IfNot, 0, "WallHug");
            AnimatorStateTransition moveOut = hugMove.AddTransition(locomotion);
            moveOut.hasExitTime = false;
            moveOut.duration = 0.25f;
            moveOut.AddCondition(AnimatorConditionMode.IfNot, 0, "WallHug");

            // Picking a prop up off the floor (LiftRules): the squat and the rise, then back to walking once the body stands.
            AnimatorState pick = machine.AddState("PickUp");
            AnimationClip pickClip = LoadClip(HideNSeek.Core.LiftRules.Clip);
            pick.motion = pickClip;
            pick.speed = HideNSeek.Core.LiftRules.Playback;
            AnimatorStateTransition intoPick = machine.AddAnyStateTransition(pick);
            intoPick.hasExitTime = false;
            intoPick.duration = 0.1f;
            intoPick.canTransitionToSelf = false;
            intoPick.AddCondition(AnimatorConditionMode.If, 0, "PickUp");
            AnimatorStateTransition pickDone = pick.AddTransition(locomotion);
            pickDone.hasExitTime = true;
            pickDone.exitTime = pickClip != null ? HideNSeek.Core.LiftRules.StandSeconds * HideNSeek.Core.LiftRules.Playback / pickClip.length : 0.95f;
            pickDone.duration = 0.15f;

            // Pulling up onto a block (ClimbRules): PlayerBodyView cross-fades into it at the frame the jump reaches, then back to walking.
            AnimatorState climb = machine.AddState("Climb");
            climb.motion = LoadClip(HideNSeek.Core.ClimbRules.Clip);
            AnimatorStateTransition climbDone = climb.AddTransition(locomotion);
            climbDone.hasExitTime = true;
            climbDone.exitTime = 0.97f;
            climbDone.duration = 0.15f;

            // Kicking a cracked wall (WallKick; tools/blender/survivor_kick.py): PlayerBodyView cross-fades into it at the start of each
            // kick cycle (the clip is one cycle, KickSeconds long), and back to walking once the key is let go or the wall is down.
            AnimatorState kickWall = machine.AddState("KickWall");
            kickWall.motion = LoadClip(HideNSeek.Core.CrackRules.KickClip);
            AnimatorStateTransition kickDone = kickWall.AddTransition(locomotion);
            kickDone.hasExitTime = false;
            kickDone.duration = 0.2f;
            kickDone.AddCondition(AnimatorConditionMode.IfNot, 0, "Kicking");

            // Squatting to stick a breach gel on a cracked wall (GelPlacer; tools/blender/gel_squat_clip.py): PlayerBodyView cross-fades into it at the start of the
            // squat (the clip is CrackRules.GelClipSeconds long: down, hold, the pick-up's rise) and it goes back to walking when the placing ends.
            AnimatorState gelSquat = machine.AddState(HideNSeek.Core.CrackRules.GelClip);
            gelSquat.motion = LoadClip(HideNSeek.Core.CrackRules.GelClip);
            AnimatorStateTransition gelDone = gelSquat.AddTransition(locomotion);
            gelDone.hasExitTime = false;
            gelDone.duration = 0.2f;
            gelDone.AddCondition(AnimatorConditionMode.IfNot, 0, "Gelling");

            AnimatorState jumpState = machine.AddState("Jump");
            jumpState.motion = LoadClip("Jump");
            AnimatorStateTransition intoJump = machine.AddAnyStateTransition(jumpState);
            intoJump.hasExitTime = false;
            intoJump.duration = 0.06f;
            intoJump.canTransitionToSelf = false;
            intoJump.AddCondition(AnimatorConditionMode.If, 0, "Jump");
            AnimatorStateTransition jumpLanded = jumpState.AddTransition(locomotion);
            jumpLanded.hasExitTime = false;
            jumpLanded.duration = 0.14f;
            jumpLanded.AddCondition(AnimatorConditionMode.IfNot, 0, "Airborne");
            AnimatorStateTransition jumpDone = jumpState.AddTransition(locomotion);
            jumpDone.hasExitTime = true;
            jumpDone.exitTime = 0.92f;
            jumpDone.duration = 0.15f;

            AnimatorState runningJumpState = machine.AddState("RunningJump");
            runningJumpState.motion = LoadClip("RunningJump");
            AnimatorStateTransition intoRunningJump = machine.AddAnyStateTransition(runningJumpState);
            intoRunningJump.hasExitTime = false;
            intoRunningJump.duration = 0.06f;
            intoRunningJump.canTransitionToSelf = false;
            intoRunningJump.AddCondition(AnimatorConditionMode.If, 0, "RunningJump");
            AnimatorStateTransition runningJumpLanded = runningJumpState.AddTransition(locomotion);
            runningJumpLanded.hasExitTime = false;
            runningJumpLanded.duration = 0.14f;
            runningJumpLanded.AddCondition(AnimatorConditionMode.IfNot, 0, "Airborne");
            AnimatorStateTransition runningJumpDone = runningJumpState.AddTransition(locomotion);
            runningJumpDone.hasExitTime = true;
            runningJumpDone.exitTime = 0.92f;
            runningJumpDone.duration = 0.15f;

            AnimatorState jamState = machine.AddState("JamDoor");
            jamState.motion = LoadClip("JamDoor");
            AnimatorStateTransition intoJam = machine.AddAnyStateTransition(jamState);
            intoJam.hasExitTime = false;
            intoJam.duration = 0.08f;
            intoJam.canTransitionToSelf = false;
            intoJam.AddCondition(AnimatorConditionMode.If, 0, "JamDoor");
            AnimatorStateTransition jamDone = jamState.AddTransition(locomotion);
            jamDone.hasExitTime = true;
            jamDone.exitTime = 0.94f;
            jamDone.duration = 0.15f;

            AnimatorState lockpickState = machine.AddState("Lockpick");
            lockpickState.motion = LoadClip("Lockpick");
            AnimatorStateTransition intoLockpick = machine.AddAnyStateTransition(lockpickState);
            intoLockpick.hasExitTime = false;
            intoLockpick.duration = 0.12f;
            intoLockpick.canTransitionToSelf = false;
            intoLockpick.AddCondition(AnimatorConditionMode.If, 0, "Lockpicking");
            AnimatorStateTransition lockpickDone = lockpickState.AddTransition(locomotion);
            lockpickDone.hasExitTime = false;
            lockpickDone.duration = 0.15f;
            lockpickDone.AddCondition(AnimatorConditionMode.IfNot, 0, "Lockpicking");

            AnimatorState crawlState = machine.AddState("LowCrawl");
            crawlState.motion = LoadClip("LowCrawl");
            crawlState.speedParameterActive = true;
            crawlState.speedParameter = "CrawlRate";
            AnimatorStateTransition intoCrawl = machine.AddAnyStateTransition(crawlState);
            intoCrawl.hasExitTime = false;
            intoCrawl.duration = 0.15f;
            intoCrawl.canTransitionToSelf = false;
            intoCrawl.AddCondition(AnimatorConditionMode.If, 0, "Crawling");
            intoCrawl.AddCondition(AnimatorConditionMode.IfNot, 0, "CrawlFast");
            intoCrawl.AddCondition(AnimatorConditionMode.IfNot, 0, "CrawlBack");

            AnimatorState crawlFastState = machine.AddState("CrawlFast");
            crawlFastState.motion = LoadClip("CrawlFast");
            crawlFastState.speedParameterActive = true;
            crawlFastState.speedParameter = "CrawlRate";
            AnimatorStateTransition intoCrawlFast = machine.AddAnyStateTransition(crawlFastState);
            intoCrawlFast.hasExitTime = false;
            intoCrawlFast.duration = 0.14f;
            intoCrawlFast.canTransitionToSelf = false;
            intoCrawlFast.AddCondition(AnimatorConditionMode.If, 0, "Crawling");
            intoCrawlFast.AddCondition(AnimatorConditionMode.If, 0, "CrawlFast");
            intoCrawlFast.AddCondition(AnimatorConditionMode.IfNot, 0, "CrawlBack");

            // Prone forward crawl (LowCrawl / CrawlFast) stands up via single-knee CrouchToStand
            AnimatorState crawlStandUp = machine.AddState("CrawlStandUp");
            crawlStandUp.motion = LoadClip("CrouchToStand");
            crawlStandUp.speed = 1.5f;
            AnimatorStateTransition crawlDone = crawlState.AddTransition(crawlStandUp);
            crawlDone.hasExitTime = false;
            crawlDone.duration = 0.20f;
            crawlDone.AddCondition(AnimatorConditionMode.IfNot, 0, "Crawling");
            AnimatorStateTransition crawlFastDone = crawlFastState.AddTransition(crawlStandUp);
            crawlFastDone.hasExitTime = false;
            crawlFastDone.duration = 0.20f;
            crawlFastDone.AddCondition(AnimatorConditionMode.IfNot, 0, "Crawling");
            AnimatorStateTransition backToCrawl = crawlStandUp.AddTransition(crawlState);
            backToCrawl.hasExitTime = false;
            backToCrawl.duration = 0.15f;
            backToCrawl.AddCondition(AnimatorConditionMode.If, 0, "Crawling");
            AnimatorStateTransition standUpDone = crawlStandUp.AddTransition(locomotion);
            standUpDone.hasExitTime = true;
            standUpDone.exitTime = 0.90f;
            standUpDone.duration = 0.18f;

            // Supine backward crawl (CrawlBack) stands up via supine GettingUp
            AnimatorState crawlBackState = machine.AddState("CrawlBack");
            crawlBackState.motion = LoadClip("CrawlBack");
            crawlBackState.speedParameterActive = true;
            crawlBackState.speedParameter = "CrawlRate";
            AnimatorStateTransition intoCrawlBack = machine.AddAnyStateTransition(crawlBackState);
            intoCrawlBack.hasExitTime = false;
            intoCrawlBack.duration = 0.18f;
            intoCrawlBack.canTransitionToSelf = false;
            intoCrawlBack.AddCondition(AnimatorConditionMode.If, 0, "Crawling");
            intoCrawlBack.AddCondition(AnimatorConditionMode.If, 0, "CrawlBack");
            AnimatorState crawlBackStandUp = machine.AddState("CrawlBackStandUp");
            crawlBackStandUp.motion = LoadClip("GettingUp");
            crawlBackStandUp.speed = 1.2f;
            AnimatorStateTransition crawlBackDone = crawlBackState.AddTransition(crawlBackStandUp);
            crawlBackDone.hasExitTime = false;
            crawlBackDone.duration = 0.22f;
            crawlBackDone.AddCondition(AnimatorConditionMode.IfNot, 0, "Crawling");
            AnimatorStateTransition backStandUpDone = crawlBackStandUp.AddTransition(locomotion);
            backStandUpDone.hasExitTime = true;
            backStandUpDone.exitTime = 0.85f;
            backStandUpDone.duration = 0.20f;

            AnimatorState ladderState = machine.AddState("LadderClimb");
            ladderState.motion = LoadClip("LadderClimb");
            ladderState.speedParameterActive = true;
            ladderState.speedParameter = "LadderRate";
            AnimatorStateTransition intoLadder = machine.AddAnyStateTransition(ladderState);
            intoLadder.hasExitTime = false;
            intoLadder.duration = 0.12f;
            intoLadder.canTransitionToSelf = false;
            intoLadder.AddCondition(AnimatorConditionMode.If, 0, "LadderClimbing");
            AnimatorStateTransition ladderDone = ladderState.AddTransition(locomotion);
            ladderDone.hasExitTime = false;
            ladderDone.duration = 0.15f;
            ladderDone.AddCondition(AnimatorConditionMode.IfNot, 0, "LadderClimbing");

            AnimatorState ladderTopState = machine.AddState("LadderClimbTop");
            ladderTopState.motion = LoadClip("LadderClimbTop");
            AnimatorStateTransition intoLadderTop = machine.AddAnyStateTransition(ladderTopState);
            intoLadderTop.hasExitTime = false;
            intoLadderTop.duration = 0.10f;
            intoLadderTop.canTransitionToSelf = false;
            intoLadderTop.AddCondition(AnimatorConditionMode.If, 0, "LadderTopOut");
            AnimatorStateTransition ladderTopDone = ladderTopState.AddTransition(locomotion);
            ladderTopDone.hasExitTime = true;
            ladderTopDone.exitTime = 0.94f;
            ladderTopDone.duration = 0.15f;

            BuildHeldStates(machine, locomotion);

            while (controller.layers.Length > 1)
            {
                controller.RemoveLayer(controller.layers.Length - 1);
            }

            AvatarMask upperMask = AssetDatabase.LoadAssetAtPath<AvatarMask>(UpperBodyMaskPath);
            if (upperMask == null)
            {
                upperMask = new AvatarMask();
                AssetDatabase.CreateAsset(upperMask, UpperBodyMaskPath);
            }
            for (int part = 0; part < (int)AvatarMaskBodyPart.LastBodyPart; part++)
            {
                AvatarMaskBodyPart bodyPart = (AvatarMaskBodyPart)part;
                bool active = bodyPart == AvatarMaskBodyPart.Body
                    || bodyPart == AvatarMaskBodyPart.Head
                    || bodyPart == AvatarMaskBodyPart.LeftArm
                    || bodyPart == AvatarMaskBodyPart.RightArm
                    || bodyPart == AvatarMaskBodyPart.LeftFingers
                    || bodyPart == AvatarMaskBodyPart.RightFingers;
                upperMask.SetHumanoidBodyPartActive(bodyPart, active);
            }
            EditorUtility.SetDirty(upperMask);

            AnimatorControllerLayer[] baseLayers = controller.layers;
            baseLayers[0].iKPass = true;
            controller.layers = baseLayers;

            AnimatorStateMachine upperMachine = new AnimatorStateMachine { name = "UpperBody" };
            AssetDatabase.AddObjectToAsset(upperMachine, controller);
            AnimatorState upperEmpty = upperMachine.AddState("Empty");
            upperEmpty.motion = null;
            upperMachine.defaultState = upperEmpty;

            AnimatorState upperThrow = upperMachine.AddState("Throw");
            upperThrow.motion = LoadClip("Throw");
            upperThrow.speed = 1.45f;
            AnimatorStateTransition intoUpperThrow = upperMachine.AddAnyStateTransition(upperThrow);
            intoUpperThrow.hasExitTime = false;
            intoUpperThrow.duration = 0.02f;
            intoUpperThrow.canTransitionToSelf = false;
            intoUpperThrow.AddCondition(AnimatorConditionMode.If, 0, "Throw");
            AnimatorStateTransition upperThrowDone = upperThrow.AddTransition(upperEmpty);
            upperThrowDone.hasExitTime = true;
            upperThrowDone.exitTime = 0.92f;
            upperThrowDone.duration = 0.14f;

            controller.AddLayer(new AnimatorControllerLayer
            {
                name = "UpperBody",
                stateMachine = upperMachine,
                avatarMask = upperMask,
                blendingMode = AnimatorLayerBlendingMode.Override,
                defaultWeight = 1f,
                iKPass = false
            });
            EditorUtility.SetDirty(controller);
        }

        /// <summary>
        /// Taken by an oni (tools/blender/survivor_held_clips.py): the yank, the struggle while held, and while a drag moves the pair the
        /// first stumble and then the dragged loop, toward or away from where the body faces. A throw or knockdown leaves through their
        /// own any-state transitions; a failed grab cross-fades to the collapse from PlayerBodyView.
        /// </summary>
        private static void BuildHeldStates(AnimatorStateMachine machine, AnimatorState locomotion)
        {
            AnimatorState yank = machine.AddState("HeldYank");
            yank.motion = LoadClip("HeldYank");
            AnimatorState struggle = machine.AddState("HeldStruggle");
            struggle.motion = LoadClip("HeldStruggle");
            AnimatorState collapse = machine.AddState("HeldCollapse");
            collapse.motion = LoadClip("HeldCollapse");
            collapse.speed = 1.5f;
            // Dead with a teammate watching (PlayerBodyView.DieOnFloor): down at the clip's own pace, then its last frame; no way out but the round's reset.
            machine.AddState("DieOnFloor").motion = LoadClip("Dying");

            AnimatorStateTransition intoYank = machine.AddAnyStateTransition(yank);
            intoYank.hasExitTime = false;
            intoYank.duration = 0.06f;
            intoYank.canTransitionToSelf = false;
            intoYank.AddCondition(AnimatorConditionMode.If, 0, "Grabbed");
            AnimatorStateTransition yankDone = yank.AddTransition(struggle);
            yankDone.hasExitTime = true;
            yankDone.exitTime = 0.9f;
            yankDone.duration = 0.2f;

            var held = new[] { yank, struggle };
            foreach (AnimatorState from in held)
            {
                Leave(from, locomotion, "Held", 0.25f);
            }

            AddDrag(machine, held, struggle, locomotion, "DragStumbleForward", "DraggedForward");
            AddDrag(machine, held, struggle, locomotion, "DragStumbleBack", "DraggedBack");
            // Pulled the other way in mid drag: straight into the other loop.
            AnimatorState forward = FindState(machine, "DraggedForward");
            AnimatorState back = FindState(machine, "DraggedBack");
            Switch(forward, back, "DraggedBack");
            Switch(back, forward, "DraggedForward");
        }

        private static void AddDrag(AnimatorStateMachine machine, AnimatorState[] held, AnimatorState struggle, AnimatorState locomotion, string stumbleClip, string loopClip)
        {
            AnimatorState stumble = machine.AddState(stumbleClip);
            stumble.motion = LoadClip(stumbleClip);
            AnimatorState loop = machine.AddState(loopClip);
            loop.motion = LoadClip(loopClip);
            loop.speedParameterActive = true;
            loop.speedParameter = "DraggedRate";
            foreach (AnimatorState from in held)
            {
                Switch(from, stumble, loopClip);
            }

            AnimatorStateTransition stumbleDone = stumble.AddTransition(loop);
            stumbleDone.hasExitTime = true;
            stumbleDone.exitTime = 0.9f;
            stumbleDone.duration = 0.2f;
            foreach (AnimatorState from in new[] { stumble, loop })
            {
                Leave(from, locomotion, "Held", 0.25f);
                Leave(from, struggle, loopClip, 0.25f);
            }
        }

        private static void Switch(AnimatorState from, AnimatorState to, string parameter)
        {
            AnimatorStateTransition transition = from.AddTransition(to);
            transition.hasExitTime = false;
            transition.duration = 0.15f;
            transition.AddCondition(AnimatorConditionMode.If, 0, parameter);
        }

        private static void Leave(AnimatorState from, AnimatorState to, string parameter, float seconds)
        {
            AnimatorStateTransition transition = from.AddTransition(to);
            transition.hasExitTime = false;
            transition.duration = seconds;
            transition.AddCondition(AnimatorConditionMode.IfNot, 0, parameter);
        }

        private static AnimatorState FindState(AnimatorStateMachine machine, string name)
        {
            foreach (ChildAnimatorState child in machine.states)
            {
                if (child.state.name == name)
                {
                    return child.state;
                }
            }

            return null;
        }
    }
}
