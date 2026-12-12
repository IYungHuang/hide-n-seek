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

        /// <summary>Exit goal markers; culled from the map preview camera unless the Exit Radar capability is active.</summary>
        public const int MapExit = 13;

        /// <summary>Tactical pickup items; culled from the map preview camera unless the Supply Sensor capability is active.</summary>
        public const int MapPickup = 14;

        /// <summary>First player's hands and throw arc, drawn only by that player's near camera; the next player uses the next layer.</summary>
        public const int FirstViewmodel = 15;

        /// <summary>First player's headless body, drawn only by that player's own camera (looking down shows chest and feet, never the head); the next player uses the next layer.</summary>
        public const int SelfBody = 17;

        /// <summary>First player's own forearms and held item while a hand mode is active, drawn only by that player's hands camera (narrow FOV, pulled back); the next player uses the next layer.</summary>
        public const int SelfHands = 19;

        /// <summary>First player's forearms and hands as everyone else (teammate, spectate, map) sees them; the next player uses the next layer.</summary>
        public const int OthersArms = 21;

        /// <summary>
        /// The rooms' ceilings (the user, 2026-11-09: the rooms have ceilings, the graybox did not show them yet): seen from inside the
        /// maze, hidden from every camera that looks down on it (map, god view, observe camera).
        /// </summary>
        public const int Ceiling = 24;

        /// <summary>
        /// See-through physical barriers such as A-2 industrial wire mesh: solid to bodies, throws and grabs
        /// (<see cref="Queries"/>), but transparent to vision rays, vision fans and flashlight beams (<see cref="SightQueries"/>).
        /// </summary>
        public const int SeeThroughBarrier = 25;

        /// <summary>
        /// The mask for queries that mean "anything solid there": every layer but the onis' shin and foot bodies
        /// (<see cref="OniFeet.Layer"/>), which only exist to meet movable props and are no surface to see, stand or step on.
        /// </summary>
        public const int Queries = ~(1 << OniFeet.Layer);

        /// <summary>
        /// The mask for line-of-sight and flashlight queries: <see cref="Queries"/> excluding <see cref="SeeThroughBarrier"/>.
        /// </summary>
        public const int SightQueries = Queries & ~(1 << SeeThroughBarrier);
    }
}
