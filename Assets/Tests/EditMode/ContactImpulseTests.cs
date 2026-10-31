using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests.EditMode
{
    [TestFixture]
    public class ContactImpulseTests
    {
        const float Tol = 0.02f;

        sealed class Bolted : IPhysicalProperties
        {
            public float Mass => 600f;
            public float Restitution => 0.2f;
            public bool Anchored => true;
        }

        static readonly Planar Forward = new Planar(0f, 1f);

        [Test]
        public void ABreakerChargingAStandingPlayerThrowsThePlayerBack()
        {
            ImpulseResult r = ContactImpulse.Resolve(new Planar(0f, 4.15f), BodySpec.Breaker(), new Planar(0f, 0f), BodySpec.Player(), Forward);
            Assert.AreEqual(3.78f, r.DeltaB.Z, Tol);
            Assert.AreEqual(-1.20f, r.DeltaA.Z, Tol);
        }

        [Test]
        public void ASprintingPlayerKnocksAStalkerBack()
        {
            ImpulseResult r = ContactImpulse.Resolve(new Planar(0f, 7.2f), BodySpec.Player(), new Planar(0f, 0f), BodySpec.Stalker(), Forward);
            Assert.AreEqual(-4.16f, r.DeltaA.Z, Tol);
            Assert.AreEqual(4.48f, r.DeltaB.Z, Tol);
        }

        [Test]
        public void ASprintingPlayerBarelyMovesABreaker()
        {
            ImpulseResult r = ContactImpulse.Resolve(new Planar(0f, 7.2f), BodySpec.Player(), new Planar(0f, 0f), BodySpec.Breaker(), Forward);
            Assert.AreEqual(-6.55f, r.DeltaA.Z, Tol);
            Assert.AreEqual(2.09f, r.DeltaB.Z, Tol);
        }

        [Test]
        public void SeparatingBodiesExchangeNothing()
        {
            ImpulseResult r = ContactImpulse.Resolve(new Planar(0f, 1f), BodySpec.Player(), new Planar(0f, 3f), BodySpec.Oni(), Forward);
            Assert.AreEqual(0f, r.Impulse);
            Assert.AreEqual(0f, r.DeltaA.Z);
            Assert.AreEqual(0f, r.DeltaB.Z);
        }

        [Test]
        public void AnAnchoredBodyTakesNothingAndReflectsTheOther()
        {
            ImpulseResult r = ContactImpulse.Resolve(new Planar(0f, 5f), BodySpec.Player(), new Planar(0f, 0f), new Bolted(), Forward);
            Assert.AreEqual(0f, r.DeltaB.X);
            Assert.AreEqual(0f, r.DeltaB.Z);
            Assert.AreEqual(-(1f + 0.2f) * 5f, r.DeltaA.Z, 1e-4f);
        }

        [Test]
        public void CoincidentBodiesExchangeNothing()
        {
            ImpulseResult r = ContactImpulse.Resolve(new Planar(0f, 5f), BodySpec.Player(), new Planar(0f, 0f), BodySpec.Oni(), new Planar(0f, 0f));
            Assert.AreEqual(0f, r.Impulse);
            Assert.IsFalse(float.IsNaN(r.DeltaA.Z) || float.IsNaN(r.DeltaB.Z));
            Assert.AreEqual(0f, r.DeltaA.Z);
            Assert.AreEqual(0f, r.DeltaB.Z);
        }
    }
}
