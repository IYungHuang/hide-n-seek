using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    /// <summary>The timeline of placing a breach gel: pressed first, armed 0.75 s later, the kneel ending after the rise.</summary>
    public class GelPlaceRulesTests
    {
        [Test]
        public void TheGelGoesOnTheWallAtThePressAndArmsThreeQuartersOfASecondLater()
        {
            Assert.IsFalse(GelPlaceRules.Pressed(CrackRules.GelPressSeconds - 0.01f));
            Assert.IsTrue(GelPlaceRules.Pressed(CrackRules.GelPressSeconds));
            Assert.IsFalse(GelPlaceRules.Armed(CrackRules.GelArmSeconds - 0.01f));
            Assert.IsTrue(GelPlaceRules.Armed(CrackRules.GelArmSeconds));
            Assert.AreEqual(0.75f, CrackRules.GelArmSeconds - CrackRules.GelPressSeconds, 1e-4f);
        }

        [Test]
        public void TheStepsComeInOrderAndTheKneelEndsWithTheClip()
        {
            Assert.Less(CrackRules.GelDownSeconds, CrackRules.GelPressSeconds, "pressed once the body is at the bottom");
            Assert.Less(CrackRules.GelPressSeconds, CrackRules.GelPinchSeconds);
            Assert.Less(CrackRules.GelPinchSeconds, CrackRules.GelArmSeconds);
            Assert.Less(CrackRules.GelArmSeconds, CrackRules.GelRiseAtSeconds, "the ring is out before the body rises");
            Assert.Less(CrackRules.GelRiseAtSeconds, CrackRules.GelClipSeconds);
            Assert.AreEqual(GelPlaceRules.Phase.Squatting, GelPlaceRules.PhaseAt(0.1f));
            Assert.AreEqual(GelPlaceRules.Phase.Pressing, GelPlaceRules.PhaseAt(CrackRules.GelDownSeconds + 0.01f));
            Assert.AreEqual(GelPlaceRules.Phase.Pinching, GelPlaceRules.PhaseAt(CrackRules.GelPressSeconds + 0.01f));
            Assert.AreEqual(GelPlaceRules.Phase.Pulling, GelPlaceRules.PhaseAt(CrackRules.GelPinchSeconds + 0.01f));
            Assert.AreEqual(GelPlaceRules.Phase.Rising, GelPlaceRules.PhaseAt(CrackRules.GelRiseAtSeconds + 0.01f));
            Assert.AreEqual(GelPlaceRules.Phase.Done, GelPlaceRules.PhaseAt(CrackRules.GelClipSeconds));
        }

        [Test]
        public void TheArmTakesBlendFromPressThroughPinchToPull()
        {
            GelPlaceRules.Blends(CrackRules.GelPressSeconds, out float pinch, out float pull);
            Assert.AreEqual(0f, pinch, 1e-4f);
            Assert.AreEqual(0f, pull, 1e-4f);
            GelPlaceRules.Blends(CrackRules.GelPinchSeconds, out pinch, out pull);
            Assert.AreEqual(1f, pinch, 1e-4f);
            Assert.AreEqual(0f, pull, 1e-4f);
            GelPlaceRules.Blends(CrackRules.GelArmSeconds, out pinch, out pull);
            Assert.AreEqual(1f, pinch, 1e-4f);
            Assert.AreEqual(1f, pull, 1e-4f);
        }

        [Test]
        public void TheArmsAreUpFromTheBottomOfTheKneelToTheRise()
        {
            Assert.AreEqual(0f, GelPlaceRules.ArmsUp(0f), 1e-4f);
            Assert.AreEqual(1f, GelPlaceRules.ArmsUp(CrackRules.GelDownSeconds), 1e-4f);
            Assert.AreEqual(1f, GelPlaceRules.ArmsUp(CrackRules.GelRiseAtSeconds - 0.3f), 1e-4f);
            Assert.AreEqual(0f, GelPlaceRules.ArmsUp(CrackRules.GelRiseAtSeconds + 0.25f), 1e-4f);
            Assert.AreEqual(0f, GelPlaceRules.ArmsUp(CrackRules.GelClipSeconds), 1e-4f);
        }
    }
}
