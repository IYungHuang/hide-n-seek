namespace HideNSeek.Core
{
    /// <summary>What happens to anything that goes over the edge of a room while the rooms are apart (moving rooms, D-075).</summary>
    public static class AbyssRules
    {
        /// <summary>A body whose position is lower than this (metres, floor at 0) has fallen into the gap and will not come back.</summary>
        public const float FallY = -6f;

        /// <summary>An oni that fell comes back this many seconds later, in the room farthest from every player.</summary>
        public const float OniRespawnSeconds = 10f;
    }
}
