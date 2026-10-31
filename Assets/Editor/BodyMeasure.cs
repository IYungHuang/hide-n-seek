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
        /// Measures how thick each body part of a humanoid model is, at the model's authored size. A part's radius is the 80th
        /// percentile of how far the surface lies from the part's segment, found by rays cast out from the segment, square to it
        /// (<see cref="RaySlices"/> x <see cref="RayDirections"/>), against the whole mesh: each ray keeps its first hit, so a hose
        /// or strap that loops off a limb, beyond the limb's skin, does not count (measuring the vertices each bone weighs most took
        /// the Stalker's hose loop for a 0.33 m forearm), and armour weighted to another bone (the heavy oni's helmet rides on the
        /// chest) still counts for the part it covers. The head's length is the first surface straight up from the head bone.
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
                BodyPartShape headPart = parts.Find(p => p.Kind == BodyPartKind.Head);
                Transform neckBone = animator.GetBoneTransform(HumanBodyBones.Neck);

                var triangles = new List<Vector3>();
                var baked = new Mesh();
                foreach (SkinnedMeshRenderer skin in instance.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    skin.BakeMesh(baked, true);
                    Vector3[] vertices = baked.vertices;
                    Matrix4x4 toWorld = skin.transform.localToWorldMatrix;
                    var world = new Vector3[vertices.Length];
                    for (int i = 0; i < vertices.Length; i++)
                    {
                        world[i] = toWorld.MultiplyPoint3x4(vertices[i]);
                    }

                    int[] indices = baked.triangles;
                    for (int i = 0; i + 2 < indices.Length; i += 3)
                    {
                        triangles.Add(world[indices[i]]);
                        triangles.Add(world[indices[i + 1]]);
                        triangles.Add(world[indices[i + 2]]);
                    }
                }

                Object.DestroyImmediate(baked);

                float headLength = 0.05f;
                if (headPart != null)
                {
                    Vector3 up = neckBone != null && neckBone != headPart.StartBone ? (headPart.Start - neckBone.position).normalized : Vector3.up;
                    // The crown (the heavy oni's helmet is weighted to the chest, so the head bone's own vertices miss it).
                    float crown = float.MaxValue;
                    for (int i = 0; i + 2 < triangles.Count; i += 3)
                    {
                        if (RayTriangle(headPart.Start, up, triangles[i], triangles[i + 1], triangles[i + 2], out float distance) && distance < crown)
                        {
                            crown = distance;
                        }
                    }

                    if (crown <= MaxRayReach)
                    {
                        headLength = Mathf.Max(headLength, crown);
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

                    FirstHits(a, b, triangles, list);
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

        /// <summary>Rays cast from this many points along a part's segment...</summary>
        public const int RaySlices = 8;

        /// <summary>...each in this many directions square to it.</summary>
        public const int RayDirections = 24;

        /// <summary>A ray that meets nothing this close (m) has left the body through a gap; it is not counted.</summary>
        public const float MaxRayReach = 1f;

        /// <summary>For each ray square to the segment a-b, the distance to the first of <paramref name="triangles"/> it meets.</summary>
        private static void FirstHits(Vector3 a, Vector3 b, List<Vector3> triangles, List<float> hits)
        {
            Vector3 axis = b - a;
            if (axis.sqrMagnitude < 1e-10f || triangles.Count == 0)
            {
                return;
            }

            // Only triangles near the segment can be a first hit within reach.
            Bounds near = new Bounds(a, Vector3.zero);
            near.Encapsulate(b);
            near.Expand(2f * MaxRayReach);
            var close = new List<Vector3>();
            for (int i = 0; i + 2 < triangles.Count; i += 3)
            {
                Bounds tri = new Bounds(triangles[i], Vector3.zero);
                tri.Encapsulate(triangles[i + 1]);
                tri.Encapsulate(triangles[i + 2]);
                if (near.Intersects(tri))
                {
                    close.Add(triangles[i]);
                    close.Add(triangles[i + 1]);
                    close.Add(triangles[i + 2]);
                }
            }

            triangles = close;
            Vector3 side = Vector3.Cross(axis, Mathf.Abs(axis.normalized.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            Vector3 other = Vector3.Cross(axis.normalized, side);
            for (int s = 0; s < RaySlices; s++)
            {
                Vector3 origin = a + axis * ((s + 0.5f) / RaySlices);
                for (int d = 0; d < RayDirections; d++)
                {
                    float angle = d * 2f * Mathf.PI / RayDirections;
                    Vector3 direction = side * Mathf.Cos(angle) + other * Mathf.Sin(angle);
                    float nearest = float.MaxValue;
                    for (int i = 0; i + 2 < triangles.Count; i += 3)
                    {
                        if (RayTriangle(origin, direction, triangles[i], triangles[i + 1], triangles[i + 2], out float distance) && distance < nearest)
                        {
                            nearest = distance;
                        }
                    }

                    if (nearest <= MaxRayReach)
                    {
                        hits.Add(nearest);
                    }
                }
            }
        }

        /// <summary>Moller-Trumbore, both faces.</summary>
        private static bool RayTriangle(Vector3 origin, Vector3 direction, Vector3 v0, Vector3 v1, Vector3 v2, out float distance)
        {
            distance = 0f;
            Vector3 e1 = v1 - v0;
            Vector3 e2 = v2 - v0;
            Vector3 p = Vector3.Cross(direction, e2);
            float det = Vector3.Dot(e1, p);
            if (Mathf.Abs(det) < 1e-12f)
            {
                return false;
            }

            float inv = 1f / det;
            Vector3 s = origin - v0;
            float u = Vector3.Dot(s, p) * inv;
            if (u < 0f || u > 1f)
            {
                return false;
            }

            Vector3 q = Vector3.Cross(s, e1);
            float v = Vector3.Dot(direction, q) * inv;
            if (v < 0f || u + v > 1f)
            {
                return false;
            }

            distance = Vector3.Dot(e2, q) * inv;
            return distance > 1e-5f;
        }
    }
}
