namespace HideNSeek.Core
{
    /// <summary>How one oni sound is shared between a single pair of ears or two players' halves of the screen.</summary>
    public static class SplitAudio
    {
        /// <summary>
        /// Where to put the sound for one listener. <paramref name="relativeRight"/> is -1 (left) to 1 (right) on that
        /// listener's own right hand. One player hears the true side; with two, player 0 keeps the left half (-1..0)
        /// and player 1 the right (0..1), so each hears the oni somewhere in their own half.
        /// </summary>
        public static float Pan(int playerIndex, int playerCount, float relativeRight)
        {
            float side = Clamp(relativeRight, -1f, 1f);
            if (playerCount <= 1)
            {
                return side;
            }

            return playerIndex <= 0 ? (side - 1f) * 0.5f : (side + 1f) * 0.5f;
        }

        /// <summary>Linear falloff: full volume inside <paramref name="minDistance"/>, silent at and beyond the max.</summary>
        public static float Volume(float distance, float minDistance, float maxDistance)
        {
            if (distance <= minDistance)
            {
                return 1f;
            }

            if (maxDistance <= minDistance || distance >= maxDistance)
            {
                return 0f;
            }

            return (maxDistance - distance) / (maxDistance - minDistance);
        }

        private static float Clamp(float value, float min, float max) =>
            value < min ? min : value > max ? max : value;
    }
}
