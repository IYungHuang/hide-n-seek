namespace HideNSeek.Core
{
    /// <summary>
    /// Two onis going through one door in opposite directions (the user's report, 2026-11-02, "兩隻 boss 會互相阻擋"): pushing the leaves
    /// from both sides they held the door shut between them. The one further into the doorway goes on; the other waits at its own
    /// line-up point (outside the leaves' sweep) until the way is clear. Progress is how far each is along its own axis of travel from
    /// the door's middle (negative before the door); within 5 cm the lower id goes first, so the two always agree.
    /// </summary>
    public static class DoorwayPriority
    {
        public const float Tie = 0.05f;

        /// <summary>True when the oni at <paramref name="myAlong"/> should give way to the one at <paramref name="otherAlong"/>.</summary>
        public static bool Yields(float myAlong, int myId, float otherAlong, int otherId)
        {
            if (otherAlong > myAlong + Tie)
            {
                return true;
            }

            if (myAlong > otherAlong + Tie)
            {
                return false;
            }

            return otherId < myId;
        }
    }
}
