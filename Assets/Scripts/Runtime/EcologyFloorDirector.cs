using System;
using System.Collections.Generic;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Coordinates all active 12-floor ecology NPCs (<see cref="EcologyEntityAgent"/>) on the current floor:
    /// spawns via <see cref="FloorEcologyPlanner"/> respecting <see cref="EntityEcologyProfile.MaxActiveEntitiesPerFloor"/>,
    /// snapshots players/Onis/ecology agents, and dispatches <see cref="FactionTargetResolver.Resolve"/>
    /// with 4 Hz distant-AI throttling.
    /// </summary>
    public sealed class EcologyFloorDirector : MonoBehaviour
    {
        private const float DirectorPollIntervalSeconds = 0.05f;
        private const int PlayerEntityIdBase = 1000;
        private const int OniEntityIdBase = 2000;
        private const int AgentEntityIdBase = 3000;

        public static EcologyFloorDirector Instance { get; private set; }

        public int FloorNumber { get; private set; } = 1;
        public int ExistingOniCount { get; private set; }
        public RoomMap Map { get; private set; }
        public IReadOnlyList<EcologyEntityAgent> Agents => agents;
        public int TotalActiveEntityCount => ExistingOniCount + agents.Count;

        private readonly List<EcologyEntityAgent> agents = new List<EcologyEntityAgent>();
        private readonly List<EcologyEntitySnapshot> snapshots = new List<EcologyEntitySnapshot>(16);
        private readonly Dictionary<int, Transform> entityTransforms = new Dictionary<int, Transform>(16);
        private readonly Dictionary<int, OniController> entityOnis = new Dictionary<int, OniController>(8);
        private readonly Dictionary<int, PlayerRig> entityPlayers = new Dictionary<int, PlayerRig>(4);
        private readonly Dictionary<RoomId, int> playerRoomDistances = new Dictionary<RoomId, int>(32);
        private readonly Queue<RoomId> bfsQueue = new Queue<RoomId>(32);

        private GrayboxGame game;
        private float nextPollTime;

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            ClearAgents();
        }

        public void ClearAgents()
        {
            for (int i = 0; i < agents.Count; i++)
            {
                if (agents[i] != null)
                {
                    Destroy(agents[i].gameObject);
                }
            }

            agents.Clear();
            ExistingOniCount = 0;
        }

        public void BuildForFloor(
            int floorNumber,
            RoomMap roomMap,
            RoomId spawnRoom,
            RoomId chapelRoom,
            RoomId quarantineRoom,
            GrayboxGame activeGame,
            ulong seed)
        {
            ClearAgents();

            FloorNumber = Mathf.Max(1, floorNumber);
            Map = roomMap;
            game = activeGame;
            ExistingOniCount = activeGame != null ? activeGame.Onis.Count : 0;

            if (roomMap == null || roomMap.Layout == null)
            {
                return;
            }

            var allRooms = new List<RoomId>();
            foreach (RoomId id in roomMap.Layout.Rooms)
            {
                allRooms.Add(id);
            }

            if (allRooms.Count == 0)
            {
                return;
            }

            IRandom rng = SeededRandom.Derive(seed, 0xEC010601UL);
            IReadOnlyList<PlannedEcologySpawn> planned = FloorEcologyPlanner.PlanFloor(
                FloorNumber,
                ExistingOniCount,
                allRooms,
                spawnRoom,
                chapelRoom,
                quarantineRoom,
                rng);

            EcologyCharacterCatalog catalog = EcologyCharacterCatalog.Load();
            int maxEcologySpawns = Mathf.Max(0, EntityEcologyProfile.MaxActiveEntitiesPerFloor - ExistingOniCount);
            int spawnCount = planned != null ? Mathf.Min(planned.Count, maxEcologySpawns) : 0;

            for (int i = 0; i < spawnCount; i++)
            {
                PlannedEcologySpawn plan = planned[i];
                Room room = roomMap.Get(plan.Room);
                if (room == null)
                {
                    continue;
                }

                // Offset slightly from exact room center so agents never clip chapel altars or ward beds.
                float angle = (i * 2.15f) + 0.6f;
                Vector3 spawnPos = room.Center + new Vector3(Mathf.Cos(angle) * 1.65f, 0f, Mathf.Sin(angle) * 1.65f);

                GameObject agentObj = new GameObject($"Ecology_{plan.CharacterId}_{i + 1}");
                agentObj.transform.SetParent(transform, false);
                agentObj.transform.position = spawnPos;
                agentObj.transform.rotation = Quaternion.Euler(0f, angle * Mathf.Rad2Deg, 0f);

                EcologyEntityAgent agent = agentObj.AddComponent<EcologyEntityAgent>();
                agent.Initialize(
                    AgentEntityIdBase + i,
                    plan.CharacterId,
                    plan.Faction,
                    plan.Profile,
                    room,
                    roomMap,
                    catalog);

                agents.Add(agent);
            }

            TickThinkNow(forceAll: true);
        }

        private void Update()
        {
            if (agents.Count == 0 || Map == null)
            {
                return;
            }

            if (Time.time < nextPollTime)
            {
                return;
            }

            nextPollTime = Time.time + DirectorPollIntervalSeconds;
            TickThinkNow(forceAll: false);
        }

        /// <summary>
        /// Evaluates room-hop throttling and <see cref="FactionTargetResolver.Resolve"/> for all eligible agents.
        /// Pass <paramref name="forceAll"/> = true in tests to bypass per-agent think cooldowns.
        /// </summary>
        public void TickThinkNow(bool forceAll = false)
        {
            if (agents.Count == 0 || Map == null)
            {
                return;
            }

            ExistingOniCount = game != null ? game.Onis.Count : ExistingOniCount;
            Transform primaryPlayerLookTarget = UpdatePlayerRoomDistances();
            RebuildSnapshots();

            float now = Time.time;
            for (int i = 0; i < agents.Count; i++)
            {
                EcologyEntityAgent agent = agents[i];
                if (agent == null || !agent.IsAlive)
                {
                    continue;
                }

                int hops = ComputeAgentHopDistance(agent);
                agent.SetPlayerRoomDistance(hops, primaryPlayerLookTarget);

                if (!forceAll && now - agent.LastThinkTime < agent.CurrentThinkInterval)
                {
                    continue;
                }

                RoomId selfRoom = agent.CurrentRoom != null ? RoomMap.ToId(agent.CurrentRoom) : new RoomId(0, 0);
                EcologyEntitySnapshot selfSnap = new EcologyEntitySnapshot(
                    agent.EntityId,
                    agent.Faction,
                    agent.transform.position.x,
                    agent.transform.position.z,
                    selfRoom,
                    agent.CurrentNoiseLevel,
                    agent.IsAlive);

                Func<int, bool> hasLos = targetId => HasLineOfSight(agent, targetId);
                EcologyTargetDecision decision = FactionTargetResolver.Resolve(
                    selfSnap,
                    agent.Profile,
                    snapshots,
                    hasLos);

                entityTransforms.TryGetValue(decision.TargetEntityId, out Transform targetTransform);
                entityOnis.TryGetValue(decision.TargetEntityId, out OniController targetOni);
                entityPlayers.TryGetValue(decision.TargetEntityId, out PlayerRig targetPlayer);

                agent.ApplyDecision(decision, targetTransform, targetOni, targetPlayer, Map.NoiseLog);
            }
        }

        private Transform UpdatePlayerRoomDistances()
        {
            playerRoomDistances.Clear();
            bfsQueue.Clear();

            Transform primaryLookTarget = null;
            if (game == null || Map == null || Map.Layout == null)
            {
                return null;
            }

            for (int i = 0; i < game.Players.Count; i++)
            {
                PlayerRig rig = game.Players[i];
                if (rig == null || !rig.IsInPlay)
                {
                    continue;
                }

                if (primaryLookTarget == null)
                {
                    primaryLookTarget = rig.Camera != null ? rig.Camera.transform : rig.transform;
                }

                Room playerRoom = Map.Nearest(rig.transform.position);
                if (playerRoom == null)
                {
                    continue;
                }

                RoomId startId = RoomMap.ToId(playerRoom);
                if (!playerRoomDistances.ContainsKey(startId))
                {
                    playerRoomDistances[startId] = 0;
                    bfsQueue.Enqueue(startId);
                }
            }

            while (bfsQueue.Count > 0)
            {
                RoomId curr = bfsQueue.Dequeue();
                int dist = playerRoomDistances[curr];
                foreach (RoomId next in Map.Layout.Neighbors(curr))
                {
                    if (!playerRoomDistances.ContainsKey(next))
                    {
                        playerRoomDistances[next] = dist + 1;
                        bfsQueue.Enqueue(next);
                    }
                }
            }

            return primaryLookTarget;
        }

        private int ComputeAgentHopDistance(EcologyEntityAgent agent)
        {
            if (playerRoomDistances.Count == 0 || agent.CurrentRoom == null)
            {
                return 0;
            }

            RoomId id = RoomMap.ToId(agent.CurrentRoom);
            return playerRoomDistances.TryGetValue(id, out int hops) ? hops : EntityEcologyProfile.DistantRoomHopThreshold + 1;
        }

        private void RebuildSnapshots()
        {
            snapshots.Clear();
            entityTransforms.Clear();
            entityOnis.Clear();
            entityPlayers.Clear();

            if (game != null)
            {
                for (int i = 0; i < game.Players.Count; i++)
                {
                    PlayerRig rig = game.Players[i];
                    if (rig == null || !rig.IsInPlay)
                    {
                        continue;
                    }

                    int entityId = PlayerEntityIdBase + i;
                    Vector3 pos = rig.transform.position;
                    Room room = Map.Nearest(pos);
                    RoomId roomId = room != null ? RoomMap.ToId(room) : new RoomId(0, 0);
                    float noise = rig.Controller != null ? rig.Controller.NoiseLevel : 0f;
                    noise = Mathf.Max(noise, RecentRoomNoise(roomId));

                    snapshots.Add(new EcologyEntitySnapshot(
                        entityId,
                        EntityFaction.Survivor,
                        pos.x,
                        pos.z,
                        roomId,
                        noise,
                        isAlive: true));

                    entityTransforms[entityId] = rig.Camera != null ? rig.Camera.transform : rig.transform;
                    entityPlayers[entityId] = rig;
                }

                for (int i = 0; i < game.Onis.Count; i++)
                {
                    OniController oni = game.Onis[i];
                    if (oni == null)
                    {
                        continue;
                    }

                    int entityId = OniEntityIdBase + i;
                    Vector3 pos = oni.PhysicalPosition;
                    Room room = oni.CurrentRoom != null ? oni.CurrentRoom : Map.Nearest(pos);
                    RoomId roomId = room != null ? RoomMap.ToId(room) : new RoomId(0, 0);
                    float noise = oni.IsChasing ? 0.75f : 0.25f;

                    snapshots.Add(new EcologyEntitySnapshot(
                        entityId,
                        EntityFaction.FacilityOni,
                        pos.x,
                        pos.z,
                        roomId,
                        noise,
                        isAlive: true));

                    entityTransforms[entityId] = oni.transform;
                    entityOnis[entityId] = oni;
                }
            }

            for (int i = 0; i < agents.Count; i++)
            {
                EcologyEntityAgent agent = agents[i];
                if (agent == null || !agent.IsAlive)
                {
                    continue;
                }

                Vector3 pos = agent.transform.position;
                Room room = agent.CurrentRoom != null ? agent.CurrentRoom : Map.Nearest(pos);
                RoomId roomId = room != null ? RoomMap.ToId(room) : new RoomId(0, 0);

                snapshots.Add(new EcologyEntitySnapshot(
                    agent.EntityId,
                    agent.Faction,
                    pos.x,
                    pos.z,
                    roomId,
                    agent.CurrentNoiseLevel,
                    agent.IsAlive));

                entityTransforms[agent.EntityId] = agent.transform;
            }
        }

        private float RecentRoomNoise(RoomId roomId)
        {
            if (Map == null || Map.NoiseLog == null)
            {
                return 0f;
            }

            float maxLoudness = 0f;
            float now = Time.time;
            IReadOnlyList<DoorNoiseLog.Entry> entries = Map.NoiseLog.Entries;
            for (int i = 0; i < entries.Count; i++)
            {
                DoorNoiseLog.Entry entry = entries[i];
                if (now - entry.Time > DoorNoiseLog.LifetimeSeconds)
                {
                    continue;
                }

                if (entry.RoomA == roomId || entry.RoomB == roomId)
                {
                    float clamped = Mathf.Clamp01(entry.Loudness);
                    if (clamped > maxLoudness)
                    {
                        maxLoudness = clamped;
                    }
                }
            }

            return maxLoudness;
        }

        private bool HasLineOfSight(EcologyEntityAgent self, int targetEntityId)
        {
            if (self == null || !entityTransforms.TryGetValue(targetEntityId, out Transform target) || target == null)
            {
                return false;
            }

            Vector3 from = self.transform.position + Vector3.up * 1.45f;
            Vector3 to = target.position;
            if (to.y < 0.5f)
            {
                to.y += 1.35f;
            }

            return !Physics.Linecast(from, to, GrayboxLayers.SightQueries, QueryTriggerInteraction.Ignore);
        }
    }
}
