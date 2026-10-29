using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class VitalityTests
    {
        [Test]
        public void StartsFullAtOneHundred()
        {
            var v = new Vitality();
            Assert.AreEqual(100, v.Max);
            Assert.AreEqual(100, v.Current);
            Assert.IsFalse(v.IsCritical);
            Assert.IsFalse(v.IsDown);
        }

        [Test]
        public void DamageLowersAndStopsAtZero()
        {
            var v = new Vitality();
            Assert.AreEqual(30, v.Damage(30));
            Assert.AreEqual(70, v.Current);
            Assert.AreEqual(70, v.Damage(500));
            Assert.AreEqual(0, v.Current);
            Assert.IsTrue(v.IsDown);
        }

        [Test]
        public void DamageAtZeroIsIgnored()
        {
            var v = new Vitality();
            v.Damage(100);
            Assert.AreEqual(0, v.Damage(10));
            Assert.AreEqual(0, v.Current);

            var full = new Vitality();
            Assert.AreEqual(0, full.Damage(0));
            Assert.AreEqual(0, full.Damage(-5));
            Assert.AreEqual(100, full.Current);
        }

        [Test]
        public void CriticalIsAtOrBelowAQuarter()
        {
            var v = new Vitality();
            Assert.AreEqual(25, v.CriticalThreshold);
            v.Damage(74);
            Assert.AreEqual(26, v.Current);
            Assert.IsFalse(v.IsCritical);
            v.Damage(1);
            Assert.AreEqual(25, v.Current);
            Assert.IsTrue(v.IsCritical);

            v.Reset(999);
            Assert.AreEqual(249, v.CriticalThreshold);
        }

        [Test]
        public void HealClampsToMax()
        {
            var v = new Vitality();
            v.Damage(40);
            Assert.AreEqual(35, v.Heal(35));
            Assert.AreEqual(95, v.Current);
            Assert.AreEqual(5, v.Heal(35));
            Assert.AreEqual(100, v.Current);

            v.Damage(100);
            Assert.AreEqual(0, v.Heal(35));
            Assert.AreEqual(0, v.Current);
        }

        [Test]
        public void ResetUsesTheGivenMax()
        {
            var v = new Vitality();
            v.Reset(999);
            Assert.AreEqual(999, v.Max);
            Assert.AreEqual(999, v.Current);
            v.Reset(0);
            Assert.AreEqual(1, v.Max);
        }
    }
}
