using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class SeededRandomTests
    {
        [Test]
        public void SameSeedProducesSameSequence()
        {
            SeededRandom a = new SeededRandom(42);
            SeededRandom b = new SeededRandom(42);
            for (int i = 0; i < 100; i++)
            {
                Assert.AreEqual(a.NextUInt64(), b.NextUInt64());
            }
        }

        [Test]
        public void DifferentSeedsDiverge()
        {
            Assert.AreNotEqual(new SeededRandom(1).NextUInt64(), new SeededRandom(2).NextUInt64());
        }

        [Test]
        public void KnownVectorIsStableAcrossPlatforms()
        {
            // SplitMix64 reference output for seed 0.
            Assert.AreEqual(0xE220A8397B1DCDAFUL, new SeededRandom(0).NextUInt64());
        }

        [Test]
        public void NextIntStaysInRange()
        {
            SeededRandom rng = new SeededRandom(7);
            for (int i = 0; i < 1000; i++)
            {
                int value = rng.NextInt(3, 8);
                Assert.That(value, Is.InRange(3, 7));
            }
        }

        [Test]
        public void NextFloatStaysInUnitRange()
        {
            SeededRandom rng = new SeededRandom(7);
            for (int i = 0; i < 1000; i++)
            {
                Assert.That(rng.NextFloat(), Is.GreaterThanOrEqualTo(0f).And.LessThan(1f));
            }
        }

        [Test]
        public void DerivedStreamsAreIndependentButReproducible()
        {
            Assert.AreEqual(SeededRandom.Derive(5, 1).NextUInt64(), SeededRandom.Derive(5, 1).NextUInt64());
            Assert.AreNotEqual(SeededRandom.Derive(5, 1).NextUInt64(), SeededRandom.Derive(5, 2).NextUInt64());
        }
    }
}
