namespace HideNSeek
{
    /// <summary>Unity layers the graybox relies on. Layer 0 is everything else (floor, onis, vision fans, players).</summary>
    public static class GrayboxLayers
    {
        /// <summary>Door leaves while they do not block movement.</summary>
        public const int Leaf = Door.LeafLayer;

        /// <summary>Marker capsule of the first player; the next player uses the next layer.</summary>
        public const int FirstBody = 8;

        /// <summary>Real walls and door frames: tall and solid, seen from inside the maze, hidden from the map.</summary>
        public const int TallWall = 10;

        /// <summary>Onis and their vision fans: hidden from the opening map preview so it does not give their starts away.</summary>
        public const int Oni = 12;

        /// <summary>Knee-high copies of the walls with no collider, drawn only by the map camera so rooms stay visible from above.</summary>
        public const int MapWall = 11;
    }
}
