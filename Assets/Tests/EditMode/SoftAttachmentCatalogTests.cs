using System;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;

namespace HideNSeek.Tests
{
    public class SoftAttachmentCatalogTests
    {
        [Test]
        public void EveryCatalogEntryHasLoadableModelAndMaterial()
        {
            Assert.That(SoftAttachmentCatalog.All.Count, Is.EqualTo(6));

            foreach (SoftObjectDescriptor desc in SoftAttachmentCatalog.All)
            {
                GameObject model = Resources.Load<GameObject>(desc.ModelResource);
                Material mat = Resources.Load<Material>(desc.MaterialResource);
                Assert.That(model, Is.Not.Null, $"Missing model resource for {desc.Id}: {desc.ModelResource}");
                Assert.That(mat, Is.Not.Null, $"Missing material resource for {desc.Id}: {desc.MaterialResource}");
            }
        }

        [Test]
        public void AllDefaultSoftPhysicsMaterialAssetsLoadAndMatchCatalog()
        {
            foreach (SoftMaterialKind kind in Enum.GetValues(typeof(SoftMaterialKind)))
            {
                SoftPhysicsMaterial asset = SoftPhysicsMaterial.LoadDefault(kind);
                Assert.That(asset, Is.Not.Null, $"Missing default SoftPhysicsMaterial asset for {kind}");

                SoftMaterialSpec expected = SoftMaterialCatalog.For(kind);
                SoftMaterialSpec actual = asset.ToSpec();
                Assert.That(actual.Kind, Is.EqualTo(expected.Kind));
                Assert.That(actual.GravityScale, Is.EqualTo(expected.GravityScale).Within(1e-4f));
                Assert.That(actual.RootInertiaFollow, Is.EqualTo(expected.RootInertiaFollow).Within(1e-4f));
                Assert.That(actual.AirDrag, Is.EqualTo(expected.AirDrag).Within(1e-4f));
                Assert.That(actual.InternalDamping, Is.EqualTo(expected.InternalDamping).Within(1e-4f));
                Assert.That(actual.CollisionFriction, Is.EqualTo(expected.CollisionFriction).Within(1e-4f));
            }
        }

        [Test]
        public void BuildTentacleFanLayout_CreatesSymmetricStaggeredSlots()
        {
            SoftClusterSlot[] empty = SoftAttachmentCatalog.BuildTentacleFanLayout(0);
            Assert.That(empty.Length, Is.EqualTo(0));

            SoftClusterSlot[] slots = SoftAttachmentCatalog.BuildTentacleFanLayout(6);
            Assert.That(slots.Length, Is.EqualTo(6));

            for (int i = 0; i < slots.Length; i++)
            {
                Assert.That(slots[i].Scale, Is.GreaterThan(0f));
                Assert.That(slots[i].SlitherFrequency, Is.GreaterThan(0f));
            }

            // Symmetric X placement across left/right pairs
            Assert.That(slots[0].LocalPosX + slots[5].LocalPosX, Is.EqualTo(0f).Within(1e-5f));
            Assert.That(slots[1].LocalPosX + slots[4].LocalPosX, Is.EqualTo(0f).Within(1e-5f));
            Assert.That(slots[2].LocalPosX + slots[3].LocalPosX, Is.EqualTo(0f).Within(1e-5f));

            // Out-of-phase slither offsets
            Assert.That(Mathf.Abs(slots[0].SlitherPhaseOffset - slots[1].SlitherPhaseOffset), Is.GreaterThan(0.1f));
            Assert.That(Mathf.Abs(slots[1].SlitherPhaseOffset - slots[2].SlitherPhaseOffset), Is.GreaterThan(0.1f));
        }
    }
}
