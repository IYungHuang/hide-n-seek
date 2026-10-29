namespace HideNSeek.Core
{
    /// <summary>Tentative numbers; expect tuning after playtests.</summary>
    public sealed class ShoveTuning
    {
        public float MinClosingSpeed = 1.5f;
        public float ProgressPerRatio = 0.14f;
        public float MaxProgress = 0.9f;
        public float CooldownSeconds = 0.6f;
        public float StaminaCost = 20f;
        public float StaggerSeconds = 0.4f;
        public float RetargetWindowSeconds = 2f;
    }

    /// <summary>What a teammate's shove does to the struggle: momentum against the oni's mass, never more than a big step.</summary>
    public static class ShoveRules
    {
        public static float Progress(float shoverMass, float closingSpeed, float oniMass, ShoveTuning tuning)
        {
            if (tuning == null || float.IsNaN(shoverMass) || float.IsNaN(closingSpeed) || float.IsNaN(oniMass) ||
                shoverMass <= 0f || oniMass <= 0f || closingSpeed < tuning.MinClosingSpeed)
            {
                return 0f;
            }

            float ratio = shoverMass * closingSpeed / oniMass;
            return System.Math.Min(tuning.MaxProgress, tuning.ProgressPerRatio * ratio);
        }
    }
}
