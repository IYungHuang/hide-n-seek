using System.Collections.Generic;
using System.Text;
using HideNSeek.Core;
using UnityEditor;
using UnityEngine;

namespace HideNSeek.EditorTools
{
    /// <summary>What a model measures: how thick its torso is and how far its arm reaches.</summary>
    public struct BodyMeasurement
    {
        public float TorsoHalfDepth;
        public float ArmReach;
        public float ShoulderHeight;
    }

    /// <summary>
    /// Measures character models so the rules can use real sizes (D-039: the rules never read a look at run time). The
    /// numbers it prints are copied into <see cref="BodySpec"/>; <c>BodyMeasureTests</c> fails when a model changes and the
    /// copy does not.
    /// </summary>
    public static class BodyMeasure
    {
        public const string SurvivorPath = "Assets/Art/Characters/Survivor/Survivor.fbx";
        public const string HeavyOniPath = "Assets/Art/Characters/HeavyOni.prefab";
        public const string StalkerOniPath = "Assets/Art/Characters/StalkerOni.prefab";

        /// <summary>The asset behind an <see cref="OniLook.Prefab"/> key.</summary>
        public static string PathFor(string prefabKey)
        {
            return prefabKey == OniLooks.StalkerModel ? StalkerOniPath : HeavyOniPath;
        }

        [MenuItem("Hide-N-Seek/Measure Bodies")]
        public static void Report()
        {
            var text = new StringBuilder("Body measurements (copy into BodySpec):\n");
            Append(text, "Player", Measure(AssetDatabase.LoadAssetAtPath<GameObject>(SurvivorPath), 1f));
            foreach (OniArchetypeDefinition definition in OniArchetypeCatalog.All)
            {
                OniLook look = OniLooks.For(definition.Id);
                Append(text, definition.Id.ToString(), Measure(AssetDatabase.LoadAssetAtPath<GameObject>(PathFor(look.Prefab)), look.Scale));
            }

            text.AppendLine("Part radii (copy into PartRadii):");
            AppendRadii(text, "Survivor", MeasureParts(AssetDatabase.LoadAssetAtPath<GameObject>(SurvivorPath)));
            AppendRadii(text, "HeavyOni", MeasureParts(AssetDatabase.LoadAssetAtPath<GameObject>(HeavyOniPath)));
            AppendRadii(text, "StalkerOni", MeasureParts(AssetDatabase.LoadAssetAtPath<GameObject>(StalkerOniPath)));
            Debug.Log(text.ToString());
        }

        private static void AppendRadii(StringBuilder text, string name, PartRadii r)
        {
            text.AppendFormat("{0}: new PartRadii({1:F3}f, {2:F3}f, {3:F3}f, {4:F3}f, {5:F3}f, {6:F3}f, {7:F3}f, {8:F3}f, {9:F3}f)\n",
                name, r.Head, r.HeadLength, r.Torso, r.UpperArm, r.LowerArm, r.Hand, r.UpperLeg, r.LowerLeg, r.Foot);
        }

        private static void Append(StringBuilder text, string name, BodyMeasurement m)
        {
            text.AppendFormat("{0}: TorsoHalfDepth = {1:F2}f, ArmReach = {2:F2}f, ShoulderHeight = {3:F2}f\n", name, m.TorsoHalfDepth, m.ArmReach, m.ShoulderHeight);
        }

        /// <summary>
        /// Measures a humanoid model at rest with its root scaled by <paramref name="scale"/>, facing +Z.
        /// <b>TorsoHalfDepth</b>: half the front-to-back depth of the skinned mesh between the hip and shoulder joints,
        /// only counting vertices inside the shoulder width so a raised arm does not count as chest.
        /// <b>ArmReach</b>: the bone chain from the shoulder joint (upper arm) through the elbow and wrist to the middle
        /// finger's first knuckle (the wrist itself for a model without fingers), averaged over both arms.
        /// <b>ShoulderHeight</b>: the upper-arm (shoulder joint) height above the feet, averaged over both arms.
        /// </summary>
        public static BodyMeasurement Measure(GameObject modelPrefab, float scale)
        {
            var result = new BodyMeasurement();
            if (modelPrefab == null)
            {
                return result;
            }

            GameObject instance = Object.Instantiate(modelPrefab);
            try
            {
                instance.transform.position = Vector3.zero;
                instance.transform.rotation = Quaternion.identity;
                instance.transform.localScale = Vector3.one * scale;
                Animator animator = instance.GetComponentInChildren<Animator>();
                if (animator == null || animator.avatar == null || !animator.avatar.isHuman)
                {
                    return result;
                }

                Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
                Transform leftArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                Transform rightArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
                if (hips == null || leftArm == null || rightArm == null)
                {
                    return result;
                }

                result.ShoulderHeight = 0.5f * (leftArm.position.y + rightArm.position.y);
                result.ArmReach = 0.5f * (ArmChain(animator, true) + ArmChain(animator, false));

                float low = hips.position.y;
                float high = 0.5f * (leftArm.position.y + rightArm.position.y);
                float halfWidth = 0.5f * Mathf.Abs(leftArm.position.x - rightArm.position.x);
                float minZ = float.MaxValue;
                float maxZ = float.MinValue;
                var baked = new Mesh();
                foreach (SkinnedMeshRenderer skin in instance.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    skin.BakeMesh(baked, true);
                    Matrix4x4 toWorld = skin.transform.localToWorldMatrix;
                    foreach (Vector3 vertex in baked.vertices)
                    {
                        Vector3 world = toWorld.MultiplyPoint3x4(vertex);
                        if (world.y >= low && world.y <= high && Mathf.Abs(world.x) <= halfWidth)
                        {
                            minZ = Mathf.Min(minZ, world.z);
                            maxZ = Mathf.Max(maxZ, world.z);
                        }
                    }
                }

                Object.DestroyImmediate(baked);
                result.TorsoHalfDepth = maxZ > minZ ? 0.5f * (maxZ - minZ) : 0f;
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }

            return result;
        }

        private static float ArmChain(Animator animator, bool left)
        {
            Transform upper = animator.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
            Transform lower = animator.GetBoneTransform(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
            Transform hand = animator.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            Transform knuckle = animator.GetBoneTransform(left ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal);
            if (upper == null || lower == null || hand == null)
            {
                return 0f;
            }

            float length = Vector3.Distance(upper.position, lower.position) + Vector3.Distance(lower.position, hand.position);
            if (knuckle != null)
            {
                length += Vector3.Distance(hand.position, knuckle.position);
            }

            return length;
        }

        private const float Percentile = 0.8f;

        /// <summary>
        /// Measures how thick each body part of a humanoid model is, at the model's authored size. Every skinned vertex belongs to the
        /// part of the bone that weighs most on it (a bone with no part of its own, such as a finger, belongs to its nearest parent that
        /// has one); a part's radius is the 80th percentile of how far its vertices lie from the part's segment. The head's length is how
        /// far its vertices reach up from the head bone.
        /// </summary>
        public static PartRadii MeasureParts(GameObject modelPrefab)
        {
            if (modelPrefab == null)
            {
                return default;
            }

            GameObject instance = Object.Instantiate(modelPrefab);
            try
            {
                instance.transform.position = Vector3.zero;
                instance.transform.rotation = Quaternion.identity;
                instance.transform.localScale = Vector3.one;
                Animator animator = instance.GetComponentInChildren<Animator>();
                if (animator == null || animator.avatar == null || !animator.avatar.isHuman)
                {
                    return default;
                }

                var parts = new List<BodyPartShape>();
                BodyParts.Build(animator, default, 1f, parts);
                var owner = new Dictionary<Transform, BodyPartShape>();
                foreach (BodyPartShape part in parts)
                {
                    owner[part.StartBone] = part;
                }

                BodyPartShape torso = parts.Find(p => p.Kind == BodyPartKind.Torso);
                BodyPartShape headPart = parts.Find(p => p.Kind == BodyPartKind.Head);
                foreach (HumanBodyBones id in new[] { HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest, HumanBodyBones.LeftShoulder, HumanBodyBones.RightShoulder })
                {
                    Transform bone = animator.GetBoneTransform(id);
                    if (bone != null && torso != null)
                    {
                        owner[bone] = torso;
                    }
                }

                Transform neckBone = animator.GetBoneTransform(HumanBodyBones.Neck);
                if (neckBone != null && headPart != null && neckBone != headPart.StartBone)
                {
                    owner[neckBone] = headPart;
                }

                var samples = new Dictionary<BodyPartShape, List<Vector3>>();
                foreach (BodyPartShape part in parts)
                {
                    samples[part] = new List<Vector3>();
                }

                var baked = new Mesh();
                foreach (SkinnedMeshRenderer skin in instance.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    BoneWeight[] weights = skin.sharedMesh.boneWeights;
                    Transform[] bones = skin.bones;
                    if (weights.Length == 0)
                    {
                        continue;
                    }

                    skin.BakeMesh(baked, true);
                    Vector3[] vertices = baked.vertices;
                    Matrix4x4 toWorld = skin.transform.localToWorldMatrix;
                    for (int i = 0; i < vertices.Length && i < weights.Length; i++)
                    {
                        BoneWeight w = weights[i];
                        int best = w.boneIndex0;
                        float weight = w.weight0;
                        if (w.weight1 > weight) { best = w.boneIndex1; weight = w.weight1; }
                        if (w.weight2 > weight) { best = w.boneIndex2; weight = w.weight2; }
                        if (w.weight3 > weight) { best = w.boneIndex3; }
                        BodyPartShape part = null;
                        for (Transform bone = best >= 0 && best < bones.Length ? bones[best] : null; bone != null && part == null; bone = bone.parent)
                        {
                            owner.TryGetValue(bone, out part);
                        }

                        if (part != null)
                        {
                            samples[part].Add(toWorld.MultiplyPoint3x4(vertices[i]));
                        }
                    }
                }

                Object.DestroyImmediate(baked);

                float headLength = 0.05f;
                if (headPart != null)
                {
                    Vector3 up = neckBone != null && neckBone != headPart.StartBone ? (headPart.Start - neckBone.position).normalized : Vector3.up;
                    foreach (Vector3 v in samples[headPart])
                    {
                        headLength = Mathf.Max(headLength, Vector3.Dot(v - headPart.Start, up));
                    }

                    headPart.TipLocal = headPart.StartBone.InverseTransformVector(up * headLength);
                }

                var radius = new Dictionary<BodyPartKind, List<float>>();
                foreach (BodyPartShape part in parts)
                {
                    Vector3 a = part.Start;
                    Vector3 b = part.End;
                    if (!radius.TryGetValue(part.Kind, out List<float> list))
                    {
                        list = new List<float>();
                        radius[part.Kind] = list;
                    }

                    foreach (Vector3 v in samples[part])
                    {
                        list.Add(DistanceToSegment(v, a, b));
                    }
                }

                float Of(BodyPartKind kind)
                {
                    if (!radius.TryGetValue(kind, out List<float> list) || list.Count == 0)
                    {
                        return 0f;
                    }

                    list.Sort();
                    return list[Mathf.Min(list.Count - 1, Mathf.FloorToInt(list.Count * Percentile))];
                }

                return new PartRadii(Of(BodyPartKind.Head), headLength, Of(BodyPartKind.Torso), Of(BodyPartKind.UpperArm), Of(BodyPartKind.LowerArm),
                    Of(BodyPartKind.Hand), Of(BodyPartKind.UpperLeg), Of(BodyPartKind.LowerLeg), Of(BodyPartKind.Foot));
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        private static float DistanceToSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float len2 = ab.sqrMagnitude;
            float t = len2 < 1e-10f ? 0f : Mathf.Clamp01(Vector3.Dot(p - a, ab) / len2);
            return Vector3.Distance(p, a + ab * t);
        }
    }
}
