using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace CharacterFactory.Unity.Editor
{
    /// <summary>
    /// Imports a Character Factory delivery (<c>Model.fbx</c> + <c>manifest_v2.json</c> + packed textures) into Unity:
    /// <list type="bullet">
    /// <item>ModelImporter: Humanoid with a programmatic <see cref="HumanDescription"/> mapping Canonical Humanoid v1 bones
    /// (<c>Spine_01 -> Spine</c>, <c>Spine_02 -> Chest</c>, <c>Spine_03 -> UpperChest</c>, <c>Clavicle_X -> Shoulder</c>,
    /// <c>Toe_X -> Toes</c>, fingers when present), helper/twist/socket transforms kept (no Optimize Game Objects), 4 skin weights.</item>
    /// <item>A-Pose to T-Pose calibration: the skeleton handed to the avatar has the arms rotated level, so the -42 degree
    /// authoring pose never leaks into retargeting and clips from other avatars map without per-clip rest hacks.</item>
    /// <item>Textures and one material for the active render pipeline (Built-in / URP <c>MetallicGlossMap</c>, HDRP <c>MaskMap</c>).</item>
    /// </list>
    /// Engine-only code: no project-specific dependencies, so the folder can be dropped into any Unity 6 project.
    /// </summary>
    public static class CharacterFactoryImporter
    {
        public const string ManifestFileName = "manifest_v2.json";
        public const string UserDataMarker = "CharacterFactory.manifest_v2";

        /// <summary>Canonical Humanoid v1 bone -> Unity human bone name (HumanTrait.BoneName spelling).</summary>
        public static readonly Dictionary<string, string> CanonicalToHuman = BuildDefaultMap();

        public sealed class Result
        {
            public bool ok;
            public bool avatarValid;
            public bool avatarHuman;
            public int mappedBones;
            public string pipeline;
            public Material material;
            public readonly List<string> messages = new List<string>();

            public override string ToString()
            {
                return $"ok={ok} avatarValid={avatarValid} avatarHuman={avatarHuman} mapped={mappedBones} pipeline={pipeline}\n" +
                       string.Join("\n", messages);
            }
        }

        static Dictionary<string, string> BuildDefaultMap()
        {
            var map = new Dictionary<string, string>
            {
                { "Pelvis", "Hips" }, { "Spine_01", "Spine" }, { "Spine_02", "Chest" }, { "Spine_03", "UpperChest" },
                { "Neck_01", "Neck" }, { "Head", "Head" },
            };
            foreach (string side in new[] { "L", "R" })
            {
                string s = side == "L" ? "Left" : "Right";
                map["Clavicle_" + side] = s + "Shoulder";
                map["UpperArm_" + side] = s + "UpperArm";
                map["LowerArm_" + side] = s + "LowerArm";
                map["Hand_" + side] = s + "Hand";
                map["Thigh_" + side] = s + "UpperLeg";
                map["Calf_" + side] = s + "LowerLeg";
                map["Foot_" + side] = s + "Foot";
                map["Toe_" + side] = s + "Toes";
                string[] fingers = { "Thumb", "Index", "Middle", "Ring", "Pinky" };
                string[] unityFingers = { "Thumb", "Index", "Middle", "Ring", "Little" };
                string[] joints = { "Proximal", "Intermediate", "Distal" };
                for (int f = 0; f < fingers.Length; f++)
                    for (int j = 0; j < 3; j++)
                        map[$"{fingers[f]}_{j + 1:00}_{side}"] = $"{s} {unityFingers[f]} {joints[j]}";
                // mitten_2bone: thumb proximal + one bone for the four fingers (mapped as the middle finger).
                map["Fingers_01_" + side] = $"{s} Middle Proximal";
            }
            return map;
        }

        // -----------------------------------------------------------------------------------------------------------------
        // Menu
        // -----------------------------------------------------------------------------------------------------------------

        [MenuItem("Assets/Character Factory/Configure From Manifest", true)]
        static bool ConfigureSelectedValidate()
        {
            string path = AssetDatabase.GetAssetPath(Selection.activeObject);
            return !string.IsNullOrEmpty(path) && AssetImporter.GetAtPath(path) is ModelImporter && FindManifest(path) != null;
        }

        [MenuItem("Assets/Character Factory/Configure From Manifest")]
        static void ConfigureSelected()
        {
            string path = AssetDatabase.GetAssetPath(Selection.activeObject);
            Result r = Configure(path);
            if (r.ok) Debug.Log("[CharacterFactory] " + r);
            else Debug.LogError("[CharacterFactory] " + r);
        }

        /// <summary>The <c>manifest_v2.json</c> next to a model asset, or null.</summary>
        public static string FindManifest(string modelAssetPath)
        {
            string dir = Path.GetDirectoryName(modelAssetPath);
            if (string.IsNullOrEmpty(dir)) return null;
            string candidate = Path.Combine(dir, ManifestFileName).Replace('\\', '/');
            return File.Exists(candidate) ? candidate : null;
        }

        // -----------------------------------------------------------------------------------------------------------------
        // Main entry
        // -----------------------------------------------------------------------------------------------------------------

        /// <summary>Configures every model asset in the project that sits next to a <c>manifest_v2.json</c> (batchmode entrypoint).</summary>
        public static void ConfigureAllPending()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Model"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase)) continue;
                if (FindManifest(path) == null) continue;
                Result r = Configure(path);
                Debug.Log($"[CharacterFactory] Configure {path}: {r}");
                if (!r.ok)
                {
                    throw new System.Exception($"CharacterFactoryImporter failed for {path}: {r}");
                }
            }
        }

        /// <summary>Configures the model at <paramref name="modelAssetPath"/> from its manifest (found next to it unless given).</summary>
        public static Result Configure(string modelAssetPath, string manifestPath = null)
        {
            var result = new Result();
            var importer = AssetImporter.GetAtPath(modelAssetPath) as ModelImporter;
            if (importer == null)
            {
                result.messages.Add($"Not a model asset: {modelAssetPath}");
                return result;
            }
            manifestPath = manifestPath ?? FindManifest(modelAssetPath);
            if (manifestPath == null || !File.Exists(manifestPath))
            {
                result.messages.Add($"No {ManifestFileName} next to {modelAssetPath}");
                return result;
            }
            Dictionary<string, object> manifest;
            try
            {
                manifest = MiniJson.Parse(File.ReadAllText(manifestPath)) as Dictionary<string, object>;
            }
            catch (System.Exception e)
            {
                result.messages.Add($"Manifest parse error: {e.Message}");
                return result;
            }
            if (manifest == null)
            {
                result.messages.Add("Manifest root is not an object");
                return result;
            }
            string characterId = GetString(manifest, "character_id", Path.GetFileNameWithoutExtension(modelAssetPath));
            string manifestDir = Path.GetDirectoryName(manifestPath).Replace('\\', '/');

            // Transforms must stay exposed: the runtime driver needs the helper and twist bones.
            bool reimport = false;
            if (importer.optimizeGameObjects) { importer.optimizeGameObjects = false; reimport = true; }
            if (importer.animationType == ModelImporterAnimationType.None) { importer.animationType = ModelImporterAnimationType.Generic; reimport = true; }
            if (reimport) importer.SaveAndReimport();

            var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelAssetPath);
            if (model == null)
            {
                result.messages.Add("Model could not be loaded");
                return result;
            }

            Dictionary<string, string> boneMap = ResolveBoneMap(manifest, result);
            SkeletonBone[] skeleton = BuildSkeleton(model.transform);
            float armBefore, armAfter;
            CalibrateTPose(skeleton, model.transform, out armBefore, out armAfter);
            result.messages.Add($"A-Pose -> T-Pose calibration: arm elevation {armBefore:F1} -> {armAfter:F1} deg " +
                                $"(manifest canonical_pose.arm_angle_deg {GetCanonicalArmAngle(manifest)})");

            var present = new HashSet<string>();
            foreach (SkeletonBone b in skeleton) present.Add(b.name);
            var validHuman = new HashSet<string>(HumanTrait.BoneName);
            var human = new List<HumanBone>();
            foreach (KeyValuePair<string, string> kv in boneMap)
            {
                string boneName = FindTransformName(model.transform, kv.Key);
                if (boneName == null || !present.Contains(boneName)) continue;
                if (!validHuman.Contains(kv.Value))
                {
                    result.messages.Add($"Unknown Unity human bone '{kv.Value}' for '{kv.Key}', skipped");
                    continue;
                }
                var hb = new HumanBone { boneName = boneName, humanName = kv.Value };
                hb.limit.useDefaultValues = true;
                human.Add(hb);
            }
            result.mappedBones = human.Count;

            // Switch to Humanoid first so Unity initializes humanDescription cleanly before we overwrite skeleton/human.
            if (importer.animationType != ModelImporterAnimationType.Human ||
                importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel)
            {
                importer.animationType = ModelImporterAnimationType.Human;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importer.SaveAndReimport();
                importer = AssetImporter.GetAtPath(modelAssetPath) as ModelImporter;
            }

            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.optimizeGameObjects = false;
            importer.skinWeights = ModelImporterSkinWeights.Standard;
            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.importAnimation = false;
            importer.importBlendShapes = true;
            HumanDescription desc = importer.humanDescription;
            desc.human = human.ToArray();
            desc.skeleton = skeleton;
            desc.upperArmTwist = 0.5f;
            desc.lowerArmTwist = 0.5f;
            desc.upperLegTwist = 0.5f;
            desc.lowerLegTwist = 0.5f;
            desc.armStretch = 0.05f;
            desc.legStretch = 0.05f;
            desc.feetSpacing = 0f;
            desc.hasTranslationDoF = false;
            importer.humanDescription = desc;

            result.pipeline = DetectPipeline();
            var slotMaterials = new Dictionary<string, Material>(System.StringComparer.OrdinalIgnoreCase);
            if (manifest.TryGetValue("material_slots", out object msObj) && msObj is List<object> msList && msList.Count > 0)
            {
                foreach (object item in msList)
                {
                    if (!(item is Dictionary<string, object> slotDict)) continue;
                    string slotName = GetString(slotDict, "slot_name", "");
                    string matName = GetString(slotDict, "material_name", $"{characterId}_{slotName}");
                    if (string.IsNullOrEmpty(slotName)) continue;
                    var slotFakeManifest = new Dictionary<string, object>();
                    if (slotDict.TryGetValue("textures", out object texObj)) slotFakeManifest["textures"] = texObj;
                    Dictionary<string, string> slotTex = ResolveTextures(slotFakeManifest, manifestDir, slotName, result);
                    ConfigureTextureImporters(slotTex);
                    Material slotMat = BuildMaterial(matName, manifestDir, slotTex, result.pipeline, result);
                    if (slotMat != null)
                    {
                        slotMaterials[slotName] = slotMat;
                        if (result.material == null) result.material = slotMat;
                    }
                }
                if (slotMaterials.Count > 0)
                    importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            }
            else
            {
                Dictionary<string, string> textures = ResolveTextures(manifest, manifestDir, characterId, result);
                ConfigureTextureImporters(textures);
                result.material = BuildMaterial(characterId, manifestDir, textures, result.pipeline, result);
                if (result.material != null)
                    importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            }

            importer.userData = UserDataMarker + ":" + characterId;
            importer.SaveAndReimport();

            // The embedded materials exist only once the model imports them; remap each to the factory material(s).
            if (slotMaterials.Count > 0)
            {
                int remapped = 0;
                foreach (Object sub in AssetDatabase.LoadAllAssetsAtPath(modelAssetPath))
                {
                    if (!(sub is Material embedded)) continue;
                    Material targetMat = null;
                    foreach (KeyValuePair<string, Material> kv in slotMaterials)
                    {
                        if (embedded.name.Equals(kv.Key, System.StringComparison.OrdinalIgnoreCase) ||
                            embedded.name.IndexOf(kv.Key, System.StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            targetMat = kv.Value;
                            break;
                        }
                    }
                    if (targetMat != null && embedded != targetMat)
                    {
                        importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), embedded.name), targetMat);
                        remapped++;
                    }
                }
                if (remapped > 0) importer.SaveAndReimport();
                result.messages.Add($"multi-material slots={slotMaterials.Count} ({remapped} slots remapped)");
            }
            else if (result.material != null)
            {
                int remapped = 0;
                foreach (Object sub in AssetDatabase.LoadAllAssetsAtPath(modelAssetPath))
                    if (sub is Material embedded && embedded != result.material)
                    {
                        importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), embedded.name), result.material);
                        remapped++;
                    }
                if (remapped > 0) importer.SaveAndReimport();
                result.messages.Add($"material: {result.material.name} ({remapped} slots remapped)");
            }

            Avatar avatar = null;
            foreach (Object sub in AssetDatabase.LoadAllAssetsAtPath(modelAssetPath))
                if (sub is Avatar a) avatar = a;
            result.avatarValid = avatar != null && avatar.isValid;
            result.avatarHuman = avatar != null && avatar.isHuman;
            result.ok = result.avatarValid && result.avatarHuman;
            if (!result.ok) result.messages.Add("Avatar is not a valid humanoid; see the import log");
            return result;
        }

        /// <summary>Batchmode entrypoint for importing RaincoatAlien_v1 model, Humanoid animations, controller, and prefab.</summary>
        public static void ConfigureRaincoatAlien()
        {
            ConfigureCharacterAnimations("Assets/Art/Characters/RaincoatAlien_v1");
        }

        /// <summary>Batchmode entrypoint for importing all 5 4K Hunyuan3D characters, animations, controllers, and prefabs.</summary>
        public static void ConfigureNew4KCharacters()
        {
            string[] ids =
            {
                "DarkPriest_v1",
                "HeavyFemalePatient_v1",
                "HeavyMalePatient_v1",
                "MaleSurvivorBase_v1",
                "TallNun_v1",
            };
            foreach (string id in ids)
            {
                string charDir = $"Assets/Art/Characters/{id}";
                ConfigureCharacterAnimations(charDir);
                string prefabPath = $"{charDir}/{id}.prefab";
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                var smr = prefab != null ? prefab.GetComponentInChildren<SkinnedMeshRenderer>() : null;
                int mats = smr != null ? smr.sharedMaterials.Length : 0;
                int shapes = smr != null && smr.sharedMesh != null ? smr.sharedMesh.blendShapeCount : 0;
                var eyeCtrl = prefab != null ? prefab.GetComponent<HideNSeek.Runtime.EyeLookAtController>() : null;
                int eyes = (eyeCtrl != null ? ((eyeCtrl.EyeLeft != null ? 1 : 0) + (eyeCtrl.EyeRight != null ? 1 : 0)) : 0);
                Debug.Log($"[CharacterFactory] Verify {id}: materials={mats} blendShapes={shapes} eyes={eyes}");
            }
        }

        /// <summary>
        /// Configures a Character Factory character directory: runs <see cref="Configure"/> on its model FBX,
        /// imports all <c>Animations/*.fbx</c> as looping Humanoid clips sharing the character's Avatar,
        /// builds a locomotion <see cref="AnimatorController"/>, and saves a ready-to-use Prefab.
        /// </summary>
        public static void ConfigureCharacterAnimations(string characterDir)
        {
            string dir = characterDir.TrimEnd('/').Replace('\\', '/');
            string characterId = Path.GetFileName(dir);
            string modelAssetPath = $"{dir}/{characterId}.fbx";
            if (!File.Exists(modelAssetPath))
                throw new System.Exception($"Model FBX not found: {modelAssetPath}");

            Result modelResult = Configure(modelAssetPath);
            Debug.Log($"[CharacterFactory] Model {modelAssetPath}: {modelResult}");
            if (!modelResult.ok)
                throw new System.Exception($"CharacterFactoryImporter failed for {modelAssetPath}: {modelResult}");

            Avatar avatar = null;
            foreach (Object sub in AssetDatabase.LoadAllAssetsAtPath(modelAssetPath))
                if (sub is Avatar a) avatar = a;
            if (avatar == null || !avatar.isValid || !avatar.isHuman)
                throw new System.Exception($"Invalid Humanoid Avatar on {modelAssetPath}");

            string animDir = $"{dir}/Animations";
            var clipsByName = new Dictionary<string, AnimationClip>(System.StringComparer.OrdinalIgnoreCase);
            if (Directory.Exists(animDir))
            {
                string[] animFiles = Directory.GetFiles(animDir, "*.fbx");
                System.Array.Sort(animFiles, System.StringComparer.OrdinalIgnoreCase);
                foreach (string animFile in animFiles)
                {
                    string animAssetPath = animFile.Replace('\\', '/');
                    var animImp = AssetImporter.GetAtPath(animAssetPath) as ModelImporter;
                    if (animImp == null) continue;

                    animImp.animationType = ModelImporterAnimationType.Human;
                    animImp.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                    animImp.sourceAvatar = avatar;
                    animImp.importAnimation = true;
                    animImp.optimizeGameObjects = false;
                    animImp.materialImportMode = ModelImporterMaterialImportMode.None;
                    animImp.SaveAndReimport();

                    animImp = AssetImporter.GetAtPath(animAssetPath) as ModelImporter;
                    ModelImporterClipAnimation[] clipAnims = animImp != null ? animImp.defaultClipAnimations : null;
                    if (clipAnims != null && clipAnims.Length > 0)
                    {
                        for (int i = 0; i < clipAnims.Length; i++)
                            clipAnims[i].loopTime = true;
                        animImp.clipAnimations = clipAnims;
                        animImp.SaveAndReimport();
                    }

                    foreach (Object sub in AssetDatabase.LoadAllAssetsAtPath(animAssetPath))
                    {
                        if (sub is AnimationClip c && !c.name.StartsWith("__preview__"))
                        {
                            string key = Path.GetFileNameWithoutExtension(animAssetPath);
                            clipsByName[key] = c;
                            Debug.Log($"[CharacterFactory] Imported Humanoid clip '{c.name}' (loop={c.isLooping}) from {animAssetPath}");
                            break;
                        }
                    }
                }
            }

            if (clipsByName.Count == 0)
                throw new System.Exception($"No AnimationClips imported from {animDir}");

            string controllerPath = $"{dir}/{characterId}.controller";
            if (File.Exists(controllerPath)) AssetDatabase.DeleteAsset(controllerPath);
            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("UseInjuredWalk", AnimatorControllerParameterType.Bool);
            AnimatorStateMachine sm = controller.layers[0].stateMachine;

            AnimationClip FindClip(string suffix)
            {
                foreach (var kv in clipsByName)
                    if (kv.Key.EndsWith(suffix, System.StringComparison.OrdinalIgnoreCase))
                        return kv.Value;
                return null;
            }

            AnimationClip idleClip = FindClip("breathing_idle") ?? FindClip("idle");
            AnimationClip sadWalkClip = FindClip("sad_walk") ?? FindClip("walk");
            AnimationClip injuredWalkClip = FindClip("injured_walk");
            AnimationClip runClip = FindClip("mutant_run") ?? FindClip("run");

            AnimatorState idleState = sm.AddState("BreathingIdle", new Vector3(260, 40, 0));
            idleState.motion = idleClip;
            sm.defaultState = idleState;

            AnimatorState sadState = sm.AddState("SadWalk", new Vector3(520, -40, 0));
            sadState.motion = sadWalkClip;

            AnimatorState injuredState = sm.AddState("InjuredWalk", new Vector3(520, 120, 0));
            injuredState.motion = injuredWalkClip ?? sadWalkClip;

            AnimatorState runState = sm.AddState("MutantRun", new Vector3(780, 40, 0));
            runState.motion = runClip;

            void Wire(AnimatorState src, AnimatorState dst, System.Action<AnimatorStateTransition> cfg)
            {
                AnimatorStateTransition tr = src.AddTransition(dst);
                tr.hasExitTime = false;
                tr.duration = 0.18f;
                cfg(tr);
            }

            Wire(idleState, sadState, tr => { tr.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed"); tr.AddCondition(AnimatorConditionMode.IfNot, 0f, "UseInjuredWalk"); });
            Wire(idleState, injuredState, tr => { tr.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed"); tr.AddCondition(AnimatorConditionMode.If, 0f, "UseInjuredWalk"); });
            Wire(sadState, idleState, tr => tr.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed"));
            Wire(injuredState, idleState, tr => tr.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed"));
            Wire(sadState, runState, tr => tr.AddCondition(AnimatorConditionMode.Greater, 2.5f, "Speed"));
            Wire(injuredState, runState, tr => tr.AddCondition(AnimatorConditionMode.Greater, 2.5f, "Speed"));
            Wire(runState, sadState, tr => { tr.AddCondition(AnimatorConditionMode.Less, 2.5f, "Speed"); tr.AddCondition(AnimatorConditionMode.IfNot, 0f, "UseInjuredWalk"); });
            Wire(runState, injuredState, tr => { tr.AddCondition(AnimatorConditionMode.Less, 2.5f, "Speed"); tr.AddCondition(AnimatorConditionMode.If, 0f, "UseInjuredWalk"); });

            string prefabPath = $"{dir}/{characterId}.prefab";
            var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(modelAssetPath);
            var instance = PrefabUtility.InstantiatePrefab(modelAsset) as GameObject;
            try
            {
                var anim = instance.GetComponent<Animator>() ?? instance.AddComponent<Animator>();
                anim.avatar = avatar;
                anim.runtimeAnimatorController = controller;
                anim.applyRootMotion = false;
                if (FindTransformName(instance.transform, "Eye_L") != null || FindTransformName(instance.transform, "Eye_R") != null)
                {
                    var eyeCtrl = instance.GetComponent<HideNSeek.Runtime.EyeLookAtController>()
                                  ?? instance.AddComponent<HideNSeek.Runtime.EyeLookAtController>();
                    eyeCtrl.AutoBindReferences();
                }
                PrefabUtility.SaveAsPrefabAsset(instance, prefabPath);
            }
            finally
            {
                if (instance != null) Object.DestroyImmediate(instance);
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[CharacterFactory] SetupAnimationsAndPrefab OK: avatarValid={modelResult.avatarValid} avatarHuman={modelResult.avatarHuman} clips={clipsByName.Count} controller={controllerPath} prefab={prefabPath}");
        }

        // -----------------------------------------------------------------------------------------------------------------
        // Skeleton and T-Pose calibration
        // -----------------------------------------------------------------------------------------------------------------

        static SkeletonBone[] BuildSkeleton(Transform root)
        {
            var list = new List<SkeletonBone>();
            var stack = new Stack<Transform>();
            stack.Push(root);
            while (stack.Count > 0)
            {
                Transform t = stack.Pop();
                list.Add(new SkeletonBone { name = t.name, position = t.localPosition, rotation = t.localRotation, scale = t.localScale });
                for (int i = t.childCount - 1; i >= 0; i--) stack.Push(t.GetChild(i));
            }
            return list.ToArray();
        }

        /// <summary>
        /// Rotates <c>UpperArm_X</c> and <c>LowerArm_X</c> in the skeleton so both segments point straight out sideways (T-Pose).
        /// Works in model space with the hierarchy of <paramref name="root"/>; only rotations in <paramref name="skeleton"/> change.
        /// </summary>
        public static void CalibrateTPose(SkeletonBone[] skeleton, Transform root, out float armBeforeDeg, out float armAfterDeg)
        {
            var index = new Dictionary<string, int>();
            for (int i = 0; i < skeleton.Length; i++) index[skeleton[i].name] = i;
            var parent = new Dictionary<string, string>();
            var stack = new Stack<Transform>();
            stack.Push(root);
            while (stack.Count > 0)
            {
                Transform t = stack.Pop();
                for (int i = 0; i < t.childCount; i++)
                {
                    parent[t.GetChild(i).name] = t.name;
                    stack.Push(t.GetChild(i));
                }
            }

            armBeforeDeg = 0f;
            armAfterDeg = 0f;
            string pelvis = FindTransformName(root, "Pelvis");
            if (pelvis == null) return;
            int sides = 0;
            foreach (string side in new[] { "L", "R" })
            {
                string upper = FindTransformName(root, "UpperArm_" + side);
                string lower = FindTransformName(root, "LowerArm_" + side);
                string hand = FindTransformName(root, "Hand_" + side);
                if (upper == null || lower == null || hand == null) continue;
                Vector3 hips = ModelPosition(skeleton, index, parent, pelvis);
                Vector3 shoulder = ModelPosition(skeleton, index, parent, upper);
                Vector3 outward = new Vector3(Mathf.Sign(shoulder.x - hips.x), 0f, 0f);
                armBeforeDeg += Elevation(ModelPosition(skeleton, index, parent, lower) - shoulder);
                LevelSegment(skeleton, index, parent, upper, lower, outward);
                LevelSegment(skeleton, index, parent, lower, hand, outward);
                armAfterDeg += Elevation(ModelPosition(skeleton, index, parent, lower) - ModelPosition(skeleton, index, parent, upper));
                sides++;
            }
            if (sides > 0)
            {
                armBeforeDeg /= sides;
                armAfterDeg /= sides;
            }
        }

        static float Elevation(Vector3 d)
        {
            return Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
        }

        static void LevelSegment(SkeletonBone[] skeleton, Dictionary<string, int> index, Dictionary<string, string> parent,
                                 string bone, string child, Vector3 target)
        {
            Vector3 from = ModelPosition(skeleton, index, parent, child) - ModelPosition(skeleton, index, parent, bone);
            if (from.sqrMagnitude < 1e-10f) return;
            Quaternion delta = Quaternion.FromToRotation(from.normalized, target.normalized);
            Quaternion world = ModelRotation(skeleton, index, parent, bone);
            Quaternion parentWorld = parent.TryGetValue(bone, out string p) ? ModelRotation(skeleton, index, parent, p) : Quaternion.identity;
            int i = index[bone];
            SkeletonBone sb = skeleton[i];
            sb.rotation = Quaternion.Inverse(parentWorld) * (delta * world);
            skeleton[i] = sb;
        }

        static Quaternion ModelRotation(SkeletonBone[] skeleton, Dictionary<string, int> index, Dictionary<string, string> parent, string name)
        {
            Quaternion r = Quaternion.identity;
            var chain = Chain(parent, name);
            // Same frame as ModelPosition: the model root's own transform is the avatar root and does not count.
            for (int c = chain.Count - 2; c >= 0; c--)
                if (index.TryGetValue(chain[c], out int i)) r = r * skeleton[i].rotation;
            return r;
        }

        static Vector3 ModelPosition(SkeletonBone[] skeleton, Dictionary<string, int> index, Dictionary<string, string> parent, string name)
        {
            Vector3 pos = Vector3.zero;
            Quaternion rot = Quaternion.identity;
            Vector3 scale = Vector3.one;
            var chain = Chain(parent, name);
            // chain[last] is the model root; its own transform is the avatar root and does not count.
            for (int c = chain.Count - 2; c >= 0; c--)
            {
                if (!index.TryGetValue(chain[c], out int i)) continue;
                SkeletonBone b = skeleton[i];
                pos += rot * Vector3.Scale(scale, b.position);
                rot = rot * b.rotation;
                scale = Vector3.Scale(scale, b.scale);
            }
            return pos;
        }

        static List<string> Chain(Dictionary<string, string> parent, string name)
        {
            var chain = new List<string> { name };
            while (parent.TryGetValue(chain[chain.Count - 1], out string p)) chain.Add(p);
            return chain;
        }

        /// <summary>Name of the transform under <paramref name="root"/> matching a canonical bone (exact, or namespaced "x:Name" / "x|Name").</summary>
        public static string FindTransformName(Transform root, string canonical)
        {
            if (root.name == canonical || root.name.EndsWith(":" + canonical) || root.name.EndsWith("|" + canonical)) return root.name;
            for (int i = 0; i < root.childCount; i++)
            {
                string hit = FindTransformName(root.GetChild(i), canonical);
                if (hit != null) return hit;
            }
            return null;
        }

        // -----------------------------------------------------------------------------------------------------------------
        // Manifest helpers
        // -----------------------------------------------------------------------------------------------------------------

        static Dictionary<string, string> ResolveBoneMap(Dictionary<string, object> manifest, Result result)
        {
            var map = new Dictionary<string, string>(CanonicalToHuman);
            if (manifest.TryGetValue("bone_map", out object bm) && bm is Dictionary<string, object> bmd)
            {
                object unity = null;
                foreach (string key in new[] { "unity", "unity_humanoid", "Unity" })
                    if (bmd.TryGetValue(key, out unity)) break;
                if (unity is Dictionary<string, object> ud)
                {
                    var humanNames = new HashSet<string>(HumanTrait.BoneName);
                    int overrides = 0;
                    foreach (KeyValuePair<string, object> kv in ud)
                    {
                        if (!(kv.Value is string v)) continue;
                        // Accept both directions: canonical -> human, or human -> canonical.
                        if (humanNames.Contains(v)) { map[kv.Key] = v; overrides++; }
                        else if (humanNames.Contains(kv.Key)) { map[v] = kv.Key; overrides++; }
                    }
                    result.messages.Add($"bone_map.unity: {overrides} entries from manifest");
                }
            }
            return map;
        }

        static string GetCanonicalArmAngle(Dictionary<string, object> manifest)
        {
            if (manifest.TryGetValue("canonical_pose", out object cp) && cp is Dictionary<string, object> cpd &&
                cpd.TryGetValue("arm_angle_deg", out object a) && a is double d)
                return d.ToString("F1", CultureInfo.InvariantCulture);
            return "n/a";
        }

        static string GetString(Dictionary<string, object> d, string key, string fallback)
        {
            return d.TryGetValue(key, out object v) && v is string s && s.Length > 0 ? s : fallback;
        }

        static readonly string[] TextureKeys = { "albedo", "normal", "metallic_gloss", "mask_map", "ao", "emission", "metallic", "roughness", "detail_normal", "detail_mask" };

        static readonly Dictionary<string, string[]> TextureFallbackNames = new Dictionary<string, string[]>
        {
            { "albedo", new[] { "Albedo" } }, { "normal", new[] { "Normal" } },
            { "metallic_gloss", new[] { "MetallicGlossMap" } }, { "mask_map", new[] { "MaskMap" } },
            { "ao", new[] { "Occlusion", "AO" } }, { "emission", new[] { "Emission" } },
            { "metallic", new[] { "Metallic" } }, { "roughness", new[] { "Roughness" } },
            { "detail_normal", new[] { "DetailNormal" } }, { "detail_mask", new[] { "DetailMask" } },
        };

        static Dictionary<string, string> ResolveTextures(Dictionary<string, object> manifest, string dir, string characterId, Result result)
        {
            var found = new Dictionary<string, string>();
            Dictionary<string, object> declared = null;
            if (manifest.TryGetValue("textures", out object t) && t is Dictionary<string, object> td)
            {
                declared = td;
                // Engine blocks (textures.unity / textures.unity_<pipeline>) override the neutral entries.
                foreach (string k in new[] { "unity", "unity_builtin", "unity_urp", "unity_hdrp" })
                    if (td.TryGetValue(k, out object sub) && sub is Dictionary<string, object> sd)
                        foreach (KeyValuePair<string, object> kv in sd) declared[kv.Key.ToLowerInvariant()] = kv.Value;
            }
            foreach (string key in TextureKeys)
            {
                string rel = null;
                if (declared != null)
                    foreach (KeyValuePair<string, object> kv in declared)
                        if (kv.Key.ToLowerInvariant() == key && kv.Value is string s) rel = s;
                string path = null;
                if (rel != null)
                {
                    string cleanRel = rel.Replace('\\', '/');
                    path = cleanRel.StartsWith("Assets/", System.StringComparison.OrdinalIgnoreCase)
                        ? cleanRel
                        : (dir + "/" + cleanRel).Replace('\\', '/');
                }
                if (path == null || !File.Exists(path))
                {
                    path = null;
                    foreach (string stem in TextureFallbackNames[key])
                        foreach (string candidate in new[] { $"{dir}/{characterId}_{stem}.png", $"{dir}/{stem}.png", $"{dir}/Textures/{stem}.png" })
                            if (path == null && File.Exists(candidate)) path = candidate;
                }
                if (path != null) found[key] = path;
            }
            result.messages.Add("textures: " + string.Join(", ", found.Keys));
            return found;
        }

        static void ConfigureTextureImporters(Dictionary<string, string> textures)
        {
            foreach (KeyValuePair<string, string> kv in textures)
            {
                var ti = AssetImporter.GetAtPath(kv.Value) as TextureImporter;
                if (ti == null) continue;
                bool dirty = false;
                if (kv.Key == "normal" || kv.Key == "detail_normal")
                {
                    if (ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; dirty = true; }
                    if (ti.convertToNormalmap) { ti.convertToNormalmap = false; dirty = true; }
                }
                else
                {
                    bool srgb = kv.Key == "albedo" || kv.Key == "emission";
                    if (ti.textureType != TextureImporterType.Default) { ti.textureType = TextureImporterType.Default; dirty = true; }
                    if (ti.sRGBTexture != srgb) { ti.sRGBTexture = srgb; dirty = true; }
                    bool alpha = kv.Key == "metallic_gloss" || kv.Key == "mask_map" || kv.Key == "detail_mask";
                    if (alpha && !ti.alphaIsTransparency && ti.alphaSource != TextureImporterAlphaSource.FromInput)
                    {
                        ti.alphaSource = TextureImporterAlphaSource.FromInput;
                        dirty = true;
                    }
                }
                if (ti.mipmapEnabled == false) { ti.mipmapEnabled = true; dirty = true; }
                if (dirty) ti.SaveAndReimport();
            }
        }

        // -----------------------------------------------------------------------------------------------------------------
        // Material
        // -----------------------------------------------------------------------------------------------------------------

        /// <summary>"builtin", "urp" or "hdrp" from the active render pipeline asset.</summary>
        public static string DetectPipeline()
        {
            var rp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
            if (rp == null) return "builtin";
            string type = rp.GetType().Name;
            if (type.Contains("HDRenderPipeline")) return "hdrp";
            if (type.Contains("Universal")) return "urp";
            return "builtin";
        }

        static Material BuildMaterial(string characterId, string dir, Dictionary<string, string> tex, string pipeline, Result result)
        {
            string shaderName = pipeline == "hdrp" ? "HDRP/Lit" : pipeline == "urp" ? "Universal Render Pipeline/Lit" : "Standard";
            Shader shader = Shader.Find(shaderName);
            if (shader == null)
            {
                result.messages.Add($"Shader '{shaderName}' not found; falling back to Standard");
                shader = Shader.Find("Standard");
                pipeline = "builtin";
            }
            if (shader == null) return null;
            string matPath = $"{dir}/{characterId}_Mat.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(shader) { name = characterId + "_Mat" };
                AssetDatabase.CreateAsset(mat, matPath);
            }
            mat.shader = shader;
            Texture2D Load(string key) => tex.TryGetValue(key, out string p) ? AssetDatabase.LoadAssetAtPath<Texture2D>(p) : null;
            Texture2D albedo = Load("albedo"), normal = Load("normal"), emission = Load("emission"), ao = Load("ao");

            if (pipeline == "hdrp")
            {
                Texture2D mask = Load("mask_map");
                SetTex(mat, "_BaseColorMap", albedo);
                if (SetTex(mat, "_NormalMap", normal)) { mat.EnableKeyword("_NORMALMAP"); mat.EnableKeyword("_NORMALMAP_TANGENT_SPACE"); }
                if (SetTex(mat, "_MaskMap", mask))
                {
                    mat.EnableKeyword("_MASKMAP");
                    SetFloat(mat, "_MetallicRemapMax", 1f);
                    SetFloat(mat, "_SmoothnessRemapMax", 1f);
                    SetFloat(mat, "_AORemapMax", 1f);
                }
                else result.messages.Add("HDRP: no MaskMap packed (run pack_textures.py --pipeline hdrp)");
                if (SetTex(mat, "_EmissiveColorMap", emission))
                {
                    mat.EnableKeyword("_EMISSIVE_COLOR_MAP");
                    if (mat.HasProperty("_EmissiveColor")) mat.SetColor("_EmissiveColor", Color.white);
                }
            }
            else
            {
                Texture2D mg = Load("metallic_gloss");
                bool urp = pipeline == "urp";
                SetTex(mat, urp ? "_BaseMap" : "_MainTex", albedo);
                if (SetTex(mat, "_BumpMap", normal)) mat.EnableKeyword("_NORMALMAP");
                if (SetTex(mat, "_MetallicGlossMap", mg))
                {
                    mat.EnableKeyword(urp ? "_METALLICSPECGLOSSMAP" : "_METALLICGLOSSMAP");
                    SetFloat(mat, "_SmoothnessTextureChannel", 0f);
                    SetFloat(mat, urp ? "_Smoothness" : "_GlossMapScale", 1f);
                }
                else result.messages.Add("No MetallicGlossMap packed (run pack_textures.py)");
                if (SetTex(mat, "_OcclusionMap", ao)) { if (urp) mat.EnableKeyword("_OCCLUSIONMAP"); }
                Texture2D detailNormal = Load("detail_normal"), detailMask = Load("detail_mask");
                if (!urp && SetTex(mat, "_DetailNormalMap", detailNormal))
                {
                    mat.EnableKeyword("_DETAIL_MULX2");
                    SetFloat(mat, "_DetailNormalMapScale", 0.45f);
                    SetFloat(mat, "_BumpScale", 1.15f);
                    if (mat.HasProperty("_DetailAlbedoMap")) mat.SetTextureScale("_DetailAlbedoMap", new Vector2(12f, 12f));
                    SetTex(mat, "_DetailMask", detailMask);
                }
                if (SetTex(mat, "_EmissionMap", emission))
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                    if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.white);
                }
            }
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();
            return mat;
        }

        static bool SetTex(Material m, string prop, Texture2D t)
        {
            if (t == null || !m.HasProperty(prop)) return false;
            m.SetTexture(prop, t);
            return true;
        }

        static void SetFloat(Material m, string prop, float v)
        {
            if (m.HasProperty(prop)) m.SetFloat(prop, v);
        }

        // -----------------------------------------------------------------------------------------------------------------
        // Minimal JSON reader (objects -> Dictionary<string, object>, arrays -> List<object>, numbers -> double).
        // -----------------------------------------------------------------------------------------------------------------

        public static class MiniJson
        {
            public static object Parse(string json)
            {
                int i = 0;
                object v = ReadValue(json, ref i);
                SkipWs(json, ref i);
                if (i != json.Length) throw new System.FormatException($"Trailing characters at {i}");
                return v;
            }

            static void SkipWs(string s, ref int i)
            {
                while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
            }

            static object ReadValue(string s, ref int i)
            {
                SkipWs(s, ref i);
                if (i >= s.Length) throw new System.FormatException("Unexpected end of JSON");
                char c = s[i];
                if (c == '{') return ReadObject(s, ref i);
                if (c == '[') return ReadArray(s, ref i);
                if (c == '"') return ReadString(s, ref i);
                if (Match(s, ref i, "true")) return true;
                if (Match(s, ref i, "false")) return false;
                if (Match(s, ref i, "null")) return null;
                return ReadNumber(s, ref i);
            }

            static bool Match(string s, ref int i, string word)
            {
                if (string.CompareOrdinal(s, i, word, 0, word.Length) != 0) return false;
                i += word.Length;
                return true;
            }

            static Dictionary<string, object> ReadObject(string s, ref int i)
            {
                var d = new Dictionary<string, object>();
                i++;
                SkipWs(s, ref i);
                if (i < s.Length && s[i] == '}') { i++; return d; }
                while (true)
                {
                    SkipWs(s, ref i);
                    string key = ReadString(s, ref i);
                    SkipWs(s, ref i);
                    if (i >= s.Length || s[i] != ':') throw new System.FormatException($"Expected ':' at {i}");
                    i++;
                    d[key] = ReadValue(s, ref i);
                    SkipWs(s, ref i);
                    if (i < s.Length && s[i] == ',') { i++; continue; }
                    if (i < s.Length && s[i] == '}') { i++; return d; }
                    throw new System.FormatException($"Expected ',' or '}}' at {i}");
                }
            }

            static List<object> ReadArray(string s, ref int i)
            {
                var list = new List<object>();
                i++;
                SkipWs(s, ref i);
                if (i < s.Length && s[i] == ']') { i++; return list; }
                while (true)
                {
                    list.Add(ReadValue(s, ref i));
                    SkipWs(s, ref i);
                    if (i < s.Length && s[i] == ',') { i++; continue; }
                    if (i < s.Length && s[i] == ']') { i++; return list; }
                    throw new System.FormatException($"Expected ',' or ']' at {i}");
                }
            }

            static string ReadString(string s, ref int i)
            {
                if (i >= s.Length || s[i] != '"') throw new System.FormatException($"Expected string at {i}");
                i++;
                var sb = new StringBuilder();
                while (i < s.Length)
                {
                    char c = s[i++];
                    if (c == '"') return sb.ToString();
                    if (c != '\\') { sb.Append(c); continue; }
                    if (i >= s.Length) break;
                    char e = s[i++];
                    switch (e)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'u':
                            sb.Append((char)int.Parse(s.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                            i += 4;
                            break;
                        default: throw new System.FormatException($"Bad escape at {i}");
                    }
                }
                throw new System.FormatException("Unterminated string");
            }

            static double ReadNumber(string s, ref int i)
            {
                int start = i;
                while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
                if (start == i) throw new System.FormatException($"Unexpected character '{s[i]}' at {i}");
                return double.Parse(s.Substring(start, i - start), NumberStyles.Float, CultureInfo.InvariantCulture);
            }
        }
    }

    /// <summary>
    /// Configures a model automatically the first time it is imported next to a <c>manifest_v2.json</c> (once: the importer's
    /// userData then carries the marker). Configuration itself reimports, so it runs on the next editor tick, not inside the import.
    /// </summary>
    public sealed class CharacterFactoryPostprocessor : AssetPostprocessor
    {
        public static bool AutoConfigure = true;

        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (!AutoConfigure) return;
            foreach (string path in imported)
            {
                if (!path.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase)) continue;
                var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer == null || (importer.userData ?? "").StartsWith(CharacterFactoryImporter.UserDataMarker)) continue;
                if (CharacterFactoryImporter.FindManifest(path) == null) continue;
                string captured = path;
                EditorApplication.delayCall += () =>
                {
                    CharacterFactoryImporter.Result r = CharacterFactoryImporter.Configure(captured);
                    if (r.ok) Debug.Log($"[CharacterFactory] Auto-configured {captured}: {r}");
                    else Debug.LogWarning($"[CharacterFactory] Auto-configure {captured} incomplete: {r}");
                };
            }
        }
    }
}
