using System;
using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests.EditMode
{
    [TestFixture]
    public class PropCatalogTests
    {
        [Test]
        public void GasCylinderIsMovableWithTheSpecValues()
        {
            PhysicalPropSpec gas = PropCatalog.For(PropKind.GasCylinder);
            Assert.IsTrue(gas.Movable);
            Assert.IsFalse(gas.Anchored);
            Assert.AreEqual(200f, gas.Mass);
            Assert.AreEqual(0.95f, gas.CenterOfMassHeight);
            Assert.AreEqual(0.45f, gas.Friction);
            Assert.AreEqual(0.3f, gas.Restitution);
            Assert.AreEqual(PropShapes.GasCylinderHalfX, gas.HalfX);
            Assert.AreEqual(PropShapes.GasCylinderHalfZ, gas.HalfZ);
            Assert.AreEqual(PropShapes.GasCylinderHeight, gas.Height);
        }

        [Test]
        public void RoboticArmIsAnchored600()
        {
            PhysicalPropSpec arm = PropCatalog.For(PropKind.RoboticArm);
            Assert.IsTrue(arm.Anchored);
            Assert.IsFalse(arm.Movable);
            Assert.AreEqual(600f, arm.Mass);
            Assert.AreEqual(0.4f, arm.Restitution);
            Assert.AreEqual(PropShapes.RoboticArmHalfX, arm.HalfX);
            Assert.AreEqual(PropShapes.RoboticArmHeight, arm.Height);
        }

        [Test]
        public void TheOtherPropsAreAnchored()
        {
            Assert.IsTrue(PropCatalog.For(PropKind.Crate).Anchored);
            Assert.IsTrue(PropCatalog.For(PropKind.Pillar).Anchored);
            Assert.IsTrue(PropCatalog.For(PropKind.LowPassage).Anchored);
        }

        [Test]
        public void EveryKindHasAnEntry()
        {
            foreach (PropKind kind in Enum.GetValues(typeof(PropKind)))
            {
                PhysicalPropSpec spec = PropCatalog.For(kind);
                Assert.IsNotNull(spec, kind.ToString());
                Assert.AreEqual(kind, spec.Kind);
                Assert.Greater(spec.Mass, 0f, kind.ToString());
            }
        }

        [Test]
        public void TheLooseProps()
        {
            PhysicalPropSpec single = PropCatalog.For(PropKind.SingleCylinder);
            Assert.IsTrue(single.Movable);
            Assert.AreEqual(70f, single.Mass);
            Assert.AreEqual(0.70f, single.CenterOfMassHeight);
            Assert.AreEqual(0.02f, single.RollingResistance);
            PhysicalPropSpec crate = PropCatalog.For(PropKind.SmallCrate);
            Assert.IsTrue(crate.Movable);
            Assert.AreEqual(15f, crate.Mass);
            Assert.AreEqual(0.20f, crate.CenterOfMassHeight);
            Assert.AreEqual(0f, crate.RollingResistance);
        }

        [Test]
        public void GasCylinderToppledReach()
        {
            Assert.AreEqual(0.55f + 1.90f, PropCatalog.For(PropKind.GasCylinder).ToppledReach, 1e-4f);
        }
    }
}
