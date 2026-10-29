using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class DamageRulesTests
    {
        private readonly DamageTuning tuning = new DamageTuning();

        [Test]
        public void EachTierStaysInsideItsRange()
        {
            Assert.AreEqual(3, DamageRules.Amount(DamageTier.Graze, 0f, tuning));
            Assert.AreEqual(20, DamageRules.Amount(DamageTier.Hit, 0f, tuning));
            Assert.AreEqual(35, DamageRules.Amount(DamageTier.Tackle, 0f, tuning));
            Assert.AreEqual(45, DamageRules.Amount(DamageTier.Slam, 0f, tuning));

            Assert.AreEqual(8, DamageRules.Amount(DamageTier.Graze, 690f, tuning));
            Assert.AreEqual(30, DamageRules.Amount(DamageTier.Hit, 690f, tuning));
            Assert.AreEqual(45, DamageRules.Amount(DamageTier.Tackle, 690f, tuning));
            Assert.AreEqual(65, DamageRules.Amount(DamageTier.Slam, 690f, tuning));
        }

        [Test]
        public void MomentumPicksTheValueInsideTheTier()
        {
            Assert.AreEqual(25, DamageRules.Amount(DamageTier.Hit, 345f, tuning));
        }

        [Test]
        public void MomentumIsClampedInsideTheTier()
        {
            Assert.AreEqual(20, DamageRules.Amount(DamageTier.Hit, -50f, tuning));
            Assert.AreEqual(20, DamageRules.Amount(DamageTier.Hit, float.NaN, tuning));
            Assert.AreEqual(30, DamageRules.Amount(DamageTier.Hit, 1e9f, tuning));
            Assert.AreEqual(65, DamageRules.Amount(DamageTier.Slam, 1e9f, tuning));
        }

        [Test]
        public void ClosingMomentumOnlyCountsSpeedTowardTheTarget()
        {
            var toward = new Planar(1f, 0f);
            Assert.AreEqual(688.5f, DamageRules.ClosingMomentum(150f, new Planar(4.59f, 0f), new Planar(0f, 0f), toward), 0.01f);
            Assert.AreEqual(0f, DamageRules.ClosingMomentum(150f, new Planar(0f, 0f), new Planar(4.59f, 0f), toward), 0.01f);
            Assert.AreEqual(0f, DamageRules.ClosingMomentum(150f, new Planar(-4.59f, 0f), new Planar(0f, 0f), toward), 0.01f);
            Assert.AreEqual(0f, DamageRules.ClosingMomentum(150f, new Planar(4.59f, 0f), new Planar(0f, 0f), new Planar(0f, 0f)), 0.01f);
        }

        [Test]
        public void FixedEventsKeepTheirAmountAndNeverKnockDown()
        {
            var e = DamageEvent.Fixed(15, "spikes");
            Assert.AreEqual(15, e.Amount);
            Assert.AreEqual(DamageTier.Fixed, e.Tier);
            Assert.IsFalse(e.CanKnockDown);
            Assert.AreEqual("spikes", e.Source);
        }

        [Test]
        public void OnlyTacklesAndSlamsCanKnockDown()
        {
            Assert.IsFalse(DamageEvent.FromContact(DamageTier.Graze, 100f, "oni", tuning).CanKnockDown);
            Assert.IsFalse(DamageEvent.FromContact(DamageTier.Hit, 100f, "oni", tuning).CanKnockDown);
            Assert.IsTrue(DamageEvent.FromContact(DamageTier.Tackle, 100f, "oni", tuning).CanKnockDown);
            Assert.IsTrue(DamageEvent.FromContact(DamageTier.Slam, 100f, "oni", tuning).CanKnockDown);
        }
    }
}
