namespace HideNSeek.Core
{
    public static class CatchRules
    {
        /// <summary>
        /// A grab lands when the target is within reach on the ground and its body overlaps the heights the grab sweeps.
        /// All heights are world heights. A body under the grab (sliding) is missed.
        /// </summary>
        public static bool InReach(float flatDistance, float reach, float grabBottom, float grabTop, float targetBottom, float targetTop)
        {
            return flatDistance <= reach && targetTop >= grabBottom && targetBottom <= grabTop;
        }
    }
}
