using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class BlastRulesTests
    {
        [Test]
        public void TheImpulseFallsInAStraightLineToNothingAtTheRadius()
        {
            Assert.AreEqual(BlastRules.PeakImpulse, BlastRules.Impulse(0f, 2f), 1e-4f);
            Assert.AreEqual(BlastRules.PeakImpulse * 0.5f, BlastRules.Impulse(1f, 2f), 1e-4f);
            Assert.AreEqual(0f, BlastRules.Impulse(2f, 2f));
            Assert.AreEqual(0f, BlastRules.Impulse(3f, 2f));
        }

        [Test]
        public void TheTierIsTheThirdOfTheRadiusTheBodyStandsIn()
        {
            Assert.AreEqual(DamageTier.Slam, BlastRules.TierAt(0.5f, 2f));
            Assert.AreEqual(DamageTier.Tackle, BlastRules.TierAt(1f, 2f));
            Assert.AreEqual(DamageTier.Hit, BlastRules.TierAt(1.5f, 2f));
            Assert.AreEqual(DamageTier.Fixed, BlastRules.TierAt(2.1f, 2f));
        }

        [Test]
        public void ADamageIsInsideItsTierAndSmallerFartherOut()
        {
            DamageEvent near = BlastRules.Blow(0.1f, 2f, "t");
            DamageEvent mid = BlastRules.Blow(1f, 2f, "t");
            DamageEvent far = BlastRules.Blow(1.9f, 2f, "t");
            Assert.That(near.Amount, Is.InRange(45, 65));
            Assert.That(mid.Amount, Is.InRange(35, 45));
            Assert.That(far.Amount, Is.InRange(20, 30));
            Assert.Greater(near.Amount, mid.Amount);
            Assert.Greater(mid.Amount, far.Amount);
            Assert.IsTrue(near.CanKnockDown);
            Assert.IsFalse(far.CanKnockDown);
        }

        [Test]
        public void TheCrowbarBreaksAWallInThreePries()
        {
            Assert.GreaterOrEqual(3 * CrackRules.Damage(CrackRules.PryMomentum), CrackRules.WallStrength);
            Assert.Less(2 * CrackRules.Damage(CrackRules.PryMomentum), CrackRules.WallStrength);
            Assert.AreEqual(CrackRules.KickBand * 0f + 0.5f + CrackRules.PryBarAhead, CrackRules.PryReach(0.5f), 1e-4f);
        }
    }
}
