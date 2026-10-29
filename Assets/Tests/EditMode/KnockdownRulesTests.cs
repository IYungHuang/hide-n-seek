using System;
using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class KnockdownRulesTests
    {
        [Test]
        public void HealthyAndRestedGetsUp()
        {
            Assert.AreEqual(KnockdownOutcome.GetUp, KnockdownRules.Judge(60, 100, 50f, 100f));
        }

        [Test]
        public void AtAQuarterHpIsTooHurt()
        {
            Assert.AreEqual(KnockdownOutcome.TooHurt, KnockdownRules.Judge(25, 100, 100f, 100f));
            Assert.AreEqual(KnockdownOutcome.GetUp, KnockdownRules.Judge(26, 100, 100f, 100f));
        }

        [Test]
        public void AtAQuarterStaminaIsTooTired()
        {
            Assert.AreEqual(KnockdownOutcome.TooTired, KnockdownRules.Judge(100, 100, 25f, 100f));
            Assert.AreEqual(KnockdownOutcome.GetUp, KnockdownRules.Judge(100, 100, 25.1f, 100f));
        }

        [Test]
        public void BothLowReadsAsTooHurt()
        {
            Assert.AreEqual(KnockdownOutcome.TooHurt, KnockdownRules.Judge(10, 100, 5f, 100f));
        }

        [Test]
        public void DescribeGivesTheReasonInChinese()
        {
            StringAssert.Contains("太累", KnockdownRules.Describe(KnockdownOutcome.TooTired));
            StringAssert.Contains("傷勢太重", KnockdownRules.Describe(KnockdownOutcome.TooHurt));
            Assert.AreEqual("", KnockdownRules.Describe(KnockdownOutcome.GetUp));
        }

        [Test]
        public void OnlyFlashAndSmokeBreakAGrip()
        {
            foreach (PickupType type in Enum.GetValues(typeof(PickupType)))
            {
                bool expected = type == PickupType.TacticalFlashlight || type == PickupType.SmokeGrenade;
                Assert.AreEqual(expected ? CaptureItemEffect.BreakGrip : CaptureItemEffect.None, TacticalItemInfo.CaptureEffect(type), type.ToString());
            }
        }
    }
}
