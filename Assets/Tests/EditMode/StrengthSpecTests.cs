using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class StrengthSpecTests
    {
        private const float G = 9.81f;

        [Test]
        public void AHumanHoldsTwentyFiveKilos()
        {
            StrengthSpec human = BodySpec.Player().Strength;
            Assert.GreaterOrEqual(human.HoldForce, 24.9f * G);
            Assert.Less(human.HoldForce, 25.1f * G);
        }

        [Test]
        public void HumanNumbersAreTheReferenceTable()
        {
            StrengthSpec human = StrengthSpec.Human;
            Assert.AreEqual(245f, human.HoldForce);
            Assert.AreEqual(400f, human.PullForce);
            Assert.AreEqual(1000f, human.GripForce);
            Assert.AreEqual(0.5f, human.HandFriction);
            Assert.AreEqual(0.8f, human.SoleFriction);
        }

        [Test]
        public void OniArmsGrowWithBodyMass()
        {
            // 245 * (220 / 70)^(2/3) = 524.6 N
            Assert.AreEqual(525f, BodySpec.Breaker().Strength.HoldForce, 1f);
            Assert.AreEqual(245f, StrengthSpec.ForMass(70f).HoldForce, 1e-3f);
            Assert.Greater(BodySpec.Oni().Strength.HoldForce, BodySpec.Stalker().Strength.HoldForce);
        }

        [Test]
        public void ScalingLeavesFrictionAlone()
        {
            StrengthSpec big = StrengthSpec.Human.ScaledBy(2f);
            Assert.AreEqual(490f, big.HoldForce, 1e-3f);
            Assert.AreEqual(0.5f, big.HandFriction);
            Assert.AreEqual(0.8f, big.SoleFriction);
        }

        [Test]
        public void TractionOfAPlayerIsAboveItsDrive()
        {
            BodySpec player = BodySpec.Player();
            Assert.AreEqual(549f, BodyMotion.TractionLimit(player), 0.5f);
            Assert.Greater(BodyMotion.TractionLimit(player), player.DriveForce);
        }
    }
}
