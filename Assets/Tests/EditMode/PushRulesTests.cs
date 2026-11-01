using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests.EditMode
{
    [TestFixture]
    public class PushRulesTests
    {
        private static readonly Planar AlongX = new Planar(1f, 0f);

        [Test]
        public void OnePlayerCannotShiftTheGasCylinderArray()
        {
            Assert.IsFalse(PushRules.CanShift(420f, PropCatalog.For(PropKind.GasCylinder)));
            Assert.IsTrue(PushRules.CanShift(900f, PropCatalog.For(PropKind.GasCylinder)));
        }

        [Test]
        public void TwoPlayersToppleTheArrayWithASteadyPush()
        {
            PhysicalPropSpec array = PropCatalog.For(PropKind.GasCylinder);
            Assert.IsTrue(TipRules.SteadyPushTopples(array, 840f, 1.41f, AlongX));
            Assert.IsFalse(TipRules.SteadyPushTopples(array, 420f, 1.41f, AlongX));
        }

        [Test]
        public void APlayerCanDragTheSingleCylinderButNotLiftIt()
        {
            PhysicalPropSpec single = PropCatalog.For(PropKind.SingleCylinder);
            Assert.IsTrue(PushRules.CanShift(420f, single));
            Assert.IsFalse(PushRules.CanLift(BodySpec.Player(), single));
        }

        [Test]
        public void APlayerLiftsTheSmallCrate()
        {
            PhysicalPropSpec crate = PropCatalog.For(PropKind.SmallCrate);
            Assert.IsTrue(PushRules.CanLift(BodySpec.Player(), crate));
        }

        [Test]
        public void BoltedDownPropsCannotBeShiftedOrLifted()
        {
            PhysicalPropSpec crate = PropCatalog.For(PropKind.Crate);
            Assert.IsFalse(PushRules.CanShift(10000f, crate));
            Assert.IsFalse(PushRules.CanLift(BodySpec.Player(), crate));
        }

        [Test]
        public void ContactForceSharesTheAcceleration()
        {
            PhysicalPropSpec crate = PropCatalog.For(PropKind.SmallCrate);
            float f = 0.5f * 15f * TipRules.Gravity;
            float expected = f + 15f * (420f - f) / 85f;
            Assert.AreEqual(expected, PushRules.ContactForce(420f, 70f, crate), 0.5f);
            Assert.AreEqual(420f, PushRules.ContactForce(420f, 70f, PropCatalog.For(PropKind.GasCylinder)), 1e-3f);
        }

        private static PhysicalPropSpec LooseProp(float kilos) =>
            new PhysicalPropSpec { Kind = PropKind.SmallCrate, HalfX = 0.25f, HalfZ = 0.2f, Height = 0.4f, Mass = kilos, Friction = 0.5f };

        [Test]
        public void AHumanHoldsTwentyFiveKilos()
        {
            // HoldForce 245 N = 24.98 kg of weight at g 9.81: 24.9 kg is held, 25.1 kg is not.
            Assert.IsTrue(PushRules.CanLift(BodySpec.Player(), LooseProp(24.9f)));
            Assert.IsFalse(PushRules.CanLift(BodySpec.Player(), LooseProp(25.1f)));
        }

        [Test]
        public void TheCrateIsLiftedTheCylinderIsNot()
        {
            Assert.IsTrue(PushRules.CanLift(BodySpec.Player(), PropCatalog.For(PropKind.SmallCrate)));
            Assert.IsFalse(PushRules.CanLift(BodySpec.Player(), PropCatalog.For(PropKind.SingleCylinder)));
        }
    }
}
