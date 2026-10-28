using System.Collections.Generic;

namespace HideNSeek.Core
{
    /// <summary>Breadth-first queries over an <see cref="IMapLayout"/>. Neighbor order makes results deterministic.</summary>
    public static class RoomPathing
    {
        /// <summary>First room to enter when walking the shortest path from <paramref name="from"/> to <paramref name="to"/>.</summary>
        public static bool TryNextStep(
            IMapLayout layout, RoomId from, RoomId to, out RoomId step, System.Func<RoomId, RoomId, bool> canTraverse = null)
        {
            step = default;
            if (from == to || !layout.Contains(from) || !layout.Contains(to))
            {
                return false;
            }

            Queue<RoomId> queue = new Queue<RoomId>();
            Dictionary<RoomId, RoomId> previous = new Dictionary<RoomId, RoomId>();
            queue.Enqueue(from);
            previous[from] = from;

            while (queue.Count > 0)
            {
                RoomId current = queue.Dequeue();
                if (current == to)
                {
                    break;
                }

                foreach (RoomId neighbor in layout.Neighbors(current))
                {
                    if (!previous.ContainsKey(neighbor))
                    {
                        if (canTraverse != null && !canTraverse(current, neighbor))
                        {
                            continue;
                        }

                        previous[neighbor] = current;
                        queue.Enqueue(neighbor);
                    }
                }
            }

            if (!previous.ContainsKey(to))
            {
                return false;
            }

            RoomId node = to;
            while (previous[node] != from)
            {
                node = previous[node];
            }

            step = node;
            return true;
        }

        /// <summary>Appends rooms whose walking distance from <paramref name="from"/> is within [min, max].</summary>
        public static void CollectWithin(
            IMapLayout layout, RoomId from, int minDistance, int maxDistance, List<RoomId> results,
            System.Func<RoomId, RoomId, bool> canTraverse = null)
        {
            if (!layout.Contains(from))
            {
                return;
            }

            Queue<RoomId> queue = new Queue<RoomId>();
            Dictionary<RoomId, int> distance = new Dictionary<RoomId, int> { [from] = 0 };
            queue.Enqueue(from);

            while (queue.Count > 0)
            {
                RoomId room = queue.Dequeue();
                int d = distance[room];
                if (d >= minDistance && d <= maxDistance)
                {
                    results.Add(room);
                }

                if (d >= maxDistance)
                {
                    continue;
                }

                foreach (RoomId neighbor in layout.Neighbors(room))
                {
                    if (!distance.ContainsKey(neighbor))
                    {
                        if (canTraverse != null && !canTraverse(room, neighbor))
                        {
                            continue;
                        }

                        distance[neighbor] = d + 1;
                        queue.Enqueue(neighbor);
                    }
                }
            }
        }
    }
}
