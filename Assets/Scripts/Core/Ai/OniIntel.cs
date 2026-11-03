using System;
using System.Collections.Generic;
using System.Linq;

namespace HideNSeek.Core
{
    /// <summary>Where an ambusher should stand: in <see cref="Room"/>, watching the door toward <see cref="Watch"/>.</summary>
    public readonly struct AmbushSpot
    {
        public readonly RoomId Room;
        public readonly RoomId Watch;

        public AmbushSpot(RoomId room, RoomId watch)
        {
            Room = room;
            Watch = watch;
        }
    }

    /// <summary>
    /// Everything the onis know and share during one run: the belief map, the player's habits, which rooms each oni
    /// has claimed, and the ambush schedule. It never sees the player's real position, only evidence reported to it.
    /// </summary>
    public sealed class OniIntel
    {
        private readonly IMapLayout layout;
        private readonly BeliefTuning tuning;
        private readonly IRandom random;
        private readonly Dictionary<int, RoomId> claims = new Dictionary<int, RoomId>();
        private readonly HashSet<int> knownOnis = new HashSet<int>();
        private RoomId? lastEvidenceRoom;
        private int? ambusher;
        private int? lastAmbusher;
        private float clock;
        private float lastEvidenceAt;
        private RoomId? pendingRoom;
        private float pendingSince;

        public BeliefTuning Tuning => tuning;
        public BeliefMap Belief { get; }
        public RouteHabits Habits { get; } = new RouteHabits();

        /// <summary>How this oni has seen each player use low passages (through or turn back).</summary>
        public PassageHabits Passages { get; } = new PassageHabits();

        public float SecondsSinceEvidence { get; private set; }

        /// <summary>
        /// Where the no-evidence clock starts at a reset (0 for one oni). The onis of a floor are spread evenly over the ambush period
        /// (<see cref="StaggeredStart"/>): with the same 24 s clock from the start every oni went to ambush together, set off together
        /// and walked the same way, pushing into each other in doors (the user's pick, 2026-11-03, "計時錯開").
        /// </summary>
        public float ClockStart { get; set; }

        /// <summary>The clock start of the <paramref name="index"/>-th of <paramref name="count"/> onis: the period split evenly.</summary>
        public static float StaggeredStart(int index, int count, float period) => count <= 1 ? 0f : period * (index % count) / count;

        public OniIntel(IMapLayout layout, BeliefTuning tuning, IRandom random = null)
        {
            this.layout = layout;
            this.tuning = tuning;
            this.random = random;
            Belief = new BeliefMap(layout);
        }

        public void Reset()
        {
            Belief.Reset();
            Habits.Reset();
            Passages.Reset();
            claims.Clear();
            knownOnis.Clear();
            lastEvidenceRoom = null;
            pendingRoom = null;
            clock = 0f;
            lastEvidenceAt = 0f;
            ambusher = null;
            lastAmbusher = null;
            SecondsSinceEvidence = ClockStart;
        }

        /// <summary>Call once per tick for the whole group: time passes and the belief spreads.</summary>
        public void Advance(float deltaTime)
        {
            Belief.Diffuse(deltaTime, tuning.DiffusionPerSecond, Habits, tuning.HabitWeight);
            SecondsSinceEvidence += deltaTime;
            clock += deltaTime;
        }

        public void ReportSeen(RoomId room)
        {
            Belief.Collapse(room);
            RecordTransition(room);
            SecondsSinceEvidence = 0f;
        }

        public void ReportHeard(RoomId room)
        {
            Belief.Pull(room, tuning.HeardPullStrength);
            RecordTransition(room);
            SecondsSinceEvidence = 0f;
        }

        public void ReportDoorNoise(RoomId a, RoomId b)
        {
            Belief.Pull(a, tuning.DoorPullStrength * 0.5f);
            Belief.Pull(b, tuning.DoorPullStrength * 0.5f);
            SecondsSinceEvidence = 0f;
        }

        /// <summary>The oni has been in <paramref name="room"/> for <paramref name="dwellSeconds"/> without finding anyone.</summary>
        public void ReportSearching(RoomId room, float dwellSeconds, bool still, float deltaTime)
        {
            if (dwellSeconds < tuning.SearchDwellSeconds)
            {
                return;
            }

            float rate = still ? tuning.ClearStillPerSecond : tuning.ClearMovingPerSecond;
            Belief.Clear(room, rate * deltaTime, tuning.ClearToNeighborsShare);
        }

        /// <summary>A weighted-random room worth going to: likely, close, not the current room, not another oni's claim, none <paramref name="skip"/> leaves out.</summary>
        public RoomId? PickRoom(int oniId, RoomId from, IRandom picker, Func<RoomId, bool> skip = null)
        {
            knownOnis.Add(oniId);
            List<RoomId> candidates = new List<RoomId>();
            List<double> weights = new List<double>();
            double best = 0.0;
            foreach (RoomId room in layout.Rooms)
            {
                if (room == from || IsClaimedByOther(oniId, room) || (skip != null && skip(room)))
                {
                    continue;
                }

                double score = Math.Max(Belief[room] / (1.0 + tuning.DistanceCost * PathLength(from, room)), 0.0);
                candidates.Add(room);
                weights.Add(score);
                best = Math.Max(best, score);
            }

            if (candidates.Count == 0)
            {
                return null;
            }

            // Relative to the best candidate, so the sharpness exponent cannot underflow on big maps or flat beliefs.
            double total = 0.0;
            for (int i = 0; i < weights.Count; i++)
            {
                weights[i] = best <= 0.0 ? 0.0 : Math.Pow(weights[i] / best, tuning.GoalSharpness);
                total += weights[i];
            }

            int chosen;
            if (total <= 1e-12)
            {
                chosen = picker.NextInt(candidates.Count);
            }
            else
            {
                double roll = picker.NextFloat() * total;
                chosen = candidates.Count - 1;
                for (int i = 0; i < candidates.Count; i++)
                {
                    roll -= weights[i];
                    if (roll <= 0.0)
                    {
                        chosen = i;
                        break;
                    }
                }
            }

            claims[oniId] = candidates[chosen];
            return candidates[chosen];
        }

        /// <summary>Opens an ambush for this oni if nothing has been found for long enough and nobody else is ambushing.</summary>
        public bool TryBeginAmbush(int oniId, RoomId oniRoom, out AmbushSpot spot)
        {
            spot = default;
            knownOnis.Add(oniId);

            if (ambusher.HasValue ||
                SecondsSinceEvidence < tuning.AmbushAfterSeconds ||
                (lastAmbusher == oniId && knownOnis.Count > 1))
            {
                return false;
            }

            List<RoomId> candidates = new List<RoomId>();
            List<double> weights = new List<double>();
            double total = 0.0;
            foreach (RoomId room in layout.Rooms)
            {
                if (layout.Neighbors(room).Count == 0 ||
                    IsClaimedByOther(oniId, room) ||
                    PathLength(oniRoom, room) > tuning.AmbushMaxRooms)
                {
                    continue;
                }

                candidates.Add(room);
                weights.Add(Math.Max(Belief.NeighborMass(room), 0f));
            }

            if (candidates.Count == 0)
            {
                return false;
            }

            double bestMass = weights.Max();
            for (int i = 0; i < weights.Count; i++)
            {
                weights[i] = bestMass <= 0.0 ? 0.0 : Math.Pow(weights[i] / bestMass, tuning.AmbushSharpness);
                total += weights[i];
            }

            RoomId chosen = ChooseAmbushRoom(oniRoom, candidates, weights, total);
            RoomId watch = HottestNeighbor(chosen);
            spot = new AmbushSpot(chosen, watch);
            ambusher = oniId;
            claims[oniId] = chosen;
            return true;
        }

        public void EndAmbush(int oniId)
        {
            if (ambusher == oniId)
            {
                ambusher = null;
                lastAmbusher = oniId;
            }

            claims.Remove(oniId);
            SecondsSinceEvidence = 0f;
        }

        /// <summary>Drops this oni's claim (and its ambush, if interrupted) without counting as a finished turn.</summary>
        public void ReleaseClaim(int oniId)
        {
            claims.Remove(oniId);
            if (ambusher == oniId)
            {
                ambusher = null;
            }
        }

        private RoomId ChooseAmbushRoom(RoomId oniRoom, List<RoomId> candidates, List<double> weights, double total)
        {
            if (random != null && total > 1e-12)
            {
                double roll = random.NextFloat() * total;
                for (int i = 0; i < candidates.Count; i++)
                {
                    roll -= weights[i];
                    if (roll <= 0.0)
                    {
                        return candidates[i];
                    }
                }

                return candidates[candidates.Count - 1];
            }

            // No randomness available: the best room, nearest to the oni among equals.
            int best = 0;
            for (int i = 1; i < candidates.Count; i++)
            {
                bool better = weights[i] > weights[best] + 1e-9 ||
                              (Math.Abs(weights[i] - weights[best]) <= 1e-9 &&
                               PathLength(oniRoom, candidates[i]) < PathLength(oniRoom, candidates[best]));
                if (better)
                {
                    best = i;
                }
            }

            return candidates[best];
        }

        private RoomId HottestNeighbor(RoomId room)
        {
            IReadOnlyList<RoomId> neighbors = layout.Neighbors(room);
            RoomId best = neighbors[0];
            for (int i = 1; i < neighbors.Count; i++)
            {
                if (Belief[neighbors[i]] > Belief[best])
                {
                    best = neighbors[i];
                }
            }

            return best;
        }

        private bool IsClaimedByOther(int oniId, RoomId room)
        {
            foreach (KeyValuePair<int, RoomId> claim in claims)
            {
                if (claim.Key != oniId && claim.Value == room)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Counts the player walking from one room to an adjacent one. A new room only counts once it has held for a moment
        /// (standing on a doorway flips the nearest room back and forth), and a sighting long after the last one is not a move.
        /// </summary>
        private void RecordTransition(RoomId room)
        {
            if (lastEvidenceRoom.HasValue && clock - lastEvidenceAt > tuning.HabitMemorySeconds)
            {
                lastEvidenceRoom = null;
                pendingRoom = null;
            }

            lastEvidenceAt = clock;

            if (!lastEvidenceRoom.HasValue)
            {
                lastEvidenceRoom = room;
                pendingRoom = null;
                return;
            }

            if (room == lastEvidenceRoom.Value)
            {
                pendingRoom = null;
                return;
            }

            if (pendingRoom != room)
            {
                pendingRoom = room;
                pendingSince = clock;
                return;
            }

            if (clock - pendingSince < tuning.HabitStableSeconds)
            {
                return;
            }

            IReadOnlyList<RoomId> neighbors = layout.Neighbors(lastEvidenceRoom.Value);
            for (int i = 0; i < neighbors.Count; i++)
            {
                if (neighbors[i] == room)
                {
                    Habits.Record(lastEvidenceRoom.Value, room);
                    break;
                }
            }

            lastEvidenceRoom = room;
            pendingRoom = null;
        }

        private int PathLength(RoomId from, RoomId to)
        {
            int steps = 0;
            RoomId at = from;
            while (at != to && steps < 64 && RoomPathing.TryNextStep(layout, at, to, out at))
            {
                steps++;
            }

            return at == to ? steps : 64;
        }
    }
}
