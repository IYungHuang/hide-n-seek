using System;
using System.Collections.Generic;

namespace HideNSeek.Core
{
    /// <summary>What one oni decided to do about a player it found in a low passage.</summary>
    public enum PassagePlan
    {
        None,
        Follow,
        Flank
    }

    /// <summary>What this oni can see of another oni around the passage.</summary>
    public enum AllySeen
    {
        None,
        InPassage,
        AtFarMouth
    }

    /// <summary>Numbers for the passage game. All tunable.</summary>
    public sealed class PassageTuning
    {
        /// <summary>How long an oni waits outside the far mouth before it goes in after all.</summary>
        public float WaitSeconds = 4f;

        /// <summary>How far outside a mouth the waiting oni stands.</summary>
        public float StandOff = 1f;

        /// <summary>How far past each mouth still counts as "in the passage" for homecoming evidence.</summary>
        public float ZoneMargin = 1f;

        /// <summary>A flank that cannot even reach the far mouth gives up after this long, so it never grinds.</summary>
        public float FlankTravelSeconds = 5f;
    }

    /// <summary>
    /// How one player has used passages, as this oni has seen it: came out the far side (through) or turned back
    /// (reverse). Single-run data; reset with the run (D-016). Each oni keeps its own.
    /// </summary>
    public sealed class PassageHabits
    {
        private readonly Dictionary<int, int> through = new Dictionary<int, int>();
        private readonly Dictionary<int, int> reverse = new Dictionary<int, int>();

        public void Record(int playerId, bool through)
        {
            Dictionary<int, int> counts = through ? this.through : reverse;
            counts.TryGetValue(playerId, out int count);
            counts[playerId] = count + 1;
        }

        public int Through(int playerId) => through.TryGetValue(playerId, out int count) ? count : 0;

        public int Reverse(int playerId) => reverse.TryGetValue(playerId, out int count) ? count : 0;

        /// <summary>Share of the time this player goes through; with no data it is a coin toss.</summary>
        public double FlankChance(int playerId) =>
            (Through(playerId) + 1) / (double)(Through(playerId) + Reverse(playerId) + 2);

        public void Reset()
        {
            through.Clear();
            reverse.Clear();
        }
    }

    /// <summary>
    /// One oni's plan for a player it found in a low passage: crawl in after them, or run around to the far mouth and
    /// wait. Only this oni's own evidence starts it; waiting always times out; going through is recorded as a habit.
    /// </summary>
    public sealed class PassageGame
    {
        private readonly PassageTuning tuning;
        private int passage = -1;
        private int playerId = -1;
        private int entryMouth;
        private float waited;
        private float flankSeconds;

        public PassageGame(PassageTuning tuning)
        {
            this.tuning = tuning;
        }

        public PassagePlan Plan { get; private set; }

        /// <summary>Index of the passage in play, or -1.</summary>
        public int Passage => passage;

        public int PlayerId => playerId;

        public int EntryMouth => entryMouth;

        public int FarMouth => 1 - entryMouth;

        public float Waited => waited;

        public bool Active => Plan != PassagePlan.None;

        /// <summary>
        /// Picks Follow or Flank for this player. Seeing an ally already inside forces Flank; seeing one at the far
        /// mouth forces Follow; otherwise the oni's own habits of this player set the odds.
        /// When <paramref name="canEnter"/> is false (e.g. heavy brute), it must Flank and never crawl in.
        /// </summary>
        public PassagePlan Begin(
            int passage, int playerId, int entryMouth, AllySeen ally, PassageHabits habits, IRandom random, bool canEnter = true)
        {
            if (Active)
            {
                return Plan;
            }

            this.passage = passage;
            this.playerId = playerId;
            this.entryMouth = entryMouth;
            waited = 0f;
            flankSeconds = 0f;

            if (!canEnter)
            {
                Plan = PassagePlan.Flank;
                return Plan;
            }

            bool flank;
            switch (ally)
            {
                case AllySeen.InPassage:
                    flank = true;
                    break;
                case AllySeen.AtFarMouth:
                    flank = false;
                    break;
                default:
                    flank = random != null && random.NextFloat() < habits.FlankChance(playerId);
                    break;
            }

            Plan = flank ? PassagePlan.Flank : PassagePlan.Follow;
            return Plan;
        }

        /// <summary>Time passes. A flank only waits while it is at the far mouth, and gives up either way.</summary>
        public void Tick(float deltaTime, bool atFarMouth, bool canEnter = true)
        {
            if (Plan != PassagePlan.Flank)
            {
                return;
            }

            flankSeconds += deltaTime;
            if (atFarMouth)
            {
                waited += deltaTime;
            }

            bool waitedOut = waited >= tuning.WaitSeconds;
            bool couldNotArrive = waited <= 0f && flankSeconds >= tuning.FlankTravelSeconds;
            if ((waitedOut || couldNotArrive) && canEnter)
            {
                // Go in from this side after all: the mouth the oni is at becomes its way in.
                Plan = PassagePlan.Follow;
                entryMouth = 1 - entryMouth;
                waited = 0f;
                flankSeconds = 0f;
            }
        }

        /// <summary>This oni perceived its player outside every passage: record how they got out, then stop.</summary>
        public void SeenOutside(int playerId, int nearerMouth, PassageHabits habits)
        {
            if (!Active || playerId != this.playerId)
            {
                return;
            }

            habits.Record(this.playerId, nearerMouth == FarMouth);
            Plan = PassagePlan.None;
        }

        public void Clear()
        {
            Plan = PassagePlan.None;
            passage = -1;
            playerId = -1;
            entryMouth = 0;
            waited = 0f;
            flankSeconds = 0f;
        }
    }
}
