using System.Collections.Generic;
using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class OniBrainTests
    {
        private const float Dt = 0.1f;
        private readonly HoneycombLayout layout = new HoneycombLayout(4, 4);

        private OniBrain NewBrain(ulong seed, RoomId start)
        {
            OniBrain brain = new OniBrain(layout, new SeededRandom(seed), new OniTuning());
            brain.Reset(start);
            return brain;
        }

        private static PlayerObservation Quiet(int id, RoomId room, float distance) => new PlayerObservation
        {
            PlayerId = id,
            Room = room,
            Distance = distance,
            NoiseLevel = 0.05f
        };

        private static List<PlayerObservation> One(PlayerObservation p) => new List<PlayerObservation> { p };

        [Test]
        public void PlayerInSameRoomIsPursuedDirectly()
        {
            OniBrain brain = NewBrain(1, new RoomId(1, 1));
            OniIntent intent = brain.Tick(Dt, new RoomId(1, 1), One(Quiet(0, new RoomId(1, 1), 3f)));
            Assert.AreEqual(OniState.Chase, intent.State);
            Assert.IsTrue(intent.PursueDirect);
        }

        [Test]
        public void VisiblePlayerInNearbyRoomIsPursuedDirectly()
        {
            OniBrain brain = NewBrain(1, new RoomId(1, 1));
            PlayerObservation p = Quiet(0, new RoomId(2, 1), 6f);
            p.Visible = true;
            Assert.IsTrue(brain.Tick(Dt, new RoomId(1, 1), One(p)).PursueDirect);
        }

        [Test]
        public void VisiblePlayerFarAwayIsApproachedRoomByRoom()
        {
            OniBrain brain = NewBrain(1, new RoomId(0, 0));
            PlayerObservation p = Quiet(0, new RoomId(3, 3), 40f);
            p.Visible = true;
            OniIntent intent = brain.Tick(Dt, new RoomId(0, 0), One(p));
            Assert.IsFalse(intent.PursueDirect);
            Assert.IsTrue(new List<RoomId>(layout.Neighbors(new RoomId(0, 0))).Contains(intent.NextRoom));
        }

        [Test]
        public void ReachingPredictedRoomPicksNewGoalInsteadOfIdling()
        {
            // Regression: the oni used to stand still in the predicted room until a 1.2 s cache expired.
            OniBrain brain = NewBrain(3, new RoomId(0, 0));
            PlayerObservation far = Quiet(0, new RoomId(3, 3), 40f);
            far.Visible = true;
            far.Moving = true;
            far.MovingRecently = true;

            RoomId at = new RoomId(0, 0);
            for (int i = 0; i < 400; i++)
            {
                OniIntent intent = brain.Tick(Dt, at, One(far));
                Assert.IsTrue(intent.PursueDirect || intent.NextRoom != at, "idle at tick " + i + " in " + at);
                if (!intent.PursueDirect && i % 5 == 0)
                {
                    at = intent.NextRoom;
                }
            }
        }

        [Test]
        public void LosingThePlayerSearchesThenPatrols()
        {
            OniBrain brain = NewBrain(5, new RoomId(1, 1));
            PlayerObservation seen = Quiet(0, new RoomId(1, 1), 2f);
            brain.Tick(Dt, new RoomId(1, 1), One(seen));

            RoomId at = new RoomId(1, 1);
            bool sawInvestigate = false;
            bool sawPatrol = false;
            List<PlayerObservation> nobody = new List<PlayerObservation>();
            for (int i = 0; i < 400; i++)
            {
                OniIntent intent = brain.Tick(Dt, at, nobody);
                sawInvestigate |= intent.State == OniState.Investigate;
                sawPatrol |= intent.State == OniState.Patrol;
                Assert.AreNotEqual(at, intent.NextRoom, "idle at tick " + i);
                if (i % 5 == 0)
                {
                    at = intent.NextRoom;
                }
            }

            Assert.IsTrue(sawInvestigate);
            Assert.IsTrue(sawPatrol);
        }

        [Test]
        public void NeverIdlesWhileWanderingAgainstAScriptedPlayer()
        {
            for (ulong seed = 1; seed <= 20; seed++)
            {
                SeededRandom world = new SeededRandom(seed * 7919);
                OniBrain brain = NewBrain(seed, new RoomId(3, 0));
                RoomId oni = new RoomId(3, 0);
                RoomId player = new RoomId(0, 0);

                for (int tick = 0; tick < 3000; tick++)
                {
                    if (tick % 15 == 0)
                    {
                        IReadOnlyList<RoomId> options = layout.Neighbors(player);
                        player = options[world.NextInt(options.Count)];
                    }

                    PlayerObservation p = Quiet(0, player, 5f + world.NextFloat() * 30f);
                    p.Moving = p.MovingRecently = world.NextFloat() < 0.8f;
                    p.Sprinting = world.NextFloat() < 0.2f;
                    p.Visible = world.NextFloat() < 0.15f;
                    p.NoiseLevel = p.Sprinting ? 1f : 0.35f;

                    OniIntent intent = brain.Tick(Dt, oni, One(p));
                    Assert.IsTrue(
                        intent.PursueDirect || intent.NextRoom != oni,
                        "seed " + seed + " idle at tick " + tick);
                    if (!intent.PursueDirect && tick % 6 == 0)
                    {
                        oni = intent.NextRoom;
                    }
                    else if (intent.PursueDirect)
                    {
                        oni = player;
                    }
                }
            }
        }

        [Test]
        public void SameSeedGivesSameDecisions()
        {
            List<RoomId> a = Run(11);
            List<RoomId> b = Run(11);
            CollectionAssert.AreEqual(a, b);
            CollectionAssert.AreNotEqual(a, Run(12));
        }

        private List<RoomId> Run(ulong seed)
        {
            OniBrain brain = NewBrain(seed, new RoomId(3, 0));
            RoomId at = new RoomId(3, 0);
            List<PlayerObservation> nobody = new List<PlayerObservation>();
            List<RoomId> trail = new List<RoomId>();
            for (int i = 0; i < 300; i++)
            {
                OniIntent intent = brain.Tick(Dt, at, nobody);
                if (i % 5 == 0)
                {
                    at = intent.NextRoom;
                }

                trail.Add(at);
            }

            return trail;
        }

        [Test]
        public void NewlyPerceivedPlayerBecomesTheTarget()
        {
            OniBrain brain = NewBrain(1, new RoomId(1, 1));
            PlayerObservation first = Quiet(0, new RoomId(1, 1), 3f);
            PlayerObservation second = Quiet(1, new RoomId(3, 3), 40f);

            Assert.AreEqual(0, brain.Tick(Dt, new RoomId(1, 1), One(first)).TargetPlayerId);

            // Player 1 now makes noise while player 0 is still sensed: the newly perceived one wins.
            second.Sprinting = true;
            second.NoiseLevel = 1f;
            second.Distance = 20f;
            OniIntent intent = brain.Tick(Dt, new RoomId(1, 1), new List<PlayerObservation> { first, second });
            Assert.AreEqual(1, intent.TargetPlayerId);
        }

        [Test]
        public void SprintingPlayerWithinHearingRangeTriggersChaseAlertOnce()
        {
            OniBrain brain = NewBrain(1, new RoomId(0, 0));
            PlayerObservation p = Quiet(0, new RoomId(2, 2), 20f);
            p.Sprinting = true;
            p.NoiseLevel = 1f;

            Assert.AreEqual(OniState.Chase, brain.Tick(Dt, new RoomId(0, 0), One(p)).State);
            Assert.IsTrue(brain.TakeAlert());
            Assert.IsFalse(brain.TakeAlert());
        }

        [Test]
        public void WalkingNextDoorIsNotSensedButRunningIs()
        {
            // Adjacent room, about 10 m away, out of sight. Walking is silent; running is heard and noticed.
            PlayerObservation walking = Quiet(0, new RoomId(1, 0), 10f);
            walking.Moving = true;
            walking.NoiseLevel = 0.1f;

            OniBrain brain = NewBrain(1, new RoomId(0, 0));
            Assert.AreEqual(OniState.Patrol, brain.Tick(Dt, new RoomId(0, 0), One(walking)).State);

            PlayerObservation running = walking;
            running.MovingRecently = true;
            running.NoiseLevel = 0.35f;
            OniBrain other = NewBrain(1, new RoomId(0, 0));
            Assert.AreNotEqual(OniState.Patrol, other.Tick(Dt, new RoomId(0, 0), One(running)).State);
        }
    }
}
