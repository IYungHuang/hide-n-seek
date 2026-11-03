using System.Collections.Generic;
using System.Linq;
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
        public void FeltContactIsPursued()
        {
            OniBrain brain = NewBrain(1, new RoomId(1, 1));
            brain.FeelContact(1, new RoomId(1, 1));
            OniIntent intent = brain.Tick(Dt, new RoomId(1, 1), new List<PlayerObservation>());
            Assert.AreEqual(OniState.Chase, intent.State);
            Assert.AreEqual(1, intent.TargetPlayerId);

            // It is a single moment: the next tick knows nothing more.
            intent = brain.Tick(Dt, new RoomId(1, 1), new List<PlayerObservation>());
            Assert.AreEqual(1, intent.TargetPlayerId);
            Assert.IsFalse(intent.PursueDirect);
        }

        [Test]
        public void PlayerInSameRoomIsPursuedDirectly()
        {
            OniBrain brain = NewBrain(1, new RoomId(1, 1));
            PlayerObservation seen = Quiet(0, new RoomId(1, 1), 3f);
            seen.Visible = true;
            OniIntent intent = brain.Tick(Dt, new RoomId(1, 1), One(seen));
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
        public void JustInThroughADoorItDoesNotPickAGoalBackThroughIt()
        {
            // The oni walks on its own route; each time it steps into a room, for the next couple of seconds its patrol does not start
            // back into the room it came from (rooms with two ways or fewer are left out of the count).
            List<PlayerObservation> nobody = new List<PlayerObservation>();
            int back = 0, entries = 0;
            for (ulong seed = 1; seed <= 20; seed++)
            {
                OniBrain brain = NewBrain(seed, new RoomId(1, 1));
                RoomId at = new RoomId(1, 1), previous = at;
                float inRoom = 0f;
                for (int i = 0; i < 600; i++)
                {
                    OniIntent intent = brain.Tick(Dt, at, nobody);
                    inRoom += Dt;
                    // Patrol only: going back to start an ambush in the room it just left is a decision of its own (24 s with no
                    // evidence), not a pick of the walk.
                    if (brain.State == OniState.Patrol && inRoom < 2f && at != previous && intent.NextRoom == previous && layout.Neighbors(at).Count > 2)
                    {
                        back++;
                    }

                    if (inRoom >= 1f && intent.NextRoom != at)
                    {
                        previous = at;
                        at = intent.NextRoom;
                        inRoom = 0f;
                        entries++;
                    }
                }
            }

            Assert.Greater(entries, 100);
            Assert.AreEqual(0, back, "no way back through the door it just came in by while other ways exist");
        }

        [Test]
        public void ADoorFarAwayDoesNotPullItOffAPlayerItJustSaw()
        {
            // The user's playtest, 2026-11-03: an oni that had seen the player gave the chase up. Sight breaks for a moment (a prop,
            // a turn) and a door pushed somewhere else (an ally's, heard since onis hear each other) took it away from the chase.
            RoomId at = new RoomId(1, 1), player = new RoomId(1, 2);
            OniBrain brain = NewBrain(7, at);
            PlayerObservation seen = Quiet(0, player, 6f);
            seen.Visible = true;
            seen.Moving = true;
            seen.MovingRecently = true;
            brain.Tick(Dt, at, One(seen));
            Assert.AreEqual(OniState.Chase, brain.State);

            PlayerObservation lost = Quiet(0, player, 6f);
            var farDoor = new List<DoorNoise> { new DoorNoise { RoomA = new RoomId(3, 3), RoomB = new RoomId(3, 2), Loudness = 1f, Distance = 12f, Id = 1 } };
            OniIntent intent = brain.Tick(Dt, at, One(lost), farDoor);
            Assert.AreEqual(OniState.Chase, brain.State, "a moment out of sight it still chases the player it saw");
            Assert.AreEqual(player, intent.NextRoom, "toward where it saw them");

            // A door of the room the player was last in is them getting away: that one is followed.
            var theirDoor = new List<DoorNoise> { new DoorNoise { RoomA = player, RoomB = new RoomId(1, 3), Loudness = 1f, Distance = 8f, Id = 2 } };
            brain.Tick(Dt, at, One(lost), theirDoor);
            Assert.AreEqual(OniState.Investigate, brain.State, "the door they went through is heard");
        }

        [Test]
        public void OnPatrolItKeepsOutOfTheRoomsItSawAnAllyInOrHeadingFor()
        {
            RoomId at = new RoomId(1, 1);
            List<PlayerObservation> nobody = new List<PlayerObservation>();
            int changed = 0;
            for (ulong seed = 1; seed <= 20; seed++)
            {
                OniBrain brain = NewBrain(seed, at);
                RoomId first = brain.Tick(Dt, at, nobody).NextRoom;
                Assert.AreEqual(OniState.Patrol, brain.State);
                IReadOnlyList<RoomId> neighbors = layout.Neighbors(at);
                RoomId heading = neighbors[0] == first ? neighbors[1] : neighbors[0];

                brain.SeeAlly(first, heading);
                for (int i = 0; i * Dt < OniBrain.AllyAvoidSeconds - 0.5f; i++)
                {
                    RoomId next = brain.Tick(Dt, at, nobody).NextRoom;
                    Assert.AreNotEqual(first, next, "seed " + seed + ": the room the ally was seen in");
                    Assert.AreNotEqual(heading, next, "seed " + seed + ": the room the ally was heading for");
                }

                changed++;
            }

            Assert.AreEqual(20, changed);
        }

        [Test]
        public void SeeingAnAllyDoesNotTurnAChaseAside()
        {
            OniBrain brain = NewBrain(5, new RoomId(1, 1));
            PlayerObservation runner = Quiet(0, new RoomId(1, 2), 6f);
            runner.Visible = true;
            runner.Moving = true;
            runner.MovingRecently = true;
            brain.Tick(Dt, new RoomId(1, 1), One(runner));
            brain.SeeAlly(new RoomId(1, 2), null);
            OniIntent intent = brain.Tick(Dt, new RoomId(1, 1), One(runner));
            Assert.AreEqual(OniState.Chase, brain.State);
            Assert.IsTrue(intent.PursueDirect || intent.NextRoom == new RoomId(1, 2), "it still goes for the player it sees");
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
                Assert.IsTrue(intent.PursueDirect || intent.Scan || intent.Hold || intent.NextRoom != at, "idle at tick " + i + " in " + at);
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
                Assert.IsTrue(intent.Scan || intent.Hold || at != intent.NextRoom, "idle at tick " + i);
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
                        intent.PursueDirect || intent.Scan || intent.Hold || intent.NextRoom != oni,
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

        [Test]
        public void SameRoomBehindAndQuietIsNotSensed()
        {
            OniBrain brain = NewBrain(1, new RoomId(1, 1));
            PlayerObservation p = Quiet(0, new RoomId(1, 1), 6f);
            p.Moving = true;
            p.NoiseLevel = 0.1f;
            Assert.AreEqual(OniState.Patrol, brain.Tick(Dt, new RoomId(1, 1), One(p)).State);
        }

        [Test]
        public void ClosePlayerIsNoticedEvenWithoutSightOrSound()
        {
            // Next room over (a wall away), standing still, but only 1.2 away: inside the close-sense range.
            OniBrain brain = NewBrain(1, new RoomId(1, 1));
            PlayerObservation p = Quiet(0, new RoomId(2, 1), 1.2f);
            Assert.AreEqual(OniState.Chase, brain.Tick(Dt, new RoomId(1, 1), One(p)).State);

            OniBrain other = NewBrain(1, new RoomId(1, 1));
            PlayerObservation farther = Quiet(0, new RoomId(2, 1), 3f);
            Assert.AreEqual(OniState.Patrol, other.Tick(Dt, new RoomId(1, 1), One(farther)).State);
        }

        [Test]
        public void QuietPlayerStandingNearInTheSameRoomIsStillHeard()
        {
            OniBrain brain = NewBrain(1, new RoomId(1, 1));
            PlayerObservation p = Quiet(0, new RoomId(1, 1), 3f);
            Assert.AreNotEqual(OniState.Patrol, brain.Tick(Dt, new RoomId(1, 1), One(p)).State);
        }

        private static List<DoorNoise> Noises(float loudness, float distance) => new List<DoorNoise>
        {
            new DoorNoise { RoomA = new RoomId(0, 0), RoomB = new RoomId(1, 0), Loudness = loudness, Distance = distance }
        };

        [Test]
        public void LoudDoorNoiseSendsTheOniToTheFarSideRoom()
        {
            OniBrain brain = NewBrain(1, new RoomId(0, 0));
            OniIntent intent = brain.Tick(Dt, new RoomId(0, 0), new List<PlayerObservation>(), Noises(1f, 20f));
            Assert.AreEqual(OniState.Investigate, intent.State);
            Assert.AreEqual(new RoomId(1, 0), intent.NextRoom);

            OniBrain fromTheOtherSide = NewBrain(1, new RoomId(1, 0));
            OniIntent back = fromTheOtherSide.Tick(Dt, new RoomId(1, 0), new List<PlayerObservation>(), Noises(1f, 20f));
            Assert.AreEqual(new RoomId(0, 0), back.NextRoom);
        }

        [Test]
        public void QuietDoorNoiseFarAwayIsIgnoredButCloseOneIsHeard()
        {
            OniBrain far = NewBrain(1, new RoomId(0, 0));
            Assert.AreEqual(OniState.Patrol, far.Tick(Dt, new RoomId(0, 0), new List<PlayerObservation>(), Noises(0.05f, 12f)).State);

            OniBrain near = NewBrain(1, new RoomId(0, 0));
            Assert.AreEqual(OniState.Investigate, near.Tick(Dt, new RoomId(0, 0), new List<PlayerObservation>(), Noises(0.05f, 4f)).State);
        }

        [Test]
        public void ArrivingAtASearchGoalScansBeforeMovingOn()
        {
            OniBrain brain = NewBrain(5, new RoomId(1, 1));
            PlayerObservation seen = Quiet(0, new RoomId(1, 1), 2f);
            seen.Visible = true;
            brain.Tick(Dt, new RoomId(1, 1), One(seen));

            RoomId at = new RoomId(1, 1);
            List<PlayerObservation> nobody = new List<PlayerObservation>();
            int scanTicks = 0;
            int longestScan = 0;
            int run = 0;
            for (int i = 0; i < 200; i++)
            {
                OniIntent intent = brain.Tick(Dt, at, nobody);
                if (intent.Scan)
                {
                    scanTicks++;
                    run++;
                    longestScan = System.Math.Max(longestScan, run);
                    Assert.AreEqual(OniState.Investigate, intent.State, "scanning only while investigating");
                    Assert.AreEqual(at, intent.NextRoom);
                }
                else
                {
                    run = 0;
                    if (i % 5 == 0)
                    {
                        at = intent.NextRoom;
                    }
                }
            }

            Assert.Greater(scanTicks, 0, "the oni should look around when it reaches a search spot");
            Assert.LessOrEqual(longestScan, 17, "a scan lasts about 1.5 s, not forever");
        }

        [Test]
        public void AnAudiblePlayerInTheSameRoomIsChasedNotSweptForForever()
        {
            // A reviewer feared: heard but unseen, goal == current room, so the scan re-arms forever. Pin the real behavior.
            OniBrain brain = NewBrain(1, new RoomId(1, 1));
            PlayerObservation p = Quiet(0, new RoomId(1, 1), 3f);

            for (int i = 0; i < 100; i++)
            {
                OniIntent intent = brain.Tick(Dt, new RoomId(1, 1), One(p));
                Assert.IsFalse(intent.Scan, "tick " + i + ": never sweeping while the player is audible");
                if (i >= 2)
                {
                    Assert.AreEqual(OniState.Chase, intent.State, "tick " + i);
                    Assert.IsTrue(intent.PursueDirect);
                }
            }
        }

        [Test]
        public void ADoorNoiseIsAnsweredOnceSoTheOniDoesNotTurnBackAfterCrossing()
        {
            List<DoorNoise> noise = new List<DoorNoise>
            {
                new DoorNoise { RoomA = new RoomId(0, 0), RoomB = new RoomId(1, 0), Loudness = 1f, Distance = 10f, Id = 7 }
            };
            OniBrain brain = NewBrain(1, new RoomId(0, 0));
            Assert.AreEqual(new RoomId(1, 0), brain.Tick(Dt, new RoomId(0, 0), new List<PlayerObservation>(), noise).NextRoom);

            // The oni has crossed; the same noise (still in the log) must not send it back.
            OniIntent after = brain.Tick(Dt, new RoomId(1, 0), new List<PlayerObservation>(), noise);
            Assert.IsFalse(!after.Scan && after.NextRoom == new RoomId(0, 0), "turned back toward the door it just used");

            noise[0] = new DoorNoise { RoomA = new RoomId(0, 0), RoomB = new RoomId(1, 0), Loudness = 1f, Distance = 10f, Id = 8 };
            Assert.AreEqual(new RoomId(0, 0), brain.Tick(Dt, new RoomId(1, 0), new List<PlayerObservation>(), noise).NextRoom, "a new push is a new noise");
        }

        // ---- belief map and ambush ----

        private static readonly List<PlayerObservation> Nobody = new List<PlayerObservation>();

        /// <summary>Ticks a lone brain with no evidence for a while, walking one room per 1.5 s along its intent.</summary>
        private List<OniIntent> RunBlind(OniBrain brain, RoomId start, float seconds, out List<RoomId> rooms)
        {
            List<OniIntent> intents = new List<OniIntent>();
            rooms = new List<RoomId>();
            RoomId at = start;
            int ticks = (int)(seconds / Dt);
            for (int i = 0; i < ticks; i++)
            {
                OniIntent intent = brain.Tick(Dt, at, Nobody);
                intents.Add(intent);
                rooms.Add(at);
                if (!intent.PursueDirect && !intent.Scan && !intent.Hold && i % 15 == 0)
                {
                    at = intent.NextRoom;
                }
            }

            return intents;
        }

        [Test]
        public void AfterTwentyFourSecondsWithoutEvidenceTheOniWalksToAnAmbushHoldsAndLeaves()
        {
            OniBrain brain = NewBrain(3, new RoomId(0, 0));
            // 45 s holds exactly one ambush: the next one is 24 s after this one ends.
            List<OniIntent> intents = RunBlind(brain, new RoomId(0, 0), 45f, out List<RoomId> rooms);

            int first = intents.FindIndex(i => i.State == OniState.Ambush);
            Assert.GreaterOrEqual(first, 0, "an ambush starts");
            Assert.GreaterOrEqual(first * Dt, 23.5f, "not before 24 s of finding nothing");

            int holdTicks = intents.Count(i => i.Hold);
            Assert.That(holdTicks * Dt, Is.InRange(5.4f, 6.6f), "holds for about 6 s");

            int holdAt = intents.FindIndex(i => i.Hold);
            Assert.AreEqual(intents[holdAt].AmbushRoom, rooms[holdAt], "holds in the ambush room");
            Assert.IsTrue(layout.Neighbors(intents[holdAt].AmbushRoom).Contains(intents[holdAt].AmbushWatch));

            int lastHold = intents.FindLastIndex(i => i.Hold);
            Assert.AreNotEqual(OniState.Ambush, intents[lastHold + 3].State, "back to searching afterwards");
        }

        [Test]
        public void AnAmbushIsBrokenTheMomentThePlayerIsSensed()
        {
            OniBrain brain = NewBrain(3, new RoomId(0, 0));
            RunBlind(brain, new RoomId(0, 0), 27f, out _);

            PlayerObservation seen = Quiet(0, new RoomId(0, 0), 3f);
            seen.Visible = true;
            OniIntent intent = brain.Tick(Dt, new RoomId(0, 0), One(seen));
            Assert.AreEqual(OniState.Chase, intent.State);
            Assert.IsFalse(intent.Hold);
        }

        [Test]
        public void OnlyOneOfTwoOnisAmbushesAtATime()
        {
            OniTuning tuning = new OniTuning();
            OniIntel intel = new OniIntel(layout, new BeliefTuning(), new SeededRandom(7));
            OniBrain a = new OniBrain(layout, new SeededRandom(1), tuning, intel, 0);
            OniBrain b = new OniBrain(layout, new SeededRandom(2), tuning, intel, 1);
            a.Reset(new RoomId(0, 0));
            b.Reset(new RoomId(3, 3));
            RoomId atA = new RoomId(0, 0);
            RoomId atB = new RoomId(3, 3);

            int ambushTicks = 0;
            for (int i = 0; i < 900; i++)
            {
                intel.Advance(Dt);
                OniIntent ia = a.Tick(Dt, atA, Nobody);
                OniIntent ib = b.Tick(Dt, atB, Nobody);
                if (ia.State == OniState.Ambush && ib.State == OniState.Ambush)
                {
                    Assert.Fail("both onis ambushing at tick " + i);
                }

                if (ia.State == OniState.Ambush || ib.State == OniState.Ambush)
                {
                    ambushTicks++;
                }

                if (!ia.Scan && !ia.Hold && i % 15 == 0) atA = ia.NextRoom;
                if (!ib.Scan && !ib.Hold && i % 15 == 0) atB = ib.NextRoom;
            }

            Assert.Greater(ambushTicks, 0, "someone ambushed");
        }

        /// <summary>Share of first steps that bring the oni closer to the room where the player was last seen.</summary>
        private float FractionOfFirstStepsTowardTheHotRoom(bool useBelief, RoomId start, RoomId hot)
        {
            int toward = 0;
            int trials = 200;
            for (int i = 0; i < trials; i++)
            {
                OniTuning tuning = new OniTuning { UseBeliefMap = useBelief };
                OniIntel intel = new OniIntel(layout, new BeliefTuning(), new SeededRandom((ulong)i));
                intel.ReportSeen(hot);
                intel.Advance(0.5f);
                OniBrain brain = new OniBrain(layout, new SeededRandom((ulong)(i + 1000)), tuning, intel, 0);
                brain.Reset(start);
                OniIntent intent = brain.Tick(Dt, start, Nobody);
                if (PathLength(intent.NextRoom, hot) < PathLength(start, hot))
                {
                    toward++;
                }
            }

            return (float)toward / trials;
        }

        private static readonly RoomId[] Starts = { new RoomId(1, 1), new RoomId(2, 2) };
        private static readonly RoomId[] HotRooms = { new RoomId(3, 3), new RoomId(0, 0), new RoomId(0, 3), new RoomId(3, 0) };

        private float AverageFraction(bool useBelief)
        {
            float sum = 0f;
            int count = 0;
            foreach (RoomId start in Starts)
            {
                foreach (RoomId hot in HotRooms)
                {
                    sum += FractionOfFirstStepsTowardTheHotRoom(useBelief, start, hot);
                    count++;
                }
            }

            return sum / count;
        }

        private int PathLength(RoomId from, RoomId to)
        {
            int steps = 0;
            RoomId at = from;
            while (at != to && steps < 64 && RoomPathing.TryNextStep(layout, at, to, out at))
            {
                steps++;
            }

            return steps;
        }

        [Test]
        public void SearchHeadsTowardWhereThePlayerWasLastSeen()
        {
            foreach (RoomId start in Starts)
            {
                foreach (RoomId hot in HotRooms)
                {
                    Assert.Greater(FractionOfFirstStepsTowardTheHotRoom(true, start, hot), 0.9f, start + " toward " + hot);
                }
            }
        }

        [Test]
        public void TheBeliefOniBeatsTheRandomBaselineByAWideMarginOnAverage()
        {
            // The random baseline is not 50%: it depends on how many far rooms lie in each direction. So compare averages.
            float belief = AverageFraction(true);
            float random = AverageFraction(false);
            Assert.Greater(belief - random, 0.3f, "belief " + belief.ToString("F2") + " vs random " + random.ToString("F2"));
        }

        [Test]
        public void WithoutEvidenceTheBeliefDoesNotDependOnWhereThePlayerReallyIs()
        {
            // The player is silent, out of sight and far away, in room X for one oni and room Y for the other.
            float[] Run(RoomId playerRoom)
            {
                OniIntel intel = new OniIntel(layout, new BeliefTuning(), new SeededRandom(5));
                OniBrain brain = new OniBrain(layout, new SeededRandom(5), new OniTuning(), intel, 0);
                brain.Reset(new RoomId(0, 0));
                PlayerObservation p = Quiet(0, playerRoom, 60f);
                RoomId at = new RoomId(0, 0);
                for (int i = 0; i < 200; i++)
                {
                    OniIntent intent = brain.Tick(Dt, at, One(p));
                    if (!intent.Scan && !intent.Hold && i % 15 == 0) at = intent.NextRoom;
                }

                return layout.Rooms.Select(r => intel.Belief[r]).ToArray();
            }

            float[] x = Run(new RoomId(3, 3));
            float[] y = Run(new RoomId(2, 0));
            CollectionAssert.AreEqual(x, y, "belief must not leak the real player position");
        }

        [Test]
        public void TheHoldTimerOnlyStartsOnceTheOniIsActuallyAtTheSpot()
        {
            OniBrain brain = NewBrain(3, new RoomId(0, 0));
            brain.AtAmbushSpot = false;

            // Blind until an ambush begins and the oni is in the ambush room.
            RoomId at = new RoomId(0, 0);
            OniIntent intent = default;
            int arrivedTick = -1;
            for (int i = 0; i < 600 && arrivedTick < 0; i++)
            {
                intent = brain.Tick(Dt, at, Nobody);
                if (!intent.PursueDirect && !intent.Scan && !intent.Hold && i % 15 == 0) at = intent.NextRoom;
                if (intent.State == OniState.Ambush && intent.Hold)
                {
                    arrivedTick = i;
                }
            }

            Assert.GreaterOrEqual(arrivedTick, 0, "reached the ambush room");

            // Walking to the exact spot takes a while: the ambush must not expire meanwhile.
            for (int i = 0; i < 100; i++)
            {
                intent = brain.Tick(Dt, at, Nobody);
                Assert.AreEqual(OniState.Ambush, intent.State, "still ambushing after " + (i * Dt) + " s without reaching the spot");
            }

            brain.AtAmbushSpot = true;
            int held = 0;
            for (int i = 0; i < 100; i++)
            {
                intent = brain.Tick(Dt, at, Nobody);
                if (intent.State == OniState.Ambush)
                {
                    held++;
                }
            }

            Assert.That(held * Dt, Is.InRange(5.4f, 6.6f), "the six seconds count from arrival");
        }

        [Test]
        public void AnAmbushThatNeverReachesItsSpotGivesUpAndFreesTheSlot()
        {
            OniIntel intel = new OniIntel(layout, new BeliefTuning(), new SeededRandom(7));
            OniBrain stuck = new OniBrain(layout, new SeededRandom(1), new OniTuning(), intel, 0);
            stuck.Reset(new RoomId(0, 0));
            stuck.AtAmbushSpot = false;

            RoomId at = new RoomId(0, 0);
            int began = -1;
            int gaveUp = -1;
            for (int i = 0; i < 1200 && gaveUp < 0; i++)
            {
                intel.Advance(Dt);
                OniIntent intent = stuck.Tick(Dt, at, Nobody);
                if (intent.State == OniState.Ambush && began < 0)
                {
                    began = i;
                }

                if (began >= 0 && intent.State != OniState.Ambush)
                {
                    gaveUp = i;
                }

                if (!intent.Scan && !intent.Hold && i % 15 == 0) at = intent.NextRoom;
            }

            Assert.GreaterOrEqual(began, 0, "an ambush began");
            Assert.GreaterOrEqual(gaveUp, 0, "and was abandoned instead of lasting forever");
            Assert.That((gaveUp - began) * Dt, Is.InRange(19f, 21.5f), "after about the give-up time");
        }

        [Test]
        public void SomeoneRightBehindAWallIsNotNoticedByCloseness()
        {
            OniBrain brain = NewBrain(1, new RoomId(1, 1));
            PlayerObservation behindWall = Quiet(0, new RoomId(2, 1), 1.0f);
            behindWall.Walled = true;
            OniIntent intent = brain.Tick(Dt, new RoomId(1, 1), One(behindWall));
            Assert.AreNotEqual(OniState.Chase, intent.State, "a wall between them: no instant chase");
        }

        [Test]
        public void SomeoneRightInFrontWithNothingBetweenIsStillNoticed()
        {
            OniBrain brain = NewBrain(1, new RoomId(1, 1));
            PlayerObservation close = Quiet(0, new RoomId(2, 1), 1.0f);
            OniIntent intent = brain.Tick(Dt, new RoomId(1, 1), One(close));
            Assert.AreEqual(OniState.Chase, intent.State);
        }
    }
}
