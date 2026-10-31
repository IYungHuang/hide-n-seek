using System;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// The eight authored arm poses, baked from <c>ArmPoses.fbx</c> by <c>SurvivorImport</c>: for each pose the local rotation of
    /// every arm, hand and finger bone, by bone name. The model is the same Mixamo rig the poses were authored on, so the
    /// rotations are applied straight onto its bones (Humanoid retargeting moved the shoulders about 0.1 m, so it is not used).
    /// </summary>
    public sealed class ArmPoseSet : ScriptableObject
    {
        public const string ResourceName = "ArmPoseSet";

        [Serializable]
        public struct BoneRotation
        {
            public string Bone;
            public Quaternion Rotation;
        }

        [Serializable]
        public sealed class Pose
        {
            public string Name;
            public BoneRotation[] Bones;
        }

        public Pose[] Poses = new Pose[0];

        public Pose Find(string poseName)
        {
            foreach (Pose pose in Poses)
            {
                if (pose.Name == poseName)
                {
                    return pose;
                }
            }

            return null;
        }
    }
}
