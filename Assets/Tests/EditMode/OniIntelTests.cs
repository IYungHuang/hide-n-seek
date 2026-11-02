using System.Collections.Generic;
using System.Linq;
using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class OniIntelTests
    {
        private readonly HoneycombLayout layout = new HoneycombLayout(4, 4);

        private OniIntel NewIntel(ulong seed = 1) => new OniIntel(layout, new BeliefTuning(), new SeededRandom(seed));

        [Test]
        public void SeenCollapsesBeliefAndResetsTheEvidenceTimer()
        {
            OniIntel intel = NewIntel();
            intel.Advance(10f);
            Assert.AreEqual(10f, intel.SecondsSinceEvidence, 1e-3f);

            intel.ReportSeen(new RoomId(2, 2));
            Assert.AreEqual(1f, intel.Belief[new RoomId(2, 2)], 1e-4f);
            Assert.AreEqual(0f, intel.SecondsSinceEvidence);
        }

        [Test]
        public void HeardAndDoorNoisePullMassAndResetTheTimer()
        {
            OniIntel intel = NewIntel();
            float before = intel.Belief[new RoomId(3, 3)];
            intel.Advance(5f);
            intel.ReportHeard(new RoomId(3, 3));
            Assert.Greater(intel.Belief[new RoomId(3, 3)], before + 0.2f);
            Assert.AreEqual(0f, intel.SecondsSinceEvidence);

            intel.Advance(5f);
            intel.ReportDoorNoise(new RoomId(0, 0), new RoomId(1, 0));
            Assert.AreEqual(0f, intel.SecondsSinceEvidence);
            Assert.AreEqual(1f, intel.Belief.Total, 1e-4f);
        }

        [Test]
        public void AmbushOpensAtTwentyFourSecondsWithoutEvidence()
        {
            OniIntel intel = NewIntel();
            intel.Advance(23.9f);
            Assert.IsFalse(intel.TryBeginAmbush(0, new RoomId(0, 0), out _));
            intel.Advance(0.2f);
            Assert.IsTrue(intel.TryBeginAmbush(0, new RoomId(0, 0), out AmbushSpot spot));
            Assert.IsTrue(layout.Contains(spot.Room));
            Assert.IsTrue(layout.Neighbors(spot.Room).Contains(spot.Watch));
        }

        [Test]
        public void OnlyOneOniAmbushesAtATime()
        {
            OniIntel intel = NewIntel();
            intel.Advance(30f);
            Assert.IsTrue(intel.TryBeginAmbush(0, new RoomId(0, 0), out AmbushSpot first));
            Assert.IsFalse(intel.TryBeginAmbush(1, new RoomId(3, 3), out _));

            // And the second oni cannot take the first one's room by searching for another goal.
            for (int i = 0; i < 100; i++)
            {
                RoomId? goal = intel.PickRoom(1, new RoomId(3, 3), new SeededRandom((ulong)i));
                Assert.AreNotEqual(first.Room, goal);
            }
        }

        [Test]
        public void AmbushRotatesBetweenOnisAfterItEnds()
        {
            OniIntel intel = NewIntel();
            intel.Advance(30f);
            Assert.IsTrue(intel.TryBeginAmbush(0, new RoomId(0, 0), out _));
            Assert.IsFalse(intel.TryBeginAmbush(1, new RoomId(3, 3), out _), "registers oni 1 and is refused");
            intel.EndAmbush(0);

            intel.Advance(30f);
            Assert.IsFalse(intel.TryBeginAmbush(0, new RoomId(0, 0), out _), "oni 0 just ambushed; it is oni 1's turn");
            Assert.IsTrue(intel.TryBeginAmbush(1, new RoomId(3, 3), out _));
            intel.EndAmbush(1);

            intel.Advance(30f);
            Assert.IsTrue(intel.TryBeginAmbush(0, new RoomId(0, 0), out _));
        }

        [Test]
        public void AFlankingSingleOniMayAmbushRepeatedly()
        {
            OniIntel intel = NewIntel();
            for (int round = 0; round < 3; round++)
            {
                intel.Advance(30f);
                Assert.IsTrue(intel.TryBeginAmbush(0, new RoomId(0, 0), out _), "round " + round);
                intel.EndAmbush(0);
            }
        }

        [Test]
        public void TheAmbushSpotWatchesTheRoomWhereTheMassIs()
        {
            OniIntel intel = NewIntel();
            intel.Advance(30f);
            RoomId hot = new RoomId(2, 1);
            intel.Belief.Collapse(hot);

            Assert.IsTrue(intel.TryBeginAmbush(0, new RoomId(1, 1), out AmbushSpot spot));
            Assert.AreEqual(hot, spot.Watch);
            Assert.IsTrue(layout.Neighbors(hot).Contains(spot.Room), "stands in a room next to the hot room");
        }

        [Test]
        public void PickRoomNeverReturnsTheCurrentRoomOrAnotherOnisClaim()
        {
            OniIntel intel = NewIntel();
            RoomId from0 = new RoomId(0, 0);
            RoomId from1 = new RoomId(3, 3);
            for (int i = 0; i < 200; i++)
            {
                RoomId? a = intel.PickRoom(0, from0, new SeededRandom((ulong)(i * 2 + 1)));
                RoomId? b = intel.PickRoom(1, from1, new SeededRandom((ulong)(i * 2 + 2)));
                Assert.IsTrue(a.HasValue && b.HasValue);
                Assert.AreNotEqual(from0, a.Value);
                Assert.AreNotEqual(from1, b.Value);
                Assert.AreNotEqual(a.Value, b.Value, "two onis are sent to different rooms (iteration " + i + ")");
            }
        }

        [Test]
        public void PickRoomFavorsRoomsWhereTheMassIs()
        {
            OniIntel intel = NewIntel();
            RoomId hot = new RoomId(3, 3);
            intel.Belief.Collapse(hot);
            intel.Advance(0.5f);

            int near = 0;
            for (int i = 0; i < 300; i++)
            {
                RoomId? goal = intel.PickRoom(0, new RoomId(0, 0), new SeededRandom((ulong)i));
                if (goal.Value == hot || layout.Neighbors(hot).Contains(goal.Value))
                {
                    near++;
                }

                intel.ReleaseClaim(0);
            }

            Assert.Greater(near, 180, "most picks land on or next to the hot room");
        }

        [Test]
        public void PickRoomStillWorksWhenAllBeliefIsOnTheCurrentRoom()
        {
            OniIntel intel = NewIntel();
            intel.Belief.Collapse(new RoomId(1, 1));
            RoomId? goal = intel.PickRoom(0, new RoomId(1, 1), new SeededRandom(5));
            Assert.IsTrue(goal.HasValue);
            Assert.AreNotEqual(new RoomId(1, 1), goal.Value);
        }

        [Test]
        public void PickRoomOnASingleRoomMapHasNothingToPick()
        {
            OniIntel intel = new OniIntel(new HoneycombLayout(1, 1), new BeliefTuning(), new SeededRandom(1));
            Assert.IsNull(intel.PickRoom(0, new RoomId(0, 0), new SeededRandom(1)));
        }

        [Test]
        public void AmbushSpotsVaryInsteadOfAlwaysUsingTheSingleBestRoom()
        {
            HashSet<RoomId> spots = new HashSet<RoomId>();
            for (int i = 0; i < 60; i++)
            {
                OniIntel intel = NewIntel((ulong)i + 1);
                intel.Advance(30f);
                intel.TryBeginAmbush(0, new RoomId(1, 1), out AmbushSpot spot);
                spots.Add(spot.Room);
            }

            Assert.GreaterOrEqual(spots.Count, 3, "the ambush room is not predictable");
        }

        [Test]
        public void SearchingNeedsAtLeastOneSecondOfDwell()
        {
            OniIntel intel = NewIntel();
            RoomId room = new RoomId(1, 1);
            float start = intel.Belief[room];

            intel.ReportSearching(room, 0.9f, true, 0.5f);
            Assert.AreEqual(start, intel.Belief[room], 1e-5f, "not long enough to count as searched");

            intel.ReportSearching(room, 1.1f, true, 0.5f);
            float afterStill = intel.Belief[room];
            Assert.Less(afterStill, start);

            OniIntel moving = NewIntel();
            moving.ReportSearching(room, 1.1f, false, 0.5f);
            Assert.Greater(moving.Belief[room], afterStill, "looking while walking removes less than standing and looking");
        }

        private static void Hold(OniIntel intel, RoomId room, float seconds)
        {
            for (float t = 0f; t < seconds - 1e-4f; t += 0.1f)
            {
                intel.ReportSeen(room);
                intel.Advance(0.1f);
            }
        }

        [Test]
        public void RouteTransitionsAreRecordedOnlyBetweenAdjacentRooms()
        {
            OniIntel intel = NewIntel();
            Hold(intel, new RoomId(0, 0), 1f);
            Hold(intel, new RoomId(3, 3), 1f);
            Assert.AreEqual(0f, intel.Habits.Frequency(new RoomId(0, 0), new RoomId(3, 3)));

            Hold(intel, new RoomId(3, 2), 1f);
            Assert.AreEqual(1f, intel.Habits.Frequency(new RoomId(3, 3), new RoomId(3, 2)), 1e-4f);
        }

        [Test]
        public void FlickeringAcrossADoorwayDoesNotBuildAHabit()
        {
            OniIntel intel = NewIntel();
            RoomId a = new RoomId(1, 1);
            RoomId b = new RoomId(2, 1);
            Hold(intel, a, 1f);
            for (int i = 0; i < 60; i++)
            {
                intel.ReportSeen(i % 2 == 0 ? b : a);
                intel.Advance(0.1f);
            }

            Assert.AreEqual(0f, intel.Habits.Frequency(a, b), "standing on the threshold is not a route");
            Assert.AreEqual(0f, intel.Habits.Frequency(b, a));
        }

        [Test]
        public void ARealMoveIsRecordedOnceItHasHeldForAMoment()
        {
            OniIntel intel = NewIntel();
            RoomId a = new RoomId(1, 1);
            RoomId b = new RoomId(2, 1);
            Hold(intel, a, 1f);
            Hold(intel, b, 1f);
            Assert.AreEqual(1f, intel.Habits.Frequency(a, b), 1e-4f);
        }

        [Test]
        public void ASightingLongAfterTheLastOneIsNotAMove()
        {
            OniIntel intel = NewIntel();
            Hold(intel, new RoomId(1, 1), 1f);
            intel.Advance(40f);
            Hold(intel, new RoomId(2, 1), 1f);
            Assert.AreEqual(0f, intel.Habits.Frequency(new RoomId(1, 1), new RoomId(2, 1)), "too long ago to be one walk");
        }

        [Test]
        public void OnLargerMapsPickRoomStillPrefersNearbyRooms()
        {
            // 8x8: uniform belief is 1/64 per room, where an absolute weight threshold used to give up and pick at random.
            HoneycombLayout big = new HoneycombLayout(8, 8);
            RoomId from = new RoomId(4, 4);
            int near = 0;
            for (int i = 0; i < 300; i++)
            {
                OniIntel intel = new OniIntel(big, new BeliefTuning(), new SeededRandom((ulong)i + 1));
                RoomId? goal = intel.PickRoom(0, from, new SeededRandom((ulong)i + 500));
                int steps = 0;
                RoomId at = from;
                while (at != goal.Value && steps < 20 && RoomPathing.TryNextStep(big, at, goal.Value, out at))
                {
                    steps++;
                }

                if (steps <= 2)
                {
                    near++;
                }
            }

            // 18 of the 63 other rooms lie within two steps (29%); distance-weighted picking must do much better.
            Assert.Greater(near, 210, "picked within two rooms " + near + " of 300 times");
        }

        [Test]
        public void AnInterruptedAmbushFreesTheSlotForAnotherOni()
        {
            OniIntel intel = NewIntel();
            intel.Advance(30f);
            Assert.IsTrue(intel.TryBeginAmbush(0, new RoomId(0, 0), out _));
            Assert.IsFalse(intel.TryBeginAmbush(1, new RoomId(3, 3), out _));

            intel.ReleaseClaim(0);
            Assert.IsTrue(intel.TryBeginAmbush(1, new RoomId(3, 3), out _), "the slot is free the moment the ambush is broken");
        }

        [Test]
        public void ResetRestoresUniformBeliefAndClearsEverything()
        {
            OniIntel intel = NewIntel();
            intel.ReportSeen(new RoomId(0, 0));
            intel.ReportSeen(new RoomId(1, 0));
            intel.Advance(30f);
            Assert.IsTrue(intel.TryBeginAmbush(0, new RoomId(0, 0), out _));
            intel.Reset();

            Assert.AreEqual(1f / 16f, intel.Belief[new RoomId(2, 2)], 1e-4f);
            Assert.AreEqual(0f, intel.Habits.Frequency(new RoomId(0, 0), new RoomId(1, 0)));
            Assert.AreEqual(0f, intel.SecondsSinceEvidence);
            Assert.IsFalse(intel.TryBeginAmbush(0, new RoomId(0, 0), out _), "timer was reset");
        }

        [Test]
        public void TheAmbushSpotIsNeverMoreThanOneRoomFromTheOni()
        {
            // Travel counts toward the ambush share, so the spot must stay close to where the oni already is.
            for (int i = 0; i < 100; i++)
            {
                OniIntel intel = NewIntel((ulong)i + 1);
                intel.Advance(30f);
                RoomId oni = layout.Rooms[i % layout.Rooms.Count];
                Assert.IsTrue(intel.TryBeginAmbush(0, oni, out AmbushSpot spot));

                int steps = 0;
                RoomId at = oni;
                while (at != spot.Room && steps < 10 && RoomPathing.TryNextStep(layout, at, spot.Room, out at))
                {
                    steps++;
                }

                Assert.LessOrEqual(steps, 1, "oni in " + oni + " was sent to " + spot.Room);
            }
        }

        [Test]
        public void ClockStartsSpreadEvenlyAndAResetGoesBackToTheStart()
        {
            Assert.AreEqual(0f, OniIntel.StaggeredStart(0, 1, 24f));
            Assert.AreEqual(0f, OniIntel.StaggeredStart(0, 2, 24f));
            Assert.AreEqual(12f, OniIntel.StaggeredStart(1, 2, 24f), 1e-4f);
            Assert.AreEqual(18f, OniIntel.StaggeredStart(3, 4, 24f), 1e-4f);
            var intel = new OniIntel(new HoneycombLayout(4, 4), new BeliefTuning()) { ClockStart = 12f };
            intel.Reset();
            Assert.AreEqual(12f, intel.SecondsSinceEvidence, 1e-4f);
            intel.ReportSeen(new RoomId(1, 1));
            Assert.AreEqual(0f, intel.SecondsSinceEvidence, "evidence still starts it over");
        }
    }
}