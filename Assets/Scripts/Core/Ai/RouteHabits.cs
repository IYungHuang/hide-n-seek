using System.Collections.Generic;

namespace HideNSeek.Core
{
    /// <summary>Counts how often the player was seen or heard moving from one room to an adjacent one. Single-run data.</summary>
    public sealed class RouteHabits
    {
        private readonly Dictionary<(RoomId from, RoomId to), int> counts = new Dictionary<(RoomId, RoomId), int>();
        private readonly Dictionary<RoomId, int> totals = new Dictionary<RoomId, int>();

        public void Record(RoomId from, RoomId to)
        {
            counts.TryGetValue((from, to), out int count);
            counts[(from, to)] = count + 1;
            totals.TryGetValue(from, out int total);
            totals[from] = total + 1;
        }

        /// <summary>Share of the transitions out of <paramref name="from"/> that went to <paramref name="to"/>; 0 if none recorded.</summary>
        public float Frequency(RoomId from, RoomId to)
        {
            if (!totals.TryGetValue(from, out int total) || total == 0)
            {
                return 0f;
            }

            counts.TryGetValue((from, to), out int count);
            return (float)count / total;
        }

        public void Reset()
        {
            counts.Clear();
            totals.Clear();
        }

        /// <summary>Drops recorded transitions entering or leaving any room in <paramref name="invalidatedRooms"/> (null clears all).</summary>
        public void Invalidate(IReadOnlyCollection<RoomId> invalidatedRooms)
        {
            if (invalidatedRooms == null)
            {
                Reset();
                return;
            }

            if (invalidatedRooms.Count == 0 || counts.Count == 0)
            {
                return;
            }

            HashSet<RoomId> stale = new HashSet<RoomId>(invalidatedRooms);
            List<(RoomId from, RoomId to)> toRemove = new List<(RoomId from, RoomId to)>();
            foreach ((RoomId from, RoomId to) key in counts.Keys)
            {
                if (stale.Contains(key.from) || stale.Contains(key.to))
                {
                    toRemove.Add(key);
                }
            }

            if (toRemove.Count == 0)
            {
                return;
            }

            for (int i = 0; i < toRemove.Count; i++)
            {
                counts.Remove(toRemove[i]);
            }

            totals.Clear();
            foreach (KeyValuePair<(RoomId from, RoomId to), int> entry in counts)
            {
                totals.TryGetValue(entry.Key.from, out int total);
                totals[entry.Key.from] = total + entry.Value;
            }
        }
    }
}
