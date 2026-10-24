using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class CharacterPoseTests
    {
        [Test]
        public void APlayersPoseFollowsTheGait()
        {
            Assert.AreEqual(PoseMode.Idle, CharacterPoses.ForPlayer(Gait.Idle, PlayerStatus.Alive));
            Assert.AreEqual(PoseMode.Walk, CharacterPoses.ForPlayer(Gait.Walk, PlayerStatus.Alive));
            Assert.AreEqual(PoseMode.Run, CharacterPoses.ForPlayer(Gait.Run, PlayerStatus.Alive));
            Assert.AreEqual(PoseMode.Sprint, CharacterPoses.ForPlayer(Gait.Sprint, PlayerStatus.Alive));
        }

        [Test]
        public void ACrouchingPlayerWalksLow()
        {
            Assert.AreEqual(PoseMode.Walk, CharacterPoses.ForPlayer(Gait.Crouch, PlayerStatus.Alive));
            CharacterPose pose = new CharacterPose { Posture = Posture.Crouch, Height = 1.1f };
            Assert.AreEqual(Posture.Crouch, pose.Posture);
            Assert.AreEqual(1.1f, pose.Height);
        }

        [Test]
        public void OutAndEscapedBeatTheGait()
        {
            Assert.AreEqual(PoseMode.Out, CharacterPoses.ForPlayer(Gait.Sprint, PlayerStatus.Out));
            Assert.AreEqual(PoseMode.Escaped, CharacterPoses.ForPlayer(Gait.Run, PlayerStatus.Escaped));
        }

        [Test]
        public void AnOnisPoseFollowsItsState()
        {
            Assert.AreEqual(PoseMode.Patrol, CharacterPoses.ForOni(OniState.Patrol, false));
            Assert.AreEqual(PoseMode.Investigate, CharacterPoses.ForOni(OniState.Investigate, false));
            Assert.AreEqual(PoseMode.Chase, CharacterPoses.ForOni(OniState.Chase, false));
            Assert.AreEqual(PoseMode.Ambush, CharacterPoses.ForOni(OniState.Ambush, false));
        }

        [Test]
        public void ASpentOniLooksSpentExceptWhileLyingInWait()
        {
            Assert.AreEqual(PoseMode.Exhausted, CharacterPoses.ForOni(OniState.Chase, true));
            Assert.AreEqual(PoseMode.Exhausted, CharacterPoses.ForOni(OniState.Patrol, true));
            Assert.AreEqual(PoseMode.Ambush, CharacterPoses.ForOni(OniState.Ambush, true));
        }

        [Test]
        public void SpeedIsAFractionOfTheMaximum()
        {
            Assert.AreEqual(0.549f, CharacterPoses.Speed01(2.52f, 4.59f), 0.001f);
            Assert.AreEqual(1f, CharacterPoses.Speed01(9f, 4.59f));
            Assert.AreEqual(0f, CharacterPoses.Speed01(3f, 0f));
            Assert.AreEqual(0f, CharacterPoses.Speed01(-1f, 4f));
        }
    }
}
