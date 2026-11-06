using System;

namespace HideNSeek.Core
{
    /// <summary>
    /// How strongly the air of the abyss draws at a door that opens onto it, as 0..1 of the wind's and the dust's full strength. Looks and
    /// sound only, chosen by ear and eye (no airflow is computed): a shut door lets a little through, the 20 degree crack of a peek all of it.
    /// </summary>
    public static class AbyssDraftRules
    {
        public const float ShutStrength = 0.15f;
        public const float FullOpenDegrees = 20f;

        public static float Strength(float angleDegrees)
        {
            float open = Math.Min(1f, Math.Abs(angleDegrees) / FullOpenDegrees);
            return ShutStrength + (1f - ShutStrength) * open;
        }
    }
}
