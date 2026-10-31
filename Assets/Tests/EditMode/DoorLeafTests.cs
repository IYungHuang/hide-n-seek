using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests.EditMode
{
    [TestFixture]
    public class DoorLeafTests
    {
        private static readonly DoorLeafSpec Leaf = new DoorLeafSpec { Width = 0.9f };

        // A body square to the middle of a double door touches both leaves 0.9 m from their hinges.
        private static DoorKick Middle(BodySpec body, float speed) => DoorLeaf.Kick(body, speed, Leaf, 0.9f, 0.9f, true, true);

        [Test]
        public void LeafInertia()
        {
            Assert.AreEqual(13.5f, DoorLeaf.Inertia(Leaf), 1e-3f);
        }

        [Test]
        public void KickNumbers()
        {
            Expect(BodySpec.Player(), 2.8f, 0.90f, 121f);
            Expect(BodySpec.Player(), 4.6f, 1.48f, 198f);
            Expect(BodySpec.Player(), 7.2f, 2.32f, 311f);
            Expect(BodySpec.Breaker(), 4.15f, 0.55f, 229f);
        }

        private static void Expect(BodySpec body, float speed, float loss, float degrees)
        {
            DoorKick kick = Middle(body, speed);
            Assert.AreEqual(loss, kick.Impulse / body.Mass, 0.03f, "speed lost at " + speed);
            Assert.AreEqual(degrees, kick.OpenDegreesPerSecond, 2f, "opening speed at " + speed);
        }

        [Test]
        public void KickNeverPushesBackOrAddsSpeed()
        {
            BodySpec body = BodySpec.Player();
            foreach (float speed in new[] { 0f, -3f, 1e-6f, 1f, 7.2f, 20f })
            {
                DoorKick kick = Middle(body, speed);
                Assert.GreaterOrEqual(kick.Impulse, 0f, "impulse at " + speed);
                Assert.LessOrEqual(kick.Impulse / body.Mass, System.Math.Max(0f, speed) + 1e-6f, "loss at " + speed);
                Assert.GreaterOrEqual(kick.OpenDegreesPerSecond, 0f);
            }
        }

        [Test]
        public void OneLeafTouchedHasHalfTheEffectiveMass()
        {
            Assert.AreEqual(DoorLeaf.EffectiveMass(Leaf, 0.9f) * 2f, DoorLeaf.EffectiveMass(Leaf, 0.9f) + DoorLeaf.EffectiveMass(Leaf, 0.9f), 1e-4f);
            DoorKick both = Middle(BodySpec.Player(), 2.8f);
            DoorKick one = DoorLeaf.Kick(BodySpec.Player(), 2.8f, Leaf, 0.9f, 0.9f, true, false);
            Assert.Less(one.Impulse, both.Impulse, "half the mass to move, so less is given up");
            Assert.AreEqual(16.67f, DoorLeaf.EffectiveMass(Leaf, 0.9f), 0.01f);
        }

        [Test]
        public void OpenSpeedDecaysWithHingeDamping()
        {
            Assert.AreEqual(200f, DoorLeaf.DecayedOpenSpeed(200f, 2.5f, 0f), 1e-3f);
            Assert.AreEqual(200f * 0.2865f, DoorLeaf.DecayedOpenSpeed(200f, 2.5f, 0.5f), 0.1f);
            Assert.Less(DoorLeaf.DecayedOpenSpeed(200f, 2.5f, 2f), DoorLeaf.DecayedOpenSpeed(200f, 2.5f, 1f));
            Assert.AreEqual(200f, DoorLeaf.DecayedOpenSpeed(200f, 2.5f, -1f), 1e-3f, "no negative time");
        }

        [Test]
        public void TheDefinitionBuildsItsLeafFromTheOpening()
        {
            var def = new DoorDefinition { OpeningWidth = 2.0f };
            Assert.AreEqual(1.0f, def.Leaf.Width, 1e-4f);
            Assert.AreEqual(50f, def.Leaf.Mass);
            Assert.AreEqual(2.5f, def.HingeDamping);
        }
    }
}
