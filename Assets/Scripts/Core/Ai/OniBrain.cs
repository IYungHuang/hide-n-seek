using System.Collections.Generic;

namespace HideNSeek.Core
{
    /// <summary>
    /// Oni decision making: patrol, investigate, chase. Pure rules over <see cref="IMapLayout"/>; the engine layer
    /// supplies observations and executes the returned intent.
    /// </summary>
    public sealed class OniBrain
    {
        private readonly IMapLayout layout;
        private readonly IRandom random;
        private readonly OniTuning tuning;
        private readonly List<RoomId> scratch = new List<RoomId>();
        private readonly List<int> sensedThisTick = new List<int>();
        private readonly List<int> sensedLastTick = new List<int>();

        private RoomId currentRoom;
        private RoomId? goal;
        private RoomId? lastKnownRoom;
        private RoomId? previousKnownRoom;
        private RoomId? searchCenter;
        private RoomId? chaseGoal;
        private RoomId? chaseGoalForRoom;
        private float clock;
        private float lastKnownAt;
        private float searchUntil;
        private float nextChaseDecisionAt;
        private float nextAlertAt;
        private float scanUntil;
        private long handledNoiseId = -1;
        private bool alertPending;
        private int targetPlayerId = -1;

        public OniState State { get; private set; }

        public OniBrain(IMapLayout layout, IRandom random, OniTuning tuning)
        {
            this.layout = layout;
            this.random = random;
            this.tuning = tuning;
        }

        public void Reset(RoomId startRoom)
        {
            currentRoom = startRoom;
            State = OniState.Patrol;
            goal = null;
            lastKnownRoom = null;
            previousKnownRoom = null;
            searchCenter = null;
            chaseGoal = null;
            chaseGoalForRoom = null;
            clock = 0f;
            lastKnownAt = -999f;
            searchUntil = 0f;
            nextChaseDecisionAt = 0f;
            nextAlertAt = 0f;
            scanUntil = 0f;
            handledNoiseId = -1;
            alertPending = false;
            targetPlayerId = -1;
            sensedLastTick.Clear();
            sensedThisTick.Clear();
        }

        /// <summary>True once after the oni switches to Chase (and the alert cooldown allows a cue).</summary>
        public bool TakeAlert()
        {
            bool pending = alertPending;
            alertPending = false;
            return pending;
        }

        private static readonly List<DoorNoise> NoDoorNoises = new List<DoorNoise>();

        public OniIntent Tick(float deltaTime, RoomId oniRoom, IReadOnlyList<PlayerObservation> players)
        {
            return Tick(deltaTime, oniRoom, players, NoDoorNoises);
        }

        public OniIntent Tick(
            float deltaTime, RoomId oniRoom, IReadOnlyList<PlayerObservation> players, IReadOnlyList<DoorNoise> doorNoises)
        {
            clock += deltaTime;
            currentRoom = oniRoom;

            // Arriving at a goal invalidates it, so the oni never stands around waiting for a cache to expire.
            if (goal.HasValue && goal.Value == currentRoom)
            {
                if (State == OniState.Investigate)
                {
                    scanUntil = clock + tuning.ScanSeconds;
                }

                goal = null;
            }

            if (chaseGoal.HasValue && chaseGoal.Value == currentRoom)
            {
                chaseGoal = null;
                chaseGoalForRoom = null;
            }

            int targetIndex = Sense(players);
            Decide(players, targetIndex, doorNoises);

            sensedLastTick.Clear();
            sensedLastTick.AddRange(sensedThisTick);

            return BuildIntent(players, targetIndex);
        }

        private bool IsSameRoom(PlayerObservation p) => p.Room == currentRoom;

        private bool IsAdjacent(PlayerObservation p)
        {
            IReadOnlyList<RoomId> neighbors = layout.Neighbors(currentRoom);
            for (int i = 0; i < neighbors.Count; i++)
            {
                if (neighbors[i] == p.Room)
                {
                    return true;
                }
            }

            return false;
        }

        private bool IsLoud(PlayerObservation p) => p.Sprinting || p.LandingNoisy || p.Overstay;

        private bool IsHeard(PlayerObservation p)
        {
            if (p.Overstay && p.Distance <= tuning.OverstayHearingRange)
            {
                return true;
            }

            bool noisy = p.NoiseLevel > tuning.NoiseThreshold || p.MovingRecently;
            float range = IsLoud(p)
                ? tuning.LoudHearingRange
                : (noisy ? tuning.NoisyHearingRange : tuning.QuietHearingRange);
            return p.Distance <= range && (IsSameRoom(p) || noisy || p.Overstay);
        }

        private bool IsNearbyMovement(PlayerObservation p) =>
            p.MovingRecently && p.Distance <= tuning.AdjacentMovementRange && IsAdjacent(p);

        private bool IsClose(PlayerObservation p) => p.Distance <= tuning.CloseSenseRange;

        private bool IsSensed(PlayerObservation p) =>
            p.Visible || IsHeard(p) || IsNearbyMovement(p) || IsClose(p);

        /// <summary>Picks the chase target: a newly perceived player wins, then the current target, then the closest.</summary>
        private int Sense(IReadOnlyList<PlayerObservation> players)
        {
            sensedThisTick.Clear();
            int best = -1;
            int bestScore = -1;
            for (int i = 0; i < players.Count; i++)
            {
                PlayerObservation p = players[i];
                if (!IsSensed(p))
                {
                    continue;
                }

                sensedThisTick.Add(p.PlayerId);
                int score = 0;
                if (!sensedLastTick.Contains(p.PlayerId)) score += 2;
                if (p.PlayerId == targetPlayerId) score += 1;
                if (best < 0 || score > bestScore ||
                    (score == bestScore && p.Distance < players[best].Distance))
                {
                    best = i;
                    bestScore = score;
                }
            }

            return best;
        }

        private void Decide(IReadOnlyList<PlayerObservation> players, int targetIndex, IReadOnlyList<DoorNoise> doorNoises)
        {
            if (targetIndex >= 0)
            {
                PlayerObservation target = players[targetIndex];
                targetPlayerId = target.PlayerId;

                bool recentlyAlerted = State == OniState.Chase ||
                                       (lastKnownRoom.HasValue && clock - lastKnownAt <= tuning.RecentAlertSeconds);
                bool keepChasing = recentlyAlerted && (IsHeard(target) || IsNearbyMovement(target));
                NoteSensed(target.Room);

                if (target.Visible || IsLoud(target) || keepChasing || IsClose(target))
                {
                    SetState(OniState.Chase);
                    goal = IsSameRoom(target) ? (RoomId?)null : ChooseChaseGoal(target);
                }
                else
                {
                    SetState(OniState.Investigate);
                    goal = lastKnownRoom;
                }

                return;
            }

            if (TryHearDoor(doorNoises, out RoomId doorRoom))
            {
                SetState(OniState.Investigate);
                searchCenter = doorRoom;
                searchUntil = clock + tuning.SearchSeconds;
                goal = doorRoom;
                scanUntil = 0f;
                return;
            }

            if (searchCenter.HasValue && clock < searchUntil)
            {
                SetState(OniState.Investigate);
                return;
            }

            float memoryAge = clock - lastKnownAt;
            if (lastKnownRoom.HasValue && memoryAge <= tuning.ChaseMemorySeconds)
            {
                RoomId memoryTarget = lastKnownRoom.Value;
                if (chaseGoal.HasValue && chaseGoalForRoom == lastKnownRoom && chaseGoal.Value != memoryTarget)
                {
                    memoryTarget = chaseGoal.Value;
                }

                if (currentRoom == memoryTarget && memoryAge > tuning.SearchArrivalDelaySeconds)
                {
                    SetState(OniState.Investigate);
                    BeginSearch(memoryTarget);
                    scanUntil = clock + tuning.ScanSeconds;
                }
                else
                {
                    SetState(OniState.Chase);
                    goal = memoryTarget;
                }

                return;
            }

            searchCenter = null;
            searchUntil = 0f;
            SetState(OniState.Patrol);
        }

        private OniIntent BuildIntent(IReadOnlyList<PlayerObservation> players, int targetIndex)
        {
            OniIntent intent = new OniIntent { State = State, TargetPlayerId = targetPlayerId };

            if (State == OniState.Chase && targetIndex >= 0)
            {
                PlayerObservation target = players[targetIndex];
                if (IsSameRoom(target) || (target.Visible && target.Distance <= tuning.DirectPursuitRange))
                {
                    intent.PursueDirect = true;
                    return intent;
                }
            }

            // Scanning is for when nobody is sensed; an audible player is dealt with by the chase rules instead.
            if (State == OniState.Investigate && targetIndex < 0 && clock < scanUntil)
            {
                intent.Scan = true;
                intent.NextRoom = currentRoom;
                return intent;
            }

            if (!goal.HasValue || goal.Value == currentRoom)
            {
                goal = Reselect(targetIndex >= 0 ? players[targetIndex].Room : (RoomId?)null);
            }

            intent.NextRoom = NextStepToward(goal.Value);
            return intent;
        }

        /// <summary>Always returns a goal different from the current room when the map allows it.</summary>
        private RoomId Reselect(RoomId? targetRoom)
        {
            RoomId? picked = null;
            switch (State)
            {
                case OniState.Chase:
                    if (targetRoom.HasValue && targetRoom.Value != currentRoom)
                    {
                        picked = targetRoom;
                    }
                    else if (lastKnownRoom.HasValue && lastKnownRoom.Value != currentRoom)
                    {
                        picked = lastKnownRoom;
                    }
                    else
                    {
                        BeginSearch(currentRoom);
                        picked = ChooseSearchGoal();
                    }

                    break;
                case OniState.Investigate:
                    if (!searchCenter.HasValue)
                    {
                        BeginSearch(lastKnownRoom ?? currentRoom);
                    }

                    picked = ChooseSearchGoal();
                    break;
                default:
                    picked = ChoosePatrolRoom();
                    break;
            }

            if (!picked.HasValue || picked.Value == currentRoom)
            {
                picked = RandomNeighbor();
            }

            return picked ?? currentRoom;
        }

        /// <summary>Loudest heard door noise wins; the oni goes to the side of the door it is not on.</summary>
        private bool TryHearDoor(IReadOnlyList<DoorNoise> doorNoises, out RoomId target)
        {
            target = default;
            bool found = false;
            float bestLoudness = -1f;
            long bestId = handledNoiseId;
            for (int i = 0; i < doorNoises.Count; i++)
            {
                DoorNoise noise = doorNoises[i];
                if (noise.Id <= handledNoiseId)
                {
                    continue;
                }

                float range = noise.Loudness >= 1f
                    ? tuning.LoudHearingRange
                    : (noise.Loudness >= tuning.NoiseThreshold ? tuning.NoisyHearingRange : tuning.QuietHearingRange);
                if (noise.Distance > range || noise.Loudness <= bestLoudness)
                {
                    continue;
                }

                bestLoudness = noise.Loudness;
                bestId = noise.Id;
                found = true;
                if (currentRoom == noise.RoomA)
                {
                    target = noise.RoomB;
                }
                else if (currentRoom == noise.RoomB)
                {
                    target = noise.RoomA;
                }
                else
                {
                    target = PathLength(currentRoom, noise.RoomA) <= PathLength(currentRoom, noise.RoomB)
                        ? noise.RoomA
                        : noise.RoomB;
                }
            }

            if (found)
            {
                handledNoiseId = bestId;
            }

            return found;
        }

        private int PathLength(RoomId from, RoomId to)
        {
            int steps = 0;
            RoomId at = from;
            while (at != to && steps < 64 && RoomPathing.TryNextStep(layout, at, to, out at))
            {
                steps++;
            }

            return at == to ? steps : int.MaxValue;
        }

        private RoomId NextStepToward(RoomId destination)
        {
            if (destination != currentRoom &&
                RoomPathing.TryNextStep(layout, currentRoom, destination, out RoomId step))
            {
                return step;
            }

            return RandomNeighbor() ?? currentRoom;
        }

        private RoomId? RandomNeighbor()
        {
            IReadOnlyList<RoomId> neighbors = layout.Neighbors(currentRoom);
            return neighbors.Count == 0 ? (RoomId?)null : neighbors[random.NextInt(neighbors.Count)];
        }

        private void NoteSensed(RoomId playerRoom)
        {
            if (lastKnownRoom.HasValue && lastKnownRoom.Value != playerRoom)
            {
                previousKnownRoom = lastKnownRoom;
            }

            lastKnownRoom = playerRoom;
            lastKnownAt = clock;
            searchCenter = null;
            searchUntil = 0f;
        }

        private void SetState(OniState next)
        {
            if (State == next)
            {
                return;
            }

            State = next;
            if (next == OniState.Chase && clock >= nextAlertAt)
            {
                nextAlertAt = clock + tuning.AlertCooldownSeconds;
                alertPending = true;
            }
        }

        private RoomId ChooseChaseGoal(PlayerObservation target)
        {
            if (chaseGoalForRoom != target.Room || clock >= nextChaseDecisionAt)
            {
                chaseGoalForRoom = target.Room;
                nextChaseDecisionAt = clock + tuning.PredictionInterval;

                RoomId next = target.Room;
                if (target.Moving &&
                    target.Distance > tuning.PredictionMinDistance &&
                    random.NextFloat() < tuning.PredictionChance &&
                    TryPredictNextRoom(out RoomId predicted))
                {
                    next = predicted;
                }

                chaseGoal = next;
            }

            return chaseGoal ?? target.Room;
        }

        private bool TryPredictNextRoom(out RoomId predicted)
        {
            predicted = default;
            if (!lastKnownRoom.HasValue ||
                !previousKnownRoom.HasValue ||
                clock - lastKnownAt > tuning.PredictionMaxAgeSeconds)
            {
                return false;
            }

            return layout.TryContinue(previousKnownRoom.Value, lastKnownRoom.Value, out predicted) &&
                   predicted != previousKnownRoom.Value;
        }

        private void BeginSearch(RoomId center)
        {
            searchCenter = center;
            searchUntil = clock + tuning.SearchSeconds;
            goal = ChooseSearchGoal();
        }

        private RoomId? ChooseSearchGoal()
        {
            if (!searchCenter.HasValue)
            {
                return null;
            }

            scratch.Clear();
            RoomPathing.CollectWithin(layout, searchCenter.Value, 0, tuning.SearchRadiusRooms, scratch);
            scratch.Remove(currentRoom);
            return scratch.Count == 0 ? (RoomId?)null : scratch[random.NextInt(scratch.Count)];
        }

        private RoomId? ChoosePatrolRoom()
        {
            scratch.Clear();
            RoomPathing.CollectWithin(layout, currentRoom, tuning.PatrolMinRooms, tuning.PatrolMaxRooms, scratch);
            return scratch.Count == 0 ? RandomNeighbor() : scratch[random.NextInt(scratch.Count)];
        }
    }
}
