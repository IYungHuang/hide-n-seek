namespace HideNSeek.Core
{
    /// <summary>
    /// How much a body can still give. Being out of breath lowers how hard the legs push and how fast the body can go,
    /// but never below the body's walk: a winded runner slows to a walk, not slower than one.
    /// </summary>
    public static class Effort
    {
        /// <summary>Fraction of the drive force tired legs still have.</summary>
        public const float TiredDriveFraction = 0.5f;

        /// <summary>Top speed for a gait at this effort (0 = spent, 1 = fresh). Gaits at or below the walk ignore effort.</summary>
        public static float TopSpeed(float walkSpeed, float gaitTopSpeed, float effort)
        {
            if (gaitTopSpeed <= walkSpeed)
            {
                return gaitTopSpeed;
            }

            return walkSpeed + (gaitTopSpeed - walkSpeed) * Clamp01(effort);
        }

        public static float DriveForce(float bodyDrive, float effort)
        {
            return bodyDrive * (TiredDriveFraction + (1f - TiredDriveFraction) * Clamp01(effort));
        }

        private static float Clamp01(float value) => value < 0f ? 0f : (value > 1f ? 1f : value);
    }
}
