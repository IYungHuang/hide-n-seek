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
    }
}
