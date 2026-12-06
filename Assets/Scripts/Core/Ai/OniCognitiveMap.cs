using System;
using System.Collections.Generic;

namespace HideNSeek.Core
{
    /// <summary>
    /// One oni's own remembered map of the floor (B-029 plan 3).
    /// Before a reconfiguration (and on still floors 1-2) it delegates straight to <see cref="Truth"/>.
    /// After a reconfiguration it enters uncertainty: it knows only the room the oni stands in and the open doors it has
    /// walked into or seen from explored rooms. Unexplored rooms have no outgoing neighbors, so pathing, prediction,
    /// and ambush placement never read the real new layout ahead of exploration.
    /// </summary>
    public sealed class OniCognitiveMap : IMapLayout
    {
        private readonly IMapLayout truth;
        private readonly HashSet<RoomId> explored = new HashSet<RoomId>();
        private readonly Dictionary<RoomId, RoomId?[]> knownByEdge = new Dictionary<RoomId, RoomId?[]>();
        private readonly Dictionary<RoomId, RoomId[]> knownNeighbors = new Dictionary<RoomId, RoomId[]>();
        private bool uncertain;

        public OniCognitiveMap(IMapLayout truth)
        {
            if (truth == null)
            {
                throw new ArgumentNullException(nameof(truth));
            }

            this.truth = truth;
        }

        public IMapLayout Truth => truth;

        public IReadOnlyList<RoomId> Rooms => truth.Rooms;

        public bool IsUncertain => uncertain;

        public int ExploredCount => uncertain ? explored.Count : truth.Rooms.Count;

        public bool Contains(RoomId room) => truth.Contains(room);

        public bool IsExplored(RoomId room) => !uncertain || explored.Contains(room);

        /// <summary>Clears uncertainty so the cognitive map matches <see cref="Truth"/> completely (round reset / initial build).</summary>
        public void ResetFull()
        {
            uncertain = false;
            explored.Clear();
            knownByEdge.Clear();
            knownNeighbors.Clear();
        }

        /// <summary>
        /// Marks the layout uncertain after a floor reconfiguration and records only <paramref name="currentRoom"/>
        /// and its immediate live exits.
        /// </summary>
        public void OnReconfigured(RoomId currentRoom)
        {
            uncertain = true;
            explored.Clear();
            knownByEdge.Clear();
            knownNeighbors.Clear();
            ObserveRoom(currentRoom);
        }

        /// <summary>
        /// Records <paramref name="room"/> as explored and refreshes its six live edges from <see cref="Truth"/>.
        /// Any previously remembered neighbor that is no longer connected also has its reverse edge cleared if explored.
        /// </summary>
        public bool ObserveRoom(RoomId room)
        {
            if (!uncertain || !truth.Contains(room))
            {
                return false;
            }

            bool newlyExplored = explored.Add(room);
            if (!knownByEdge.TryGetValue(room, out RoomId?[] row))
            {
                row = new RoomId?[6];
                knownByEdge[room] = row;
                knownNeighbors[room] = Array.Empty<RoomId>();
            }

            bool changed = false;
            for (int e = 0; e < 6; e++)
            {
                RoomId? live = truth.TryGetNeighbor(room, e, out RoomId nb) ? (RoomId?)nb : null;
                if (!NullableEquals(row[e], live))
                {
                    if (row[e].HasValue)
                    {
                        RoomId oldNb = row[e].Value;
                        int opp = (e + 3) % 6;
                        if (knownByEdge.TryGetValue(oldNb, out RoomId?[] revRow) &&
                            revRow[opp].HasValue &&
                            revRow[opp].Value == room)
                        {
                            revRow[opp] = null;
                            RebuildNeighbors(oldNb);
                        }
                    }

                    row[e] = live;
                    changed = true;
                }
            }

            if (changed)
            {
                RebuildNeighbors(room);
            }

            return newlyExplored || changed;
        }

        public IReadOnlyList<RoomId> Neighbors(RoomId room)
        {
            if (!uncertain)
            {
                return truth.Neighbors(room);
            }

            return knownNeighbors.TryGetValue(room, out RoomId[] list) ? list : Array.Empty<RoomId>();
        }

        public bool TryGetNeighbor(RoomId room, int edgeIndex, out RoomId neighbor)
        {
            if (!uncertain)
            {
                return truth.TryGetNeighbor(room, edgeIndex, out neighbor);
            }

            neighbor = default;
            if (edgeIndex < 0 || edgeIndex >= 6 || !knownByEdge.TryGetValue(room, out RoomId?[] row) || !row[edgeIndex].HasValue)
            {
                return false;
            }

            neighbor = row[edgeIndex].Value;
            return true;
        }

        public bool TryContinue(RoomId from, RoomId via, out RoomId next)
        {
            if (!uncertain)
            {
                return truth.TryContinue(from, via, out next);
            }

            next = default;
            if (!knownByEdge.TryGetValue(from, out RoomId?[] fromRow) || !knownByEdge.TryGetValue(via, out RoomId?[] viaRow))
            {
                return false;
            }

            for (int e = 0; e < 6; e++)
            {
                if (fromRow[e].HasValue && fromRow[e].Value == via)
                {
                    if (viaRow[e].HasValue)
                    {
                        next = viaRow[e].Value;
                        return true;
                    }

                    return false;
                }
            }

            return false;
        }

        /// <summary>
        /// Collects unexplored frontier rooms reachable from <paramref name="from"/> through explored rooms,
        /// ordered by BFS distance (world-edge neighbor order for ties). Does not expand past unexplored rooms.
        /// </summary>
        public void CollectFrontiers(
            RoomId from,
            List<(RoomId Room, int Distance)> results,
            Func<RoomId, RoomId, bool> canTraverse = null)
        {
            results.Clear();
            if (!uncertain || !truth.Contains(from))
            {
                return;
            }

            Queue<RoomId> queue = new Queue<RoomId>();
            Dictionary<RoomId, int> distance = new Dictionary<RoomId, int> { [from] = 0 };
            queue.Enqueue(from);

            while (queue.Count > 0)
            {
                RoomId current = queue.Dequeue();
                int d = distance[current];
                if (!explored.Contains(current))
                {
                    results.Add((current, d));
                    continue;
                }

                IReadOnlyList<RoomId> neighbors = Neighbors(current);
                for (int i = 0; i < neighbors.Count; i++)
                {
                    RoomId next = neighbors[i];
                    if (!distance.ContainsKey(next))
                    {
                        if (canTraverse != null && !canTraverse(current, next))
                        {
                            continue;
                        }

                        distance[next] = d + 1;
                        queue.Enqueue(next);
                    }
                }
            }
        }

        /// <summary>True when <paramref name="room"/> is unexplored and directly reachable from at least one explored room.</summary>
        public bool IsFrontier(RoomId room)
        {
            if (!uncertain || explored.Contains(room))
            {
                return false;
            }

            foreach (RoomId[] list in knownNeighbors.Values)
            {
                for (int i = 0; i < list.Length; i++)
                {
                    if (list[i] == room)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private void RebuildNeighbors(RoomId room)
        {
            if (!knownByEdge.TryGetValue(room, out RoomId?[] row))
            {
                return;
            }

            List<RoomId> list = new List<RoomId>(6);
            for (int e = 0; e < 6; e++)
            {
                if (row[e].HasValue)
                {
                    list.Add(row[e].Value);
                }
            }

            knownNeighbors[room] = list.Count == 0 ? Array.Empty<RoomId>() : list.ToArray();
        }

        private static bool NullableEquals(RoomId? a, RoomId? b)
        {
            if (a.HasValue != b.HasValue)
            {
                return false;
            }

            return !a.HasValue || a.Value == b.Value;
        }
    }
}
