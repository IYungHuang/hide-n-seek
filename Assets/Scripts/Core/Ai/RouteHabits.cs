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
    }
}
