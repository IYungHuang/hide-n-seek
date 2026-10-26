using System;
using System.Collections.Generic;

namespace HideNSeek.Core
{
    /// <summary>
    /// Generates organic, braided hexagonal mazes with procedural walls, doors, and topological spawn/exit points.
    /// Pure Core logic with zero engine references.
    /// </summary>
    public sealed class ProceduralHoneycombGenerator : IMazeGenerator
    {
        private sealed class DisjointSet
        {
            private readonly Dictionary<RoomId, RoomId> parent = new Dictionary<RoomId, RoomId>();

            public DisjointSet(IEnumerable<RoomId> rooms)
            {
                foreach (RoomId r in rooms)
                {
                    parent[r] = r;
                }
            }

            public RoomId Find(RoomId x)
            {
                if (parent[x] != x)
                {
                    parent[x] = Find(parent[x]);
                }
                return parent[x];
            }

            public bool Union(RoomId x, RoomId y)
            {
                RoomId rootX = Find(x);
                RoomId rootY = Find(y);
                if (rootX == rootY)
                {
                    return false;
                }

                parent[rootX] = rootY;
                return true;
            }
        }

        public MazeTopology Generate(MazeGenParams parameters)
        {
            int width = Math.Max(2, parameters.Width);
            int height = Math.Max(2, parameters.Height);
            IRandom rng = new SeededRandom(parameters.Seed);

            // Step 1: Initialize all grid rooms
            List<RoomId> allRooms = new List<RoomId>(width * height);
            for (int r = 0; r < height; r++)
            {
                for (int q = 0; q < width; q++)
                {
                    allRooms.Add(new RoomId(q, r));
                }
            }

            // Step 2: Carve out boundary rooms to create organic honeycomb silhouettes
            HashSet<RoomId> active = new HashSet<RoomId>(allRooms);
            if (parameters.CarveRatio > 0f && allRooms.Count >= 8)
            {
                int maxCarve = Math.Max(1, (int)(allRooms.Count * parameters.CarveRatio));
                List<RoomId> candidates = GetCarveCandidates(active, width, height);
                Shuffle(candidates, rng);

                int carved = 0;
                foreach (RoomId candidate in candidates)
                {
                    if (carved >= maxCarve) break;

                    active.Remove(candidate);
                    if (IsConnected(active))
                    {
                        carved++;
                    }
                    else
                    {
                        active.Add(candidate); // Revert if it disconnects the map
                    }
                }
            }

            // Step 3: Collect all internal shared edges between active rooms
            List<MazeEdge> allEdges = new List<MazeEdge>();
            HashSet<MazeEdge> seenEdges = new HashSet<MazeEdge>();

            foreach (RoomId room in active)
            {
                for (int e = 0; e < 6; e++)
                {
                    (int dq, int dr) = MazeTopology.EdgeOffsets[e];
                    RoomId neighbor = new RoomId(room.Q + dq, room.R + dr);
                    if (active.Contains(neighbor))
                    {
                        MazeEdge edge = new MazeEdge(room, neighbor);
                        if (seenEdges.Add(edge))
                        {
                            allEdges.Add(edge);
                        }
                    }
                }
            }

            // Step 4: Kruskal's algorithm to form spanning tree (guarantees 100% reachability)
            Shuffle(allEdges, rng);
            DisjointSet dsu = new DisjointSet(active);
            Dictionary<MazeEdge, MazeEdgeKind> edgeMap = new Dictionary<MazeEdge, MazeEdgeKind>();
            List<MazeEdge> cycleEdges = new List<MazeEdge>();

            foreach (MazeEdge edge in allEdges)
            {
                if (dsu.Union(edge.RoomA, edge.RoomB))
                {
                    edgeMap[edge] = MazeEdgeKind.OpenDoor;
                }
                else
                {
                    cycleEdges.Add(edge);
                }
            }

            // Step 5: Braiding / Loops (re-add a percentage of cycle edges as doors to prevent dead-end traps)
            Shuffle(cycleEdges, rng);
            int loopsToAdd = Math.Max(1, (int)(cycleEdges.Count * Math.Clamp(parameters.LoopRatio, 0.1f, 0.8f)));
            for (int i = 0; i < cycleEdges.Count; i++)
            {
                if (i < loopsToAdd)
                {
                    edgeMap[cycleEdges[i]] = MazeEdgeKind.OpenDoor;
                }
                else
                {
                    edgeMap[cycleEdges[i]] = MazeEdgeKind.SolidWall;
                }
            }

            // Step 6: Determine Spawn and Exit via Topological Diameter (furthest BFS distance)
            RoomId spawnCoord;
            RoomId exitCoord;
            if (parameters.CarveRatio <= 0.001f && active.Contains(new RoomId(0, 0)))
            {
                spawnCoord = new RoomId(0, 0);
                exitCoord = BFSFurthest(spawnCoord, active, edgeMap);
            }
            else
            {
                FindFarthestPair(active, edgeMap, rng, out spawnCoord, out exitCoord);
            }

            return new MazeTopology(width, height, active, edgeMap, spawnCoord, exitCoord);
        }

        private static List<RoomId> GetCarveCandidates(HashSet<RoomId> active, int width, int height)
        {
            List<RoomId> candidates = new List<RoomId>();
            foreach (RoomId room in active)
            {
                int neighborCount = 0;
                for (int e = 0; e < 6; e++)
                {
                    (int dq, int dr) = MazeTopology.EdgeOffsets[e];
                    if (active.Contains(new RoomId(room.Q + dq, room.R + dr)))
                    {
                        neighborCount++;
                    }
                }

                // Rooms on the boundary have fewer than 5 active neighbors
                if (neighborCount <= 4)
                {
                    candidates.Add(room);
                }
            }
            return candidates;
        }

        private static bool IsConnected(HashSet<RoomId> rooms)
        {
            if (rooms.Count <= 1) return true;

            using var enumerator = rooms.GetEnumerator();
            enumerator.MoveNext();
            RoomId start = enumerator.Current;

            HashSet<RoomId> visited = new HashSet<RoomId>();
            Queue<RoomId> queue = new Queue<RoomId>();
            queue.Enqueue(start);
            visited.Add(start);

            while (queue.Count > 0)
            {
                RoomId curr = queue.Dequeue();
                for (int e = 0; e < 6; e++)
                {
                    (int dq, int dr) = MazeTopology.EdgeOffsets[e];
                    RoomId neighbor = new RoomId(curr.Q + dq, curr.R + dr);
                    if (rooms.Contains(neighbor) && visited.Add(neighbor))
                    {
                        queue.Enqueue(neighbor);
                    }
                }
            }

            return visited.Count == rooms.Count;
        }

        private static void FindFarthestPair(
            HashSet<RoomId> rooms,
            Dictionary<MazeEdge, MazeEdgeKind> edges,
            IRandom rng,
            out RoomId spawn,
            out RoomId exit)
        {
            List<RoomId> list = new List<RoomId>(rooms);
            RoomId seedNode = list[rng.NextInt(list.Count)];

            // First BFS finds one endpoint of the diameter
            RoomId endpointA = BFSFurthest(seedNode, rooms, edges);

            // Second BFS from endpointA finds the farthest opposite room
            RoomId endpointB = BFSFurthest(endpointA, rooms, edges);

            spawn = endpointA;
            exit = endpointB;
        }

        private static RoomId BFSFurthest(
            RoomId start,
            HashSet<RoomId> rooms,
            Dictionary<MazeEdge, MazeEdgeKind> edges)
        {
            Queue<RoomId> queue = new Queue<RoomId>();
            HashSet<RoomId> visited = new HashSet<RoomId>();
            queue.Enqueue(start);
            visited.Add(start);

            RoomId furthest = start;

            while (queue.Count > 0)
            {
                RoomId curr = queue.Dequeue();
                furthest = curr;

                for (int e = 0; e < 6; e++)
                {
                    (int dq, int dr) = MazeTopology.EdgeOffsets[e];
                    RoomId neighbor = new RoomId(curr.Q + dq, curr.R + dr);
                    if (rooms.Contains(neighbor) && !visited.Contains(neighbor))
                    {
                        MazeEdge edge = new MazeEdge(curr, neighbor);
                        if (edges.TryGetValue(edge, out MazeEdgeKind kind) && kind == MazeEdgeKind.OpenDoor)
                        {
                            visited.Add(neighbor);
                            queue.Enqueue(neighbor);
                        }
                    }
                }
            }

            return furthest;
        }

        private static void Shuffle<T>(List<T> list, IRandom rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.NextInt(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}
