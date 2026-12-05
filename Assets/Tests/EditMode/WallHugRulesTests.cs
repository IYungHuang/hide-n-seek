using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class WallHugRulesTests
    {
        [Test]
        public void ClipRateIsOneAtTheClipsOwnSpeedAndCapped()
        {
            Assert.AreEqual(1f, WallHugRules.ClipRate(WallHugRules.ClipSpeed), 1e-5f);
            Assert.AreEqual(WallHugRules.Speed / WallHugRules.ClipSpeed, WallHugRules.ClipRate(WallHugRules.Speed), 1e-5f);
            Assert.AreEqual(WallHugRules.ClipRate(0.5f), WallHugRules.ClipRate(-0.5f), 1e-5f);
            Assert.AreEqual(0f, WallHugRules.ClipRate(0f));
            Assert.AreEqual(WallHugRules.MaxClipRate, WallHugRules.ClipRate(10f), 1e-5f);
        }

        [Test]
        public void TheViewStaysWithinTheLookRangeOfTheWall()
        {
            Assert.AreEqual(30f, WallHugRules.StepLook(0f, 30f), 1e-5f);
            Assert.AreEqual(WallHugRules.MaxLookYaw, WallHugRules.StepLook(90f, 50f), 1e-5f);
            Assert.AreEqual(-WallHugRules.MaxLookYaw, WallHugRules.StepLook(-90f, -50f), 1e-5f);
            Assert.AreEqual(-80f, WallHugRules.StepLook(WallHugRules.MaxLookYaw, -180f), 1e-5f);
        }

        [Test]
        public void TheWallIsLostWhenTooFewProbesTouchIt()
        {
            Assert.IsFalse(WallHugRules.WallStillThere(0));
            Assert.IsFalse(WallHugRules.WallStillThere(WallHugRules.ProbesNeeded - 1));
            Assert.IsTrue(WallHugRules.WallStillThere(WallHugRules.ProbesNeeded));
            Assert.IsTrue(WallHugRules.WallStillThere(3));
        }

        [Test]
        public void FacingOutOfAWallPointsAlongItsNormal()
        {
            Assert.AreEqual(0f, WallHugRules.FacingYaw(0f, 1f), 1e-4f);
            Assert.AreEqual(90f, WallHugRules.FacingYaw(1f, 0f), 1e-4f);
            Assert.AreEqual(180f, System.Math.Abs(WallHugRules.FacingYaw(0f, -1f)), 1e-4f);
            Assert.AreEqual(-90f, WallHugRules.FacingYaw(-1f, 0f), 1e-4f);
        }

        [Test]
        public void OnlyStrafingMovesTheBodyAndAtAFixedSpeed()
        {
            Assert.AreEqual(WallHugRules.Speed, WallHugRules.LateralSpeed(1f), 1e-5f);
            Assert.AreEqual(-WallHugRules.Speed, WallHugRules.LateralSpeed(-1f), 1e-5f);
            Assert.AreEqual(WallHugRules.Speed, WallHugRules.LateralSpeed(5f), 1e-5f);
            Assert.AreEqual(0f, WallHugRules.LateralSpeed(0f));
        }

        [Test]
        public void TheKeyOrABusyBodyEndsTheMode()
        {
            Assert.IsFalse(WallHugRules.ShouldLeave(false, false));
            Assert.IsTrue(WallHugRules.ShouldLeave(true, false));
            Assert.IsTrue(WallHugRules.ShouldLeave(false, true));
        }

        [Test]
        public void ReachesAreOrderedSoTheModeDoesNotFlicker()
        {
            Assert.Greater(WallHugRules.StayReach, WallHugRules.EnterReach);
        }
    }
}
