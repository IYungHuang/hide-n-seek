using System;

namespace HideNSeek.Core
{
    /// <summary>How far the hands of a grabbed player are pushed out from the chest. Only a look reads it (D-039).</summary>
    public static class GrabPushRules
    {
        /// <summary>
        /// Metres past the resting hold point: 0.05 at the start of the struggle up to 0.20 at full progress; while the escape
        /// is not advancing (<paramref name="progressRate"/> at most 0) the hands are dragged back toward the oni instead.
        /// </summary>
        public static float Reach(float progress, float progressRate)
        {
            float clamped = Math.Max(0f, Math.Min(1f, progress));
            float reach = 0.05f + 0.15f * clamped;
            return progressRate > 0f ? reach : reach * 0.25f - 0.04f;
        }
    }
}
