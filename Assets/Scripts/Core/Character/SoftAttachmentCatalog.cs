using System;
using System.Collections.Generic;

namespace HideNSeek.Core
{
    /// <summary>Identifier for every standalone soft-body object in the library.</summary>
    public enum SoftObjectId
    {
        SurvivorCape,
        TatteredCloak,
        ArmourWaistcloth,
        Whip,
        Tentacle,
        MetalChain
    }

    /// <summary>Runtime driver component used by a soft-body object.</summary>
    public enum SoftDriverKind
    {
        SpringCloth,
        ActiveChain
    }

    /// <summary>Standard character socket bone targets (or <see cref="Custom"/> by bone name).</summary>
    public enum SoftSocketBone
    {
        Custom,
        Chest,
        UpperChest,
        Spine,
        Hips,
        Neck,
        LeftShoulder,
        RightShoulder,
        LeftHand,
        RightHand
    }

    /// <summary>Pure-data descriptor mapping a <see cref="SoftObjectId"/> to its Resources paths and defaults.</summary>
    public readonly struct SoftObjectDescriptor
    {
        public readonly SoftObjectId Id;
        public readonly string ModelResource;
        public readonly string MaterialResource;
        public readonly SoftDriverKind DriverKind;
        public readonly SoftMaterialKind DefaultMaterial;
        public readonly SoftSocketBone DefaultSocket;

        public SoftObjectDescriptor(
            SoftObjectId id,
            string modelResource,
            string materialResource,
            SoftDriverKind driverKind,
            SoftMaterialKind defaultMaterial,
            SoftSocketBone defaultSocket)
        {
            Id = id;
            ModelResource = modelResource;
            MaterialResource = materialResource;
            DriverKind = driverKind;
            DefaultMaterial = defaultMaterial;
            DefaultSocket = defaultSocket;
        }
    }

    /// <summary>Pure-data slot transform and slither parameters for a multi-tentacle boss cluster.</summary>
    public readonly struct SoftClusterSlot
    {
        public readonly float LocalPosX;
        public readonly float LocalPosY;
        public readonly float LocalPosZ;
        public readonly float LocalPitchDeg;
        public readonly float LocalYawDeg;
        public readonly float LocalRollDeg;
        public readonly float Scale;
        public readonly float SlitherPhaseOffset;
        public readonly float SlitherFrequency;

        public SoftClusterSlot(
            float localPosX,
            float localPosY,
            float localPosZ,
            float localPitchDeg,
            float localYawDeg,
            float localRollDeg,
            float scale,
            float slitherPhaseOffset,
            float slitherFrequency)
        {
            LocalPosX = localPosX;
            LocalPosY = localPosY;
            LocalPosZ = localPosZ;
            LocalPitchDeg = localPitchDeg;
            LocalYawDeg = localYawDeg;
            LocalRollDeg = localRollDeg;
            Scale = scale;
            SlitherPhaseOffset = slitherPhaseOffset;
            SlitherFrequency = slitherFrequency;
        }
    }

    /// <summary>Catalog of all standalone soft-body objects available for optional character mounting.</summary>
    public static class SoftAttachmentCatalog
    {
        private static readonly SoftObjectDescriptor[] Entries =
        {
            new SoftObjectDescriptor(
                SoftObjectId.SurvivorCape,
                "Characters/SurvivorCape",
                "Characters/Mat_SurvivorCape",
                SoftDriverKind.SpringCloth,
                SoftMaterialKind.HeavyCanvas,
                SoftSocketBone.UpperChest),

            new SoftObjectDescriptor(
                SoftObjectId.TatteredCloak,
                "SoftObjects/TatteredCloak",
                "SoftObjects/Mat_TatteredCloak",
                SoftDriverKind.SpringCloth,
                SoftMaterialKind.ThinCloth,
                SoftSocketBone.UpperChest),

            new SoftObjectDescriptor(
                SoftObjectId.ArmourWaistcloth,
                "SoftObjects/ArmourWaistcloth",
                "SoftObjects/Mat_ArmourWaistcloth",
                SoftDriverKind.SpringCloth,
                SoftMaterialKind.Leather,
                SoftSocketBone.Hips),

            new SoftObjectDescriptor(
                SoftObjectId.Whip,
                "SoftObjects/Whip",
                "SoftObjects/Mat_Whip",
                SoftDriverKind.ActiveChain,
                SoftMaterialKind.RubberWhip,
                SoftSocketBone.RightHand),

            new SoftObjectDescriptor(
                SoftObjectId.Tentacle,
                "SoftObjects/Tentacle",
                "SoftObjects/Mat_Tentacle",
                SoftDriverKind.ActiveChain,
                SoftMaterialKind.RubberWhip,
                SoftSocketBone.Chest),

            new SoftObjectDescriptor(
                SoftObjectId.MetalChain,
                "SoftObjects/MetalChain",
                "SoftObjects/Mat_MetalChain",
                SoftDriverKind.ActiveChain,
                SoftMaterialKind.MetalChain,
                SoftSocketBone.RightHand)
        };

        public static IReadOnlyList<SoftObjectDescriptor> All => Entries;

        public static SoftObjectDescriptor Get(SoftObjectId id)
        {
            for (int i = 0; i < Entries.Length; i++)
            {
                if (Entries[i].Id == id)
                {
                    return Entries[i];
                }
            }

            return Entries[0];
        }

        /// <summary>
        /// Computes a symmetric, staggered back-arc fan of tentacle mount slots with out-of-phase slither parameters
        /// so multi-tentacle boss prototypes move organically instead of in unison.
        /// </summary>
        public static SoftClusterSlot[] BuildTentacleFanLayout(
            int count,
            float arcSpanDeg = 140f,
            float basePitchDeg = -18f,
            float radiusMeters = 0.18f,
            float verticalSpreadMeters = 0.14f,
            float baseFrequency = 2.2f)
        {
            if (count <= 0)
            {
                return Array.Empty<SoftClusterSlot>();
            }

            var slots = new SoftClusterSlot[count];
            const float degToRad = (float)(Math.PI / 180.0);

            for (int i = 0; i < count; i++)
            {
                float t = count == 1 ? 0.5f : i / (float)(count - 1);
                float yawDeg = (t - 0.5f) * arcSpanDeg;
                float yawRad = yawDeg * degToRad;

                float x = (float)Math.Sin(yawRad) * radiusMeters;
                float z = -(float)Math.Cos(yawRad) * radiusMeters * 0.45f;
                float y = count >= 4 ? ((i % 2 == 0) ? 0.5f : -0.5f) * verticalSpreadMeters : 0f;

                float localYaw = 180f + yawDeg;
                float localPitch = basePitchDeg + ((i % 2 == 0) ? -10f : 8f);
                float centerProximity = 1f - Math.Abs(t - 0.5f) * 2f; // 0 at outer edges, 1 at center
                float scale = 0.90f + 0.18f * centerProximity;
                float phaseOffset = i * (2f * (float)Math.PI / count) + (i % 2) * 0.7f;
                float frequency = baseFrequency * (0.88f + 0.24f * (((i * 37) % 10) / 9f));

                slots[i] = new SoftClusterSlot(
                    x, y, z,
                    localPitch, localYaw, 0f,
                    scale,
                    phaseOffset,
                    frequency);
            }

            return slots;
        }
    }
}
