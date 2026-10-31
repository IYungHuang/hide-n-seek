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

            Debug.Log(text.ToString());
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
    }
}
