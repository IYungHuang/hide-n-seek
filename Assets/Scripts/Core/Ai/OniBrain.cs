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
        private OniTuning tuning;
        private readonly List<RoomId> scratch = new List<RoomId>();
        private readonly List<int> sensedThisTick = new List<int>();
        private readonly List<int> sensedLastTick = new List<int>();

        private RoomId currentRoom;
        private RoomId? goal;

        /// <summary>Rooms this oni has seen an ally in or heading for, and until when (<see cref="SeeAlly"/>).</summary>
        private readonly Dictionary<RoomId, float> allyRooms = new Dictionary<RoomId, float>();

        /// <summary>How long a room an ally was seen in or heading for stays one to keep out of on patrol.</summary>
        public const float AllyAvoidSeconds = 8f;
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
        private int feltPlayerId = -1;
        private int feltNow = -1;
        private RoomId feltRoom;
        private readonly List<PlayerObservation> feltScratch = new List<PlayerObservation>();

        private readonly OniIntel intel;
        private readonly OniCognitiveMap cognitiveMap;
        private readonly bool ownsIntel;
        private readonly int oniId;
        private RoomId? dwellRoom;
        private float roomDwell;

        /// <summary>The room it walked in from, and when (<see cref="Backtracks"/>).</summary>
        private RoomId? cameFrom;
        private float arrivedAt;
        private float nextHeardReportAt;
        private AmbushSpot? ambushSpot;
        private float ambushHoldUntil;
        private bool ambushHolding;
        private float ambushBeganAt;
        private RoomId? exploreGoal;
        private RoomId? fallbackGoal;
        private readonly List<(RoomId Room, int Distance)> frontierScratch = new List<(RoomId, int)>();

        public OniState State { get; private set; }

        /// <summary>What this brain knows: shared when one was given, otherwise this oni's own.</summary>
        public OniIntel Intel => intel;

        /// <summary>This oni's cognitive map when backed by <see cref="OniCognitiveMap"/>, otherwise null.</summary>
        public OniCognitiveMap CognitiveMap => cognitiveMap;

        /// <summary>True when the latest intent moves toward an unexplored frontier room.</summary>
        public bool IsExploring { get; private set; }

        public OniTuning Tuning
        {
            get => tuning;
            set => tuning = value ?? new OniTuning();
        }

        /// <summary>
        /// Set by the engine layer: is the oni standing at its exact ambush spot? The hold timer only runs while true.
        /// Defaults to true so a brain with no engine layer holds as soon as it is in the right room.
        /// </summary>
        public bool AtAmbushSpot { get; set; } = true;

        /// <summary>
        /// Optional predicate determining whether an edge between two rooms can be traversed by this oni.
        /// Used to reroute around closed bulkhead blast doors, turnstiles, or roll-up grates.
        /// </summary>
        public System.Func<RoomId, RoomId, bool> CanTraverseEdge { get; set; }

        /// <param name="intel">Belief and ambush data shared by every oni; null makes a private one this brain advances itself.</param>
        public OniBrain(IMapLayout layout, IRandom random, OniTuning tuning, OniIntel intel = null, int oniId = 0)
        {
            this.layout = layout;
            cognitiveMap = layout as OniCognitiveMap;
            this.random = random;
            this.tuning = tuning;
            this.oniId = oniId;
            ownsIntel = intel == null;
            this.intel = intel ?? new OniIntel(layout, new BeliefTuning(), random);
        }

        public void Reset(RoomId startRoom)
        {
            currentRoom = startRoom;
            State = OniState.Patrol;
            goal = null;
            exploreGoal = null;
            fallbackGoal = null;
            IsExploring = false;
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
            feltPlayerId = -1;
            feltNow = -1;
            sensedLastTick.Clear();
            sensedThisTick.Clear();

            allyRooms.Clear();
            dwellRoom = null;
            roomDwell = 0f;
            cameFrom = null;
            arrivedAt = 0f;
            nextHeardReportAt = 0f;
            glimpsedLight = null;
            ambushSpot = null;
            ambushHoldUntil = 0f;
            ambushHolding = false;
            AtAmbushSpot = true;
            cognitiveMap?.ResetFull();
            intel.ReleaseClaim(oniId);
            if (ownsIntel)
            {
                intel.Reset();
            }
        }

        /// <summary>
        /// The floor reconfigured (moving rooms, B-029 plan 3): drop route memory, reset the cognitive map to
        /// <paramref name="currentRoom"/> alone, invalidate moved rooms in <see cref="OniIntel"/>, and begin exploring anew.
        /// </summary>
        public void OnReconfigured(RoomId currentRoom, IReadOnlyCollection<RoomId> movedRooms = null)
        {
            this.currentRoom = currentRoom;
            cognitiveMap?.OnReconfigured(currentRoom);
            LeaveAmbush();
            State = OniState.Patrol;
            goal = null;
            exploreGoal = null;
            fallbackGoal = null;
            IsExploring = false;
            lastKnownRoom = null;
            previousKnownRoom = null;
            searchCenter = null;
            searchUntil = 0f;
            chaseGoal = null;
            chaseGoalForRoom = null;
            nextChaseDecisionAt = 0f;
            scanUntil = 0f;
            glimpsedLight = null;
            cameFrom = null;
            allyRooms.Clear();
            dwellRoom = currentRoom;
            roomDwell = 0f;
            arrivedAt = clock;
            intel.ReleaseClaim(oniId);
            if (ownsIntel)
            {
                intel.OnReconfigured(movedRooms);
            }
        }

        /// <summary>
        /// This oni's own eyes saw an ally in <paramref name="room"/>, heading for <paramref name="heading"/> when it is walking
        /// toward a door. On patrol it keeps out of those rooms for <see cref="AllyAvoidSeconds"/>: a patrol goal there, or one
        /// whose way leads through there, is given up for another (two onis that met kept walking the same way, side by side).
        /// Nothing here comes from the ally's own memory or plans; it is what this oni saw.
        /// </summary>
        public void SeeAlly(RoomId room, RoomId? heading)
        {
            allyRooms[room] = clock + AllyAvoidSeconds;
            if (heading.HasValue)
            {
                allyRooms[heading.Value] = clock + AllyAvoidSeconds;
            }

            if (State == OniState.Patrol && goal.HasValue && LeadsThroughAlly(goal.Value))
            {
                goal = null;
            }

            if (State == OniState.Patrol && exploreGoal.HasValue && LeadsThroughAlly(exploreGoal.Value))
            {
                exploreGoal = null;
            }
        }

        private bool AllySeenIn(RoomId room) => allyRooms.TryGetValue(room, out float until) && until > clock;

        /// <summary>The goal is a room an ally was seen in or heading for, or the first step toward it is.</summary>
        private bool LeadsThroughAlly(RoomId target)
        {
            if (AllySeenIn(target))
            {
                return true;
            }

            return target != currentRoom &&
                RoomPathing.TryNextStep(layout, currentRoom, target, out RoomId step, CanTraverseEdge) &&
                AllySeenIn(step);
        }

        private bool AnyAllySeen()
        {
            foreach (KeyValuePair<RoomId, float> seen in allyRooms)
            {
                if (seen.Value > clock)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>True once after the oni switches to Chase (and the alert cooldown allows a cue).</summary>
        public bool TakeAlert()
        {
            bool pending = alertPending;
            alertPending = false;
            return pending;
        }

        /// <summary>
        /// This oni was touched by this player (a shove): for the next tick only it counts as having seen them, in the room
        /// given. It never hands out later positions, and no other oni learns of it.
        /// </summary>
        public void FeelContact(int playerId, RoomId room)
        {
            feltPlayerId = playerId;
            feltRoom = room;
        }

        // A lit spot this oni's own eyes saw this frame (B-037). It lasts until the next tick; the search it starts is the brain's own.
        private RoomId? glimpsedLight;

        /// <summary>
        /// This oni's own eyes saw a lit spot (the lamp's beam on a wall or the floor) in <paramref name="room"/>, bright enough to
        /// notice (B-037, the user's pick 2026-11-09). Like a heard door: when nothing better is sensed it goes to look, and the
        /// belief map is pulled to the room as a heard sound pulls it. It is only where the light falls, never where the player is.
        /// Seeing the lamp itself is not this: the engine layer reports that player as <see cref="PlayerObservation.Visible"/>.
        /// </summary>
        public void SeeLight(RoomId room)
        {
            glimpsedLight = room;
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
            if (cognitiveMap != null && cognitiveMap.IsUncertain)
            {
                cognitiveMap.ObserveRoom(oniRoom);
                if (exploreGoal.HasValue && (exploreGoal.Value == currentRoom || cognitiveMap.IsExplored(exploreGoal.Value)))
                {
                    exploreGoal = null;
                }
            }

            if (fallbackGoal.HasValue && fallbackGoal.Value == currentRoom)
            {
                fallbackGoal = null;
            }

            players = WithFeltContact(players);
            if (ownsIntel)
            {
                intel.Advance(deltaTime);
            }

            if (dwellRoom != oniRoom)
            {
                cameFrom = dwellRoom;
                arrivedAt = clock;
                dwellRoom = oniRoom;
                roomDwell = 0f;
            }
            else
            {
                roomDwell += deltaTime;
            }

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
            glimpsedLight = null;

            sensedLastTick.Clear();
            sensedLastTick.AddRange(sensedThisTick);

            OniIntent intent = BuildIntent(players, targetIndex);

            // Nobody sensed: the oni's own presence in this room is evidence the player is not here.
            if (targetIndex < 0)
            {
                intel.ReportSearching(currentRoom, roomDwell, intent.Scan || intent.Hold, deltaTime);
            }

            return intent;
        }

        private IReadOnlyList<PlayerObservation> WithFeltContact(IReadOnlyList<PlayerObservation> players)
        {
            feltNow = feltPlayerId;
            if (feltPlayerId < 0)
            {
                return players;
            }

            feltScratch.Clear();
            for (int i = 0; i < players.Count; i++)
            {
                if (players[i].PlayerId != feltPlayerId)
                {
                    feltScratch.Add(players[i]);
                }
            }

            // Within arm's reach, in the room it was felt in: nothing about where the player goes next.
            feltScratch.Add(new PlayerObservation
            {
                PlayerId = feltPlayerId,
                Room = feltRoom,
                Distance = 1f,
                Visible = true,
                NoiseLevel = 1f
            });
            feltPlayerId = -1;
            return feltScratch;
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

        private bool IsClose(PlayerObservation p) => p.Distance <= tuning.CloseSenseRange && !p.Walled;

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

                // A body just felt outranks anything merely noticed this tick.
                if (p.PlayerId == feltNow) score += 4;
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
                if (State == OniState.Ambush)
                {
                    LeaveAmbush();
                }

                ReportEvidence(target);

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

            // A player it saw a moment ago outranks a door pushed somewhere else (the user's playtest, 2026-11-03: since the onis hear
            // each other's doors, sight breaking for a moment let an ally's door take the oni off the chase). While the memory is
            // fresh, only a door of the room the player was last in is heard: that is the player getting away through it.
            bool chasingMemory = lastKnownRoom.HasValue && clock - lastKnownAt <= tuning.ChaseMemorySeconds;
            if (glimpsedLight.HasValue && (!chasingMemory || glimpsedLight.Value == lastKnownRoom))
            {
                // A lit spot, answered like a heard door: look at that room, and the belief map is pulled to it like a sound.
                RoomId lit = glimpsedLight.Value;
                if (State == OniState.Ambush)
                {
                    LeaveAmbush();
                }

                if (clock >= nextHeardReportAt)
                {
                    intel.ReportHeard(lit);
                    nextHeardReportAt = clock + 0.5f;
                }

                SetState(OniState.Investigate);
                searchCenter = lit;
                searchUntil = clock + tuning.SearchSeconds;
                goal = lit;
                scanUntil = 0f;
                return;
            }

            if (TryHearDoor(doorNoises, out RoomId doorRoom, chasingMemory ? lastKnownRoom : null))
            {
                if (State == OniState.Ambush)
                {
                    LeaveAmbush();
                }

                SetState(OniState.Investigate);
                searchCenter = doorRoom;
                searchUntil = clock + tuning.SearchSeconds;
                goal = doorRoom;
                scanUntil = 0f;
                return;
            }

            if (State == OniState.Ambush)
            {
                ContinueAmbush();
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

            if (tuning.UseBeliefMap && intel.TryBeginAmbush(oniId, currentRoom, out AmbushSpot spot, CanTraverseEdge))
            {
                BeginAmbush(spot);
                return;
            }

            SetState(OniState.Patrol);
        }

        private void ReportEvidence(PlayerObservation target)
        {
            if (target.Visible || IsClose(target))
            {
                intel.ReportSeen(target.Room);
            }
            else if (clock >= nextHeardReportAt)
            {
                // Throttled: a pull every frame would turn "heard" into "seen".
                intel.ReportHeard(target.Room);
                nextHeardReportAt = clock + 0.5f;
            }
        }

        private void BeginAmbush(AmbushSpot spot)
        {
            ambushSpot = spot;
            ambushHolding = false;
            ambushBeganAt = clock;
            goal = spot.Room;
            SetState(OniState.Ambush);
        }

        private void ContinueAmbush()
        {
            if (!ambushSpot.HasValue)
            {
                SetState(OniState.Patrol);
                return;
            }

            if (!ambushHolding && clock - ambushBeganAt >= intel.Tuning.AmbushGiveUpSeconds)
            {
                // Never settled at the spot (blocked, or the engine could not reach it): give the slot back.
                intel.EndAmbush(oniId);
                ambushSpot = null;
                goal = null;
                SetState(OniState.Patrol);
                return;
            }

            if (currentRoom != ambushSpot.Value.Room || !AtAmbushSpot)
            {
                // Still on the way: the waiting does not start until the oni is really there.
                ambushHolding = false;
                return;
            }

            if (!ambushHolding)
            {
                ambushHolding = true;
                ambushHoldUntil = clock + intel.Tuning.AmbushHoldSeconds;
            }

            if (clock >= ambushHoldUntil)
            {
                intel.EndAmbush(oniId);
                ambushSpot = null;
                ambushHolding = false;
                goal = null;
                SetState(OniState.Patrol);
            }
        }

        /// <summary>Gives up an ambush because something came up; the claim is released without counting as a finished turn.</summary>
        private void LeaveAmbush()
        {
            intel.ReleaseClaim(oniId);
            ambushSpot = null;
            ambushHolding = false;
        }

        private OniIntent BuildIntent(IReadOnlyList<PlayerObservation> players, int targetIndex)
        {
            IsExploring = false;
            OniIntent intent = new OniIntent { State = State, TargetPlayerId = targetPlayerId };

            if (State == OniState.Chase && targetIndex >= 0)
            {
                PlayerObservation target = players[targetIndex];
                bool canDirectPursue = IsSameRoom(target) ||
                    (target.Visible && target.Distance <= tuning.DirectPursuitRange &&
                     (CanTraverseEdge == null || CanTraverseEdge(currentRoom, target.Room)));
                if (canDirectPursue)
                {
                    exploreGoal = null;
                    fallbackGoal = null;
                    intent.PursueDirect = true;
                    return intent;
                }
            }

            if (State == OniState.Ambush && ambushSpot.HasValue)
            {
                exploreGoal = null;
                fallbackGoal = null;
                intent.AmbushRoom = ambushSpot.Value.Room;
                intent.AmbushWatch = ambushSpot.Value.Watch;
                if (currentRoom == ambushSpot.Value.Room)
                {
                    intent.Hold = true;
                    intent.NextRoom = currentRoom;
                }
                else
                {
                    intent.NextRoom = NextStepToward(ambushSpot.Value.Room, out _);
                }

                return intent;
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

            intent.NextRoom = NextStepToward(goal.Value, out bool exploring);
            IsExploring = exploring;
            intent.Exploring = exploring;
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

        /// <summary>
        /// Loudest heard door noise wins; the oni goes to the side of the door it is not on. With <paramref name="onlyRoom"/>, only a
        /// door of that room is heard (the rest are left for later: their ids are not marked handled).
        /// </summary>
        private bool TryHearDoor(IReadOnlyList<DoorNoise> doorNoises, out RoomId target, RoomId? onlyRoom = null)
        {
            target = default;
            bool found = false;
            float bestLoudness = -1f;
            long bestId = handledNoiseId;
            DoorNoise bestNoise = default;
            for (int i = 0; i < doorNoises.Count; i++)
            {
                DoorNoise noise = doorNoises[i];
                if (noise.Id <= handledNoiseId)
                {
                    continue;
                }

                if (onlyRoom.HasValue && noise.RoomA != onlyRoom.Value && noise.RoomB != onlyRoom.Value)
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
                bestNoise = noise;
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
                intel.ReportDoorNoise(bestNoise.RoomA, bestNoise.RoomB);
            }

            return found;
        }

        private int PathLength(RoomId from, RoomId to)
        {
            int steps = 0;
            RoomId at = from;
            while (at != to && steps < 64 && RoomPathing.TryNextStep(layout, at, to, out at, CanTraverseEdge))
            {
                steps++;
            }

            return at == to ? steps : int.MaxValue;
        }

        private RoomId NextStepToward(RoomId destination, out bool exploring)
        {
            exploring = false;
            if (destination != currentRoom &&
                RoomPathing.TryNextStep(layout, currentRoom, destination, out RoomId step, CanTraverseEdge))
            {
                fallbackGoal = null;
                exploring = cognitiveMap != null && cognitiveMap.IsUncertain && !cognitiveMap.IsExplored(destination);
                exploreGoal = exploring ? destination : (RoomId?)null;
                return step;
            }

            if (cognitiveMap != null && cognitiveMap.IsUncertain)
            {
                if (exploreGoal.HasValue &&
                    exploreGoal.Value != currentRoom &&
                    !cognitiveMap.IsExplored(exploreGoal.Value) &&
                    RoomPathing.TryNextStep(layout, currentRoom, exploreGoal.Value, out RoomId expStep, CanTraverseEdge))
                {
                    fallbackGoal = null;
                    exploring = true;
                    return expStep;
                }

                exploreGoal = ChooseExplorationGoal();
                if (exploreGoal.HasValue &&
                    RoomPathing.TryNextStep(layout, currentRoom, exploreGoal.Value, out RoomId newExpStep, CanTraverseEdge))
                {
                    fallbackGoal = null;
                    exploring = true;
                    return newExpStep;
                }
            }

            exploreGoal = null;
            if (fallbackGoal.HasValue &&
                fallbackGoal.Value != currentRoom &&
                RoomPathing.TryNextStep(layout, currentRoom, fallbackGoal.Value, out RoomId fbStep, CanTraverseEdge))
            {
                return fbStep;
            }

            fallbackGoal = RandomNeighbor();
            return fallbackGoal ?? currentRoom;
        }

        private RoomId? RandomNeighbor()
        {
            IReadOnlyList<RoomId> neighbors = layout.Neighbors(currentRoom);
            if (neighbors.Count == 0) return null;

            if (CanTraverseEdge != null)
            {
                List<RoomId> traversable = new List<RoomId>(neighbors.Count);
                for (int i = 0; i < neighbors.Count; i++)
                {
                    if (CanTraverseEdge(currentRoom, neighbors[i]))
                    {
                        traversable.Add(neighbors[i]);
                    }
                }
                if (traversable.Count > 0)
                {
                    return traversable[random.NextInt(traversable.Count)];
                }
            }

            return neighbors[random.NextInt(neighbors.Count)];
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
            if (next == OniState.Chase)
            {
                intel.ReleaseClaim(oniId);
            }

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

            if (cognitiveMap != null && cognitiveMap.IsUncertain &&
                searchCenter.Value != currentRoom &&
                !RoomPathing.TryNextStep(layout, currentRoom, searchCenter.Value, out _, CanTraverseEdge))
            {
                RoomId? explore = ChooseExplorationGoal();
                if (explore.HasValue)
                {
                    return explore;
                }
            }

            if (tuning.UseBeliefMap)
            {
                RoomId? likely = intel.PickRoom(oniId, currentRoom, random, null, CanTraverseEdge);
                if (likely.HasValue)
                {
                    return likely;
                }
            }

            if (cognitiveMap != null && cognitiveMap.IsUncertain)
            {
                RoomId? explore = ChooseExplorationGoal();
                if (explore.HasValue)
                {
                    return explore;
                }
            }

            scratch.Clear();
            RoomPathing.CollectWithin(layout, searchCenter.Value, 0, tuning.SearchRadiusRooms, scratch, CanTraverseEdge);
            scratch.Remove(currentRoom);
            return scratch.Count == 0 ? (RoomId?)null : scratch[random.NextInt(scratch.Count)];
        }

        /// <summary>Just in from <see cref="cameFrom"/> (within <see cref="OniTuning.NoBacktrackSeconds"/>) and the way to <paramref name="target"/> starts back into it.</summary>
        private bool Backtracks(RoomId target)
        {
            if (!cameFrom.HasValue || clock - arrivedAt >= tuning.NoBacktrackSeconds || target == currentRoom)
            {
                return false;
            }

            if (target == cameFrom.Value)
            {
                return true;
            }

            return RoomPathing.TryNextStep(layout, currentRoom, target, out RoomId step, CanTraverseEdge) && step == cameFrom.Value;
        }

        private List<System.Func<RoomId, bool>> BuildSkips()
        {
            bool avoiding = AnyAllySeen();
            bool backtrackWindow = cameFrom.HasValue && clock - arrivedAt < tuning.NoBacktrackSeconds;
            // In order: neither back the way it came nor toward a seen ally; then not back (a U-turn through the door it just came
            // through is what shows); then not toward the ally; then anything.
            var skips = new List<System.Func<RoomId, bool>>();
            if (avoiding && backtrackWindow) skips.Add(room => LeadsThroughAlly(room) || Backtracks(room));
            if (backtrackWindow) skips.Add(Backtracks);
            if (avoiding) skips.Add(LeadsThroughAlly);
            return skips;
        }

        private RoomId? ChooseExplorationGoal()
        {
            if (cognitiveMap == null || !cognitiveMap.IsUncertain)
            {
                return null;
            }

            cognitiveMap.CollectFrontiers(currentRoom, frontierScratch, CanTraverseEdge);
            if (frontierScratch.Count == 0)
            {
                return null;
            }

            List<System.Func<RoomId, bool>> skips = BuildSkips();
            foreach (System.Func<RoomId, bool> skip in skips)
            {
                RoomId? picked = intel.PickFrontier(oniId, currentRoom, frontierScratch, random, skip, tuning.UseBeliefMap);
                if (picked.HasValue)
                {
                    return picked;
                }
            }

            RoomId? chosen = intel.PickFrontier(oniId, currentRoom, frontierScratch, random, null, tuning.UseBeliefMap);
            if (chosen.HasValue)
            {
                return chosen;
            }

            // All frontiers are claimed by allies in shared-intel setups: pick randomly among closest frontiers so it never stalls.
            int minDist = frontierScratch[0].Distance;
            for (int i = 1; i < frontierScratch.Count; i++)
            {
                if (frontierScratch[i].Distance < minDist)
                {
                    minDist = frontierScratch[i].Distance;
                }
            }

            int closestCount = 0;
            for (int i = 0; i < frontierScratch.Count; i++)
            {
                if (frontierScratch[i].Distance == minDist)
                {
                    closestCount++;
                }
            }

            int pick = random != null ? random.NextInt(closestCount) : 0;
            for (int i = 0; i < frontierScratch.Count; i++)
            {
                if (frontierScratch[i].Distance == minDist)
                {
                    if (pick == 0)
                    {
                        return frontierScratch[i].Room;
                    }

                    pick--;
                }
            }

            return frontierScratch[0].Room;
        }

        private RoomId? ChoosePatrolRoom()
        {
            if (cognitiveMap != null && cognitiveMap.IsUncertain)
            {
                RoomId? explore = ChooseExplorationGoal();
                if (explore.HasValue)
                {
                    return explore;
                }
            }

            List<System.Func<RoomId, bool>> skips = BuildSkips();
            if (tuning.UseBeliefMap)
            {
                RoomId? likely = null;
                foreach (System.Func<RoomId, bool> skip in skips)
                {
                    likely = intel.PickRoom(oniId, currentRoom, random, skip, CanTraverseEdge);
                    if (likely.HasValue)
                    {
                        break;
                    }
                }

                likely = likely ?? intel.PickRoom(oniId, currentRoom, random, null, CanTraverseEdge);
                if (likely.HasValue)
                {
                    return likely;
                }
            }

            scratch.Clear();
            RoomPathing.CollectWithin(layout, currentRoom, tuning.PatrolMinRooms, tuning.PatrolMaxRooms, scratch, CanTraverseEdge);
            foreach (System.Func<RoomId, bool> skip in skips)
            {
                if (scratch.Exists(room => !skip(room)))
                {
                    scratch.RemoveAll(room => skip(room));
                    break;
                }
            }

            return scratch.Count == 0 ? RandomNeighbor() : scratch[random.NextInt(scratch.Count)];
        }
    }
}
