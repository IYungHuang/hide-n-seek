namespace HideNSeek.Core
{
    /// <summary>
    /// How wide an oni sees at speed (the user's pick, 2026-11-05): a body running flat out looks where it is going, so the cone's angle narrows
    /// from its full width at a walk to <see cref="AtFullSpeed"/> of it at a run. The range stays: what is straight ahead is still seen.
    /// </summary>
    public static class VisionRules
    {
        public const float AtFullSpeed = 0.8f;

        public static float HalfAngle(float fullHalfAngle, float speed, float walkSpeed, float runSpeed)
        {
            if (runSpeed <= walkSpeed)
            {
                return fullHalfAngle;
            }

            float share = (speed - walkSpeed) / (runSpeed - walkSpeed);
            share = share < 0f ? 0f : share > 1f ? 1f : share;
            return fullHalfAngle * (1f - (1f - AtFullSpeed) * share);
        }
    }
}
