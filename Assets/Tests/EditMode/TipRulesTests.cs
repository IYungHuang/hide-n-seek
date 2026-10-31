using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests.EditMode
{
    [TestFixture]
    public class TipRulesTests
    {
        // The hit lands along the 0.88 m depth (local z), at the body's shoulder or the prop's top, whichever is lower.
        static readonly Planar Depth = new Planar(0f, 1f);

        static float HitHeight(PhysicalPropSpec prop, BodySpec body) => System.Math.Min(body.ShoulderHeight, prop.Height);

        static PhysicalPropSpec Gas(float mass)
        {
            PhysicalPropSpec src = PropCatalog.For(PropKind.GasCylinder);
            return new PhysicalPropSpec
            {
                Kind = src.Kind, HalfX = src.HalfX, HalfZ = src.HalfZ, Height = src.Height, Mass = mass,
                CenterOfMassHeight = src.CenterOfMassHeight, Friction = src.Friction, Restitution = src.Restitution,
                Anchored = false
            };
        }

        static TipOutcome Hit(PhysicalPropSpec prop, BodySpec body, float speed, Planar direction) =>
            TipRules.Predict(prop, body, speed, HitHeight(prop, body), direction);

        [Test]
        public void TheTwoHundredKilogramArrayFollowsTheSpecTableAtShoulderHeight()
        {
            PhysicalPropSpec gas = Gas(200f);
            Assert.AreEqual(TipOutcome.Stays, Hit(gas, BodySpec.Player(), 2.8f, Depth), "walk rocks");
            Assert.AreEqual(TipOutcome.Topples, Hit(gas, BodySpec.Player(), 4.6f, Depth), "run");
            Assert.AreEqual(TipOutcome.Topples, Hit(gas, BodySpec.Player(), 7.2f, Depth), "sprint");
            Assert.AreEqual(TipOutcome.Topples, Hit(gas, BodySpec.Stalker(), 4.85f, Depth), "stalker");
            Assert.AreEqual(TipOutcome.Topples, Hit(gas, BodySpec.Breaker(), 4.15f, Depth), "breaker");
        }

        [Test]
        public void ThreeHundredKilogramsOnlyFallsToASprintOrABreaker()
        {
            PhysicalPropSpec gas = Gas(300f);
            Assert.AreNotEqual(TipOutcome.Topples, Hit(gas, BodySpec.Player(), 2.8f, Depth));
            Assert.AreNotEqual(TipOutcome.Topples, Hit(gas, BodySpec.Player(), 4.6f, Depth));
            Assert.AreEqual(TipOutcome.Topples, Hit(gas, BodySpec.Player(), 7.2f, Depth));
            Assert.AreEqual(TipOutcome.Topples, Hit(gas, BodySpec.Breaker(), 4.15f, Depth));
        }

        [Test]
        public void AnOffAxisHitHasALongerLeverToLiftOver()
        {
            PhysicalPropSpec gas = Gas(200f);
            Planar diagonal = new Planar(1f, 1f);
            Assert.AreEqual(TipOutcome.Topples, Hit(gas, BodySpec.Player(), 4.6f, Depth));
            Assert.AreNotEqual(TipOutcome.Topples, Hit(gas, BodySpec.Player(), 4.6f, diagonal), "45 degrees: the far corner is further out");
            Assert.AreEqual(TipOutcome.Topples, Hit(gas, BodySpec.Breaker(), 4.15f, diagonal), "a Breaker still tips it");
            Assert.AreEqual(0.7f, TipRules.SupportDistance(gas, 0.7071f, 0.7071f), 0.01f);
        }

        [Test]
        public void ANarrowTallPropTopplesFromAWalk()
        {
            PhysicalPropSpec pole = new PhysicalPropSpec { HalfX = 0.15f, HalfZ = 0.15f, Height = 1.8f, Mass = 60f, CenterOfMassHeight = 0.9f, Friction = 0.5f, Restitution = 0.3f };
            Assert.AreEqual(TipOutcome.Topples, Hit(pole, BodySpec.Player(), 2.8f, Depth));
        }

        [Test]
        public void AWideLowPropOnlySlides()
        {
            PhysicalPropSpec slab = new PhysicalPropSpec { HalfX = 0.8f, HalfZ = 0.8f, Height = 0.6f, Mass = 100f, CenterOfMassHeight = 0.3f, Friction = 0.45f, Restitution = 0.3f };
            Assert.AreEqual(TipOutcome.Slides, Hit(slab, BodySpec.Player(), 2.8f, Depth));
            Assert.AreEqual(0.6f, HitHeight(slab, BodySpec.Player()), "the hit lands on its top edge");
        }

        [Test]
        public void ThePivotInertiaOverrideIsUsed()
        {
            PhysicalPropSpec gas = Gas(200f);
            Assert.AreEqual(TipOutcome.Topples, Hit(gas, BodySpec.Player(), 4.6f, Depth));
            PhysicalPropSpec heavy = Gas(200f);
            heavy.PivotInertia = 5000f;
            Assert.AreNotEqual(TipOutcome.Topples, Hit(heavy, BodySpec.Player(), 4.6f, Depth), "a far larger inertia resists the same hit");
            Assert.AreEqual(5000f, TipRules.PivotInertia(heavy, 0f, 1f));
            Assert.AreEqual(292.3f, TipRules.PivotInertia(gas, 0f, 1f), 0.5f, "uniform box: m ((2b)^2 + H^2) / 3");
        }

        [Test]
        public void ASteadyPushOfOnePlayerNeitherTipsNorSlidesTheArray()
        {
            PhysicalPropSpec gas = PropCatalog.For(PropKind.GasCylinder);
            Assert.IsFalse(TipRules.SteadyPushTopples(gas, 420f, 1.2f, Depth));
            Assert.IsFalse(TipRules.SteadyPushSlides(gas, 420f));
            Assert.IsTrue(TipRules.SteadyPushSlides(gas, 900f));
            Assert.IsTrue(TipRules.SteadyPushTopples(gas, 840f, 1.2f, Depth), "two players together");
        }
    }
}
