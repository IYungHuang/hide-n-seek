using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace HideNSeek.EditorTools
{
    /// <summary>
    /// Compares what the heavy oni's bones do in the game's Humanoid playback with the same clip file played as plain Generic
    /// on its own skeleton (the source): for each bone the world rotation against the character root, at every frame, as the angle
    /// between the two. Also the head and neck yaw against the chest (flat, degrees) for both. The same kind of check that showed
    /// the survivor's feet match their source clips within about 3 degrees. Written to <c>Logs/oni-clip-fidelity.txt</c>.
    /// </summary>
    public static class OniClipFidelity
    {
        private const string TempDir = "Assets/TmpOniSource";

        private static readonly string[] Bones =
        {
            "Hips", "Spine", "Spine2", "Neck", "Head", "LeftUpLeg", "LeftLeg", "LeftFoot",
            "RightUpLeg", "RightLeg", "RightFoot"
        };

        // Mixamo name -> Humanoid bone, for finding the same bone on the model (its bones carry other names).
        private static readonly Dictionary<string, HumanBodyBones> Human = new Dictionary<string, HumanBodyBones>
        {
            { "Hips", HumanBodyBones.Hips }, { "Spine", HumanBodyBones.Spine }, { "Spine2", HumanBodyBones.Chest }, { "Neck", HumanBodyBones.Neck }, { "Head", HumanBodyBones.Head },
            { "LeftUpLeg", HumanBodyBones.LeftUpperLeg }, { "LeftLeg", HumanBodyBones.LeftLowerLeg },
            { "LeftFoot", HumanBodyBones.LeftFoot }, { "LeftToeBase", HumanBodyBones.LeftToes },
            { "RightUpLeg", HumanBodyBones.RightUpperLeg }, { "RightLeg", HumanBodyBones.RightLowerLeg },
            { "RightFoot", HumanBodyBones.RightFoot }, { "RightToeBase", HumanBodyBones.RightToes },
            { "LeftArm", HumanBodyBones.LeftUpperArm }, { "LeftForeArm", HumanBodyBones.LeftLowerArm },
            { "RightArm", HumanBodyBones.RightUpperArm }, { "RightForeArm", HumanBodyBones.RightLowerArm }
        };

        private static Dictionary<string, Transform> IndexHuman(Animator animator)
        {
            var d = new Dictionary<string, Transform>();
            foreach (var pair in Human)
            {
                Transform t = animator.GetBoneTransform(pair.Value);
                if (t != null) d["mixamorig:" + pair.Key] = t;
            }

            return d;
        }

        public static readonly string[] Clips =
        {
            "HeavyOni_Idle", "HeavyOni_Walk", "HeavyOni_Run", "HeavyOni_SideStep", "HeavyOni_Attack", "HeavyOni_Roar", "HeavyOni_PushDoor"
        };

        /// <summary>How far each clip file's own shown pose (what an avatar built from the file takes as rest) is from the survivor's Mixamo rest, per bone.</summary>
        public static void RestDifferences()
        {
            Avatar neutral = null;
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(SurvivorImport.ModelPath)) neutral ??= asset as Avatar;
            var rest = new Dictionary<string, Quaternion>();
            foreach (SkeletonBone bone in neutral.humanDescription.skeleton) rest[bone.name] = bone.rotation;
            var sb = new StringBuilder();
            AssetDatabase.DeleteAsset(TempDir);
            AssetDatabase.CreateFolder("Assets", "TmpOniSource");
            try
            {
                foreach (string name in Clips)
                {
                    string dst = $"{TempDir}/{name}.fbx";
                    AssetDatabase.CopyAsset($"{CharacterPipeline.AnimDir}/{name}.fbx", dst);
                    var importer = (ModelImporter)AssetImporter.GetAtPath(dst);
                    importer.animationType = ModelImporterAnimationType.Generic;
                    importer.SaveAndReimport();
                    GameObject go = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(dst));
                    sb.Append(name + ":");
                    foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
                    {
                        if (t.name != "mixamorig:Hips" && rest.TryGetValue(t.name, out Quaternion q))
                        {
                            float a = Quaternion.Angle(t.localRotation, q);
                            if (a > 5f) sb.Append($" {t.name.Replace("mixamorig:", "")} {a:F0}");
                        }
                    }

                    sb.AppendLine();
                    Object.DestroyImmediate(go);
                }
            }
            finally
            {
                AssetDatabase.DeleteAsset(TempDir);
            }

            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/oni-rest-differences.txt", sb.ToString());
        }

        /// <summary>
        /// Round trip on a body that has the clips' own skeleton (the survivor is a Mixamo character, so its bone axes and rest are
        /// the clips'): each clip played Humanoid on the survivor must give the source's rotations, bone by bone. Run with the avatar
        /// the file builds from its shown pose ("old") and with the neutral rest applied ("new"). The angle is the raw world rotation
        /// against the root, max / mean over the clip; the head yaw is against the chest.
        /// </summary>
        public static void RoundTrip()
        {
            var sb = new StringBuilder();
            GameObject survivor = AssetDatabase.LoadAssetAtPath<GameObject>(SurvivorImport.ModelPath);
            AssetDatabase.DeleteAsset(TempDir);
            AssetDatabase.CreateFolder("Assets", "TmpOniSource");
            try
            {
                foreach (string name in Clips)
                {
                    string src = $"{CharacterPipeline.AnimDir}/{name}.fbx";
                    AnimationClip source = ImportCopy(src, $"{TempDir}/{name}_generic.fbx", false, false, out GameObject sourceGo);
                    foreach (bool neutral in new[] { false, true })
                    {
                        AnimationClip clip = ImportCopy(src, $"{TempDir}/{name}_{(neutral ? "new" : "old")}.fbx", true, neutral, out _);
                        GameObject a = (GameObject)Object.Instantiate(sourceGo);
                        GameObject b = (GameObject)Object.Instantiate(survivor);
                        var anim = b.GetComponent<Animator>() ?? b.GetComponentInChildren<Animator>();
                        anim.applyRootMotion = false;
                        anim.runtimeAnimatorController = null;
                        var tA = Index(a.transform);
                        var tB = Index(b.transform);
                        int n = Mathf.Max(2, Mathf.RoundToInt(source.length * source.frameRate));
                        var max = new Dictionary<string, float>();
                        var sum = new Dictionary<string, float>();
                        float sMin = 999, sMax = -999, gMin = 999, gMax = -999;
                        for (int f = 0; f < n; f++)
                        {
                            float t = Mathf.Min(f / source.frameRate, source.length - 1e-4f);
                            source.SampleAnimation(a, t);
                            clip.SampleAnimation(b, Mathf.Min(t, clip.length - 1e-4f));
                            foreach (string bone in Bones)
                            {
                                string key = "mixamorig:" + bone;
                                float ang = Quaternion.Angle(Rel(a.transform, tA[key]), Rel(b.transform, tB[key]));
                                max[bone] = Mathf.Max(max.GetValueOrDefault(bone), ang);
                                sum[bone] = sum.GetValueOrDefault(bone) + ang;
                            }

                            Quaternion relA = Quaternion.Inverse(tA["mixamorig:Spine2"].rotation) * tA["mixamorig:Head"].rotation;
                            Quaternion relB = Quaternion.Inverse(tB["mixamorig:Spine2"].rotation) * tB["mixamorig:Head"].rotation;
                            max["HeadInChest"] = Mathf.Max(max.GetValueOrDefault("HeadInChest"), Quaternion.Angle(relA, relB));
                            sum["HeadInChest"] = sum.GetValueOrDefault("HeadInChest") + Quaternion.Angle(relA, relB);
                            float sy = Twist(relA), gy = Twist(relB);
                            sMin = Mathf.Min(sMin, sy); sMax = Mathf.Max(sMax, sy);
                            gMin = Mathf.Min(gMin, gy); gMax = Mathf.Max(gMax, gy);
                        }

                        sb.AppendLine($"{name} {(neutral ? "NEW rest" : "OLD rest")} on the survivor, game vs source degrees (max/mean):");
                        var line = new StringBuilder("  ");
                        foreach (string bone in Bones) line.Append($"{bone} {max[bone]:F1}/{sum[bone] / n:F1}  ");
                        line.Append($"HeadInChest {max["HeadInChest"]:F1}/{sum["HeadInChest"] / n:F1}");
                        sb.AppendLine(line.ToString());
                        sb.AppendLine($"  head twist about its own long axis against the chest (the turn of the head): source {sMin:F1}..{sMax:F1}, game {gMin:F1}..{gMax:F1}");
                        Object.DestroyImmediate(a);
                        Object.DestroyImmediate(b);
                    }
                }
            }
            finally
            {
                AssetDatabase.DeleteAsset(TempDir);
            }

            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/oni-clip-roundtrip.txt", sb.ToString());
        }

        /// <summary>The turn of a rotation about the bone's long axis (local Y), degrees, in -180..180.</summary>
        private static float Twist(Quaternion q)
        {
            float t = 2f * Mathf.Atan2(q.y, q.w) * Mathf.Rad2Deg;
            return Mathf.DeltaAngle(0f, t);
        }

        private static float RawYaw(Transform root, Dictionary<string, Transform> t)
        {
            Vector3 chest = Flat(Rel(root, t["mixamorig:Spine2"]) * Vector3.forward);
            Vector3 head = Flat(Rel(root, t["mixamorig:Head"]) * Vector3.forward);
            return Vector3.SignedAngle(chest, head, Vector3.up);
        }

        private static AnimationClip ImportCopy(string src, string dst, bool human, bool neutral, out GameObject go)
        {
            // The file alone (a copied .meta would bring the rest pose already stored in the original's import settings).
            File.Copy(src, dst, true);
            AssetDatabase.ImportAsset(dst);
            var importer = (ModelImporter)AssetImporter.GetAtPath(dst);
            importer.animationType = human ? ModelImporterAnimationType.Human : ModelImporterAnimationType.Generic;
            importer.SaveAndReimport();
            if (neutral && CharacterPipeline.UseNeutralRestPose(importer))
            {
                importer.SaveAndReimport();
            }

            if (human)
            {
                // The settings the game imports the clip with (CharacterPipeline.ConfigureAnimations).
                ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
                bool loop = !dst.Contains("Attack") && !dst.Contains("Roar");
                foreach (var clip in clips)
                {
                    clip.lockRootRotation = true;
                    clip.lockRootHeightY = true;
                    clip.lockRootPositionXZ = !loop;
                    clip.keepOriginalPositionXZ = false;
                }

                importer.clipAnimations = clips;
                importer.SaveAndReimport();
            }

            go = AssetDatabase.LoadAssetAtPath<GameObject>(dst);
            foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(dst))
            {
                if (o is AnimationClip c && !c.name.StartsWith("__preview__")) return c;
            }

            return null;
        }

        /// <summary>Test-only: every heavy oni clip's avatar takes the rest its file's shown pose gives, or the neutral one, for before / after runs. <c>CharacterPipeline.ReimportOniClips</c> undoes it.</summary>
        public static void UseShownPoseRest()
        {
            foreach (string name in Clips)
            {
                CharacterPipeline.UseShownPoseRest((ModelImporter)AssetImporter.GetAtPath($"{CharacterPipeline.AnimDir}/{name}.fbx"));
            }
        }

        public static void UseNeutralRestEverywhere()
        {
            foreach (string name in Clips)
            {
                var importer = (ModelImporter)AssetImporter.GetAtPath($"{CharacterPipeline.AnimDir}/{name}.fbx");
                if (CharacterPipeline.UseNeutralRestPose(importer)) importer.SaveAndReimport();
            }
        }

        [MenuItem("Hide-N-Seek/Measure Oni Clip Fidelity")]
        public static void Report()
        {
            string text = Run();
            Directory.CreateDirectory("Logs");
            string tag = System.Environment.GetEnvironmentVariable("FIDELITY_TAG") ?? "";
            File.WriteAllText($"Logs/oni-clip-fidelity{tag}.txt", text);
            Debug.Log("[OniClipFidelity]\n" + text);
        }

        public static string Run()
        {
            var sb = new StringBuilder();
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterPipeline.CharacterModelPath);
            AssetDatabase.DeleteAsset(TempDir);
            AssetDatabase.CreateFolder("Assets", "TmpOniSource");
            // Bone axes differ between the clips' skeleton and the model's (a thigh is 170 degrees apart in raw world rotation
            // on the same pose), so each bone is compared by the world rotation it has turned since a neutral pose: the first frame of the Idle clip, in the
            // game and in the source.
            var neutralGame = new Dictionary<string, Quaternion>();
            var neutralSrc = new Dictionary<string, Quaternion>();
            // For the head turn in the game: the model's own bind pose (head and chest both face forward there), not a clip's first frame.
            var bindGame = new Dictionary<string, Quaternion>();
            {
                GameObject bind = (GameObject)Object.Instantiate(model);
                var bindAnim = bind.GetComponent<Animator>() ?? bind.GetComponentInChildren<Animator>();
                foreach (var pair in BoneMap(bindAnim, bind.transform)) bindGame[pair.Key] = Rel(bind.transform, pair.Value);
                Object.DestroyImmediate(bind);
            }
                        try
            {
                foreach (string name in Clips)
                {
                    string src = $"{CharacterPipeline.AnimDir}/{name}.fbx";
                    string dst = $"{TempDir}/{name}.fbx";
                    AssetDatabase.CopyAsset(src, dst);
                    var importer = (ModelImporter)AssetImporter.GetAtPath(dst);
                    importer.animationType = ModelImporterAnimationType.Generic;
                    importer.SaveAndReimport();
                    GameObject sourceGo = AssetDatabase.LoadAssetAtPath<GameObject>(dst);
                    AnimationClip sourceClip = null;
                    foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(dst))
                    {
                        if (o is AnimationClip c && !c.name.StartsWith("__preview__")) { sourceClip = c; }
                    }

                    AnimationClip gameClip = null;
                    foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(src))
                    {
                        if (o is AnimationClip c && c.name == name) { gameClip = c; }
                    }

                    if (sourceClip == null || gameClip == null) { sb.AppendLine(name + ": clip missing"); continue; }

                    GameObject a = (GameObject)Object.Instantiate(sourceGo);
                    GameObject b = (GameObject)Object.Instantiate(model);
                    var anim = b.GetComponent<Animator>() ?? b.GetComponentInChildren<Animator>();
                    anim.applyRootMotion = false;
                    anim.runtimeAnimatorController = null;
                    var tA = Index(a.transform);
                    var tB = BoneMap(anim, b.transform);
                    if (name == "HeavyOni_Idle")
                    {
                        sourceClip.SampleAnimation(a, 0f);
                        foreach (var pair in tA) neutralSrc[pair.Key] = Rel(a.transform, pair.Value);
                        gameClip.SampleAnimation(b, 0f);
                        foreach (var pair in tB) neutralGame[pair.Key] = Rel(b.transform, pair.Value);
                    }
                    int n = Mathf.Max(2, Mathf.RoundToInt(sourceClip.length * sourceClip.frameRate));
                    var footPitchDiff = new List<float>();
                    var footYawDiff = new List<float>();
                    var max = new Dictionary<string, float>();
                    var sum = new Dictionary<string, float>();
                    float srcYawMin = 999, srcYawMax = -999, gameYawMin = 999, gameYawMax = -999, srcNYawMax = 0, gameNYawMax = 0;
                    float srcNYawMin = 999, gameNYawMin = 999;
                    for (int f = 0; f < n; f++)
                    {
                        float t = Mathf.Min(f / sourceClip.frameRate, sourceClip.length - 1e-4f);
                        sourceClip.SampleAnimation(a, t);
                        gameClip.SampleAnimation(b, Mathf.Min(t, gameClip.length - 1e-4f));
                        foreach (string bone in Bones)
                        {
                            string key = "mixamorig:" + bone;
                            if (!tA.TryGetValue(key, out Transform ba) || !tB.TryGetValue(key, out Transform bb)) continue;
                            float ang = Quaternion.Angle(Delta(a.transform, ba, neutralSrc[key]), Delta(b.transform, bb, neutralGame[key]));
                            max[bone] = Mathf.Max(max.GetValueOrDefault(bone), ang);
                            sum[bone] = sum.GetValueOrDefault(bone) + ang;
                        }

                        float sy = Yaw(a, tA, neutralSrc, "Head"), gy = Yaw(b, tB, bindGame, "Head");
                        float sn = Yaw(a, tA, neutralSrc, "Neck"), gn = Yaw(b, tB, bindGame, "Neck");
                        srcYawMin = Mathf.Min(srcYawMin, sy); srcYawMax = Mathf.Max(srcYawMax, sy);
                        gameYawMin = Mathf.Min(gameYawMin, gy); gameYawMax = Mathf.Max(gameYawMax, gy);
                        srcNYawMin = Mathf.Min(srcNYawMin, sn); srcNYawMax = Mathf.Max(srcNYawMax, sn);
                        gameNYawMin = Mathf.Min(gameNYawMin, gn); gameNYawMax = Mathf.Max(gameNYawMax, gn);
                    }

                    sb.AppendLine($"{name} ({n} frames) angle game vs source, degrees (max / mean):");
                    var line = new StringBuilder("  ");
                    foreach (string bone in Bones)
                    {
                        if (max.ContainsKey(bone)) line.Append($"{bone} {max[bone]:F1}/{sum[bone] / n:F1}  ");
                    }

                    sb.AppendLine(line.ToString());
                    sb.AppendLine($"  head yaw vs chest (Spine2; game against the model's bind pose, source against the Idle source's first frame) source {srcYawMin:F1}..{srcYawMax:F1}, game {gameYawMin:F1}..{gameYawMax:F1}; neck source {srcNYawMin:F1}..{srcNYawMax:F1}, game {gameNYawMin:F1}..{gameNYawMax:F1}");
                    Object.DestroyImmediate(a);
                    Object.DestroyImmediate(b);
                }
            }
            finally
            {
                AssetDatabase.DeleteAsset(TempDir);
            }

            return sb.ToString();
        }

        private static float Yaw(GameObject root, Dictionary<string, Transform> t, Dictionary<string, Quaternion> neutral, string bone)
        {
            Vector3 chest = Flat(Delta(root.transform, t["mixamorig:Spine2"], neutral["mixamorig:Spine2"]) * Vector3.forward);
            Vector3 b = Flat(Delta(root.transform, t["mixamorig:" + bone], neutral["mixamorig:" + bone]) * Vector3.forward);
            return Vector3.SignedAngle(chest, b, Vector3.up);
        }

        /// <summary>The world rotation a bone has turned through since its neutral one (root-relative).</summary>
        private static Quaternion Delta(Transform root, Transform bone, Quaternion neutral) => Rel(root, bone) * Quaternion.Inverse(neutral);

        private static Dictionary<string, Transform> BoneMap(Animator animator, Transform root)
        {
            var d = IndexHuman(animator);
            if (!d.ContainsKey("mixamorig:Spine2")) { d["mixamorig:Spine2"] = Index(root)["Chest"]; }
            return d;
        }

        private static Vector3 Flat(Vector3 v) { v.y = 0; return v.normalized; }

        private static Quaternion Rel(Transform root, Transform bone) => Quaternion.Inverse(root.rotation) * bone.rotation;

        private static Dictionary<string, Transform> Index(Transform root)
        {
            var d = new Dictionary<string, Transform>();
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) d[t.name] = t;
            return d;
        }
    }
}
