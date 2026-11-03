using System.Collections.Generic;
using System.Text;
using HideNSeek.Core;
using UnityEditor;
using UnityEngine;

namespace HideNSeek.EditorTools
{
    /// <summary>What a model measures: how thick its torso is, how far its arm reaches and how far its armour spreads.</summary>
    public struct BodyMeasurement
    {
        public float TorsoHalfDepth;
        public float ArmReach;
        public float ShoulderHeight;
        public float ArmourHalfWidth;
        public float ArmourFront;
        public float ArmourBack;
        public float ArmourBottom;
        public float ArmourTop;
        public float ShoulderHalfWidth;
        public float ShoulderFront;
        public float ShoulderBack;
        public float ShoulderBottom;
        public float ShoulderTop;
        public float LegHalfWidth;
        public float LegFront;
        public float LegBack;
        public float LegBottom;
        public float LegTop;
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
            text.AppendFormat("{0}: TorsoHalfDepth = {1:F2}f, ArmReach = {2:F2}f, ShoulderHeight = {3:F2}f, ArmourHalfWidth = {4:F2}f, ArmourFront = {5:F2}f, ArmourBack = {6:F2}f, ArmourBottom = {7:F2}f, ArmourTop = {8:F2}f, ShoulderHalfWidth = {9:F2}f, ShoulderFront = {10:F2}f, ShoulderBack = {11:F2}f, ShoulderBottom = {12:F2}f, ShoulderTop = {13:F2}f, LegHalfWidth = {14:F2}f, LegFront = {15:F2}f, LegBack = {16:F2}f, LegBottom = {17:F2}f, LegTop = {18:F2}f\n",
                name, m.TorsoHalfDepth, m.ArmReach, m.ShoulderHeight, m.ArmourHalfWidth, m.ArmourFront, m.ArmourBack, m.ArmourBottom, m.ArmourTop,
                m.ShoulderHalfWidth, m.ShoulderFront, m.ShoulderBack, m.ShoulderBottom, m.ShoulderTop,
                m.LegHalfWidth, m.LegFront, m.LegBack, m.LegBottom, m.LegTop);
        }

        /// <summary>
        /// Measures a humanoid model at rest with its root scaled by <paramref name="scale"/>, facing +Z.
        /// <b>TorsoHalfDepth</b>: half the front-to-back depth of the skinned mesh between the hip and shoulder joints,
        /// only counting vertices inside the shoulder width so a raised arm does not count as chest.
        /// <b>ArmReach</b>: the bone chain from the shoulder joint (upper arm) through the elbow and wrist to the middle
        /// finger's first knuckle (the wrist itself for a model without fingers), averaged over both arms.
        /// <b>ShoulderHeight</b>: the upper-arm (shoulder joint) height above the feet, averaged over both arms.
        /// <b>Armour*</b>: the chest block's extent in the body's frame (model root on the vertical axis, facing +Z), see
        /// <see cref="MeasureArmour"/>.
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
                MeasureArmour(instance, animator, ref result);
                MeasureShoulders(instance, animator, ref result);
                MeasureLegs(instance, animator, ref result);
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }

            return result;
        }

        /// <summary>Rays per axis of the armour grid (16 x 16 = 256 per face).</summary>
        public const int ArmourGrid = 16;

        /// <summary>
        /// The chest block: the torso skin between the hip joint (<b>ArmourBottom</b>) and the shoulder joints
        /// (<b>ArmourTop</b>), heights above the feet. Triangles skinned mostly to an arm or a leg (the bones below an upper arm
        /// or an upper leg) are left out, so a hanging arm, a raised arm or a leg does not count as chest; armour weighted half
        /// to the shoulder (pauldrons) and the plates and back tanks on the spine do. <b>ArmourFront</b> and <b>ArmourBack</b>:
        /// how far the surface lies in front of / behind the model root's vertical axis (negative when the whole torso is on
        /// the other side), found by rays cast square onto the block from far in front and behind over a
        /// <see cref="ArmourGrid"/> x <see cref="ArmourGrid"/> grid across the shoulder width and the block's height, each ray
        /// keeping its first hit. <b>ArmourHalfWidth</b>: the same from both sides over the block's depth, the farther of the
        /// two sides' 80th percentile. All use the 80th percentile (<see cref="Percentile"/>) of the rays that hit, so a
        /// strap or a spike sticking out of a small part of the block does not push the box out.
        /// </summary>
        private static void MeasureArmour(GameObject instance, Animator animator, ref BodyMeasurement result)
        {
            Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            Transform leftArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            Transform rightArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            var limbs = new List<Transform>
            {
                leftArm, rightArm,
                animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg), animator.GetBoneTransform(HumanBodyBones.RightUpperLeg)
            };
            float low = hips.position.y;
            float high = 0.5f * (leftArm.position.y + rightArm.position.y);
            float shoulderHalf = 0.5f * Mathf.Abs(leftArm.position.x - rightArm.position.x);
            if (high <= low || shoulderHalf <= 0f)
            {
                return;
            }

            var triangles = new List<Vector3>();
            var baked = new Mesh();
            foreach (SkinnedMeshRenderer skin in instance.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                skin.BakeMesh(baked, true);
                Vector3[] vertices = baked.vertices;
                int[] indices = baked.triangles;
                BoneWeight[] weights = skin.sharedMesh.boneWeights;
                Transform[] bones = skin.bones;
                Matrix4x4 toWorld = skin.transform.localToWorldMatrix;
                var limb = new bool[vertices.Length];
                for (int i = 0; i < vertices.Length; i++)
                {
                    BoneWeight w = weights[i];
                    float best = w.weight0;
                    int boneIndex = w.boneIndex0;
                    if (w.weight1 > best) { best = w.weight1; boneIndex = w.boneIndex1; }
                    if (w.weight2 > best) { best = w.weight2; boneIndex = w.boneIndex2; }
                    if (w.weight3 > best) { best = w.weight3; boneIndex = w.boneIndex3; }
                    Transform bone = bones[boneIndex];
                    foreach (Transform each in limbs)
                    {
                        limb[i] |= bone == each || bone.IsChildOf(each);
                    }
                }

                for (int i = 0; i + 2 < indices.Length; i += 3)
                {
                    if (limb[indices[i]] && limb[indices[i + 1]] && limb[indices[i + 2]])
                    {
                        continue;
                    }

                    Vector3 a = toWorld.MultiplyPoint3x4(vertices[indices[i]]);
                    Vector3 b = toWorld.MultiplyPoint3x4(vertices[indices[i + 1]]);
                    Vector3 c = toWorld.MultiplyPoint3x4(vertices[indices[i + 2]]);
                    if (Mathf.Max(a.y, b.y, c.y) < low || Mathf.Min(a.y, b.y, c.y) > high)
                    {
                        continue;
                    }

                    triangles.Add(a);
                    triangles.Add(b);
                    triangles.Add(c);
                }
            }

            Object.DestroyImmediate(baked);
            float front = BlockDepth(triangles, low, high, -shoulderHalf, shoulderHalf, 2, +1f);
            float back = BlockDepth(triangles, low, high, -shoulderHalf, shoulderHalf, 2, -1f);
            float zLow = -back;
            float zHigh = front;
            float widthRight = BlockDepth(triangles, low, high, zLow, zHigh, 0, +1f);
            float widthLeft = BlockDepth(triangles, low, high, zLow, zHigh, 0, -1f);
            result.ArmourFront = front;
            result.ArmourBack = back;
            result.ArmourHalfWidth = Mathf.Max(widthRight, widthLeft);
            result.ArmourBottom = low;
            result.ArmourTop = high;
        }

        /// <summary>
        /// The 80th percentile of the signed distance, along <paramref name="axis"/> (0 = x, 2 = z) in direction
        /// <paramref name="sign"/>, from the model root's axis to the first surface of <paramref name="triangles"/> met by
        /// rays cast from 5 m out toward it, square onto the block, over a grid across [<paramref name="lateralLow"/>,
        /// <paramref name="lateralHigh"/>] (the other horizontal axis) and [<paramref name="low"/>, <paramref name="high"/>].
        /// </summary>
        private static float BlockDepth(List<Vector3> triangles, float low, float high, float lateralLow, float lateralHigh, int axis, float sign)
        {
            var depths = new List<float>();
            Vector3 direction = axis == 2 ? new Vector3(0f, 0f, -sign) : new Vector3(-sign, 0f, 0f);
            for (int i = 0; i < ArmourGrid; i++)
            {
                for (int j = 0; j < ArmourGrid; j++)
                {
                    float lateral = Mathf.Lerp(lateralLow, lateralHigh, (i + 0.5f) / ArmourGrid);
                    float y = Mathf.Lerp(low, high, (j + 0.5f) / ArmourGrid);
                    Vector3 origin = axis == 2 ? new Vector3(lateral, y, sign * 5f) : new Vector3(sign * 5f, y, lateral);
                    float nearest = float.MaxValue;
                    for (int t = 0; t + 2 < triangles.Count; t += 3)
                    {
                        if (RayTriangle(origin, direction, triangles[t], triangles[t + 1], triangles[t + 2], out float distance) && distance < nearest)
                        {
                            nearest = distance;
                        }
                    }

                    if (nearest < float.MaxValue)
                    {
                        depths.Add(sign * (axis == 2 ? origin.z + direction.z * nearest : origin.x + direction.x * nearest));
                    }
                }
            }

            if (depths.Count == 0)
            {
                return 0f;
            }

            depths.Sort();
            return depths[Mathf.Min(depths.Count - 1, Mathf.FloorToInt(depths.Count * Percentile))];
        }

        /// <summary>
        /// The shoulder block: the pauldrons, rigid armour that is part of the body (the user's pick, 2026-11-02). The rig skins a
        /// pauldron half to the shoulder (clavicle) bone and half to the upper arm (<c>rigidify_armor</c>), and only its back part is
        /// clavicle-rigid: measuring just the triangles that carry the clavicle puts the block wholly behind the body's axis
        /// (heavy oni: front -0.22, back 0.35, half width 0.51) and misses the plate over the shoulder. So the plates are taken as the
        /// triangles whose three corners are skinned mostly (the bone with the largest weight) to a shoulder (clavicle) bone or to an
        /// upper-arm bone, and all lie at or above the shoulder joint, the upper-arm bone's own height (an anatomical landmark of the
        /// model, no tuned cutoff). Everything below the joint is the arm, left to the limb solver. A model whose shoulders stay inside
        /// its capsule (the survivor, the Stalker) simply measures a block that gives no collider (<see cref="BodySpec.HasShoulders"/>).
        /// Extents like <see cref="MeasureArmour"/>: rays cast square onto the block from far outside over a
        /// <see cref="ArmourGrid"/> x <see cref="ArmourGrid"/> grid, each keeping its first hit, 80th percentile. <b>ShoulderFront/Back</b>
        /// are how far the plates lie ahead of / behind the model root's vertical axis (negative when all lie on the other side),
        /// <b>ShoulderHalfWidth</b> the farther side's distance from the axis, and <b>ShoulderBottom/Top</b> the heights above the
        /// feet, from rays up from below and down from above.
        /// </summary>
        private static void MeasureShoulders(GameObject instance, Animator animator, ref BodyMeasurement result)
        {
            var clavicles = new List<Transform>
            {
                animator.GetBoneTransform(HumanBodyBones.LeftShoulder), animator.GetBoneTransform(HumanBodyBones.RightShoulder)
            };
            clavicles.RemoveAll(t => t == null);
            var uppers = new List<Transform>
            {
                animator.GetBoneTransform(HumanBodyBones.LeftUpperArm), animator.GetBoneTransform(HumanBodyBones.RightUpperArm)
            };
            uppers.RemoveAll(t => t == null);
            if (clavicles.Count == 0 || uppers.Count == 0)
            {
                return;
            }

            float jointHeight = 0.5f * (uppers[0].position.y + uppers[uppers.Count - 1].position.y);

            var triangles = new List<Vector3>();
            var baked = new Mesh();
            foreach (SkinnedMeshRenderer skin in instance.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                skin.BakeMesh(baked, true);
                Vector3[] vertices = baked.vertices;
                int[] indices = baked.triangles;
                BoneWeight[] weights = skin.sharedMesh.boneWeights;
                Transform[] bones = skin.bones;
                Matrix4x4 toWorld = skin.transform.localToWorldMatrix;
                var plate = new bool[vertices.Length];
                for (int i = 0; i < vertices.Length; i++)
                {
                    BoneWeight w = weights[i];
                    float best = w.weight0;
                    int boneIndex = w.boneIndex0;
                    if (w.weight1 > best) { best = w.weight1; boneIndex = w.boneIndex1; }
                    if (w.weight2 > best) { best = w.weight2; boneIndex = w.boneIndex2; }
                    if (w.weight3 > best) { best = w.weight3; boneIndex = w.boneIndex3; }
                    Transform bone = bones[boneIndex];
                    bool onShoulder = clavicles.Contains(bone) || uppers.Contains(bone);
                    plate[i] = onShoulder && toWorld.MultiplyPoint3x4(vertices[i]).y >= jointHeight;
                }

                for (int i = 0; i + 2 < indices.Length; i += 3)
                {
                    if (plate[indices[i]] && plate[indices[i + 1]] && plate[indices[i + 2]])
                    {
                        triangles.Add(toWorld.MultiplyPoint3x4(vertices[indices[i]]));
                        triangles.Add(toWorld.MultiplyPoint3x4(vertices[indices[i + 1]]));
                        triangles.Add(toWorld.MultiplyPoint3x4(vertices[indices[i + 2]]));
                    }
                }
            }

            Object.DestroyImmediate(baked);
            if (triangles.Count == 0)
            {
                return;
            }

            // The bounds of the plates only place the ray grids; the extents come from the rays.
            Bounds bounds = new Bounds(triangles[0], Vector3.zero);
            foreach (Vector3 corner in triangles)
            {
                bounds.Encapsulate(corner);
            }

            float reachX = Mathf.Max(Mathf.Abs(bounds.min.x), Mathf.Abs(bounds.max.x));
            float front = PlateDepth(triangles, 2, +1f, -reachX, reachX, bounds.min.y, bounds.max.y);
            float back = PlateDepth(triangles, 2, -1f, -reachX, reachX, bounds.min.y, bounds.max.y);
            float zLow = Mathf.Min(bounds.min.z, -back);
            float zHigh = Mathf.Max(bounds.max.z, front);
            float right = PlateDepth(triangles, 0, +1f, bounds.min.y, bounds.max.y, zLow, zHigh);
            float left = PlateDepth(triangles, 0, -1f, bounds.min.y, bounds.max.y, zLow, zHigh);
            float top = PlateDepth(triangles, 1, +1f, -reachX, reachX, zLow, zHigh);
            float bottom = -PlateDepth(triangles, 1, -1f, -reachX, reachX, zLow, zHigh);
            result.ShoulderFront = front;
            result.ShoulderBack = back;
            result.ShoulderHalfWidth = Mathf.Max(right, left);
            result.ShoulderBottom = bottom;
            result.ShoulderTop = top;
        }

        /// <summary>
        /// The lower-body block: the boots and greaves, rigid armour that is part of the body (the user's pick, 2026-11-02, "加下半身塊").
        /// The legs stand straight under the hips, but the boots and greaves of the heavy onis reach far past the narrow stance the capsule
        /// covers. The skin taken is every triangle whose three corners are skinned mostly (the bone with the largest weight) to a leg bone:
        /// UpperLeg, LowerLeg, Foot or Toes of either side. Extents like <see cref="MeasureShoulders"/>: rays cast square onto the leg skin
        /// from far outside, each keeping its first hit, 80th percentile. <b>LegBottom</b> is not the floor: a box down to the floor would
        /// drag on it and block the step-up, so the block starts at <see cref="RigidCharacter.MaxStep"/> (the highest edge a body steps
        /// onto; below that the feet stay the solver's). <b>LegTop</b>: the top of the leg skin from rays down from above (80th percentile).
        /// <b>LegFront/Back/HalfWidth</b> are measured on the leg skin between LegBottom and LegTop (the rest pose has no stride swing).
        /// </summary>
        private static void MeasureLegs(GameObject instance, Animator animator, ref BodyMeasurement result)
        {
            var legs = new List<Transform>();
            foreach (HumanBodyBones id in new[]
            {
                HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes,
                HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, HumanBodyBones.RightToes
            })
            {
                Transform bone = animator.GetBoneTransform(id);
                if (bone != null)
                {
                    legs.Add(bone);
                }
            }

            if (legs.Count == 0)
            {
                return;
            }

            var triangles = new List<Vector3>();
            var baked = new Mesh();
            foreach (SkinnedMeshRenderer skin in instance.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                skin.BakeMesh(baked, true);
                Vector3[] vertices = baked.vertices;
                int[] indices = baked.triangles;
                BoneWeight[] weights = skin.sharedMesh.boneWeights;
                Transform[] bones = skin.bones;
                Matrix4x4 toWorld = skin.transform.localToWorldMatrix;
                var leg = new bool[vertices.Length];
                for (int i = 0; i < vertices.Length; i++)
                {
                    BoneWeight w = weights[i];
                    float best = w.weight0;
                    int boneIndex = w.boneIndex0;
                    if (w.weight1 > best) { best = w.weight1; boneIndex = w.boneIndex1; }
                    if (w.weight2 > best) { best = w.weight2; boneIndex = w.boneIndex2; }
                    if (w.weight3 > best) { best = w.weight3; boneIndex = w.boneIndex3; }
                    leg[i] = legs.Contains(bones[boneIndex]);
                }

                for (int i = 0; i + 2 < indices.Length; i += 3)
                {
                    if (leg[indices[i]] && leg[indices[i + 1]] && leg[indices[i + 2]])
                    {
                        triangles.Add(toWorld.MultiplyPoint3x4(vertices[indices[i]]));
                        triangles.Add(toWorld.MultiplyPoint3x4(vertices[indices[i + 1]]));
                        triangles.Add(toWorld.MultiplyPoint3x4(vertices[indices[i + 2]]));
                    }
                }
            }

            Object.DestroyImmediate(baked);
            if (triangles.Count == 0)
            {
                return;
            }

            Bounds bounds = new Bounds(triangles[0], Vector3.zero);
            foreach (Vector3 corner in triangles)
            {
                bounds.Encapsulate(corner);
            }

            float reachX = Mathf.Max(Mathf.Abs(bounds.min.x), Mathf.Abs(bounds.max.x));
            float zLow = bounds.min.z;
            float zHigh = bounds.max.z;
            float bottom = RigidCharacter.MaxStep;
            float top = PlateDepth(triangles, 1, +1f, -reachX, reachX, zLow, zHigh);
            if (top <= bottom)
            {
                return;
            }

            float front = PlateDepth(triangles, 2, +1f, -reachX, reachX, bottom, top);
            float back = PlateDepth(triangles, 2, -1f, -reachX, reachX, bottom, top);
            float right = PlateDepth(triangles, 0, +1f, bottom, top, Mathf.Min(zLow, -back), Mathf.Max(zHigh, front));
            float left = PlateDepth(triangles, 0, -1f, bottom, top, Mathf.Min(zLow, -back), Mathf.Max(zHigh, front));
            result.LegFront = front;
            result.LegBack = back;
            result.LegHalfWidth = Mathf.Max(right, left);
            result.LegBottom = bottom;
            result.LegTop = top;
        }

        /// <summary>
        /// As <see cref="BlockDepth"/> for any axis (0 x, 1 y, 2 z): the 80th percentile of the signed distance along
        /// <paramref name="axis"/> in direction <paramref name="sign"/> to the first surface met by rays cast from 5 m out, over
        /// a grid across [<paramref name="a0"/>, <paramref name="a1"/>] and [<paramref name="b0"/>, <paramref name="b1"/>] (the
        /// other two axes in x, y, z order).
        /// </summary>
        private static float PlateDepth(List<Vector3> triangles, int axis, float sign, float a0, float a1, float b0, float b1)
        {
            var depths = new List<float>();
            Vector3 direction = Vector3.zero;
            direction[axis] = -sign;
            int first = axis == 0 ? 1 : 0;
            int second = axis == 2 ? 1 : 2;
            for (int i = 0; i < ArmourGrid; i++)
            {
                for (int j = 0; j < ArmourGrid; j++)
                {
                    Vector3 origin = Vector3.zero;
                    origin[first] = Mathf.Lerp(a0, a1, (i + 0.5f) / ArmourGrid);
                    origin[second] = Mathf.Lerp(b0, b1, (j + 0.5f) / ArmourGrid);
                    origin[axis] = sign * 5f;
                    float nearest = float.MaxValue;
                    for (int t = 0; t + 2 < triangles.Count; t += 3)
                    {
                        if (RayTriangle(origin, direction, triangles[t], triangles[t + 1], triangles[t + 2], out float distance) && distance < nearest)
                        {
                            nearest = distance;
                        }
                    }

                    if (nearest < float.MaxValue)
                    {
                        depths.Add(sign * (origin[axis] + direction[axis] * nearest));
                    }
                }
            }

            if (depths.Count == 0)
            {
                return 0f;
            }

            depths.Sort();
            return depths[Mathf.Min(depths.Count - 1, Mathf.FloorToInt(depths.Count * Percentile))];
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
