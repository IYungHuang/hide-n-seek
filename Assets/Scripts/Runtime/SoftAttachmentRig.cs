using System;
using System.Collections.Generic;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    [Serializable]
    public struct SoftAttachmentEntry
    {
        public SoftObjectId ObjectId;
        public SoftSocketBone SocketBone;
        public string CustomBoneName;
        public Vector3 LocalPosition;
        public Vector3 LocalEulerAngles;
        public Vector3 LocalScale;
        public bool OverrideMaterial;
        public SoftMaterialKind MaterialOverride;
        public SoftPhysicsMaterial PhysicsMaterialOverride;
    }

    [CreateAssetMenu(menuName = "Hide-N-Seek/Soft Attachment Profile", fileName = "SoftAttachmentProfile")]
    public sealed class SoftAttachmentProfile : ScriptableObject
    {
        public List<SoftAttachmentEntry> Entries = new List<SoftAttachmentEntry>();
    }

    /// <summary>
    /// Data-driven socket mounter for standalone soft-body objects.
    /// Does not mount anything automatically unless <see cref="AutoApplyOnStart"/> is explicitly enabled
    /// or <see cref="ApplyProfile"/> / <see cref="Mount"/> is called.
    /// </summary>
    public sealed class SoftAttachmentRig : MonoBehaviour
    {
        public SoftAttachmentProfile Profile;
        public bool AutoApplyOnStart = false;

        private readonly List<GameObject> mountedObjects = new List<GameObject>();
        private readonly List<SpringBoneGroup> mountedCloths = new List<SpringBoneGroup>();
        private readonly List<ActiveSoftChain> mountedChains = new List<ActiveSoftChain>();

        public IReadOnlyList<GameObject> MountedObjects => mountedObjects;

        private void Start()
        {
            if (AutoApplyOnStart && Profile != null)
            {
                ApplyProfile(Profile);
            }
        }

        public void ApplyProfile(SoftAttachmentProfile profile)
        {
            UnmountAll();
            Profile = profile;
            if (profile == null || profile.Entries == null)
            {
                return;
            }

            for (int i = 0; i < profile.Entries.Count; i++)
            {
                Mount(profile.Entries[i]);
            }
        }

        public GameObject Mount(SoftAttachmentEntry entry)
        {
            SoftObjectDescriptor desc = SoftAttachmentCatalog.Get(entry.ObjectId);
            Transform socket = ResolveSocketTransform(entry.SocketBone, entry.CustomBoneName);
            SoftMaterialKind matKind = entry.OverrideMaterial ? entry.MaterialOverride : desc.DefaultMaterial;
            Quaternion localRot = Quaternion.Euler(entry.LocalEulerAngles);

            GameObject spawned = null;
            if (desc.DriverKind == SoftDriverKind.SpringCloth)
            {
                SpringBoneGroup cloth = SpringBoneGroup.SpawnStandalone(
                    desc.ModelResource,
                    desc.MaterialResource,
                    socket,
                    matKind,
                    entry.LocalPosition,
                    localRot);
                if (cloth != null)
                {
                    if (entry.PhysicsMaterialOverride != null)
                    {
                        cloth.SetPhysicsMaterial(entry.PhysicsMaterialOverride);
                    }

                    spawned = cloth.gameObject;
                    mountedCloths.Add(cloth);
                }
            }
            else
            {
                ActiveSoftChain chain = ActiveSoftChain.Spawn(
                    desc.ModelResource,
                    desc.MaterialResource,
                    socket,
                    matKind,
                    entry.LocalPosition,
                    localRot);
                if (chain != null)
                {
                    if (entry.PhysicsMaterialOverride != null)
                    {
                        chain.SetPhysicsMaterial(entry.PhysicsMaterialOverride);
                    }

                    spawned = chain.gameObject;
                    mountedChains.Add(chain);
                }
            }

            if (spawned == null)
            {
                return null;
            }

            spawned.transform.localScale = entry.LocalScale.sqrMagnitude > 1e-6f ? entry.LocalScale : Vector3.one;
            mountedObjects.Add(spawned);
            return spawned;
        }

        public void UnmountAll()
        {
            for (int i = 0; i < mountedObjects.Count; i++)
            {
                GameObject obj = mountedObjects[i];
                if (obj != null)
                {
                    if (Application.isPlaying)
                    {
                        Destroy(obj);
                    }
                    else
                    {
                        DestroyImmediate(obj);
                    }
                }
            }

            mountedObjects.Clear();
            mountedCloths.Clear();
            mountedChains.Clear();
        }

        public void SetGlobalWind(Vector3 worldAccel)
        {
            for (int i = 0; i < mountedCloths.Count; i++)
            {
                if (mountedCloths[i] != null)
                {
                    mountedCloths[i].SetExternalWind(worldAccel);
                }
            }
        }

        public void SetFloorY(float floorY)
        {
            for (int i = 0; i < mountedCloths.Count; i++)
            {
                if (mountedCloths[i] != null)
                {
                    mountedCloths[i].SetFloorY(floorY);
                }
            }

            for (int i = 0; i < mountedChains.Count; i++)
            {
                if (mountedChains[i] != null)
                {
                    mountedChains[i].SetFloorY(floorY);
                }
            }
        }

        private Transform ResolveSocketTransform(SoftSocketBone socketBone, string customBoneName)
        {
            if (socketBone != SoftSocketBone.Custom)
            {
                Animator anim = GetComponentInChildren<Animator>();
                if (anim != null && anim.isHuman)
                {
                    Transform humanBone = anim.GetBoneTransform(ToHumanBodyBone(socketBone));
                    if (humanBone != null)
                    {
                        return humanBone;
                    }
                }
            }

            string targetName = socketBone == SoftSocketBone.Custom
                ? customBoneName
                : (!string.IsNullOrEmpty(customBoneName) ? customBoneName : socketBone.ToString());

            if (!string.IsNullOrEmpty(targetName))
            {
                foreach (Transform t in GetComponentsInChildren<Transform>(true))
                {
                    if (string.Equals(t.name, targetName, StringComparison.OrdinalIgnoreCase))
                    {
                        return t;
                    }
                }
            }

            return transform;
        }

        private static HumanBodyBones ToHumanBodyBone(SoftSocketBone socketBone)
        {
            switch (socketBone)
            {
                case SoftSocketBone.Chest: return HumanBodyBones.Chest;
                case SoftSocketBone.UpperChest: return HumanBodyBones.UpperChest;
                case SoftSocketBone.Spine: return HumanBodyBones.Spine;
                case SoftSocketBone.Hips: return HumanBodyBones.Hips;
                case SoftSocketBone.Neck: return HumanBodyBones.Neck;
                case SoftSocketBone.LeftShoulder: return HumanBodyBones.LeftShoulder;
                case SoftSocketBone.RightShoulder: return HumanBodyBones.RightShoulder;
                case SoftSocketBone.LeftHand: return HumanBodyBones.LeftHand;
                case SoftSocketBone.RightHand: return HumanBodyBones.RightHand;
                default: return HumanBodyBones.Hips;
            }
        }
    }
}
