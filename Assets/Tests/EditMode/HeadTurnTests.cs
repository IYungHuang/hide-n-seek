using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    /// <summary>The oni's head-turn model (looks only, D-039): the human head speed, the range and the split.</summary>
    public class HeadTurnTests
    {
        [Test]
        public void TheLargestJumpStartsAtThePeakAndSmallerOnesSlower()
        {
            Assert.AreEqual(HeadTurn.PeakSpeed, HeadTurn.SpeedFor(HeadTurn.ReferenceAmplitude), 1e-3f);
            Assert.AreEqual(HeadTurn.PeakSpeed, HeadTurn.SpeedFor(180f), 1e-3f, "capped");
            Assert.Less(HeadTurn.SpeedFor(20f), HeadTurn.SpeedFor(60f));
            Assert.AreEqual(HeadTurn.RestSpeed, HeadTurn.SpeedFor(0f), 1e-3f);
        }

        [Test]
        public void AStepNeverMovesFasterThanTheCapOrPastTheTarget()
        {
            float yaw = 0f;
            float last = yaw;
            for (int i = 0; i < 400; i++)
            {
                yaw = HeadTurn.Step(yaw, 90f, 0.02f);
                Assert.LessOrEqual(yaw - last, HeadTurn.PeakSpeed * 0.02f + 1e-4f);
                Assert.LessOrEqual(yaw, 90f);
                last = yaw;
            }

            Assert.AreEqual(90f, yaw, 1e-3f);
        }

        [Test]
        public void TheStepTakesTheShortWayRound()
        {
            float yaw = HeadTurn.Step(170f, -170f, 0.02f);
            Assert.Greater(yaw, 170f, "through 180, not back through 0");
        }

        [Test]
        public void TurnSecondsMatchesTheIntegratedSteps()
        {
            foreach (float amplitude in new[] { 20f, 90f, 135f })
            {
                float yaw = 0f;
                float t = 0f;
                while (yaw < amplitude && t < 10f)
                {
                    yaw = HeadTurn.Step(yaw, amplitude, 0.001f);
                    t += 0.001f;
                }

                Assert.AreEqual(HeadTurn.TurnSeconds(amplitude), t, 0.01f, "amplitude " + amplitude);
            }
        }

        [Test]
        public void TheSharesAddUpAndFollowTheRanges()
        {
            HeadTurn.Share(90f, out float head, out float neck, out float thoracic);
            Assert.AreEqual(90f, head + neck + thoracic, 1e-3f);
            Assert.AreEqual(head, neck, 1e-3f, "C1-C2 is half of the cervical turn");
            Assert.AreEqual(HeadTurn.CervicalRange / HeadTurn.TotalRange, (head + neck) / 90f, 1e-4f);
            HeadTurn.Share(-40f, out head, out neck, out thoracic);
            Assert.Less(thoracic, 0f);
        }

        [Test]
        public void AWantedLookIsHeldWithinTheTotalRangeOfThePelvis()
        {
            Assert.AreEqual(90f + 120f, HeadTurn.ClampToPelvis(90f, 90f + 130f), 1e-3f);
            Assert.AreEqual(10f + 60f, HeadTurn.ClampToPelvis(10f, 70f), 1e-3f);
            Assert.AreEqual(-120f, HeadTurn.ClampToPelvis(0f, -150f), 1e-3f);
            Assert.AreEqual(-72f, HeadTurn.ClampToPelvis(0f, -150f, HeadTurn.RangeFor(0.4f)), 1e-3f, "a helmet on 0.4 of the head: trunk 40 + 0.4 x 80");
        }

        [Test]
        public void AFaceOnPartOfTheHeadIsTurnedByTheTrunkMakingUpTheRest()
        {
            const float share = 0.4f;
            HeadTurn.Share(36f, share, out float head, out float neck, out float trunk);
            Assert.AreEqual(36f, trunk + share * (head + neck), 1e-3f, "the face (0.4 head, 0.6 chest) turns by the asked amount");
            Assert.AreEqual(0.5f, trunk / HeadTurn.TrunkRange, 1e-4f, "half of the range asked for, half of every range used");
            Assert.AreEqual(0.5f, (head + neck) / HeadTurn.CervicalRange, 1e-4f);
            HeadTurn.Share(HeadTurn.RangeFor(share), share, out head, out neck, out trunk);
            Assert.AreEqual(HeadTurn.TrunkRange, trunk, 1e-3f, "at the face's limit the trunk is at its stop");
            Assert.AreEqual(HeadTurn.CervicalRange, head + neck, 1e-3f, "and so is the neck");
        }

        [Test]
        public void TheWeightFadesOutAndInOverTheControllersCrossFades()
        {
            float w = 1f;
            w = HeadTurn.FadeWeight(w, true, HeadTurn.FadeOutSeconds);
            Assert.AreEqual(0f, w, 1e-4f);
            w = HeadTurn.FadeWeight(w, false, HeadTurn.FadeInSeconds);
            Assert.AreEqual(1f, w, 1e-4f);
        }
    }
}
