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
        public const string TextureFolder = Folder + "/Textures";
        public const string MaterialFolder = "Assets/Materials/Characters";
        public const string MaterialP1Path = MaterialFolder + "/Mat_Survivor_P1.mat";
        public const string MaterialP2Path = MaterialFolder + "/Mat_Survivor_P2.mat";

        public static readonly string[] LoopClips = { "Idle", "Walking", "Running", "FastRun", "CrouchedWalking", "CrouchIdle" };
        public static readonly string[] OneShotClips = { "RunningSlide", "StumbleBackwards" };

        /// <summary>Walking speeds (m/s) the locomotion blend tree puts each clip at; the crouch tree uses 0 and the first.</summary>
        public static readonly float[] LocomotionSpeeds = { 0f, 1.4f, 3.5f, 6f };

        public static string ClipPath(string name) => Folder + "/Animations/" + name + ".fbx";

        /// <summary>The authored arm poses: one static take each in <c>ArmPoses.fbx</c> (named ArmPose_&lt;pose&gt;), baked into the ArmPoseSet asset.</summary>
        public const string ArmPosesPath = Folder + "/Animations/ArmPoses.fbx";
        public static readonly string[] PoseNames = { "flashlight", "push", "syringe", "canister", "bar", "penknife", "card", "aim", "push_far", "push_pulled", "aim_start", "aim_release",
        "sprint_0", "sprint_1", "sprint_2", "sprint_3", "sprint_4", "sprint_5", "sprint_6", "sprint_7" };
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

            ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
            if (clips == null || clips.Length == 0)
            {
                Debug.LogError("[SurvivorImport] " + path + " has no animation take.");
                return;
            }

            // One take per file; it is the only clip, named after the file.
            ModelImporterClipAnimation clip = clips[0];
            clip.name = name;
            clip.loopTime = loop;
            clip.loopPose = loop;
            // Bake the travel into the pose: the clip plays in place and the physics decides where the body really goes.
            clip.lockRootRotation = true;
            clip.lockRootHeightY = true;
            clip.lockRootPositionXZ = true;
            clip.keepOriginalOrientation = true;
            clip.keepOriginalPositionY = true;
            clip.keepOriginalPositionXZ = false;
            importer.clipAnimations = new[] { clip };
            importer.SaveAndReimport();
        }

        /// <summary>
        /// ArmPoses.fbx is read as plain Generic clips (the model is the same rig, so bone rotations apply as they are) and
        /// baked into one <see cref="ArmPoseSet"/> asset the body view loads. Humanoid retargeting is not used: it moved the shoulders.
        /// </summary>
        private static void ConfigureArmPoses()
        {
            ModelImporter importer = AssetImporter.GetAtPath(ArmPosesPath) as ModelImporter;
            if (importer == null)
            {
                Debug.LogError("[SurvivorImport] No arm poses at " + ArmPosesPath);
                return;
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
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(ArmPosesPath))
            {
                AnimationClip clip = asset as AnimationClip;
                if (clip != null && clip.name == "ArmPose_" + pose)
                {
                    return clip;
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
            controller.AddParameter("Crouched", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Sliding", AnimatorControllerParameterType.Bool);
            controller.AddParameter("KnockedDown", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Held", AnimatorControllerParameterType.Bool);

            AnimatorStateMachine machine = controller.layers[0].stateMachine;

            BlendTree locomotionTree;
            AnimatorState locomotion = controller.CreateBlendTreeInController("Locomotion", out locomotionTree);
            locomotionTree.blendType = BlendTreeType.Simple1D;
            locomotionTree.blendParameter = "Speed";
            locomotionTree.useAutomaticThresholds = false;
            string[] moveClips = { "Idle", "Walking", "Running", "FastRun" };
            for (int i = 0; i < moveClips.Length; i++)
            {
                locomotionTree.AddChild(LoadClip(moveClips[i]), LocomotionSpeeds[i]);
            }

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
            // Without foot IK the retargeted left leg of the sprint clip lands its foot far off (ankle bent past 140 degrees);
            // foot IK keeps each foot where the clip put it. The fixed pitch left over is undone in PlayerBodyView.
            foreach (AnimatorState state in new[] { locomotion, crouch, slide, stumble })
            {
                state.iKOnFeet = true;
            }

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

            while (controller.layers.Length > 1)
            {
                controller.RemoveLayer(controller.layers.Length - 1);
            }

            AnimatorControllerLayer[] layers = controller.layers;
            layers[0].iKPass = true;
            controller.layers = layers;
            EditorUtility.SetDirty(controller);
        }
    }
}
