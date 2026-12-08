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
    }
}
