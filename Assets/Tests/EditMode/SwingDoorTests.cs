using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class SwingDoorTests
    {
        private readonly DoorDefinition def = new DoorDefinition();

        private static readonly DoorPush NoPush = default;

        private static DoorPush Push(int side, float loudness = 0.35f) => new DoorPush { Side = side, Loudness = loudness };

        private void Run(SwingDoor door, float seconds, DoorPush push, int peekSide = 0, float maxOpen = 90f)
        {
            for (float t = 0f; t < seconds - 1e-4f; t += 0.02f)
            {
                door.Tick(0.02f, push, peekSide, maxOpen);
            }
        }

        [Test]
        public void StaysClosedWithoutAnyone()
        {
            SwingDoor door = new SwingDoor(def);
            Run(door, 1f, NoPush);
            Assert.IsTrue(door.IsClosed);
        }

        [Test]
        public void SwingsAwayFromThePusher()
        {
            SwingDoor fromPositive = new SwingDoor(def);
            Run(fromPositive, 0.5f, Push(+1));
            Assert.AreEqual(-90f, fromPositive.Angle, 0.5f);

            SwingDoor fromNegative = new SwingDoor(def);
            Run(fromNegative, 0.5f, Push(-1));
            Assert.AreEqual(90f, fromNegative.Angle, 0.5f);
        }

        [Test]
        public void SpringsBackShutAfterThePushEnds()
        {
            SwingDoor door = new SwingDoor(def);
            Run(door, 0.5f, Push(+1));
            Run(door, 0.4f, NoPush);
            Assert.IsFalse(door.IsClosed, "still swinging back after 0.4 s");
            Run(door, 0.6f, NoPush);
            Assert.IsTrue(door.IsClosed);
        }

        [Test]
        public void PushingPastTheThresholdMakesNoiseExactlyOnce()
        {
            SwingDoor door = new SwingDoor(def);
            Run(door, 1f, Push(+1, 1f));

            Assert.IsTrue(door.TryTakeNoise(out float loudness));
            Assert.AreEqual(1f, loudness);
            Assert.IsFalse(door.TryTakeNoise(out _), "no repeat while it stays open");

            Run(door, 1f, NoPush);
            Run(door, 0.5f, Push(+1, 0.1f));
            Assert.IsTrue(door.TryTakeNoise(out float second), "a new push after closing is a new noise");
            Assert.AreEqual(0.1f, second);
        }

        [Test]
        public void PeekingHoldsAShallowCrackAndMakesOnlyTheQuietPeekNoise()
        {
            SwingDoor door = new SwingDoor(def);
            Run(door, 1f, NoPush, peekSide: +1);
            Assert.AreEqual(-def.PeekAngle, door.Angle, 0.2f);

            Assert.IsTrue(door.TryTakeNoise(out float loudness));
            Assert.AreEqual(def.PeekNoise, loudness);
            Assert.IsFalse(door.TryTakeNoise(out _));

            Run(door, 1f, NoPush);
            Assert.IsTrue(door.IsClosed);
        }

        [Test]
        public void PushingFromAPeekStillMakesNoise()
        {
            // This door's rules run without leaves, so its peek reaches the hand's target; a real hold sags below the threshold (PeekTests).
            SwingDoor door = new SwingDoor(new DoorDefinition { PeekAngle = def.NoiseThresholdAngle - 5f });
            Run(door, 1f, NoPush, peekSide: +1);
            door.TryTakeNoise(out _);

            Run(door, 0.5f, Push(+1, 0.35f), peekSide: +1);
            Assert.IsTrue(door.TryTakeNoise(out float loudness), "the push crosses the noise threshold");
            Assert.AreEqual(0.35f, loudness);
        }

        [Test]
        public void PeekAngleSitsBelowTheNoiseThresholdAndOpensASlit()
        {

            // Leaf tips (length half-width + 0.03 overlap) only part once the swing pulls them back past the centre.
            double half = def.OpeningWidth / 2.0;
            double tipOffset = -half + (half + 0.03) * System.Math.Cos(def.PeekAngle * System.Math.PI / 180.0);
            Assert.Less(tipOffset, 0.0, "tips have pulled back past the centre line, leaving a gap");
        }

        [Test]
        public void PushingWinsOverPeeking()
        {
            SwingDoor door = new SwingDoor(def);
            Run(door, 0.5f, Push(+1), peekSide: +1);
            Assert.AreEqual(-90f, door.Angle, 0.5f);
        }

        [Test]
        public void PushesFromBothSidesDoNotJitterTheDoor()
        {
            SwingDoor door = new SwingDoor(def);
            Run(door, 0.5f, Push(+1));

            float previous = door.Angle;
            for (int i = 0; i < 100; i++)
            {
                door.Tick(0.02f, Push(i % 2 == 0 ? -1 : +1), 0, 90f);
                Assert.Less(door.Angle, 0f, "stays swung to the first pusher's side");
                Assert.GreaterOrEqual(door.Angle, previous - 1e-3f - 90f);
                previous = door.Angle;
            }

            Assert.AreEqual(-90f, door.Angle, 0.5f);
        }

        [Test]
        public void ObstacleLimitStopsTheDoorAndFlagsItJammed()
        {
            SwingDoor door = new SwingDoor(def);
            Run(door, 1f, Push(+1), maxOpen: 30f);
            Assert.AreEqual(-30f, door.Angle, 0.5f);
            Assert.IsTrue(door.IsJammed);

            Run(door, 1f, Push(+1), maxOpen: 90f);
            Assert.AreEqual(-90f, door.Angle, 0.5f);
            Assert.IsFalse(door.IsJammed);
        }

        [Test]
        public void AnObstacleAppearingWhileOpenPushesTheDoorBackToTheLimit()
        {
            SwingDoor door = new SwingDoor(def);
            Run(door, 0.5f, Push(+1));
            Run(door, 1f, Push(+1), maxOpen: 30f);
            Assert.AreEqual(-30f, door.Angle, 0.5f);
        }

        [Test]
        public void ResetClosesTheDoorAndForgetsNoise()
        {
            SwingDoor door = new SwingDoor(def);
            Run(door, 0.5f, Push(+1));
            door.Reset();
            Assert.IsTrue(door.IsClosed);
            Assert.IsFalse(door.TryTakeNoise(out _));
            Assert.IsFalse(door.IsJammed);
        }

        [Test]
        public void ADoorHeldOpenFromOneSideKeepsThatSideAgainstTheOtherPusher()
        {
            SwingDoor door = new SwingDoor(def);
            Run(door, 0.5f, Push(+1));

            Assert.AreEqual(+1, door.PreviewPushSide(-1), "the holder wins");
            Assert.AreEqual(+1, door.PreviewPushSide(+1));
            Assert.AreEqual(0, door.PreviewPushSide(0));

            door.ClearActiveSide();
            Assert.AreEqual(-1, door.PreviewPushSide(-1), "once the holder has left, the other side can push");
        }

        [Test]
        public void AClosedDoorLetsWhoeverPushesFirstWin()
        {
            SwingDoor door = new SwingDoor(def);
            Assert.AreEqual(-1, door.PreviewPushSide(-1));
            Assert.AreEqual(+1, door.PreviewPushSide(+1));
        }
    }

    public class DoorGeometryTests
    {
        // Hinge at the origin, leaf closed along +X, 0.9 long.
        private static float Clear(float ox, float oz, float r, int sign) =>
            DoorGeometry.MaxClearAngle(0f, 0f, 1f, 0f, 0.9f, ox, oz, r, sign, 90f);

        [Test]
        public void ObstacleOnTheSwingSideLimitsTheAngle()
        {
            float angle = Clear(0.5f, 0.5f, 0.3f, +1);
            Assert.That(angle, Is.GreaterThan(5f).And.LessThan(60f));
        }

        [Test]
        public void ObstacleOnTheOtherSideDoesNotLimit()
        {
            Assert.AreEqual(90f, Clear(0.5f, 0.5f, 0.3f, -1), 0.01f);
        }

        [Test]
        public void ObstacleOutOfReachDoesNotLimit()
        {
            Assert.AreEqual(90f, Clear(3f, 0.4f, 0.3f, +1), 0.01f);
        }

        [Test]
        public void ObstacleTouchingTheClosedLeafJamsTheDoorShut()
        {
            Assert.AreEqual(0f, Clear(0.1f, 0f, 0.3f, +1), 0.01f);
            Assert.AreEqual(0f, Clear(0.5f, 0.2f, 0.3f, +1), 0.01f);
        }

        [Test]
        public void NeverReturnsNegative()
        {
            for (float x = -1f; x <= 1.5f; x += 0.25f)
            {
                for (float z = -1f; z <= 1f; z += 0.25f)
                {
                    Assert.GreaterOrEqual(Clear(x, z, 0.3f, +1), 0f);
                    Assert.GreaterOrEqual(Clear(x, z, 0.3f, -1), 0f);
                }
            }
        }

        [Test]
        public void ADoorWithSomeoneStillInTheDoorwayDoesNotSpringShut()
        {
            SwingDoor door = new SwingDoor(new DoorDefinition());
            DoorPush push = new DoorPush { Side = 1, Loudness = 0.35f };
            for (int i = 0; i < 20; i++)
            {
                door.Tick(0.05f, push, 0, 90f);
            }

            float open = System.Math.Abs(door.Angle);
            Assert.Greater(open, 80f);

            for (int i = 0; i < 40; i++)
            {
                door.Tick(0.05f, default, 0, 90f, true);
            }

            Assert.AreEqual(open, System.Math.Abs(door.Angle), 0.01f, "held open while the doorway is occupied");

            for (int i = 0; i < 40; i++)
            {
                door.Tick(0.05f, default, 0, 90f, false);
            }

            Assert.IsTrue(door.IsClosed, "and shuts once the doorway is clear");
        }
    }
}
