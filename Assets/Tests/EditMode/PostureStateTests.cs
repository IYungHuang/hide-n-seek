using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class PostureStateTests
    {
        [Test]
        public void StartsStandingAtFullHeight()
        {
            PostureState state = new PostureState(BodySpec.Player());
            Assert.AreEqual(1.8f, state.Height, 1e-4f);
            Assert.AreEqual(Posture.Stand, state.Target);
            Assert.IsFalse(state.IsLow);
        }

        [Test]
        public void CrouchTakesPostureSeconds()
        {
            PostureState state = new PostureState(BodySpec.Player());
            state.Set(Posture.Crouch);
            state.Tick(0.125f, 10f);
            Assert.AreEqual(1.45f, state.Height, 1e-3f);
            state.Tick(0.2f, 10f);
            Assert.AreEqual(1.1f, state.Height, 1e-4f);
            Assert.IsTrue(state.IsLow);
        }

        [Test]
        public void CannotRiseAboveHeadroom()
        {
            PostureState state = new PostureState(BodySpec.Player());
            state.Snap(Posture.Crouch);
            state.Set(Posture.Stand);
            state.Tick(1f, 1.2f);
            Assert.AreEqual(1.2f, state.Height, 1e-4f);
        }

        [Test]
        public void SnapChangesHeightAtOnce()
        {
            PostureState state = new PostureState(BodySpec.Player());
            state.Snap(Posture.Slide);
            Assert.AreEqual(0.6f, state.Height, 1e-4f);
            Assert.AreEqual(Posture.Slide, state.Target);
        }

        [Test]
        public void DroppingIntoASlideIsFast()
        {
            BodySpec body = BodySpec.Player();
            PostureState state = new PostureState(body);
            state.Set(Posture.Slide);
            state.Tick(body.SlideDropSeconds, 10f);
            Assert.AreEqual(0.6f, state.Height, 1e-3f);
        }

        [Test]
        public void PosedHeightsScaleWithHeight()
        {
            BodySpec body = BodySpec.Player();
            Assert.AreEqual(1.65f * 1.1f / 1.8f, body.EyeHeight * body.Scale(1.1f), 1e-4f);
            Assert.AreEqual(1.1f, body.HeightOf(Posture.Crouch), 1e-4f);
            Assert.AreEqual(0.6f, body.HeightOf(Posture.Slide), 1e-4f);
        }

        [Test]
        public void OniGrabBandDropsWhenCrouched()
        {
            BodySpec body = BodySpec.Oni();
            Assert.AreEqual(0.8f, body.GrabLow, 1e-4f);
            Assert.AreEqual(2.0f, body.GrabHigh, 1e-4f);
            Assert.AreEqual(0.5f, body.PostureSeconds, 1e-4f);
            Assert.Less(body.GrabLow * body.Scale(body.CrouchHeight), 0.6f);
        }
    }
}
