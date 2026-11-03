using System.Collections.Generic;
using System.Linq;
using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    /// <summary>
    /// Headless games on an abstract 4x4 honeycomb: how fast does an oni find a player it cannot see?
    /// Perception is simple on purpose: same room = seen; next room and the player is moving = heard about half the time.
    /// </summary>
    public class OniSimulationTests
    {
        private const float Dt = 0.1f;
        private const int OniStepTicks = 25;
        private static readonly HoneycombLayout Layout = new HoneycombLayout(4, 4);
        private static readonly List<PlayerObservation> Nobody = new List<PlayerObservation>();

        private enum PlayerKind
        {
            RandomWalker,
            CamperRotation
        }

        private static float FindTime(bool useBelief, PlayerKind kind, ulong seed, float maxSeconds, BeliefTuning beliefTuning = null)
        {
            SeededRandom world = new SeededRandom(seed * 7919 + 13);
            OniIntel intel = new OniIntel(Layout, beliefTuning ?? new BeliefTuning(), new SeededRandom(seed + 3));
            OniBrain brain = new OniBrain(Layout, new SeededRandom(seed + 1), new OniTuning { UseBeliefMap = useBelief, NoBacktrackSeconds = useBelief ? new OniTuning().NoBacktrackSeconds : 0f }, intel, 0);
            bool sharedIntel = true;
            RoomId oni = Layout.Rooms[world.NextInt(Layout.Rooms.Count)];
            RoomId player;
            do
            {
                player = Layout.Rooms[world.NextInt(Layout.Rooms.Count)];
            }
            while (player == oni);

            brain.Reset(oni);
            int movingUntil = 0;
            int rotation = 0;

            int ticks = (int)(maxSeconds / Dt);
            for (int t = 0; t < ticks; t++)
            {
                int moveEvery = kind == PlayerKind.RandomWalker ? 25 : 80;
                if (t > 0 && t % moveEvery == 0)
                {
                    IReadOnlyList<RoomId> options = Layout.Neighbors(player);
                    player = kind == PlayerKind.RandomWalker
                        ? options[world.NextInt(options.Count)]
                        : options[rotation++ % options.Count];
                    movingUntil = t + 10;
                }

                bool moving = kind == PlayerKind.RandomWalker || t < movingUntil;
                if (oni == player)
                {
                    return t * Dt;
                }

                bool adjacent = Layout.Neighbors(oni).Contains(player);
                PlayerObservation p = new PlayerObservation { PlayerId = 0, Room = player, Distance = 60f, NoiseLevel = 0.05f };
                if (adjacent && moving && world.NextFloat() < 0.05f)
                {
                    p.Distance = 10f;
                    p.Moving = true;
                    p.MovingRecently = true;
                    p.NoiseLevel = 0.35f;
                }

                if (sharedIntel)
                {
                    intel.Advance(Dt);
                }

                OniIntent intent = brain.Tick(Dt, oni, new List<PlayerObservation> { p });
                if (t % OniStepTicks == 0 && !intent.Scan && !intent.Hold && !intent.PursueDirect)
                {
                    oni = intent.NextRoom;
                }
            }

            return maxSeconds;
        }

        private static float Average(bool useBelief, PlayerKind kind, int games, BeliefTuning beliefTuning = null)
        {
            float sum = 0f;
            for (int i = 0; i < games; i++)
            {
                sum += FindTime(useBelief, kind, (ulong)i + 1, 300f, beliefTuning);
            }

            return sum / games;
        }

        [Test]
        [Explicit("Parameter sweep: prints belief/baseline ratios; run by hand with -testFilter Sweep")]
        public void Sweep()
        {
            float baseRw = Average(false, PlayerKind.RandomWalker, 300);
            float baseCamper = Average(false, PlayerKind.CamperRotation, 300);
            List<string> lines = new List<string>();
            foreach (float diffusion in new[] { 0.15f, 0.2f, 0.3f })
            foreach (float sharpness in new[] { 8f, 12f })
            foreach (float distance in new[] { 0.4f, 0.8f })
            foreach (float clear in new[] { 0.5f, 1.0f })
            {
                BeliefTuning b = new BeliefTuning
                {
                    DiffusionPerSecond = diffusion, GoalSharpness = sharpness, DistanceCost = distance,
                    ClearMovingPerSecond = clear, ClearStillPerSecond = clear * 2f
                };
                float rw = Average(true, PlayerKind.RandomWalker, 300, b) / baseRw;
                float camper = Average(true, PlayerKind.CamperRotation, 300, b) / baseCamper;
                lines.Add("SWEEP d=" + diffusion + " sharp=" + sharpness + " dist=" + distance + " clear=" + clear + "  rw=" + rw.ToString("F2") + " camper=" + camper.ToString("F2") + " sum=" + (rw + camper).ToString("F2"));
            }

            foreach (string line in lines.OrderBy(l => float.Parse(l.Substring(l.IndexOf("sum=") + 4))).Take(10))
            {
                TestContext.WriteLine(line);
            }

            TestContext.WriteLine("SWEEP baselines rw=" + baseRw.ToString("F1") + " camper=" + baseCamper.ToString("F1"));
        }

        [Test]
        [Explicit("Prints belief/baseline ratios for different Clear neighbor shares; run by hand with -testFilter SweepClear")]
        public void SweepClear()
        {
            float baseRw = Average(false, PlayerKind.RandomWalker, 300);
            float baseCamper = Average(false, PlayerKind.CamperRotation, 300);
            foreach (float share in new[] { 0f, 0.15f, 0.3f, 0.45f, 0.6f })
            {
                BeliefTuning b = new BeliefTuning { ClearToNeighborsShare = share };
                float rw = Average(true, PlayerKind.RandomWalker, 300, b) / baseRw;
                float camper = Average(true, PlayerKind.CamperRotation, 300, b) / baseCamper;
                TestContext.WriteLine("SWEEPCLEAR share=" + share + " rw=" + rw.ToString("F2") + " camper=" + camper.ToString("F2"));
            }
        }

        [Test]
        public void BeliefOniFindsARandomWalkerFasterThanTheRandomBaseline()
        {
            float belief = Average(true, PlayerKind.RandomWalker, 300);
            float baseline = Average(false, PlayerKind.RandomWalker, 300);
            TestContext.WriteLine("SIM random walker: belief " + belief.ToString("F1") + " s, baseline " + baseline.ToString("F1") + " s, ratio " + (belief / baseline).ToString("F2"));
            Assert.LessOrEqual(belief, baseline * 0.85f, "belief " + belief.ToString("F1") + " vs baseline " + baseline.ToString("F1"));
        }

        [Test]
        public void BeliefOniFindsACamperRotationFasterThanTheRandomBaseline()
        {
            // The baseline is the plain random walk, with no rule against turning back (with one it explores faster: 20.2 -> 18.1 s).
            float belief = Average(true, PlayerKind.CamperRotation, 300);
            float baseline = Average(false, PlayerKind.CamperRotation, 300);
            TestContext.WriteLine("SIM camper: belief " + belief.ToString("F1") + " s, baseline " + baseline.ToString("F1") + " s, ratio " + (belief / baseline).ToString("F2"));
            Assert.LessOrEqual(belief, baseline * 0.85f, "belief " + belief.ToString("F1") + " vs baseline " + baseline.ToString("F1"));
        }

        /// <summary>Two onis on the same abstract map, each with the same simple ears. Reports how long until either finds the walker.</summary>
        private static float FindTimeTwo(bool shared, ulong seed, float maxSeconds)
        {
            SeededRandom world = new SeededRandom(seed * 7919 + 13);
            OniIntel sharedIntel = shared ? new OniIntel(Layout, new BeliefTuning(), new SeededRandom(seed + 3)) : null;
            OniBrain[] brains = new OniBrain[2];
            RoomId[] oni = new RoomId[2];
            for (int i = 0; i < 2; i++)
            {
                brains[i] = new OniBrain(Layout, new SeededRandom(seed + 1 + (ulong)i), new OniTuning(), sharedIntel, i);
                oni[i] = Layout.Rooms[world.NextInt(Layout.Rooms.Count)];
                brains[i].Reset(oni[i]);
            }

            RoomId player;
            do
            {
                player = Layout.Rooms[world.NextInt(Layout.Rooms.Count)];
            }
            while (player == oni[0] || player == oni[1]);

            int movingUntil = 0;
            int ticks = (int)(maxSeconds / Dt);
            for (int t = 0; t < ticks; t++)
            {
                if (t > 0 && t % 25 == 0)
                {
                    IReadOnlyList<RoomId> options = Layout.Neighbors(player);
                    player = options[world.NextInt(options.Count)];
                    movingUntil = t + 10;
                }

                bool moving = t < movingUntil;
                for (int i = 0; i < 2; i++)
                {
                    if (oni[i] == player)
                    {
                        return t * Dt;
                    }
                }

                if (shared)
                {
                    sharedIntel.Advance(Dt);
                }

                for (int i = 0; i < 2; i++)
                {
                    bool adjacent = Layout.Neighbors(oni[i]).Contains(player);
                    PlayerObservation p = new PlayerObservation { PlayerId = 0, Room = player, Distance = 60f, NoiseLevel = 0.05f };
                    if (adjacent && moving && world.NextFloat() < 0.05f)
                    {
                        p.Distance = 10f;
                        p.Moving = true;
                        p.MovingRecently = true;
                        p.NoiseLevel = 0.35f;
                    }

                    OniIntent intent = brains[i].Tick(Dt, oni[i], new List<PlayerObservation> { p });
                    if (t % OniStepTicks == 0 && !intent.Scan && !intent.Hold && !intent.PursueDirect)
                    {
                        oni[i] = intent.NextRoom;
                    }
                }
            }

            return maxSeconds;
        }

        [Test]
        public void TwoOnisFindTimeSharedVersusOwn()
        {
            float shared = 0f;
            float own = 0f;
            const int games = 300;
            for (int i = 0; i < games; i++)
            {
                ulong seed = (ulong)i + 1;
                shared += FindTimeTwo(true, seed, 300f);
                own += FindTimeTwo(false, seed, 300f);
            }

            shared /= games;
            own /= games;
            TestContext.WriteLine(
                "SIM two onis: shared " + shared.ToString("F1") + " s, own " + own.ToString("F1") + " s, ratio " +
                (own / shared).ToString("F2"));
            Assert.Less(shared, 300f, "the shared pair finds the walker");
            Assert.Less(own, 300f, "the two own-mind onis find the walker");
        }

        /// <summary>Onis that never find anyone: ambush share of time (travel included) and how many ambushes there were.</summary>
        private static void BlindRun(int onis, float seconds, out float share, out int ambushes, out int[] perOni, out bool overlap)
        {
            BeliefTuning beliefTuning = new BeliefTuning();
            OniIntel intel = new OniIntel(Layout, beliefTuning, new SeededRandom(99));
            OniBrain[] brains = new OniBrain[onis];
            RoomId[] at = new RoomId[onis];
            for (int i = 0; i < onis; i++)
            {
                brains[i] = new OniBrain(Layout, new SeededRandom((ulong)(i + 5)), new OniTuning(), intel, i);
                at[i] = Layout.Rooms[(i * 7) % Layout.Rooms.Count];
                brains[i].Reset(at[i]);
            }

            int ticks = (int)(seconds / Dt);
            int ambushTicks = 0;
            ambushes = 0;
            overlap = false;
            perOni = new int[onis];
            bool[] was = new bool[onis];
            for (int t = 0; t < ticks; t++)
            {
                intel.Advance(Dt);
                int ambushing = 0;
                for (int i = 0; i < onis; i++)
                {
                    OniIntent intent = brains[i].Tick(Dt, at[i], Nobody);
                    bool now = intent.State == OniState.Ambush;
                    if (now)
                    {
                        ambushing++;
                    }

                    if (now && !was[i])
                    {
                        ambushes++;
                        perOni[i]++;
                    }

                    was[i] = now;
                    if (t % OniStepTicks == 0 && !intent.Scan && !intent.Hold && !intent.PursueDirect)
                    {
                        at[i] = intent.NextRoom;
                    }
                }

                if (ambushing > 1)
                {
                    overlap = true;
                }

                if (ambushing > 0)
                {
                    ambushTicks++;
                }
            }

            share = (float)ambushTicks / ticks;
        }

        [Test]
        public void AmbushShareStaysNearTwentyPercentWhenThePlayerIsNeverFound()
        {
            BlindRun(1, 600f, out float share, out int ambushes, out _, out _);
            TestContext.WriteLine("SIM ambush share (one oni, travel included): " + share.ToString("P0") + " over " + ambushes + " ambushes");
            Assert.That(share, Is.InRange(0.15f, 0.30f));
            Assert.Greater(ambushes, 5);
        }

        [Test]
        public void OnlyOneOniAmbushesAtATimeAndTheyTakeTurns()
        {
            BlindRun(2, 900f, out float share, out int ambushes, out int[] perOni, out bool overlap);
            TestContext.WriteLine("SIM two onis: share " + share.ToString("P0") + ", ambushes " + ambushes + " (" + perOni[0] + " / " + perOni[1] + ")");
            Assert.IsFalse(overlap, "two onis ambushed at once");
            Assert.Greater(perOni[0], 0);
            Assert.Greater(perOni[1], 0, "the second oni gets turns too");
        }
    }
}
