using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests.EditMode
{
    [TestFixture]
    public class PhysicalPropertiesTests
    {
        sealed class Bolted : IPhysicalProperties
        {
            public float Mass => 600f;
            public float Restitution => 0.4f;
            public bool Anchored => true;
        }

        [Test]
        public void EveryBodySpecIsAPhysicalBody()
        {
            BodySpec[] specs = { BodySpec.Player(), BodySpec.Oni(), BodySpec.Breaker(), BodySpec.Stalker() };
            foreach (BodySpec spec in specs)
            {
                IPhysicalProperties p = spec;
                Assert.AreEqual(spec.Mass, p.Mass);
                Assert.AreEqual(0.2f, p.Restitution, 1e-6f);
                Assert.IsFalse(p.Anchored);
            }
        }

        [Test]
        public void AnchoredBodiesHaveNoInverseMass()
        {
            Assert.AreEqual(0f, PhysicalMath.InverseMass(new Bolted()));
            Assert.AreEqual(1f / 70f, PhysicalMath.InverseMass(BodySpec.Player()), 1e-6f);
            Assert.AreEqual(0f, PhysicalMath.InverseMass(new BodySpec { Mass = 0f }));
        }

        [Test]
        public void CombinedRestitutionIsTheSmaller()
        {
            var soft = new BodySpec { Restitution = 0.2f };
            var hard = new BodySpec { Restitution = 0.3f };
            Assert.AreEqual(0.2f, PhysicalMath.CombinedRestitution(soft, hard), 1e-6f);
            Assert.AreEqual(0.2f, PhysicalMath.CombinedRestitution(hard, soft), 1e-6f);
        }
    }
}
